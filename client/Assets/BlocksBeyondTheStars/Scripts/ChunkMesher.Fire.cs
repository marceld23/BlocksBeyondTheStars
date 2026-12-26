// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The burning cell (#4519, #4521). A <c>fire</c> cell used to be a see-through cube wearing one still flame picture
    /// on all six faces. The flames are the flame view's now (<see cref="FlameView"/>, the <c>BlockFlame</c> shader), and
    /// the mesher draws what burns under them — by the fuel kind the server stamped into the cell (<see cref="FireFuel"/>):
    /// <list type="bullet">
    /// <item>a plant, a rug, oil, and every fire without a stamp: a bed of embers laid on the block below
    /// (<see cref="AddFireBed"/>) — nothing where no block carries it;</item>
    /// <item>a tree crown: the cell's shell in charred leaves, a rigid cutout like the energy fence;</item>
    /// <item>a solid block: the cube in charcoal with glowing cracks.</item>
    /// </list>
    /// The crown and the block are drawn by the ordinary cube path with a few values replaced
    /// (<see cref="BuildGeometry"/>), so they get its face culling, its light and its ambient occlusion; all three glow
    /// with the torch's flicker (tint mode 7). A lit torch wears its stick without the painted flame.
    /// <para>
    /// Only where the flame view draws the flames: the streamed world chunks, and only the things it draws flames for
    /// (<see cref="GameLook.FlameLook"/>). A ship, a held miniature, an icon, a client without the flame shader and a
    /// fire or torch whose tile a player painted keep the classic flame cube and the classic torch.
    /// </para>
    /// </summary>
    public static partial class ChunkMesher
    {
        /// <summary>How strongly the embers, the charred crown and the charred block glow (the shader adds the tile's own
        /// colour times this, so the coals and cracks shine and the charcoal stays dark).</summary>
        private const float FireBodyEmission = 0.7f;

        /// <summary>The torch's flicker (tint mode 7): the glow breathes, per cell.</summary>
        private const float FireFlickerMode = 7f;

        /// <summary>How far the ember bed floats above the ground's top face, and how far its quad stays inside the
        /// cell's edge (blocks): enough to win the depth test, too little to see from the side.</summary>
        private const float FireBedLift = 0.006f, FireBedInset = 0.03f;

        [System.ThreadStatic] private static Vector3[] _fireQuadScratch;

        /// <summary>The atlas tiles of the burning things for one build; <see cref="On"/> is false where the classic
        /// flame cube stays.</summary>
        private readonly struct FireTiles
        {
            public readonly bool On;
            public readonly Rect Embers, Leaves, Block, Stick;

            public FireTiles(Rect embers, Rect leaves, Rect block, Rect stick)
            {
                On = true;
                Embers = embers;
                Leaves = leaves;
                Block = block;
                Stick = stick;
            }
        }

        /// <summary>The tiles of the burning things, or none: the build is not one the flame view draws flames for, or a
        /// tile got no atlas slot.</summary>
        private static FireTiles FireTilesFor(GameContent content, BlockTextureAtlas atlas, bool liveFlames)
        {
            if (!liveFlames || atlas == null)
            {
                return default;
            }

            var slots = ShapeFaceTextures.TextureSlots(content, out _);
            if (!slots.TryGetValue(LookFlames.EmbersTile, out int embers) || !slots.TryGetValue(LookFlames.CharredLeavesTile, out int leaves)
                || !slots.TryGetValue(LookFlames.CharredTile, out int block) || !slots.TryGetValue(LookFlames.TorchStickTile, out int stick))
            {
                return default;
            }

            return new FireTiles(atlas.TileUv((ushort)embers), atlas.TileUv((ushort)leaves), atlas.TileUv((ushort)block),
                atlas.TileUv((ushort)stick));
        }

        /// <summary>
        /// True when a charred crown or block draws no face toward the neighbour: the neighbour burns too and its own
        /// body covers the face — a charred block hides behind a charred block, a charred crown behind a crown or a
        /// block. A neighbour that burns over an ember bed hides nothing.
        /// </summary>
        private static bool FireBodyHides(MeshBuild ctx, FireFuelKind own, BlockId neighbour, int nx, int ny, int nz)
        {
            if (!ctx.Traits.Has(neighbour, TraitFire) || ctx.Shape == null)
            {
                return false;
            }

            var other = FireFuel.FromStamp(ctx.Shape(nx, ny, nz));
            return other == FireFuelKind.Block || (own == FireFuelKind.Crown && other == FireFuelKind.Crown);
        }

        /// <summary>
        /// The bed of embers under a fire that burns something small: one quad a hair above the top face of the block
        /// below, wearing the cut-out ember tile turned by the cell's hash, glowing and flickering. Nothing when the block
        /// below is no plain opaque cube — a fire in the air (a burning vine) is flames only.
        /// </summary>
        private static void AddFireBed(ChunkMeshData data, MeshBuild ctx, Rect uv, int x, int y, int z, int wx, int wy, int wz)
        {
            var below = ctx.World(wx, wy - 1, wz);
            if (below.IsAir || ctx.Traits.ExposesOpaqueFace(below) || ctx.ShapedNeighbourOpens(wx, wy - 1, wz))
            {
                return;
            }

            const int Top = 0;
            var q = FaceQuad(new Vector3(x, y - 1, z), Top, ref _fireQuadScratch);
            var lift = new Vector3(0f, FireBedLift, 0f);
            float sky = ctx.Light.Skylight(wx, wy, wz);
            Vector3 bl = ctx.Light.BlockLightAt(wx, wy, wz), blDir = ctx.Light.BlockLightDirAt(wx, wy, wz);
            var col = new Color(0f, 0f, FaceShade(Top), FireBodyEmission); // no gloss, no metal, the top face's shade, the glow
            var leaf = new Vector4(LeafCodeRigid, 0f, 0f, 0f);
            Vector3 tan3 = (q[3] - q[0]).normalized;
            float hand = Vector3.Dot(Vector3.Cross(Vector3.up, tan3), q[1] - q[0]) < 0f ? -1f : 1f;
            var tan = new Vector4(tan3.x, tan3.y, tan3.z, hand);
            Vector3 centre = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
            int turn = unchecked((wx * 73856093) ^ (wy * 19349663) ^ (wz * 83492791)) & 3;
            var verts = data.Verts;
            int first = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = Vector3.Lerp(q[i], centre, FireBedInset * 2f);
                verts.Add(p + lift);
                // The picture turns by quarter turns round the cell's middle, so a burning meadow is no row of stamps.
                float u = Mathf.Clamp01(p.x - x), v = Mathf.Clamp01(p.z - z);
                for (int t = 0; t < turn; t++)
                {
                    (u, v) = (1f - v, u);
                }

                data.Uvs.Add(new Vector2(uv.xMin + (u * uv.width), uv.yMin + (v * uv.height)));
                data.Colors.Add(col);
                data.Tangents.Add(tan);
                data.SkyUv.Add(new Vector2(sky, FireFlickerMode));
                data.LeafUv.Add(leaf);
                data.BlockLight.Add(bl);
                data.BlockLightDir.Add(blDir);
            }

            var tris = data.OpaqueTris;
            tris.Add(first); tris.Add(first + 1); tris.Add(first + 2);
            tris.Add(first); tris.Add(first + 2); tris.Add(first + 3);
        }
    }
}

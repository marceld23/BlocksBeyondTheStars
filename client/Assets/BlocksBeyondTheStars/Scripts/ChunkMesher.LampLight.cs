// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // The lamp light of a building form (a slab, a stair, an awning): it read one cell, the one above it, for all its vertices, so
    // an awning under a lit window changed its colour from block to block. On Medium and High (GameLook.SmoothLampLight) it reads
    // the corners of that same cell, by the rule of the cubes beside it.
    public static partial class ChunkMesher
    {
        /// <summary>Lays the corner light over a form's vertices, from <paramref name="first"/> on, by their place in the cell. A form
        /// with a solid block on top keeps its one value: the corners would bring it light from beyond that block.</summary>
        private static void SmoothFormLight(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, int first, Vector3 light, Vector3 dir)
        {
            int x = cell.Wx, y = cell.Wy, z = cell.Wz;
            if (!ctx.SmoothLamp || !ctx.Light.NearLit(x, y + 1, z) || !ctx.Traits.ExposesOpaqueFace(ctx.World(x, y + 1, z)))
            {
                return;
            }

            var c = DeviceCellScratch();
            if (!ctx.Ao.FaceCornerBlockLight(c.CornerLight, c.CornerLightDir, x, y, z, 0, light, dir))
            {
                return; // all four corners dark, as the one value is
            }

            for (int i = first; i < data.Verts.Count; i++)
            {
                Vector2 at = CubeFaceFraction(0, data.Verts[i] - cell.Local);
                at = new Vector2(Mathf.Clamp01(at.x), Mathf.Clamp01(at.y)); // a form may stand out of its cell
                data.BlockLight[i] = CornerValue(c.CornerLight, 0, at);
                data.BlockLightDir[i] = CornerValue(c.CornerLightDir, 0, at);
            }
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The geyser's opening (#4709): <see cref="VentForm"/> drawn into the vent's cell — a square cut out of the ground's top face, a
    /// low broken rim of stone over its border and a dark shaft below. Only where air lies over the vent; its sides, its underside,
    /// its cut edges and its collider stay the cube's, so nobody falls in.
    /// <para>
    /// Rim and shaft wear the ground's own tile, under living plants the earth's (<see cref="VentGroundRules.OpeningOf"/>); the
    /// <c>stone</c> tile would be the same grey on every world. All presets and the browser draw the same form.
    /// </para>
    /// </summary>
    public static partial class ChunkMesher
    {
        /// <summary>The tint mode that multiplies the tile by the colour in TEXCOORD2.yzw (the hull paint's).</summary>
        private const float VentShaftMode = 2f;

        /// <summary>Cuts the opening's square out of the ground's top face, whose quad and streams were just added: four quads around
        /// it take the place of the one. The outer corners stay as they are, so nothing shows at the neighbours; the inner ones read
        /// every stream between them and are darker, the rim's shadow on the ground.</summary>
        private static void OpenVentTop(ChunkMeshData data, Vector3 cell, float relief)
        {
            int o = data.Verts.Count - 4; // FaceQuad's order: (x0, z0), (x0, z1), (x1, z1), (x1, z0)
            Vector3 low = data.Verts[o], high = data.Verts[o + 2];
            for (int i = 0; i < 4; i++)
            {
                float x = cell.x + (i < 2 ? VentForm.CutLow : VentForm.CutHigh);
                float z = cell.z + (i is 1 or 2 ? VentForm.CutHigh : VentForm.CutLow);
                float u = (x - low.x) / (high.x - low.x), v = (z - low.z) / (high.z - low.z);
                float w0 = (1f - u) * (1f - v), w1 = (1f - u) * v, w2 = u * v, w3 = u * (1f - v);
                Color c = (data.Colors[o] * w0) + (data.Colors[o + 1] * w1) + (data.Colors[o + 2] * w2) + (data.Colors[o + 3] * w3);
                c.b *= StepAngleShade;
                float sky = (data.SkyUv[o].x * w0) + (data.SkyUv[o + 1].x * w1) + (data.SkyUv[o + 2].x * w2) + (data.SkyUv[o + 3].x * w3);
                data.Verts.Add(new Vector3(x, low.y, z));
                data.Colors.Add(c);
                data.Uvs.Add((data.Uvs[o] * w0) + (data.Uvs[o + 1] * w1) + (data.Uvs[o + 2] * w2) + (data.Uvs[o + 3] * w3));
                data.Tangents.Add(data.Tangents[o]);
                data.SkyUv.Add(new Vector2(sky, data.SkyUv[o].y));
                data.LeafUv.Add(data.LeafUv[o]);
                data.BlockLight.Add((data.BlockLight[o] * w0) + (data.BlockLight[o + 1] * w1) + (data.BlockLight[o + 2] * w2)
                    + (data.BlockLight[o + 3] * w3));
                data.BlockLightDir.Add((data.BlockLightDir[o] * w0) + (data.BlockLightDir[o + 1] * w1) + (data.BlockLightDir[o + 2] * w2)
                    + (data.BlockLightDir[o + 3] * w3));
            }

            data.MarkRelief(o + 4, relief);
            var tris = data.OpaqueTris;
            tris.RemoveRange(tris.Count - 6, 6);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) & 3;
                AddPolygon(data, o + i, o + j, o + 4 + j);
                AddPolygon(data, o + i, o + 4 + j, o + 4 + i);
            }
        }

        private static void AddPolygon(ChunkMeshData data, int a, int b, int c)
        {
            data.OpaqueTris.Add(a);
            data.OpaqueTris.Add(b);
            data.OpaqueTris.Add(c);
        }

        /// <summary>Adds rim and shaft of the vent in <paramref name="ground"/>'s cell. <paramref name="look"/> = the look the cube path
        /// gave the ground's faces.</summary>
        private static void AddVentForm(ChunkMeshData data, MeshBuild ctx, in MeshCell ground, in CubeLook look)
        {
            var c = DeviceCellScratch();
            int wx = ground.Wx, wy = ground.Wy, wz = ground.Wz;
            float sky = ctx.Light.Skylight(wx, wy + 1, wz);
            Vector3 light = ctx.Light.BlockLightAt(wx, wy + 1, wz), dir = ctx.Light.BlockLightDirAt(wx, wy + 1, wz);
            var ao = ctx.Ao.FaceAo(wx, wy, wz, 0);
            for (int f = 0; f < 6; f++)
            {
                c.Set(f, f == 0, sky, light, dir, ao);
                c.LightSide[f] = 0; // everything stands in the light of the vent's top side
            }

            c.Lit[0] = ctx.Light.NearLit(wx, wy + 1, wz)
                && ctx.Ao.FaceCornerBlockLight(c.CornerLight, c.CornerLightDir, wx, wy, wz, 0, light, dir);
            c.SkyVaries[0] = ctx.SmoothLamp && ctx.Ao.FaceCornerSky(c.CornerSky, 0, wx, wy, wz, 0, sky);

            var stone = VentStone(ctx, in ground, look, c, out float mode, out var leaf);
            float relief = ctx.Traits.ReliefOf(stone.Id);
            foreach (var face in VentForm.Faces(VentForm.VariantOf(wx, wy, wz)))
            {
                int first = data.Verts.Count;
                if (face.IsShaft)
                {
                    AddShaftFace(data, stone.Local, face, c);
                }
                else
                {
                    AddRimFace(data, in stone, face, c, mode + (c.Anim[face.Dir] && !face.IsSlanted ? stone.AnimCode : 0f), leaf);
                    if (!face.IsSlanted && face.IsQuad) // a relief run covers four vertices
                    {
                        data.MarkRelief(first, relief);
                    }
                }

                if (face.IsSlanted)
                {
                    data.MarkCut(first, face.Corners);
                }

                AddPolygon(data, first, first + 1, first + 2);
                if (face.IsQuad)
                {
                    AddPolygon(data, first, first + 2, first + 3);
                }
            }
        }

        /// <summary>The block rim and shaft are made of, with its tiles laid into <paramref name="c"/>: the ground as it is drawn, or the
        /// earth under a cover of living plants.</summary>
        private static MeshCell VentStone(MeshBuild ctx, in MeshCell ground, in CubeLook look, DeviceCell c, out float mode, out Vector4 leaf)
        {
            var traits = ctx.Traits;
            string own = traits.Content.BlockById(ground.Id)?.Key ?? string.Empty, below = VentGroundRules.OpeningOf(own);
            var earth = below == own ? null : traits.Content.GetBlock(below);
            if (earth == null)
            {
                mode = look.TintMode;
                leaf = look.Leaf;
                c.SetCubeTiles(ctx.Atlas, ground.Uv, look.HasCap, look.CapUv, look.UvRot, look.Tiles, look.Front);
                return ground;
            }

            mode = 0f;
            leaf = Vector4.zero;
            var id = earth.NumericId;
            var mat = traits.MaterialOf(id);
            var tile = ctx.Atlas.TileUv(id.Value);
            c.SetCubeTiles(ctx.Atlas, tile, false, default, look.UvRot, null, -1);
            return new MeshCell(ground.X, ground.Y, ground.Z, ground.Wx, ground.Wy, ground.Wz, id, tile, mat.x, mat.y, traits.EmissionOf(id), 0f,
                false, Color.black, false, Color.black);
        }

        /// <summary>One polygon of the rim, a flat one as a terrain step's face and a cut as its strips (<c>AddStepFace</c>,
        /// <c>AddStepCut</c>). It stands on the ground, one block higher than the tile it shows.</summary>
        private static void AddRimFace(ChunkMeshData data, in MeshCell stone, in VentFace face, DeviceCell c, float mode, Vector4 leaf)
        {
            Vector3 a = VentCorner(face, 0), far = VentCorner(face, face.Corners - 1);
            Vector3 normal = Vector3.Cross(VentCorner(face, 1) - a, far - a).normalized, along = (far - a).normalized;
            float shade = face.IsSlanted ? Mathf.Clamp(0.72f + (0.28f * normal.y), 0.5f, 1f) : FaceShade(face.Dir);
            var tangent = face.IsSlanted ? new Vector4(along.x, along.y, along.z, -1f) : VentTangent(face.Dir, c.Rot[face.Dir], normal);
            for (int i = 0; i < face.Corners; i++)
            {
                Vector3 p = VentCorner(face, i), inTile = p - new Vector3(0f, VentForm.Ground, 0f);
                bool foot = face.Dir != 0 && inTile.y < 0.01f; // the angle between the stone and the ground
                data.Verts.Add(stone.Local + p);
                data.Colors.Add(new Color(stone.MatR, stone.MatG, shade * CornerAo(c.Ao[0], new Vector2(p.x, p.z)) * (foot ? StepAngleShade : 1f),
                    stone.Emission));
                data.Uvs.Add(face.IsSlanted
                    ? InTile(stone.Uv, face.Dir is 2 or 3 ? new Vector2(inTile.y, p.z) : new Vector2(p.x, face.Dir < 2 ? p.z : inTile.y))
                    : InTile(c.Tile[face.Dir], TurnFraction(CubeFaceFraction(face.Dir, inTile), c.Rot[face.Dir])));
                data.Tangents.Add(tangent);
                data.SkyUv.Add(new Vector2(c.SkyAt(face.Dir, p), mode));
                data.LeafUv.Add(leaf);
                c.AddBlockLight(data, face.Dir, p);
            }
        }

        /// <summary>One polygon of the shaft: the stone's tile without gloss, glow or relief, darker with every step down. The tint does
        /// the most of it, on every path of the shader (tint mode 2 multiplies the tile before any light); less daylight and less
        /// lamp light alone would leave the floor of a sunny vent readable, above all with traced light, which asks the scene instead
        /// of the vertex.</summary>
        private static void AddShaftFace(ChunkMeshData data, Vector3 cell, in VentFace face, DeviceCell c)
        {
            int dir = face.Dir;
            Vector3 a = VentCorner(face, 0);
            var tangent = VentTangent(dir, c.Rot[dir], Vector3.Cross(VentCorner(face, 1) - a, VentCorner(face, face.Corners - 1) - a).normalized);
            for (int i = 0; i < face.Corners; i++)
            {
                Vector3 p = VentCorner(face, i);
                float tint = VentForm.Tint(p.y), lamp = VentForm.Lamp(p.y);
                data.Verts.Add(cell + p);
                data.Colors.Add(new Color(0f, 0f, FaceShade(dir), 0f));
                data.Uvs.Add(InTile(c.Tile[dir], TurnFraction(CubeFaceFraction(dir, p), c.Rot[dir])));
                data.Tangents.Add(tangent);
                data.SkyUv.Add(new Vector2(c.SkyAt(dir, p) * VentForm.Sky(p.y), VentShaftMode));
                data.LeafUv.Add(new Vector4(0f, tint, tint, tint));
                c.AddBlockLight(data, dir, p);
                data.BlockLight[data.BlockLight.Count - 1] *= lamp;
            }
        }

        private static Vector3 VentCorner(in VentFace face, int i)
        {
            var p = face[i];
            return new Vector3(p.X, p.Y, p.Z);
        }

        private static Vector2 InTile(Rect tile, Vector2 at) => new Vector2(tile.xMin + (at.x * tile.width), tile.yMin + (at.y * tile.height));

        /// <summary>The tangent of <c>AddFace</c> for a face along <paramref name="dir"/> with these quarter turns, laid into the plane of
        /// <paramref name="normal"/>.</summary>
        private static Vector4 VentTangent(int dir, int rot, Vector3 normal)
        {
            CubeFaceAxes(dir, out var u, out var v);
            Vector3 tan = (rot & 3) switch { 1 => v, 2 => -u, 3 => -v, _ => u };
            Vector3 bit = (rot & 3) switch { 1 => -u, 2 => -v, 3 => u, _ => v };
            tan = (tan - (normal * Vector3.Dot(normal, tan))).normalized;
            float hand = Vector3.Dot(Vector3.Cross(normal, tan), bit) < 0f ? -1f : 1f;
            return new Vector4(tan.x, tan.y, tan.z, hand);
        }
    }
}

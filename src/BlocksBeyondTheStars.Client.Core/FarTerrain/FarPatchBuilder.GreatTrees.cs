// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>
    /// The lone great trees on the horizon (terrain generation 62). Unlike the silhouettes of the woods these are the world's real
    /// trees: they stand where the generator roots them, at their true height and width, because a player sees one from far away
    /// and walks to it. The boxes lie a little inside the real crown, so nothing peeps out beside it where its chunks are drawn.
    /// </summary>
    public sealed partial class FarPatchBuilder
    {
        private const float GreatInside = 0.86f; // a box's half width, of the crown's own radius at that height

        private static readonly uint GreatTrunk = PackColour(FloraTints.Mahogany, 0.8f);

        private readonly bool _greatWanted;
        private List<LoneGreatTree>? _great;

        /// <summary>The patch's great trees: one look at the generator, as the sampling's last step on the sampling's thread.</summary>
        private List<LoneGreatTree> GreatTrees()
        {
            if (_great == null)
            {
                _great = new List<LoneGreatTree>();
                _source.LoneGreatTreesIn(Key.OriginX, Key.OriginZ, _n * _cell, _great);
            }

            return _great;
        }

        private void AppendGreatTrees(FarPatchGeometry geo, FarTreePlan plan)
        {
            var trees = GreatTrees();
            if (trees.Count == 0)
            {
                return;
            }

            var mesh = NewMesh(geo.VertexCount);
            foreach (var tree in trees)
            {
                AddGreatTree(mesh, tree, tree.X - Key.OriginX, tree.Z - Key.OriginZ, FarTerrainLayout.HeightOffset(Key.Level) - 0.6f, plan);
            }

            Merge(geo, mesh);
            NoteOverhang(geo, mesh);
        }

        /// <summary>One tree on its root column (<paramref name="rx"/>, <paramref name="rz"/>); <paramref name="sink"/> lets the trunk
        /// reach the far ground, which lies a little under the true one.</summary>
        private static void AddGreatTree(FloatMesh mesh, in LoneGreatTree tree, int rx, int rz, float sink, FarTreePlan plan)
        {
            var size = tree.Size;
            uint look = Mix(tree.X, tree.Z, plan.Seed);
            uint crown = Shade(plan.Crown, 0.84f + ((look & 0xF) * 0.012f)), top = Shade(crown, 1.14f);
            float ground = tree.BaseY + 1f, x = rx + 0.5f, z = rz + 0.5f, r = size.CrownRadius;
            float trunk = size.Trunk * 0.5f, off = trunk - (size.Trunk / 2);
            Box(mesh, rx + off, ground + sink, rz + off, trunk, size.Height - 1f - sink, GreatTrunk, GreatTrunk);
            if (tree.Form == GreatTreeForm.Conifer)
            {
                float foot = ground + (size.Height * 0.25f), step = size.Height * 0.75f / 4f;
                for (int k = 0; k < 4; k++)
                {
                    float half = 1f + ((r - 1f) * (1f - ((k + 0.35f) / 4f)));
                    Box(mesh, x, foot + (k * step), z, half * GreatInside, step, Shade(crown, 0.94f + (k * 0.03f)), top);
                }

                Box(mesh, x, foot + (4f * step), z, 0.6f, 2f, crown, top);
                return;
            }

            float middle = ground + size.Height - 1.5f, ry = size.CrownHalfHeight;
            Layer(mesh, x, middle, z, r, ry, -0.8f, -0.4f, Shade(crown, 0.9f), crown);
            Layer(mesh, x, middle, z, r, ry, -0.4f, 0.35f, crown, top);
            Layer(mesh, x, middle, z, r, ry, 0.35f, 0.82f, Shade(crown, 1.05f), top);

            // Two of the leaf balls at the branches' ends, on opposite sides: they break the outline of the dome.
            float out1 = r * 0.7f, ball = Math.Max(2f, size.Trunk * 0.6f), high = ground + (size.Height * 0.6f);
            bool along = (look & 0x10) != 0;
            Box(mesh, x + (along ? out1 : 0f), high, z + (along ? 0f : out1), ball, ball * 1.8f, Shade(crown, 0.95f), top);
            Box(mesh, x - (along ? out1 : 0f), high + 2f, z - (along ? 0f : out1), ball, ball * 1.8f, crown, top);
        }

        /// <summary>One box of a domed crown between two heights, given as shares of its half height; as wide as the dome is at the
        /// end farther from its middle.</summary>
        private static void Layer(FloatMesh mesh, float x, float middle, float z, float r, float ry, float from, float to, uint side, uint top)
        {
            float end = Math.Max(Math.Abs(from), Math.Abs(to));
            float half = r * (float)Math.Sqrt(1.0 - (end * end)) * (end > 0.5f ? 1f : GreatInside + 0.06f);
            Box(mesh, x, middle + (from * ry), z, half, (to - from) * ry, side, top);
        }

        private static uint PackColour((float R, float G, float B) c, float by)
            => ((uint)(c.B * by * 255f) << 16) | ((uint)(c.G * by * 255f) << 8) | (uint)(c.R * by * 255f);
    }
}

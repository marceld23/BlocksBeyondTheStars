// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Crystal far forms: what a crystal plant looks like beyond the range of the plant bodies, and at any distance on the
    /// presets that draw no bodies. Its collider is a cone (<c>BlockShapeGeometry</c>, twelve sides), and the cone used to be the
    /// far picture as well, so a cluster of cut stones turned into one smooth cone where the range ends. These are the near
    /// bodies (<c>PlantForms.Solid</c>) with as few facets as the outline needs, in the same measures:
    /// <list type="bullet">
    /// <item><b>cluster</b> (<c>flora_crystal</c>): the tall stone in the middle, five-sided, and two small ones leaning out;</item>
    /// <item><b>shards</b> (<c>flora_shardbloom</c>): a short stalk and five shards fanned out around an upright one;</item>
    /// <item><b>cup</b> (<c>flora_emberbloom</c>): the stalk, six pointed petals (drawn from both sides) and the heart.</item>
    /// </list>
    /// At most <see cref="MaxVertices"/> vertices each, about the cone's. All flat facets inside the cell's 0..1 box, standing on its floor;
    /// a few turned variants, so neighbours do not stand in step. Pure: the same facets for every client. Display only.
    /// </summary>
    public static class CrystalFarForms
    {
        /// <summary>The kinds of far form; <see cref="None"/> = the block has none.</summary>
        public const byte None = 0, Cluster = 1, Shards = 2, Cup = 3;

        /// <summary>Turned variants per kind.</summary>
        public const int Variants = 8;

        /// <summary>The most vertices of a far form. The cone they stand in for has 72 (twelve sides and its floor).</summary>
        public const int MaxVertices = 80;

        /// <summary>A flat facet, a quad (A..D) or a triangle (A..C); its outward normal is (B − A) × (D − A), for a triangle
        /// (B − A) × (C − A).</summary>
        public readonly struct Facet
        {
            public Facet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool isQuad)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                IsQuad = isQuad;
            }

            public Vector3 A { get; }

            public Vector3 B { get; }

            public Vector3 C { get; }

            public Vector3 D { get; }

            public bool IsQuad { get; }

            /// <summary>The outward normal, not normalised.</summary>
            public Vector3 Normal => Vector3.Cross(B - A, (IsQuad ? D : C) - A);

            /// <summary>Where a corner of the facet lies on the block's tile (0..1): as high as it stands in the cell, and
            /// sideways by the axis the facet looks along least. The height is not a matter of taste: the block shader bends a
            /// solid plant by its place on the tile (<c>BbtsBlockSway</c>), so facets that meet in a corner must agree on it,
            /// or the stone opens along its edges in the wind.</summary>
            public Vector2 OnTile(Vector3 corner)
            {
                var n = Normal;
                return new Vector2(Math.Abs(n.X) >= Math.Abs(n.Z) ? corner.Z : corner.X, corner.Y);
            }
        }

        /// <summary>The far form of a block, by its key: every plant whose solid shape is the cone. <c>flora_frostflower</c> is
        /// one of them by its shape, but it is no solid plant today: it is drawn as a crossed picture and never asks.</summary>
        public static byte KindOf(string? key) => key switch
        {
            "flora_crystal" => Cluster,
            "flora_shardbloom" or "flora_frostflower" => Shards,
            "flora_emberbloom" => Cup,
            _ => None,
        };

        /// <summary>The facets of a kind, one of its <see cref="Variants"/>.</summary>
        public static List<Facet> Build(int kind, int variant)
        {
            var f = new List<Facet>();
            float turn = variant * 2.39996f; // the golden angle: no two variants look the same way
            switch (kind)
            {
                case Cluster:
                    AddCluster(f, turn, variant);
                    break;
                case Shards:
                    AddShards(f, turn, variant);
                    break;
                case Cup:
                    AddCup(f, turn);
                    break;
            }

            return f;
        }

        /// <summary>0..1, a different value per variant and <paramref name="roll"/>.</summary>
        private static float Vary(int variant, int roll) => ((variant * 5) + (roll * 3)) % Variants / (float)(Variants - 1);

        private static Vector3 Around(float angle) => new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle));

        /// <summary>The direction that leans away from upright by <paramref name="lean"/> (radians) toward <paramref name="angle"/>.</summary>
        private static Vector3 Leaning(float angle, float lean) => (Around(angle) * (float)Math.Sin(lean)) + (Vector3.UnitY * (float)Math.Cos(lean));

        private static void AddCluster(List<Facet> f, float turn, int variant)
        {
            var foot = new Vector3(0.5f, 0f, 0.5f);
            AddStone(f, foot, Leaning(turn + 2f, 0.05f), 0.21f, 0.74f + (0.12f * Vary(variant, 0)), 5, turn);
            AddStone(f, foot + (Around(turn) * 0.15f), Leaning(turn, 0.32f + (0.12f * Vary(variant, 1))), 0.13f, 0.42f, 3, turn);
            float other = turn + 2.2f + (0.9f * Vary(variant, 2));
            AddStone(f, foot + (Around(other) * 0.17f), Leaning(other, 0.55f), 0.11f, 0.3f + (0.06f * Vary(variant, 3)), 3, other + 0.5f);
        }

        private static void AddShards(List<Facet> f, float turn, int variant)
        {
            const float Heart = 0.28f;
            const int Count = 5;
            var middle = new Vector3(0.5f, Heart, 0.5f);
            AddStalk(f, turn, 0.05f, Heart);
            AddShard(f, middle, Vector3.UnitY, 0.085f, 0.2f, turn);
            for (int i = 0; i < Count; i++)
            {
                float angle = turn + (i * 6.2832f / Count), lean = 0.65f + (0.35f * Vary(variant, i));
                AddShard(f, middle, Leaning(angle, lean), 0.08f, 0.33f, angle);
            }
        }

        private static void AddCup(List<Facet> f, float turn)
        {
            const float Rim = 0.5f, Length = 0.27f, Half = 0.09f;
            const int Petals = 6;
            var head = new Vector3(0.5f, Rim, 0.5f);
            AddStalk(f, turn, 0.05f, Rim);
            AddShard(f, head, Vector3.UnitY, 0.07f, 0.12f, turn);
            for (int i = 0; i < Petals; i++)
            {
                float angle = turn + (i * 6.2832f / Petals);
                Vector3 along = Leaning(angle, 0.75f), side = Around(angle + 1.5708f) * Half;
                Vector3 root = head + (Around(angle) * 0.03f), middle = root + (along * (Length * 0.55f)), tip = root + (along * Length);
                f.Add(new Facet(root, middle + side, tip, middle - side, true));
                f.Add(new Facet(root, middle - side, tip, middle + side, true));
            }
        }

        /// <summary>A cut stone: from a narrow foot to its girdle at a third of its height, and up to a point — the near stone
        /// (<c>PlantForms.AddGem</c>) without the ring of its crown. What would stand under the floor is cut off there.</summary>
        private static void AddStone(List<Facet> f, Vector3 from, Vector3 axis, float girdle, float height, int sides, float turn)
        {
            Vector3 waist = from + (axis * (height * 0.34f)), point = from + (axis * height);
            for (int k = 0; k < sides; k++)
            {
                Vector3 o0 = Out(axis, turn + (k * 6.2832f / sides)) * girdle, o1 = Out(axis, turn + ((k + 1) * 6.2832f / sides)) * girdle;
                f.Add(new Facet(OnFloor(from + (o0 * 0.55f), waist + o0), OnFloor(from + (o1 * 0.55f), waist + o1), waist + o1, waist + o0, true));
                f.Add(new Facet(waist + o0, waist + o1, point, default, false));
            }
        }

        /// <summary>A shard: three sides from its foot up to a point.</summary>
        private static void AddShard(List<Facet> f, Vector3 from, Vector3 axis, float radius, float length, float turn)
        {
            for (int k = 0; k < 3; k++)
            {
                f.Add(new Facet(from + (Out(axis, turn + (k * 2.0944f)) * radius), from + (Out(axis, turn + ((k + 1) * 2.0944f)) * radius),
                    from + (axis * length), default, false));
            }
        }

        private static void AddStalk(List<Facet> f, float turn, float radius, float height)
        {
            var foot = new Vector3(0.5f, 0f, 0.5f);
            Vector3 up = Vector3.UnitY * height;
            for (int k = 0; k < 3; k++)
            {
                Vector3 a = foot + (Out(Vector3.UnitY, turn + (k * 2.0944f)) * radius), b = foot + (Out(Vector3.UnitY, turn + ((k + 1) * 2.0944f)) * radius);
                f.Add(new Facet(a, b, b + up, a + up, true));
            }
        }

        /// <summary>A foot corner under the floor moves up along its edge until it stands on it.</summary>
        private static Vector3 OnFloor(Vector3 foot, Vector3 above)
            => foot.Y >= 0f || above.Y <= foot.Y ? foot : foot + ((above - foot) * (-foot.Y / (above.Y - foot.Y)));

        /// <summary>The direction at <paramref name="angle"/> around <paramref name="axis"/>, square to it; rising angles run around
        /// so that (next − this) × axis points outward.</summary>
        private static Vector3 Out(Vector3 axis, float angle)
        {
            Vector3 u = Vector3.Normalize(Vector3.Cross(Math.Abs(axis.Y) > 0.99f ? Vector3.UnitX : Vector3.UnitY, axis)), v = Vector3.Cross(axis, u);
            return (u * (float)Math.Cos(angle)) + (v * (float)Math.Sin(angle));
        }
    }
}

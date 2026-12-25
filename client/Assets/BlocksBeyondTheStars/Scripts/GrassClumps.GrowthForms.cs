// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The shapes of the small growth (<see cref="GrowthKind"/>), one mesh per kind, 28 to 180 triangles. As everywhere in the
    /// look no colour is in them: brightness, the weight of the grass hue, the weight of the thing's own colour, the bend. No
    /// shape is taller than <see cref="GroundGrowthRules.HeightOf"/>. Few, clear, faceted bodies: what is ten centimetres tall
    /// must read at a glance or it is only noise on the ground. Wide rather than high: the height is taken by the plants one
    /// can collect.
    /// </summary>
    public sealed partial class GrassClumps
    {
        /// <summary>The weights a part of a body carries (see <see cref="Shape"/>): brightness at its foot and top, the grass hue,
        /// the thing's own colour.</summary>
        private readonly struct Tone
        {
            public Tone(float low, float high, float grass = 0f, float own = 0f)
            {
                Low = low;
                High = high;
                Grass = grass;
                Own = own;
            }

            public float Low { get; }

            public float High { get; }

            public float Grass { get; }

            public float Own { get; }
        }

        private static Mesh BuildGrowthMesh(GrowthKind kind)
        {
            var rng = new System.Random(12007 + ((int)kind * 211));
            var s = new Shape();
            float height = GroundGrowthRules.HeightOf(kind);
            switch (kind)
            {
                case GrowthKind.TuftLow: GrowTuft(s, rng, 8, height, 0.45f, 0.95f, 0.12f); break;
                case GrowthKind.TuftTall: GrowTuft(s, rng, 10, height, 0.42f, 0.70f, 0.10f); break;
                case GrowthKind.Reed: GrowReed(s, rng, height); break;
                case GrowthKind.Chips: GrowChips(s, rng, 6, 0.30f, height); break;
                case GrowthKind.Stone: GrowStone(s, rng, height); break;
                case GrowthKind.Shell: GrowShells(s, height); break;
                case GrowthKind.Twig: GrowTwig(s, height); break;
                case GrowthKind.Succulent: GrowSucculent(s, rng, height); break;
                case GrowthKind.Shard: GrowShards(s, rng, height); break;
                case GrowthKind.GlowDot: GrowGlowDots(s, rng, height); break;
                case GrowthKind.Moss: GrowDomes(s, rng, 3, 0.15f, height, new Tone(0.42f, 0.88f, 0.9f)); break;
                case GrowthKind.Mushroom: GrowMushrooms(s, rng, height); break;
                case GrowthKind.Needle: GrowNeedles(s, rng, height); break;
                case GrowthKind.Lump: GrowDomes(s, rng, 2, 0.19f, height, new Tone(0.62f, 1f)); break;
                default: GrowEmbers(s, rng, height); break;
            }

            return s.ToMesh("Growth " + kind, new Bounds(new Vector3(0f, 0.15f, 0f), new Vector3(1.4f, 0.7f, 1.4f)));
        }

        /// <summary>The dark foot: a disc of one block's radius on the ground, full in its middle and gone at its rim. Without it
        /// a stone or a tuft floats: none of these things throws a shadow.</summary>
        private static Mesh BuildFoot()
        {
            const int Sides = 9;
            var s = new Shape();
            AddBodyPoint(s, Vector3.zero, 1f, default, 0f);
            for (int k = 0; k < Sides; k++)
            {
                AddBodyPoint(s, Around(k * 6.2832f / Sides, 1f), 0f, default, 0f);
            }

            for (int k = 0; k < Sides; k++)
            {
                AddTri(s, 0, 1 + k, 1 + ((k + 1) % Sides));
            }

            return s.ToMesh("Growth foot", new Bounds(Vector3.zero, new Vector3(2f, 0.1f, 2f)));
        }

        private static float Roll(System.Random rng, float from, float to) => Mathf.Lerp(from, to, (float)rng.NextDouble());

        private static Vector3 Around(float angle, float radius) => new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

        // --- blades ---

        /// <summary>A tussock: blades of several heights splaying out of one root, the tallest in the middle.</summary>
        private static void GrowTuft(Shape s, System.Random rng, int blades, float tallest, float lowest, float splay, float foot)
        {
            for (int b = 0; b < blades; b++)
            {
                float turn = ((b * 0.618f) + (0.12f * (float)rng.NextDouble())) * 6.2832f;
                float outer = blades > 1 ? b / (blades - 1f) : 0f; // the first blade stands up, the last one lies widest
                float height = tallest * Mathf.Lerp(1f, lowest, outer) * Roll(rng, 0.9f, 1f);
                float lean = height * splay * Mathf.Lerp(0.15f, 1f, outer);
                Vector3 root = Around(turn, foot * Mathf.Sqrt(outer)), away = Around(turn + Roll(rng, -0.4f, 0.4f), 1f);
                var middle = root + (away * (lean * 0.4f)) + new Vector3(0f, height * 0.6f, 0f);
                var tip = root + (away * lean) + new Vector3(0f, height, 0f);
                AddBlade(s, root, middle, tip, Roll(rng, 0.017f, 0.024f), Roll(rng, 0.45f, 1f), (float)rng.NextDouble(), 1f);
            }
        }

        /// <summary>Reeds: stiff, slim stalks close together, every other one with a dark head — far lower than a real reed plant.</summary>
        private static void GrowReed(Shape s, System.Random rng, float tallest)
        {
            const float Head = 0.010f;
            for (int b = 0; b < 6; b++)
            {
                float turn = ((b * 0.618f) + 0.1f) * 6.2832f;
                float height = (tallest - (Head * 3.6f)) * (1f - (0.09f * b));
                Vector3 root = Around(turn, 0.03f + (0.012f * b)), away = Around(turn, height * Roll(rng, 0.06f, 0.2f));
                var tip = root + away + new Vector3(0f, height, 0f);
                float phase = (float)rng.NextDouble();
                AddBlade(s, root, root + (away * 0.4f) + new Vector3(0f, height * 0.6f, 0f), tip, 0.011f, Roll(rng, 0.4f, 0.9f), phase, 0.8f);
                if (b % 2 == 0)
                {
                    AddHead(s, tip + new Vector3(0f, Head * 1.8f, 0f), Head, phase, 0.8f * (height / 0.32f));
                }
            }
        }

        // --- stones ---

        private static void GrowChips(Shape s, System.Random rng, int chips, float wide, float height)
        {
            for (int i = 0; i < chips; i++)
            {
                float size = i == 0 ? 0.11f : Roll(rng, 0.045f, 0.08f);
                var at = Around(((i * 0.618f) + 0.2f) * 6.2832f, wide * Mathf.Sqrt(i / (float)chips));
                AddChip(s, rng, at, size, i == 0 ? height : height * Roll(rng, 0.4f, 0.75f));
            }
        }

        /// <summary>One flat, angular chip: five uneven corners and a tilted top.</summary>
        private static void AddChip(Shape s, System.Random rng, Vector3 at, float radius, float height)
        {
            const int Corners = 5;
            int first = s.Verts.Count;
            float turn = Roll(rng, 0f, 6.28f), tilt = Roll(rng, 0f, 6.28f);
            for (int ring = 0; ring < 2; ring++)
            {
                for (int k = 0; k < Corners; k++)
                {
                    float a = turn + (k * 6.2832f / Corners);
                    float r = radius * (0.78f + (0.22f * Mathf.Cos((k * 2.4f) + turn))) * (ring == 0 ? 1.12f : 0.86f);
                    float y = ring == 0 ? -0.01f : height * (0.8f + (0.2f * Mathf.Cos(a - tilt)));
                    AddBodyPoint(s, at + Around(a, r) + new Vector3(0f, y, 0f), ring == 0 ? 0.42f : 0.80f, default, 0f);
                }
            }

            for (int k = 0; k < Corners; k++)
            {
                int a = first + k, b = first + ((k + 1) % Corners);
                AddQuad(s, a, b, b + Corners, a + Corners);
            }

            int top = first + Corners;
            for (int k = 1; k < Corners - 1; k++)
            {
                AddTri(s, top, top + k, top + k + 1);
            }
        }

        /// <summary>A stone with two chips at its foot; its top carries the grass hue, which only living soil gives a share
        /// (moss).</summary>
        private static void GrowStone(Shape s, System.Random rng, float height)
        {
            AddDome(s, rng, Vector3.zero, 0.17f, height, 7, new Tone(0.40f, 0.84f, 0.75f), 0.16f);
            AddChip(s, rng, new Vector3(0.23f, 0f, 0.05f), 0.07f, height * 0.4f);
            AddChip(s, rng, new Vector3(-0.09f, 0f, 0.22f), 0.05f, height * 0.3f);
        }

        /// <summary>Cinder with a glowing seam: dark lumps, the melt's colour in one crack of each.</summary>
        private static void GrowEmbers(Shape s, System.Random rng, float height)
        {
            for (int i = 0; i < 3; i++)
            {
                var at = Around(((i * 0.37f) + 0.1f) * 6.2832f, i == 0 ? 0f : 0.13f);
                int first = s.Verts.Count;
                float size = 1f - (0.24f * i);
                AddDome(s, rng, at, 0.07f * size, height * size, 6, new Tone(0.12f, 0.34f), 0.2f);
                for (int seam = 0; seam < 2; seam++)
                {
                    int point = first + (seam * 6) + ((i * 2) % 6); // one corner, foot and shoulder: a seam that runs up the lump
                    var tone = s.Tones[point];
                    s.Tones[point] = new Color(0.9f, tone.g, 1f, tone.a);
                }
            }
        }

        // --- round things ---

        private static void GrowDomes(Shape s, System.Random rng, int domes, float radius, float height, Tone tone)
        {
            for (int i = 0; i < domes; i++)
            {
                float size = 1f - (0.24f * i);
                AddDome(s, rng, Around(((i * 0.4f) + 0.15f) * 6.2832f, i == 0 ? 0f : radius * 1.05f), radius * size, height * size, 7, tone, 0.1f);
            }
        }

        /// <summary>A low dome of two rings and a top point. <paramref name="rough"/> = how uneven its outline is.</summary>
        private static void AddDome(Shape s, System.Random rng, Vector3 at, float radius, float height, int sides, Tone tone, float rough)
        {
            int first = s.Verts.Count;
            float turn = Roll(rng, 0f, 6.28f);
            for (int ring = 0; ring < 2; ring++)
            {
                for (int k = 0; k < sides; k++)
                {
                    float a = turn + (k * 6.2832f / sides);
                    float r = radius * (ring == 0 ? 1f : 0.74f) * Roll(rng, 1f - rough, 1f + rough);
                    float y = ring == 0 ? -0.01f : height * Roll(rng, 0.58f, 0.74f);
                    var here = new Tone(0f, 0f, tone.Grass * (ring == 0 ? 0.3f : 0.8f), tone.Own);
                    AddBodyPoint(s, at + Around(a, r) + new Vector3(0f, y, 0f), Mathf.Lerp(tone.Low, tone.High, ring * 0.65f), here, 0f);
                }
            }

            int top = s.Verts.Count;
            AddBodyPoint(s, at + new Vector3(0f, height, 0f), tone.High, tone, 0f);
            for (int k = 0; k < sides; k++)
            {
                int a = first + k, b = first + ((k + 1) % sides);
                AddQuad(s, a, b, b + sides, a + sides);
                AddTri(s, a + sides, b + sides, top);
            }
        }

        /// <summary>Two ribbed fans, one flat on the ground, one half leaning on it.</summary>
        private static void GrowShells(Shape s, float height)
        {
            AddFan(s, new Vector3(-0.09f, 0f, 0f), 0.3f, 0.093f, height * 0.6f);
            AddFan(s, new Vector3(0.13f, 0f, 0.10f), 2.4f, 0.068f, height);
        }

        private static void AddFan(Shape s, Vector3 hinge, float turn, float radius, float height)
        {
            const int Ribs = 6;
            int first = s.Verts.Count;
            var pale = new Tone(0f, 0f, 0f, 0.85f);
            AddBodyPoint(s, hinge + new Vector3(0f, 0.004f, 0f), 0.55f, pale, 0f);
            for (int ring = 0; ring < 2; ring++)
            {
                for (int k = 0; k <= Ribs; k++)
                {
                    float a = turn + Mathf.Lerp(-1.15f, 1.15f, k / (float)Ribs);
                    float rib = (k & 1) == 0 ? 1f : 0.82f; // the ribs: every other line higher and lighter
                    float y = ring == 0 ? height * rib : height * 0.12f;
                    var at = hinge + Around(a, radius * (ring == 0 ? 0.55f : 1.15f * Mathf.Lerp(0.94f, 1f, rib)));
                    AddBodyPoint(s, at + new Vector3(0f, y, 0f), (ring == 0 ? 0.95f : 0.78f) * rib, pale, 0f);
                }
            }

            for (int k = 0; k < Ribs; k++)
            {
                int inner = first + 1 + k, outer = inner + Ribs + 1;
                AddTri(s, first, inner, inner + 1);
                AddQuad(s, inner, outer, outer + 1, inner + 1);
            }
        }

        // --- stems and spikes ---

        /// <summary>A dry branch on the ground: one stick with two forks, one end lifted.</summary>
        private static void GrowTwig(Shape s, float height)
        {
            var bark = new Tone(0.5f, 0.8f, 0f, 0.9f);
            Vector3 foot = new Vector3(-0.28f, 0.011f, -0.03f), fork = new Vector3(0.03f, 0.022f, 0.03f), end = new Vector3(0.28f, height - 0.011f, -0.04f);
            AddStem(s, foot, fork, 0.017f, 0.014f, bark, 0f);
            AddStem(s, fork, end, 0.014f, 0.007f, bark, 0f);
            AddStem(s, fork, new Vector3(0.17f, 0.028f, 0.20f), 0.010f, 0.006f, bark, 0f);
            AddStem(s, new Vector3(-0.13f, 0.017f, 0f), new Vector3(-0.03f, 0.063f, -0.17f), 0.010f, 0.006f, bark, 0f);
        }

        /// <summary>A three-sided stem from one point to another. <paramref name="bend"/> = how far the wind moves its upper end.</summary>
        private static void AddStem(Shape s, Vector3 from, Vector3 to, float thick, float thin, Tone tone, float bend)
        {
            int first = s.Verts.Count;
            Vector3 along = (to - from).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, along);
            for (int ring = 0; ring < 2; ring++)
            {
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.0944f, r = ring == 0 ? thick : thin;
                    var at = (ring == 0 ? from : to) + (side * (Mathf.Cos(a) * r)) + (up * (Mathf.Sin(a) * r));
                    AddBodyPoint(s, at, ring == 0 ? tone.Low : tone.High, tone, ring * bend);
                }
            }

            for (int k = 0; k < 3; k++)
            {
                int a = first + k, b = first + ((k + 1) % 3);
                AddQuad(s, a, b, b + 3, a + 3);
            }

            AddTri(s, first + 3, first + 4, first + 5);
        }

        /// <summary>A spike: a base of <paramref name="sides"/> corners, a shoulder and a point — a crystal, a needle of ice, a fat
        /// leaf.</summary>
        private static void AddSpike(Shape s, Vector3 foot, Vector3 tip, float radius, float shoulder, int sides, Tone tone)
        {
            int first = s.Verts.Count;
            for (int ring = 0; ring < 2; ring++)
            {
                Vector3 centre = ring == 0 ? foot : Vector3.Lerp(foot, tip, shoulder);
                for (int k = 0; k < sides; k++)
                {
                    var at = centre + Around(k * 6.2832f / sides, radius * (ring == 0 ? 0.8f : 1f));
                    AddBodyPoint(s, at, Mathf.Lerp(tone.Low, tone.High, ring * 0.6f) + ((k & 1) == 0 ? 0.05f : -0.05f), tone, 0f);
                }
            }

            int top = s.Verts.Count;
            AddBodyPoint(s, tip, tone.High, tone, 0f);
            for (int k = 0; k < sides; k++)
            {
                int a = first + k, b = first + ((k + 1) % sides);
                AddQuad(s, a, b, b + sides, a + sides);
                AddTri(s, a + sides, b + sides, top);
            }
        }

        /// <summary>A handful of small crystals leaning apart, flat-sided, dull beside the real one.</summary>
        private static void GrowShards(Shape s, System.Random rng, float tallest)
        {
            for (int i = 0; i < 5; i++)
            {
                float turn = ((i * 0.618f) + 0.05f) * 6.2832f, height = tallest * (1f - (0.17f * i));
                var foot = Around(turn, i == 0 ? 0.02f : 0.075f);
                var tip = foot + Around(turn, height * (i == 0 ? 0.12f : 0.5f)) + new Vector3(0f, height, 0f);
                AddSpike(s, foot, tip, 0.016f + (height * 0.07f), 0.72f, 4, new Tone(0.42f, 0.95f, 0f, Roll(rng, 0.75f, 0.95f)));
            }
        }

        private static void GrowNeedles(Shape s, System.Random rng, float tallest)
        {
            for (int i = 0; i < 6; i++)
            {
                float turn = i * 0.618f * 6.2832f, height = tallest * (1f - (0.11f * i)) * Roll(rng, 0.9f, 1f);
                var foot = Around(turn, 0.034f * i);
                AddSpike(s, foot, foot + Around(turn, height * 0.30f) + new Vector3(0f, height, 0f), 0.036f, 0.3f, 4, new Tone(0.45f, 1f));
            }
        }

        /// <summary>A rosette of fat pointed leaves: a small succulent, the inner leaves upright.</summary>
        private static void GrowSucculent(Shape s, System.Random rng, float height)
        {
            for (int i = 0; i < 9; i++)
            {
                bool inner = i < 3;
                float turn = ((i * (inner ? 0.333f : 0.1667f)) + (inner ? 0.08f : 0f)) * 6.2832f;
                float tall = inner ? height : height * Roll(rng, 0.45f, 0.6f);
                var foot = Around(turn, 0.015f);
                AddSpike(s, foot, foot + Around(turn, inner ? 0.047f : 0.135f) + new Vector3(0f, tall, 0f), 0.032f, 0.5f, 4,
                    new Tone(0.45f, 0.95f, 0.9f));
            }
        }

        /// <summary>Thread-thin stems with a small ball on each: they glow like the plant they grew beside.</summary>
        private static void GrowGlowDots(Shape s, System.Random rng, float tallest)
        {
            const float Ball = 0.013f;
            for (int i = 0; i < 6; i++)
            {
                float turn = i * 0.618f * 6.2832f, height = (tallest - (2f * Ball)) * (1f - (0.11f * i));
                var foot = Around(turn, 0.035f * i * Roll(rng, 0.7f, 1f));
                var tip = foot + Around(turn, height * 0.3f) + new Vector3(0f, height, 0f);
                float bend = 0.35f * (height / 0.14f);
                AddStem(s, foot, tip, 0.005f, 0.004f, new Tone(0.4f, 0.75f, 0.9f), bend);
                AddBall(s, tip + new Vector3(0f, Ball, 0f), Ball, bend);
            }
        }

        private static void AddBall(Shape s, Vector3 at, float radius, float bend)
        {
            int first = s.Verts.Count;
            var own = new Tone(0f, 0f, 0f, 1f);
            AddBodyPoint(s, at + new Vector3(0f, radius, 0f), 1f, own, bend);
            AddBodyPoint(s, at - new Vector3(0f, radius, 0f), 0.75f, own, bend);
            for (int k = 0; k < 4; k++)
            {
                AddBodyPoint(s, at + Around(k * 1.5708f, radius), 0.9f, own, bend);
            }

            for (int k = 0; k < 4; k++)
            {
                int a = first + 2 + k, b = first + 2 + ((k + 1) % 4);
                AddTri(s, a, b, first);
                AddTri(s, b, a, first + 1);
            }
        }

        /// <summary>Three little mushrooms of different heights: a pale stem, a flat cap.</summary>
        private static void GrowMushrooms(Shape s, System.Random rng, float tallest)
        {
            for (int i = 0; i < 3; i++)
            {
                float size = 1f - (0.24f * i), height = tallest * size;
                var foot = Around(((i * 0.37f) + 0.2f) * 6.2832f, i == 0 ? 0.03f : 0.105f);
                AddStem(s, foot, foot + new Vector3(0f, height * 0.72f, 0f), 0.018f * size, 0.014f * size, new Tone(0.75f, 1f), 0f);
                int cap = s.Verts.Count;
                AddDome(s, rng, foot + new Vector3(0f, height * 0.62f, 0f), 0.062f * size, height * 0.38f, 7, new Tone(0.62f, 0.95f, 0f, 1f), 0.05f);
                s.Verts[cap] = new Vector3(s.Verts[cap].x, s.Verts[cap].y + 0.004f, s.Verts[cap].z); // one side of the brim a little up
            }
        }

        // --- the points and faces of a body ---

        /// <summary>A point of a body. Its own axis is itself: a stone does not widen with distance as a blade does.</summary>
        private static void AddBodyPoint(Shape s, Vector3 at, float bright, Tone tone, float bend)
        {
            s.Verts.Add(at);
            s.Tones.Add(new Color(bright, tone.Grass, tone.Own, bend));
            s.Phase.Add(Vector2.zero);
            s.Axis.Add(new Vector2(at.x, at.z));
        }

        private static void AddQuad(Shape s, int a, int b, int c, int d)
        {
            AddTri(s, a, b, c);
            AddTri(s, a, c, d);
        }

        private static void AddTri(Shape s, int a, int b, int c)
        {
            s.Tris.Add(a);
            s.Tris.Add(b);
            s.Tris.Add(c);
        }
    }
}

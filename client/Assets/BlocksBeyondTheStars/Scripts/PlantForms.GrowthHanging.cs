// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The two growth forms that hang. Like every hanging plant they are built growing upward from y = 0 and the instance turns
    /// them over: y runs down from the top of the cell, and the ledge vine's wall stands at z = +0.5.
    /// </summary>
    public static partial class PlantForms
    {
        /// <summary>Individuals of the ledge vine: the bits below, together the index of its mesh.</summary>
        public const int WallVineVariants = 8;

        public const int WallVineOtherEnds = 1; // the second set of strand lengths, so a curtain's lower edge does not repeat
        public const int WallVineGoesOn = 2;    // the same vine fills the cell below: every strand runs through to its lower face
        public const int WallVineStarts = 4;    // no vine above: the strands come out of the wall under the cell's upper edge

        /// <summary>How far the ledge vine's stems hang from the middle of their cell toward the wall.</summary>
        public const float WallVineDepth = 0.4f;

        /// <summary>The strands of a ledge vine across its cell. Every individual has them at the same places: only so the strands
        /// of two cells join, and the one far picture fits all of them.</summary>
        public const int WallVineStrands = 4;

        // Uneven on purpose, and every other column mirrors them: evenly spaced strands read as a bead curtain.
        private static readonly float[] WallVinePlaces = { -0.375f, -0.19f, 0.09f, 0.335f };
        private static readonly float[] WallVineSizes = { 0.84f, 1.14f, 0.76f, 1f };
        private static readonly float[] WallVineCuts = { -0.5f, -0.285f, -0.05f, 0.215f, 0.5f };

        // How far the strands of the lowest cell reach down, for both sets of lengths.
        private static readonly float[] WallVineEnds = { 0.97f, 0.5f, 0.78f, 0.34f, 0.62f, 0.93f, 0.4f, 0.83f };

        /// <summary>The length of strand <paramref name="strand"/> of an individual of the ledge vine; its far picture is cut off
        /// at the same places.</summary>
        public static float WallVineLength(int individual, int strand)
            => (individual & WallVineGoesOn) != 0 ? 1f : WallVineEnds[((individual & WallVineOtherEnds) * WallVineStrands) + strand];

        /// <summary>The place of a strand across its cell, from the middle.</summary>
        public static float WallVinePlace(int strand) => WallVinePlaces[strand];

        /// <summary>Where the far picture of the ledge vine is cut between two strands (0 = the cell's left edge …
        /// <see cref="WallVineStrands"/> = its right one), from the middle of the cell.</summary>
        public static float WallVineCut(int cut) => WallVineCuts[cut];

        /// <summary>A curtain of leafy strands flat before a wall. Place, wave and thickness of a strand are rolled per species
        /// and the wave is one cell long, so the strands of a cell go on in the cell below.</summary>
        private static void BuildWallVine(Shape s, System.Random species, System.Random own, int individual)
        {
            var shape = new Leaflet
            {
                Length = Range(species, 0.108f, 0.132f), Width = Range(species, 0.46f, 0.64f), Fold = Range(species, 0.15f, 0.4f),
                Blunt = Range(species, 0.45f, 0.75f), Flutter = 0.7f,
            };
            float splay = Range(species, 0.6f, 1f), pitch = Range(species, 0.082f, 0.095f), stem = Range(species, 0.013f, 0.018f);
            for (int i = 0; i < WallVineStrands; i++)
            {
                float side = Range(species, 0.016f, 0.03f) * (species.Next(2) == 0 ? 1f : -1f), wavePhase = Range(species, 0f, 6.2832f);
                var path = new StrandWave(new Vector3(WallVinePlaces[i], 0f, WallVineDepth), new Vector3(1f, 0f, 0.5f), side, wavePhase);
                var strand = new WallStrand(path, WallVineLength(individual, i), (individual & WallVineStarts) != 0, (individual & WallVineGoesOn) != 0);
                AddWallStrand(s, own, strand, shape.Sized(WallVineSizes[i]), splay, pitch, stem * WallVineSizes[i]);
            }

            s.StayAtWall();
        }

        /// <summary>One strand of a ledge vine: where it runs in this cell.</summary>
        private readonly struct WallStrand
        {
            private readonly StrandWave _path;
            private readonly bool _starts;
            public readonly bool GoesOn;
            public readonly float Length;

            public WallStrand(StrandWave path, float length, bool starts, bool goesOn)
            {
                _path = path;
                _starts = starts;
                GoesOn = goesOn;
                Length = length;
            }

            /// <summary>The strand's point <paramref name="y"/> below the cell's upper edge. The first one of a curtain comes out of
            /// the wall and hangs over like something that grew across the edge.</summary>
            public Vector3 At(float y)
            {
                var at = _path.At(y);
                if (_starts && y < 0.3f)
                {
                    float t = y / 0.3f;
                    at.z = Mathf.Lerp(0.495f, at.z, Mathf.Sin(t * 1.5708f)) - (0.07f * Mathf.Sin(t * 3.1416f));
                }

                return at;
            }
        }

        private static void AddWallStrand(Shape s, System.Random own, WallStrand strand, Leaflet leaf, float splay, float pitch, float stem)
        {
            const int Points = 6;
            var line = new Vector3[Points];
            var radius = new float[Points];
            for (int p = 0; p < Points; p++)
            {
                float t = p / (Points - 1f);
                line[p] = strand.At(strand.Length * t);
                radius[p] = stem * (strand.GoesOn ? 1f : Mathf.Lerp(1f, 0.45f, t));
            }

            float phase = Range(own, 0f, 1f);
            AddTube(s, line, radius, 4, 0.5f, 0.5f, phase, dark: 0.12f); // no flutter: its ends have to meet the next cell's
            int pairs = Mathf.Max(3, Mathf.RoundToInt((strand.Length - 0.07f) / pitch));
            for (int k = 0; k < pairs * 2; k++)
            {
                float y = (((k * 0.5f) + 0.15f) * (strand.Length - 0.07f) / pairs) + Range(own, -0.012f, 0.012f);
                float t = y / strand.Length, small = strand.GoesOn ? 1f : Mathf.Lerp(1.05f, 0.6f, t * t);
                // The first leaves of a piece stand out and the last ones hang down: they close the joint between two cells.
                float turn = (k < 2 ? 1.1f : k >= (pairs * 2) - 2 ? 0.45f : splay) * Range(own, 0.75f, 1.2f), away = Range(own, 0.1f, 0.75f);
                var along = new Vector3((k % 2 == 0 ? 1f : -1f) * Mathf.Sin(turn), Mathf.Cos(turn), -away).normalized;
                bool young = own.NextDouble() < 0.3;
                leaf.Phase = Frac(phase + (0.07f * k));
                leaf.Tone = Range(own, 0.82f, 1.05f);
                leaf.Second = young ? Range(own, 0.25f, 0.55f) : 0f;
                AddLeaflet(s, strand.At(y), along, Vector3.back, leaf.Sized(small * Range(own, 0.82f, 1.12f)));
                if (k % 9 == 4)
                {
                    AddBall(s, strand.At(y + 0.03f) + new Vector3(along.x * 0.04f, 0f, -0.04f), 0.019f, 4, 3, 1f, 0.6f, 0f, leaf.Phase, 0.5f); // a bead
                }
            }

            if (!strand.GoesOn)
            {
                AddBall(s, strand.At(strand.Length - 0.03f), 0.022f, 5, 3, 0.98f, 0.8f, 0f, phase, 0f, 1.35f); // the drop it ends in
            }
        }

        /// <summary>A blossom vine: a long strand and one or two shorter ones out of one point, each with a few leaves at its top,
        /// open blossoms down its length, smaller and farther apart toward the end, and buds at the tip.</summary>
        private static void BuildBlossomVine(Shape s, System.Random species, System.Random own, float height)
        {
            var petal = new Leaflet
            {
                Length = Range(species, 0.07f, 0.082f), Width = Range(species, 0.78f, 1f), Fold = 0.3f, Flutter = 0.6f, Petal = true,
            };
            var leaf = new Leaflet
            {
                Length = Range(species, 0.12f, 0.15f), Width = Range(species, 0.42f, 0.56f), Fold = 0.3f, Blunt = 0.6f, Flutter = 0.7f,
            };
            int petals = 4 + species.Next(2), side = 1 + own.Next(2);
            float turn = Range(own, 0f, 6.2832f);
            for (int i = 0; i <= side; i++)
            {
                float phi = turn + (i * 2.4f), length = height * (i == 0 ? 1f : i == 1 ? Range(own, 0.5f, 0.6f) : Range(own, 0.28f, 0.36f));
                AddBlossomStrand(s, own, SwayingLine(phi, i == 0 ? 0.03f : 0.13f, length - 0.03f, Range(own, 0f, 6.2832f)), length, petal, leaf, petals, i == 0);
            }
        }

        /// <summary>A thread hanging from the root: out to <paramref name="reach"/> in its first third, then down in a slack wave.</summary>
        private static Vector3[] SwayingLine(float phi, float reach, float length, float wave)
        {
            var line = new Vector3[7];
            for (int p = 0; p < line.Length; p++)
            {
                float t = p / (line.Length - 1f), away = reach * Mathf.Sin(Mathf.Min(t * 2.5f, 1f) * 1.5708f), slack = 0.022f * Mathf.Min(t * 3f, 1f);
                line[p] = new Vector3((Mathf.Cos(phi) * away) + (slack * Mathf.Sin((t * 7f) + wave)), length * t,
                    (Mathf.Sin(phi) * away) + (slack * Mathf.Cos((t * 5f) + wave)));
            }

            return line;
        }

        /// <summary>One strand of a blossom vine. Only the <paramref name="main"/> one has blossoms with a middle: the short ones
        /// hang behind it.</summary>
        private static void AddBlossomStrand(Shape s, System.Random own, Vector3[] line, float length, Leaflet petal, Leaflet leaf,
            int petals, bool main)
        {
            float phase = Range(own, 0f, 1f), stem = main ? 0.01f : 0.008f;
            AddTube(s, line, new[] { stem, stem, stem, stem * 0.9f, stem * 0.8f, stem * 0.7f, stem * 0.6f }, 3, 0.3f, 0.5f, phase, dark: 0.3f);
            for (int k = 0; k < (main ? 4 : 2); k++)
            {
                float phi = k * 1.9f, y = 0.015f + (0.03f * k);
                leaf.Tone = Range(own, 0.85f, 1.05f);
                leaf.Phase = Frac(phase + (0.1f * k));
                AddLeaflet(s, PointOn(line, y / length), new Vector3(Mathf.Cos(phi), 0.75f, Mathf.Sin(phi)).normalized, Vector3.down, leaf.Sized(Range(own, 0.8f, 1.1f)));
            }

            float at = 0.1f, open = length - (main ? 0.3f : 0.2f), around = Range(own, 0f, 6.2832f);
            for (int k = 0; at < length - 0.05f; k++)
            {
                float t = at / length, small = Mathf.Lerp(1.08f, 0.66f, t);
                around += 2.4f + Range(own, -0.3f, 0.3f);
                var aside = new Vector3(Mathf.Cos(around), Range(own, 0.1f, 0.6f), Mathf.Sin(around)).normalized;
                float tone = Range(own, 0.78f, 1.05f);
                petal.Phase = Frac(phase + (0.09f * k));
                if (at < open)
                {
                    petal.Tone = tone;
                    AddBlossom(s, own, Frame.Along(PointOn(line, t) + (aside * (0.03f * small)), aside), petal.Sized(small), petals, main);
                }
                else
                {
                    AddBall(s, PointOn(line, t) + (aside * (0.026f * small)), 0.034f * small, 4, 3, tone - 0.05f, 0f, 1f, petal.Phase, 0.5f, 1.35f); // still closed
                }

                at += Mathf.Lerp(0.045f, 0.085f, t);
            }

            AddBall(s, line[line.Length - 1], 0.023f, 4, 3, 0.95f, 0f, 1f, phase, 0f, 1.5f);
        }

        /// <summary>An open blossom: a star of petals, with a light middle where one can come close to it.</summary>
        private static void AddBlossom(Shape s, System.Random own, Frame f, Leaflet petal, int petals, bool middle)
        {
            petal.Accent = 1f;
            float turn = Range(own, 0f, 6.2832f);
            for (int k = 0; k < petals; k++)
            {
                AddLeaflet(s, f.O, (f.Out(turn + (k * 6.2832f / petals)) + (f.A * 0.7f)).normalized, f.A, petal);
            }

            if (middle)
            {
                AddBall(s, f.O + (f.A * (petal.Length * 0.2f)), petal.Length * 0.18f, 4, 2, 1f, 1f, 0f, petal.Phase, petal.Flutter);
            }
        }

        /// <summary>A small leaf or petal of a hanging strand (<see cref="AddLeaflet"/>).</summary>
        private struct Leaflet
        {
            public float Length;
            public float Width;   // the widest place, as a share of the length
            public float Fold;    // how deep it is folded along its midrib, as a share of the half width
            public float Blunt;   // how wide it still is shortly before its tip, as a share of the widest place
            public float Second;
            public float Accent;
            public float Tone;
            public float Phase;
            public float Flutter;
            public bool Petal;    // a petal is flat along its length and light down to its root

            public Leaflet Sized(float factor)
            {
                var other = this;
                other.Length *= factor;
                return other;
            }
        }

        /// <summary>A leaf of two flat halves: a garland needs dozens of them, and <see cref="AddLeaf"/>'s curved blade costs two to
        /// six times as much. <paramref name="face"/> = the way its upper side looks.</summary>
        private static void AddLeaflet(Shape s, Vector3 root, Vector3 along, Vector3 face, Leaflet leaf)
        {
            var side = Vector3.Cross(along, face).normalized;
            var up = Vector3.Cross(side, along);
            up = Vector3.Dot(up, face) < 0f ? -up : up;
            float half = leaf.Length * leaf.Width * 0.5f;
            Vector3 wide = root + (along * (leaf.Length * (leaf.Petal ? 0.6f : 0.42f))), tip = root + (along * leaf.Length) - (up * (leaf.Petal ? 0f : leaf.Length * 0.16f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 edge = wide + (side * (sign * half)) + (up * (half * leaf.Fold));
                var normal = Vector3.Cross(edge - root, tip - root).normalized;
                normal = Vector3.Dot(normal, up) < 0f ? -normal : normal;
                int first = s.Count;
                AddLeafletCorner(s, root, normal, leaf, leaf.Petal ? 0.78f : 0.46f, 0.1f, root);
                AddLeafletCorner(s, edge, normal, leaf, 0.92f, 0.5f, root);
                if (leaf.Petal)
                {
                    AddLeafletCorner(s, tip, normal, leaf, 1f, 1f, root);
                    s.Tri(first, first + 1, first + 2);
                    continue;
                }

                AddLeafletCorner(s, tip + (side * (sign * half * leaf.Blunt)) - (along * (leaf.Length * 0.2f)), normal, leaf, 1f, 1f, root);
                AddLeafletCorner(s, tip, normal, leaf, 1f, 1f, root);
                AddLeafletCorner(s, wide, normal, leaf, 0.72f, 0.5f, root); // the midrib lies a little deeper than the rim
                s.Tri(first, first + 1, first + 4);
                s.Tri(first + 1, first + 2, first + 4);
                s.Tri(first + 2, first + 3, first + 4);
            }
        }

        private static void AddLeafletCorner(Shape s, Vector3 at, Vector3 normal, Leaflet leaf, float tone, float loose, Vector3 pivot)
            => s.Add(at, normal, tone * leaf.Tone, leaf.Second, leaf.Accent, leaf.Phase, 0f, 1f, leaf.Flutter * loose, pivot);

        private sealed partial class Shape
        {
            /// <summary>Keeps the last corners of a ledge vine in its cell and in front of its wall. Cut and not scaled: a scaled
            /// strand would miss the one in the next cell.</summary>
            public void StayAtWall()
            {
                for (int i = 0; i < _verts.Count; i++)
                {
                    var v = _verts[i];
                    _verts[i] = new Vector3(Mathf.Clamp(v.x, -GrowthReach, GrowthReach), Mathf.Clamp(v.y, 0f, 1f), Mathf.Min(v.z, 0.497f));
                }
            }
        }
    }
}

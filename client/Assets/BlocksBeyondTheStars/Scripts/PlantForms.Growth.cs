// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The growth forms (<see cref="GrowthForms"/>): plants of which one block is a whole bundle, taller than its cell — a
    /// crystal group, a ball plant, a thick grass tuft, a finger coral (PlantForms.GrowthCoral.cs), two vines
    /// (PlantForms.GrowthHanging.cs). The individual of such a species is its height step: the mesh is built to exactly the
    /// height server and mesher read from the cell, so an instance is never scaled or leaned and the far picture beside it ends
    /// at the same height. The ledge vine is one cell long everywhere: its individuals are the pieces of a curtain.
    /// </summary>
    public static partial class PlantForms
    {
        public const int GemGroup = 18;   // one big cut stone, small ones at its foot
        public const int OrbHeads = 19;   // bent stems with heads made of many small balls
        public const int ThickTuft = 20;  // a fountain of blades, much denser than a grass tuft
        public const int WallVine = 21;   // leafy strands flat before a wall, joined from cell to cell
        public const int FingerCoral = 22; // a fan of thick round fingers with light tips
        public const int BlossomStrand = 23; // a hanging strand of small blossoms

        /// <summary>How far a growth form reaches sideways from its root at most, and the half width of its far picture: the
        /// whole bundle stands inside its cell's footprint, so the frame around the cell holds it.</summary>
        public const float GrowthReach = 0.49f;

        /// <summary>The same for the blossom vine, a slim strand: framed as wide as a bundle, its picture would be a few texels.</summary>
        public const float BlossomReach = 0.26f;

        /// <summary>The individual a growth form's far picture is baked from: the third height, whose picture is stretched the
        /// least when it stands in for the other three.</summary>
        public const int GrowthFarStep = 2;

        /// <summary>How much higher than its bundle a growth form's picture is: one texel of the tile stays clear above the tip, so
        /// that nothing bleeds in from the next tile, and without the room the picture would end lower than the body.</summary>
        public const float GrowthPictureRoom = PlantFarBake.Size / (PlantFarBake.Size - 1f);

        /// <summary>Whether a body family is a growth form: built to its cell's height, one individual per height step.</summary>
        public static bool IsGrowth(int family) => family >= GemGroup && family <= BlossomStrand;

        /// <summary>Whether a growth family is hard and stands still: no wind and no current moves its body or its picture.</summary>
        public static bool IsStill(int family) => family == GemGroup || family == FingerCoral;

        /// <summary>Whether a plant hangs: it is built from its root upward like every other, drawn turned over, and its tile and
        /// its far picture are painted with the root at the top.</summary>
        public static bool Hangs(string key) => key != null && (FloraCatalog.IsHanging(key) || GrowthForms.Hangs(key));

        /// <summary>How far a growth family reaches sideways at most.</summary>
        public static float ReachOf(int family) => family == BlossomStrand ? BlossomReach : GrowthReach;

        /// <summary>How many individuals a family is built in.</summary>
        public static int VariantsOf(int family) => family == WallVine ? WallVineVariants : Variants;

        /// <summary>The block of a growth family (null for every other family).</summary>
        public static string GrowthKeyOf(int family)
        {
            switch (family)
            {
                case GemGroup: return GrowthForms.PrismClusterKey;
                case OrbHeads: return GrowthForms.OrbClusterKey;
                case ThickTuft: return GrowthForms.BigTuftKey;
                case WallVine: return GrowthForms.LedgeVineKey;
                case FingerCoral: return GrowthForms.FingerCoralKey;
                case BlossomStrand: return GrowthForms.BlossomVineKey;
                default: return null;
            }
        }

        private static int GrowthFamilyOf(string key)
        {
            switch (key)
            {
                case GrowthForms.PrismClusterKey: return GemGroup;
                case GrowthForms.OrbClusterKey: return OrbHeads;
                case GrowthForms.BigTuftKey: return ThickTuft;
                case GrowthForms.LedgeVineKey: return WallVine;
                case GrowthForms.FingerCoralKey: return FingerCoral;
                case GrowthForms.BlossomVineKey: return BlossomStrand;
                default: return -1;
            }
        }

        /// <summary>The individual a species' far picture is baked from: a standing strand its running piece, a growth form its
        /// <see cref="GrowthFarStep"/> (of the ledge vine that is the piece whose strands run through), every other species the
        /// first.</summary>
        public static int FarVariantOf(int family, bool straight) => IsGrowth(family) ? GrowthFarStep : straight ? 2 : 0;

        /// <summary>The frame of a growth form's far picture: its bundles are drawn at exactly the size they are built in, so the
        /// picture is framed by the bundle (<paramref name="verts"/>) and not by a typical plant. The ledge vine's picture is one
        /// card on its wall: exactly its cell wide, exactly one cell long between the picture's clear border rows, and seen from
        /// the front only — its corners are moved for that.</summary>
        public static PlantFarBake.Frame GrowthFrame(int family, List<Vector3> verts)
        {
            if (family == WallVine)
            {
                const float Border = 1f / (PlantFarBake.Size - 2f);
                const float OutOfTheSideView = 100f; // the bake lays a side view under the front view; from the side a curtain is a line
                for (int i = 0; i < verts.Count; i++)
                {
                    verts[i] += new Vector3(0f, Border, OutOfTheSideView);
                }

                return new PlantFarBake.Frame(0.5f, 1f + (2f * Border));
            }

            float top = 0.05f;
            foreach (var v in verts)
            {
                top = Mathf.Max(top, v.y);
            }

            return new PlantFarBake.Frame(ReachOf(family), top * GrowthPictureRoom);
        }

        /// <summary>A cut stone shows its cut in its picture too. The body gets it from the shader, which sets every facet's
        /// brightness by the way it looks (PlantBody.shader, BbtsGemCut); the picture carries it in its texels — without it a
        /// crystal group is one flat patch of colour from the range on. Leaves every part that is no stone as it is.</summary>
        public static void CutFacets(List<Vector3> normals, List<Color> tones, List<Vector4> parts)
        {
            for (int i = 0; i < tones.Count && i < parts.Count; i++)
            {
                if (parts[i].z < 1.5f)
                {
                    continue;
                }

                float wave = 0.5f + (0.5f * Mathf.Sin(Vector3.Dot(normals[i], new Vector3(7.3f, 4.7f, 9.1f)) + 1.3f));
                var tone = tones[i];
                tone.r = Mathf.Clamp01(0.1f + (0.9f * wave * wave));
                tone.g = Mathf.Clamp01((wave - 0.6f) * 2.5f);
                tones[i] = tone;
                var part = parts[i];
                part.y = 0.85f * (1f - wave); // the deep facets toward the dark slot, a darker main colour; the light ones above, toward the second
                parts[i] = part;
            }
        }

        /// <summary>Builds the bundle of one height step; returns how much the wind bows it (0 = stone stands still).</summary>
        private static float BuildGrowth(Shape s, int family, System.Random species, System.Random own, int step)
        {
            if (family == WallVine)
            {
                BuildWallVine(s, species, own, step);
                return (step & WallVineGoesOn) != 0 ? 0f : 0.14f; // bowed by the wind a piece would tear off the next one; its loose ends stir a little
            }

            float height = GrowthForms.HeightOfStep(GrowthKeyOf(family), step);
            float stiffness;
            switch (family)
            {
                case GemGroup:
                    BuildGemGroup(s, species, own, height);
                    stiffness = 0f;
                    break;
                case OrbHeads:
                    BuildOrbHeads(s, species, own, height);
                    stiffness = 0.45f; // thick stems: it nods, it does not wave like grass
                    break;
                case FingerCoral:
                    BuildFingerCoral(s, species, own, height);
                    stiffness = 0f;
                    break;
                case BlossomStrand:
                    BuildBlossomVine(s, species, own, height);
                    stiffness = 0.5f;
                    break;
                default:
                    BuildThickTuft(s, species, own, height);
                    stiffness = 0.9f;
                    break;
            }

            s.StandAt(height, ReachOf(family));
            return stiffness;
        }

        /// <summary>A crystal group: one sturdy cut stone that carries the whole height, sunk into the ground up to near its
        /// girdle, and two to four small ones leaning out of its foot on the side it leans away from.</summary>
        private static void BuildGemGroup(Shape s, System.Random species, System.Random own, float height)
        {
            int sides = 6 + species.Next(2);
            float waist = Range(species, 0.2f, 0.27f);
            float girdle = Mathf.Clamp(height * Range(species, 0.27f, 0.31f), 0.29f, 0.36f);
            float phase = Range(own, 0f, 1f), turn = Range(own, 0f, 6.2832f);
            float lean = Range(own, 0.03f, 0.12f);
            var away = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            var axis = (away * Mathf.Sin(lean)) + (Vector3.up * Mathf.Cos(lean));
            var foot = (away * -0.08f) + new Vector3(0f, -0.4f * waist * height, 0f);
            AddCutStone(s, own, foot, axis, girdle, (height - foot.y) / axis.y, waist, sides, 0.84f, phase, turn);

            int small = 2 + own.Next(3);
            for (int i = 0; i < small; i++)
            {
                // Spread over the open side, the first one the biggest: a family of stones, not a ring of equal ones.
                float phi = turn + ((i % 2 == 0 ? 1f : -1f) * (0.35f + (0.8f * i))) + Range(own, -0.2f, 0.2f);
                var dir = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                float g = girdle * Mathf.Lerp(0.52f, 0.3f, i / 3f) * Range(own, 0.9f, 1.15f);
                float h = height * Mathf.Lerp(0.5f, 0.24f, i / 3f) * Range(own, 0.85f, 1.15f);
                float tilt = Range(own, 0.15f, 0.45f);
                var smallAxis = (dir * Mathf.Sin(tilt)) + (Vector3.up * Mathf.Cos(tilt));
                float room = GrowthReach - Mathf.Max((h * Mathf.Sin(tilt)) + 0.01f, g + (h * waist * Mathf.Sin(tilt)));
                AddCutStone(s, own, (dir * Mathf.Clamp(room, 0.12f, 0.36f)) + new Vector3(0f, -0.35f * waist * h, 0f), smallAxis, g, h,
                    waist, 5, Range(own, 0.74f, 0.95f), Frac(phase + (0.2f * i)), phi);
            }
        }

        /// <summary>A cut stone like <see cref="AddGem"/>'s and marked as one for the shader, but with the crown ring turned half
        /// a side against the girdle and its corners a little uneven: large three-cornered facets of different sizes, which
        /// still read on a stone as high as the player's chest where even strips from girdle to tip would look like a cone.</summary>
        private static void AddCutStone(Shape s, System.Random own, Vector3 from, Vector3 axis, float girdle, float height, float waist,
            int sides, float tone, float phase, float turn)
        {
            var f = Frame.Along(from, axis);
            var foot = new Vector3[sides];
            var wide = new Vector3[sides];
            var crown = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float at = turn + (k * 6.2832f / sides), half = 3.1416f / sides;
                foot[k] = from + (f.Out(at) * (girdle * 0.7f));
                wide[k] = from + (f.A * (height * waist * Range(own, 0.88f, 1.12f))) + (f.Out(at) * (girdle * Range(own, 0.9f, 1f)));
                crown[k] = from + (f.A * (height * Range(own, 0.5f, 0.62f))) + (f.Out(at + half) * (girdle * Range(own, 0.6f, 0.72f)));
            }

            var tip = from + (f.A * height);
            for (int k = 0; k < sides; k++)
            {
                int next = (k + 1) % sides;
                float step = k % 2 == 0 ? 0.05f : -0.05f;
                AddFacet(s, from, f.A, foot[k], foot[next], wide[next], tone + step - 0.14f, phase);
                AddFacet(s, from, f.A, foot[k], wide[next], wide[k], tone + step - 0.14f, phase);
                AddFacet(s, from, f.A, wide[k], wide[next], crown[k], tone + step, phase);
                AddFacet(s, from, f.A, crown[k], wide[next], crown[next], tone - step + 0.04f, phase);
                AddFacet(s, from, f.A, crown[k], crown[next], tip, tone + step + 0.1f, phase);
            }
        }

        /// <summary>One flat facet of a cut stone, turned outward; thin = 2 marks it as cut stone (<see cref="AddGem"/>).</summary>
        private static void AddFacet(Shape s, Vector3 from, Vector3 axis, Vector3 a, Vector3 b, Vector3 c, float tone, float phase)
        {
            var normal = Vector3.Cross(b - a, c - a).normalized;
            var middle = ((a + b + c) / 3f) - from;
            if (Vector3.Dot(normal, middle - (axis * Vector3.Dot(middle, axis))) < 0f)
            {
                normal = -normal;
            }

            int first = s.Count;
            s.Add(a, normal, tone, 0f, 0f, phase, 0f, 2f, 0f, from);
            s.Add(b, normal, tone, 0f, 0f, phase, 0f, 2f, 0f, from);
            s.Add(c, normal, tone, 0f, 0f, phase, 0f, 2f, 0f, from);
            s.Tri(first, first + 1, first + 2);
        }

        /// <summary>A ball plant: three or four thick stems that bow out of one root and rise again. The first carries the big
        /// head and the height, the second a smaller one (on some worlds nearly as big), the others a small head or a bud.</summary>
        private static void BuildOrbHeads(Shape s, System.Random species, System.Random own, float height)
        {
            int stems = 3 + own.Next(2);
            float head = Mathf.Clamp(height * Range(species, 0.27f, 0.32f), 0.2f, 0.28f);
            float secondHead = species.Next(2) == 0 ? 0.8f : 0.62f;
            float thick = Range(species, 0.03f, 0.04f);
            float turn = Range(own, 0f, 6.2832f);
            for (int i = 0; i < stems; i++)
            {
                float phi = turn + (i == 0 ? 0f : 3.1416f + ((i == 1 ? 0f : i == 2 ? 1.75f : -1.6f) + Range(own, -0.25f, 0.25f)));
                var dir = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                float size = head * (i == 0 ? 1f : i == 1 ? secondHead : 0.5f);
                float top = i == 0 ? height - (size * 0.86f) : height * (i == 1 ? Range(own, 0.5f, 0.62f) : Range(own, 0.32f, 0.5f));
                float reach = i == 0 ? Range(own, 0.06f, 0.12f) : Mathf.Min(GrowthReach - size - 0.01f, Range(own, 0.24f, 0.33f));
                var end = (dir * reach) + new Vector3(0f, top, 0f);
                var line = Bow(dir * 0.03f, (dir * (reach * 1.1f)) + new Vector3(0f, top * 0.35f, 0f), end);
                float phase = Range(own, 0f, 1f), r = thick * (i == 0 ? 1.2f : 0.85f);
                // The stems wear the plant's own colour, only deeper: wood-brown stalks would look like a bought flower.
                AddTube(s, line, new[] { r * 1.25f, r * 0.95f, r * 0.85f, r * 0.95f }, 5, 0.18f, 0.5f, phase, dark: 0.25f, flutter: 0.2f);
                var frame = Frame.Along(end, (Vector3.up + (dir * (i == 0 ? 0.12f : 0.35f))).normalized);
                if (i == 3)
                {
                    AddBall(s, end + (frame.A * (size * 0.4f)), size * 0.55f, 6, 3, 0.86f, 0.12f, 0f, phase, 0.35f, 1.25f); // a bud
                }
                else
                {
                    AddOrbHead(s, own, frame, size, i, phase);
                }
            }
        }

        /// <summary>A head of small balls: a wide rim, a smaller ring above it and one ball on top, around a dark core that closes
        /// the gaps between them. <paramref name="radius"/> = how far the rim reaches from the stem; <paramref name="rank"/> =
        /// 0 for the big head, 1 for the second, 2 for a small one, which gets by with fewer and simpler balls.</summary>
        private static void AddOrbHead(Shape s, System.Random own, Frame f, float radius, int rank, float phase)
        {
            int rim = rank == 0 ? 8 : rank == 1 ? 6 : 5, upper = rank == 0 ? 5 : rank == 1 ? 4 : 0, rings = rank == 0 ? 4 : 3;
            float turn = Range(own, 0f, 6.2832f), ball = radius * (rank == 0 ? 0.33f : rank == 1 ? 0.36f : 0.42f);
            if (rank < 2)
            {
                AddBall(s, f.O + (f.A * (radius * 0.16f)), radius * 0.68f, 5, 3, 0.34f, 0f, 0f, phase, 0.35f, 0.7f);
            }

            for (int k = 0; k < rim + upper; k++)
            {
                bool low = k < rim;
                float phi = turn + (low ? k * 6.2832f / rim : 0.4f + ((k - rim) * 6.2832f / upper));
                float lift = low ? (k % 2 == 0 ? 0.1f : -0.06f) : 0.42f;
                var at = f.O + (f.A * (radius * lift)) + (f.Out(phi) * (low ? radius - ball : radius * 0.38f));
                AddBall(s, at, ball * Range(own, 0.88f, 1.08f), 5, rings, (low ? 0.66f : 0.88f) + Range(own, -0.08f, 0.08f),
                    Range(own, 0f, 0.16f), 0f, Frac(phase + (0.03f * k)), 0.35f);
            }

            AddBall(s, f.O + (f.A * (radius * (rank < 2 ? 0.56f : 0.42f))), ball * 1.05f, 5, rings, 0.98f, 0.1f, 0f, phase, 0.35f);
        }

        /// <summary>A line of four points from <paramref name="from"/> to <paramref name="to"/>, pulled toward
        /// <paramref name="via"/> on its way.</summary>
        private static Vector3[] Bow(Vector3 from, Vector3 via, Vector3 to)
        {
            var line = new Vector3[4];
            for (int p = 0; p < line.Length; p++)
            {
                float t = p / (line.Length - 1f);
                line[p] = Vector3.Lerp(Vector3.Lerp(from, via, t), Vector3.Lerp(via, to, t), t);
            }

            return line;
        }

        /// <summary>A thick grass tuft: a fountain of pointed blades out of one root, dark at the foot — long upright ones in
        /// its middle, wide arching ones around them and short ones that close the foot.</summary>
        private static void BuildThickTuft(Shape s, System.Random species, System.Random own, float height)
        {
            int blades = 40 + species.Next(9);
            float width = Range(species, 0.024f, 0.032f);
            float droop = Range(species, 0.85f, 1.35f);
            float fold = Range(species, 0.15f, 0.35f);
            float turn = Range(own, 0f, 6.2832f);
            var frame = Frame.Upright(Vector3.zero);
            for (int i = 0; i < blades; i++)
            {
                float rank = i / (float)(blades - 1); // 0 in the middle … 1 at the foot
                bool low = rank > 0.8f;
                float length = height * (low ? Range(own, 0.32f, 0.5f) : Mathf.Lerp(1.08f, 0.82f, rank) * Range(own, 0.82f, 1.06f));
                AddLeaf(s, frame, new Leaf
                {
                    Phi = turn + (i * 2.39996f) + Range(own, -0.3f, 0.3f),
                    Length = length,
                    HalfWidth = width * (low ? 0.8f : 1f) * Range(own, 0.85f, 1.15f),
                    Theta = low ? Range(own, 0.4f, 0.8f) : Mathf.Lerp(0.03f, 0.5f, rank) + Range(own, -0.05f, 0.08f),
                    Droop = droop * (low ? 0.5f : Mathf.Lerp(0.3f, 1.1f, rank * 1.25f)),
                    Fold = fold,
                    Second = own.NextDouble() < 0.25 ? Range(own, 0.15f, 0.4f) : 0f,
                    Phase = Range(own, 0f, 1f),
                    Tone = Range(own, 0.88f, 1.05f),
                    RootOffset = 0.015f + (0.07f * rank),
                    MaxReach = GrowthReach,
                    OnGround = true,
                    RootTone = 0.2f,
                });
            }
        }

        private sealed partial class Shape
        {
            /// <summary>Brings the finished body to exactly <paramref name="height"/> and no wider than <paramref name="reach"/>:
            /// what the rolls left open by a few percent. Built into the vertices, so the instance is drawn at scale 1.</summary>
            public void StandAt(float height, float reach)
            {
                float top = 0.05f, wide = 0.05f;
                foreach (var v in _verts)
                {
                    top = Mathf.Max(top, v.y);
                    wide = Mathf.Max(wide, new Vector2(v.x, v.z).magnitude);
                }

                float up = height / top, across = Mathf.Min(up, reach / wide);
                var size = new Vector3(across, up, across);
                for (int i = 0; i < _verts.Count; i++)
                {
                    _verts[i] = Vector3.Scale(_verts[i], size);
                    _pivot[i] = Vector3.Scale(_pivot[i], size);
                    _normals[i] = new Vector3(_normals[i].x / across, _normals[i].y / up, _normals[i].z / across).normalized;
                }
            }
        }
    }
}

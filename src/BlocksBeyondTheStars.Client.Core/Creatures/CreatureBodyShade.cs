// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Makes one body of an animal's boxes for the eye. Each part is drawn by itself and knows nothing of the others, so its shade
    /// used to start anew on every box: a light top and a dark underside per leg, per neck link, per head. Here the finished body
    /// is measured once in its rest pose, and every part gets what its shader needs to shade it as a piece of the whole: how high
    /// it sits between the feet and the back, how fast that changes along it, and which of its ends go into a bigger neighbour (a
    /// leg into the belly, a neck into the chest), where a soft shade lies.
    /// <para>The values fit into the 32 bits a renderer hands its shader (<see cref="Pack"/>, read by <c>BbtsPartOf</c> in
    /// <c>CreatureLight.hlsl</c>). They hang on the part, not on the world: when the animal lies down or jumps, its belly stays
    /// the belly.</para>
    /// </summary>
    public static class CreatureBodyShade
    {
        /// <summary>The faces of a part as bits of <see cref="Shade.Joined"/>, in the order of its own axes.</summary>
        public const int Right = 1, Top = 2, Front = 4, Left = 8, Bottom = 16, Back = 32;

        /// <summary>The body's height at the lower edge of the trunk: the belly is in half shade, the feet (−1) in full.</summary>
        public const float BellyHeight = -0.55f;

        /// <summary>One box of a finished body, in metres: its middle and its three half axes.</summary>
        public readonly struct Part
        {
            public readonly Vector3 Middle, X, Y, Z;

            /// <summary>A piece of the trunk: the back and the belly are its upper and lower edge.</summary>
            public readonly bool Trunk;

            /// <summary>An ear, a fin, a wing: it hides nothing behind it and casts no shade on what it stands on.</summary>
            public readonly bool Thin;

            public Part(Vector3 middle, Vector3 x, Vector3 y, Vector3 z, bool trunk, bool thin)
            {
                Middle = middle;
                X = x;
                Y = y;
                Z = z;
                Trunk = trunk;
                Thin = thin;
            }

            internal float HalfHeight => Math.Abs(X.Y) + Math.Abs(Y.Y) + Math.Abs(Z.Y);

            /// <summary>It lies: next to its width it has no height.</summary>
            internal bool Flat => !Trunk && HalfHeight < 0.15f * Radius;

            internal float Volume => 8f * X.Length() * Y.Length() * Z.Length();

            internal float Radius => (float)Math.Sqrt(X.LengthSquared() + Y.LengthSquared() + Z.LengthSquared());
        }

        /// <summary>What the shader has to know about one part.</summary>
        public readonly struct Shade
        {
            /// <summary>The body's height at the part's middle: −1 the feet, 1 the back.</summary>
            public readonly float Height;

            /// <summary>How much that grows per metre upward.</summary>
            public readonly float Slope;

            /// <summary>The faces that go into a bigger neighbour (<see cref="Right"/> …).</summary>
            public readonly int Joined;

            /// <summary>How far the shade of such a joint runs into the part, in metres.</summary>
            public readonly float Reach;

            public Shade(float height, float slope, int joined, float reach)
            {
                Height = height;
                Slope = slope;
                Joined = joined;
                Reach = reach;
            }
        }

        /// <summary>The shades of a whole body, one per part in the parts' order.</summary>
        public static Shade[] Measure(IReadOnlyList<Part> parts)
        {
            var shades = new Shade[parts.Count];
            var levels = Levels.Of(parts);
            for (int i = 0; i < shades.Length; i++)
            {
                if (!parts[i].Flat)
                {
                    shades[i] = OfABox(parts, i, levels);
                }
            }

            for (int i = 0; i < shades.Length; i++)
            {
                if (parts[i].Flat)
                {
                    shades[i] = OfAPlate(parts, i, shades, levels);
                }
            }

            return shades;
        }

        private static Shade OfABox(IReadOnlyList<Part> parts, int index, in Levels levels)
        {
            var part = parts[index];
            float half = Math.Max(part.HalfHeight, 1e-3f);
            float low = levels.At(part.Middle.Y - half), high = levels.At(part.Middle.Y + half);
            if (!part.Trunk && part.Middle.Y > levels.Above)
            {
                // A head, a horn, a hump: all of it is higher than the back. It still has an underside, the soft shade of a chin.
                low = Math.Min(low, 0.15f);
                high = Math.Max(high, 0.85f);
            }

            float reach = 0f;
            int joined = part.Thin ? 0 : Joints(parts, index, out reach);
            return new Shade((low + high) * 0.5f, (high - low) / (2f * half), joined, reach);
        }

        /// <summary>A lying plate has no height of its own to measure a shade by: from its upper to its lower side it would run from full
        /// light to full shade. An eyelid (open, it is folded to nothing) or a stripe on the back takes the shade of the part it
        /// lies on, so a closing lid matches its head; a spread wing has one shade, whichever way it beats.</summary>
        private static Shade OfAPlate(IReadOnlyList<Part> parts, int index, Shade[] shades, in Levels levels)
        {
            var plate = parts[index];
            int under = -1;
            for (int i = 0; i < parts.Count; i++)
            {
                if (!parts[i].Flat && (under < 0 || parts[i].Volume > parts[under].Volume) && Holds(parts[i], plate.Middle, 0.5f * plate.Radius))
                {
                    under = i;
                }
            }

            return under < 0
                ? new Shade(levels.At(plate.Middle.Y), 0f, 0, 0f)
                : new Shade(shades[under].Height + (shades[under].Slope * (plate.Middle.Y - parts[under].Middle.Y)), shades[under].Slope, 0, 0f);
        }

        /// <summary>The body's height at <paramref name="y"/> for something that is no box (a feather, a tuft).</summary>
        public static float HeightAt(IReadOnlyList<Part> parts, float y) => Levels.Of(parts).At(y);

        /// <summary>Where the ground, the belly and the back of a body are.</summary>
        private readonly struct Levels
        {
            private readonly float _foot, _belly, _back;

            private Levels(float foot, float belly, float back)
            {
                _foot = foot;
                _belly = belly;
                _back = back;
            }

            /// <summary>What has its middle over this line stands above the trunk.</summary>
            public float Above => _belly + ((_back - _belly) * 0.72f);

            public static Levels Of(IReadOnlyList<Part> parts)
            {
                float foot = float.MaxValue, belly = float.MaxValue, back = float.MinValue, most = 0f;
                bool trunk = false;
                int biggest = -1;
                for (int i = 0; i < parts.Count; i++)
                {
                    var p = parts[i];
                    float half = p.HalfHeight;
                    foot = Math.Min(foot, p.Middle.Y - half);
                    if (p.Volume > most)
                    {
                        most = p.Volume;
                        biggest = i;
                    }

                    if (p.Trunk)
                    {
                        trunk = true;
                        belly = Math.Min(belly, p.Middle.Y - half);
                        back = Math.Max(back, p.Middle.Y + half);
                    }
                }

                if (!trunk && biggest >= 0)
                {
                    belly = parts[biggest].Middle.Y - parts[biggest].HalfHeight;
                    back = parts[biggest].Middle.Y + parts[biggest].HalfHeight;
                }

                return biggest < 0 ? new Levels(0f, 0f, 1f) : new Levels(foot, belly, Math.Max(back, belly + 1e-3f));
            }

            public float At(float y)
            {
                if (y >= _belly)
                {
                    return Math.Min(1f, BellyHeight + ((1f - BellyHeight) * (y - _belly) / (_back - _belly)));
                }

                float leg = _belly - _foot;
                return leg < 1e-3f ? BellyHeight : Math.Max(-1f, BellyHeight - ((1f + BellyHeight) * (_belly - y) / leg));
            }
        }

        /// <summary>The faces of part <paramref name="index"/> that go into a neighbour much bigger than they are. Two links of
        /// one chain — the segments of a trunk, thigh and shin, a tail — are close in size and stay without a shade: a ring at
        /// every joint would take the body apart again.</summary>
        private static int Joints(IReadOnlyList<Part> parts, int index, out float reach)
        {
            var part = parts[index];
            int joined = 0;
            reach = 0f;
            for (int face = 0; face < 6; face++)
            {
                int axis = face % 3;
                var outward = (axis == 0 ? part.X : axis == 1 ? part.Y : part.Z) * (face < 3 ? 1f : -1f);
                var u = axis == 0 ? part.Y : part.X;
                var v = axis == 2 ? part.Y : part.Z;
                if (!GoesIntoABiggerOne(parts, index, outward, u, v))
                {
                    continue;
                }

                joined |= 1 << face;
                float across = 2f * (float)Math.Sqrt(u.Length() * v.Length());
                reach = Math.Max(reach, Math.Min(0.85f * across, 1.3f * outward.Length()));
            }

            return joined;
        }

        private static bool GoesIntoABiggerOne(IReadOnlyList<Part> parts, int index, Vector3 outward, Vector3 u, Vector3 v)
        {
            var part = parts[index];
            var end = part.Middle + outward;
            var way = outward / Math.Max(outward.Length(), 1e-6f);
            float area = 4f * u.Length() * v.Length();
            float gap = 0.3f * Math.Min(outward.Length(), Math.Min(u.Length(), v.Length())); // parts may stop a hair apart
            for (int i = 0; i < parts.Count; i++)
            {
                var other = parts[i];
                if (i == index || other.Thin || (other.Middle - end).Length() > other.Radius + gap || AreaAcross(other, way) < 2.3f * area)
                {
                    continue;
                }

                int inside = Holds(other, end, gap) ? 1 : 0;
                for (int corner = 0; corner < 4 && inside + (4 - corner) >= 4; corner++)
                {
                    var at = end + (u * ((corner & 1) == 0 ? 0.55f : -0.55f)) + (v * ((corner & 2) == 0 ? 0.55f : -0.55f));
                    inside += Holds(other, at, gap) ? 1 : 0;
                }

                if (inside >= 4)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The area of a box's outline seen along <paramref name="way"/>.</summary>
        private static float AreaAcross(in Part p, Vector3 way)
            => 4f * (Math.Abs(Vector3.Dot(way, Vector3.Cross(p.X, p.Y))) + Math.Abs(Vector3.Dot(way, Vector3.Cross(p.Y, p.Z)))
                     + Math.Abs(Vector3.Dot(way, Vector3.Cross(p.Z, p.X))));

        private static bool Holds(in Part p, Vector3 at, float gap)
        {
            var d = at - p.Middle;
            return Within(d, p.X, gap) && Within(d, p.Y, gap) && Within(d, p.Z, gap);
        }

        private static bool Within(Vector3 d, Vector3 axis, float gap)
        {
            float half = axis.Length();
            return Math.Abs(Vector3.Dot(d, axis)) <= half * (half + gap);
        }

        // ------------------------------------------------------------------------------------------------ the 32 bits

        /// <summary>Packs a part's shade for its renderer. The bits travel in a float register, so they are kept to a plain number
        /// (bit 30 set, bit 29 clear: never zero, infinite or no number). 0 means "nothing known".</summary>
        public static uint Pack(in Shade shade, bool furred, bool thin)
        {
            uint height = (uint)Math.Round((Clamp(shade.Height, -1f, 1f) + 1f) * 63.5f);
            uint slope = shade.Slope <= 0.02f ? 0u : (uint)Clamp((float)Math.Round(Math.Log(shade.Slope / 0.02, 2.0) * 63.0 / 11.0), 1f, 63f);
            uint reach = shade.Reach <= 0.03f ? 0u : (uint)Clamp((float)Math.Round(Math.Log(shade.Reach / 0.03, 2.0)), 0f, 7f);
            return 0x40000000u | height | (slope << 7) | ((uint)(shade.Joined & 63) << 13) | (furred ? 1u << 19 : 0u) | (thin ? 1u << 20 : 0u) | (reach << 21);
        }

        /// <summary><see cref="Pack"/> undone, the way the shader does it.</summary>
        public static Shade Unpack(uint bits, out bool furred, out bool thin)
        {
            uint slope = (bits >> 7) & 63u;
            furred = ((bits >> 19) & 1u) != 0u;
            thin = ((bits >> 20) & 1u) != 0u;
            return new Shade(((bits & 127u) / 63.5f) - 1f, slope == 0u ? 0f : (float)(0.02 * Math.Pow(2.0, slope * (11.0 / 63.0))),
                (int)((bits >> 13) & 63u), (float)(0.03 * Math.Pow(2.0, (bits >> 21) & 7u)));
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}

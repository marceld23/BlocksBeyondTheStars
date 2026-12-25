// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the ends of a box part are drawn in, on top of its <see cref="PartTaper"/>: a chest and a rump that round off
    /// instead of ending in a cut face, a belly that is narrower below, a thigh whose top sinks into the flank instead of
    /// lying on it as a lid. The middle of the part stays the box it is, and nothing leaves the unit cube.
    /// <para>The bend follows a square, so the side runs on without an edge where it begins and is steepest at the end;
    /// <see cref="LinesOn"/> gives the rows a mesh needs to show it. The numbers are quantised (lengths and widths to 1/16,
    /// heights to 1/32), so the animals of a species share their meshes. Unity-free: meshes, fur and measurements all bend
    /// through <see cref="PartTaper.Warp(ref float, ref float, ref float)"/>.</para>
    /// </summary>
    public readonly struct PartSoft : IEquatable<PartSoft>
    {
        private const float Coarse = 16f;
        private const float Fine = 32f;

        /// <summary>Half a step of the heights: taken off, a share is rounded down.</summary>
        public const float HalfStep = 0.5f / Fine;

        private const int AtFront = 1, AtBack = 2, AtTop = 4;

        private readonly byte _where;       // AtFront, AtBack, AtTop
        private readonly byte _cut, _width; // 1/16
        private readonly byte _fall, _rise; // 1/32
        private readonly byte _keel;        // 1/16 that the lower edge LOSES, so that default is the plain box

        private PartSoft(int where, float cut, float width, float fall, float rise, float keel)
        {
            _cut = Steps(cut, Coarse, 1, 8);
            _width = Steps(width, Coarse, 2, 16);
            _fall = Steps(fall, Fine, 0, 28);
            _rise = Steps(rise, Fine, 0, 28 - _fall); // something of the end face always stays
            _keel = Steps(1f - keel, Coarse, 0, 14);
            _where = (byte)where;
            if (_where == 0)
            {
                _cut = _width = _fall = _rise = 0;
            }
        }

        /// <summary>A piece of a trunk that lies along Z: at the <paramref name="front"/>, the <paramref name="back"/> or both
        /// the last <paramref name="cut"/> of its length rounds off. The end keeps <paramref name="width"/> of the width, its top
        /// comes down by <paramref name="fall"/> and its underside goes up by <paramref name="rise"/> (shares of the height).
        /// <paramref name="keel"/> is what the lower edge keeps of the width, over the whole length.</summary>
        public static PartSoft Trunk(bool front, bool back, float cut, float width, float fall, float rise, float keel = 1f)
            => new PartSoft((front ? AtFront : 0) | (back ? AtBack : 0), cut, width, fall, rise, keel);

        /// <summary>A limb that hangs down: over the upper <paramref name="cut"/> of its height it draws in to
        /// <paramref name="width"/> of its width and depth.</summary>
        public static PartSoft Crown(float cut, float width) => new PartSoft(AtTop, cut, width, 0f, 0f, 1f);

        /// <summary>True for a part without it (also what <c>default</c> is).</summary>
        public bool IsNone => _where == 0 && _keel == 0;

        /// <summary>True where the front (the back) end of the part rounds off.</summary>
        public bool Front => (_where & AtFront) != 0;

        /// <inheritdoc cref="Front"/>
        public bool Back => (_where & AtBack) != 0;

        /// <summary>The rounded share of the length, and how far the top comes down at its end (a share of the height).</summary>
        public float Cut => _cut / Coarse;

        /// <inheritdoc cref="Cut"/>
        public float Fall => _fall / Fine;

        private float Width => _width / Coarse;

        private float Rise => _rise / Fine;

        private float KeelLoss => _keel / Coarse;

        /// <summary>A number of its own for each, 0 for none (28 bits).</summary>
        public int Key => IsNone ? 0 : _where | (_cut << 3) | (_width << 7) | (_fall << 12) | (_rise << 17) | (_keel << 22);

        /// <summary>The same for a band that lies on the part (a stripe, a cape): it follows the ends it reaches, comes down by
        /// <paramref name="fall"/> of ITS height, and its lower edge stays where it is.</summary>
        public PartSoft OnBand(bool front, bool back, float fall) => Trunk(front && Front, back && Back, Cut, Width, fall, 0f);

        /// <summary>Moves a point of the unit cube and turns its normal with it (see <see cref="PartTaper"/>).</summary>
        public void Warp(ref float x, ref float y, ref float z, ref float nx, ref float ny, ref float nz)
        {
            if (_keel != 0)
            {
                float s = 0.5f - y, k = 1f - (KeelLoss * s * s);
                ny -= nx * x * 2f * KeelLoss * s / k;
                nx /= k;
                x *= k;
            }

            if ((_where & AtTop) != 0)
            {
                Draw(y, out float g, out float slope);
                float k = 1f - ((1f - Width) * g), grow = -(1f - Width) * slope;
                ny -= grow * ((x * nx) + (z * nz)) / k;
                nx /= k;
                nz /= k;
                x *= k;
                z *= k;
            }
            else if (z > 0f ? Front : Back)
            {
                float sign = z > 0f ? 1f : -1f;
                Draw(sign * z, out float g, out float slope);
                float kx = 1f - ((1f - Width) * g), ky = 1f - ((Fall + Rise) * g), off = (Rise - Fall) * 0.5f;
                nx /= kx;
                ny /= ky;
                nz -= sign * slope * ((-(1f - Width) * x * nx) + ((off - ((Fall + Rise) * y)) * ny));
                x *= kx;
                y = (ky * y) + (off * g);
            }
        }

        /// <summary>How far the end is drawn in at a place along the axis (0..1), and how fast.</summary>
        private void Draw(float along, out float g, out float slope)
        {
            float t = (along - (0.5f - Cut)) / Cut;
            t = t < 0f ? 0f : t;
            g = t * t;
            slope = 2f * t / Cut;
        }

        /// <summary>The places (−0.5..0.5) along an axis (0 = X, 1 = Y, 2 = Z) where a mesh of this part needs a row of its own
        /// beside the box's edges.</summary>
        public void LinesOn(int axis, List<float> at)
        {
            if (axis == 1 && (_where & AtTop) != 0)
            {
                at.Add(0.5f - Cut);
                at.Add(0.5f - (Cut * 0.45f));
            }
            else if (axis == 1 && _keel != 0)
            {
                at.Add(0.05f);
                at.Add(-0.25f);
            }
            else if (axis == 2)
            {
                if (Back)
                {
                    at.Add(-0.5f + (Cut * 0.45f));
                    at.Add(-0.5f + Cut);
                }

                if (Front && !(Back && Cut >= 0.5f))
                {
                    at.Add(0.5f - Cut);
                }

                if (Front)
                {
                    at.Add(0.5f - (Cut * 0.45f));
                }
            }
        }

        private static byte Steps(float share, float steps, int least, int most)
        {
            double at = float.IsNaN(share) ? least : Math.Round(share * steps, MidpointRounding.AwayFromZero);
            return (byte)Math.Max(least, Math.Min(most, at));
        }

        public bool Equals(PartSoft other) => Key == other.Key;

        public override bool Equals(object? obj) => obj is PartSoft other && Equals(other);

        public override int GetHashCode() => Key;

        public static bool operator ==(PartSoft left, PartSoft right) => left.Equals(right);

        public static bool operator !=(PartSoft left, PartSoft right) => !left.Equals(right);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The end of a part that is made narrower (<see cref="PartTaper"/>), in the part's own axes.</summary>
    public enum TaperEnd
    {
        /// <summary>The plain box.</summary>
        None = 0,

        /// <summary>The +X end.</summary>
        Right = 1,

        /// <summary>The −X end.</summary>
        Left = 2,

        /// <summary>The +Y end.</summary>
        Top = 3,

        /// <summary>The −Y end.</summary>
        Bottom = 4,

        /// <summary>The +Z end.</summary>
        Front = 5,

        /// <summary>The −Z end.</summary>
        Back = 6,
    }

    /// <summary>
    /// How a creature's box part narrows towards one end: a thigh that is wide at the hip and slim at the knee, a muzzle
    /// smaller at the nose, a torso with a waist. The sides stay flat — it is still a block, only not a brick — and the
    /// part never leaves the unit cube its transform scales, so its collider, its far stage and every measurement made
    /// on its size stay right.
    /// <para>The narrow end keeps a share of the width and of the depth (the two axes across the chosen one, in the
    /// order X, Y, Z) and may sit off the middle: a shift of 1 makes the end flush with the +side of that axis, −1 with
    /// the −side, so a muzzle can keep a straight nose line and rise only from below.</para>
    /// <para>The numbers are quantised (shares to 1/32, shifts to a quarter), so animals of a species, and most parts of
    /// a kind, share one mesh. Unity-free: the box (<see cref="TiledCube"/>), the rounded box, the plate
    /// (<see cref="PlateForm"/>) and the fur's roots all bend through the same <see cref="Warp"/>.</para>
    /// <para>On top of that a part may have soft ends (<see cref="PartSoft"/>, <see cref="With"/>): they bend the box first,
    /// the taper bends the result.</para>
    /// </summary>
    public readonly struct PartTaper : IEquatable<PartTaper>
    {
        /// <summary>The smallest share a narrow end keeps — a point would leave no face for a normal and no texel for the
        /// hide.</summary>
        public const float Smallest = 2f / ShareSteps;

        private const float ShareSteps = 32f;
        private const float ShiftSteps = 4f;

        private readonly byte _shareA, _shareB; // 2..32, in 1/32
        private readonly sbyte _shiftA, _shiftB; // −4..4, in quarters

        /// <summary>A taper towards <paramref name="end"/>. <paramref name="shareA"/> and <paramref name="shareB"/> are
        /// what the narrow end keeps of the two axes across it, in the order X, Y, Z (towards ±Z: width X, height Y;
        /// towards ±Y: width X, depth Z; towards ±X: height Y, depth Z); the shifts move the narrow end along the same two
        /// axes (−1..1, ±1 = flush with that side). The named factories below read better.</summary>
        public PartTaper(TaperEnd end, float shareA, float shareB, float shiftA = 0f, float shiftB = 0f)
        {
            _shareA = QuantiseShare(shareA);
            _shareB = QuantiseShare(shareB);
            _shiftA = _shareA < ShareSteps ? QuantiseShift(shiftA) : (sbyte)0;
            _shiftB = _shareB < ShareSteps ? QuantiseShift(shiftB) : (sbyte)0;
            End = _shareA < ShareSteps || _shareB < ShareSteps ? end : TaperEnd.None;
            Soft = default;
        }

        private PartTaper(PartTaper plain, PartSoft soft)
        {
            this = plain;
            Soft = soft;
        }

        /// <summary>The same taper with these soft ends in place of its own.</summary>
        public PartTaper With(PartSoft soft) => new PartTaper(this, soft);

        /// <summary>How the ends of the part are drawn in (none by default).</summary>
        public PartSoft Soft { get; }

        /// <summary>The end that is narrower.</summary>
        public TaperEnd End { get; }

        /// <summary>The plain box (also what <c>default</c> is).</summary>
        public static PartTaper None => default;

        /// <summary>True for a part without a taper and without soft ends.</summary>
        public bool IsNone => End == TaperEnd.None && Soft.IsNone;

        /// <summary>What the narrow end keeps of the first and of the second axis across the taper (X before Y before Z).</summary>
        public float ShareA => End == TaperEnd.None ? 1f : _shareA / ShareSteps;

        /// <inheritdoc cref="ShareA"/>
        public float ShareB => End == TaperEnd.None ? 1f : _shareB / ShareSteps;

        /// <summary>A number of its own for every taper, 0 for none (a cache key).</summary>
        public long Key => (End == TaperEnd.None ? 0L : (long)End | ((long)_shareA << 3) | ((long)_shareB << 9) | ((long)(_shiftA + 4) << 15) | ((long)(_shiftB + 4) << 19))
            | ((long)Soft.Key << 23);

        /// <summary>The same taper on the other side of the body (X mirrored).</summary>
        public PartTaper Mirrored
        {
            get
            {
                if (End == TaperEnd.None)
                {
                    return this; // soft ends are the same on both sides
                }

                var end = End == TaperEnd.Right ? TaperEnd.Left : End == TaperEnd.Left ? TaperEnd.Right : End;
                bool acrossX = Axis != 0; // then X is the first of the two axes across
                return new PartTaper(end, ShareA, ShareB, (acrossX ? -_shiftA : _shiftA) / ShiftSteps, _shiftB / ShiftSteps).With(Soft);
            }
        }

        private int Axis => End switch
        {
            TaperEnd.Right or TaperEnd.Left => 0,
            TaperEnd.Top or TaperEnd.Bottom => 1,
            _ => 2,
        };

        private bool TowardsPlus => End is TaperEnd.Right or TaperEnd.Top or TaperEnd.Front;

        /// <summary>Narrower at the front (+Z): a muzzle, a snout. <paramref name="shiftY"/> 1 keeps the top line straight,
        /// −1 the bottom line.</summary>
        public static PartTaper Front(float width, float height, float shiftY = 0f, float shiftX = 0f)
            => new PartTaper(TaperEnd.Front, width, height, shiftX, shiftY);

        /// <summary>Narrower at the back (−Z): a rump, a tail link.</summary>
        public static PartTaper Back(float width, float height, float shiftY = 0f, float shiftX = 0f)
            => new PartTaper(TaperEnd.Back, width, height, shiftX, shiftY);

        /// <summary>Narrower at the top (+Y): a skull, a horn, a neck that leaves the shoulders.</summary>
        public static PartTaper Top(float width, float depth, float shiftZ = 0f, float shiftX = 0f)
            => new PartTaper(TaperEnd.Top, width, depth, shiftX, shiftZ);

        /// <summary>Narrower at the bottom (−Y): a thigh, a shin, a belly.</summary>
        public static PartTaper Bottom(float width, float depth, float shiftZ = 0f, float shiftX = 0f)
            => new PartTaper(TaperEnd.Bottom, width, depth, shiftX, shiftZ);

        /// <summary>Narrower at the right end (+X): an arm or a wing bone of the right side.</summary>
        public static PartTaper Right(float height, float depth, float shiftY = 0f, float shiftZ = 0f)
            => new PartTaper(TaperEnd.Right, height, depth, shiftY, shiftZ);

        /// <summary>Narrower at the left end (−X).</summary>
        public static PartTaper Left(float height, float depth, float shiftY = 0f, float shiftZ = 0f)
            => new PartTaper(TaperEnd.Left, height, depth, shiftY, shiftZ);

        /// <summary>Moves a point of the unit cube (−0.5..0.5) to where the tapered part has it and turns its normal with
        /// it. The normal is one of the UNSCALED cube (what a mesh stores; the transform's scale turns it into the
        /// world's), of any length; it comes back normalised.</summary>
        public void Warp(ref float x, ref float y, ref float z, ref float nx, ref float ny, ref float nz)
        {
            if (IsNone)
            {
                return;
            }

            Soft.Warp(ref x, ref y, ref z, ref nx, ref ny, ref nz);
            if (End != TaperEnd.None)
            {
                switch (Axis)
                {
                    case 0: Bend(ref y, ref z, x, ref ny, ref nz, ref nx); break;
                    case 1: Bend(ref x, ref z, y, ref nx, ref nz, ref ny); break;
                    default: Bend(ref x, ref y, z, ref nx, ref ny, ref nz); break;
                }
            }

            float length = (float)Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
            if (length > 1e-9f)
            {
                nx /= length;
                ny /= length;
                nz /= length;
            }
        }

        /// <summary><see cref="Warp"/> for a point without a normal.</summary>
        public void Warp(ref float x, ref float y, ref float z)
        {
            float nx = 0f, ny = 0f, nz = 0f;
            Warp(ref x, ref y, ref z, ref nx, ref ny, ref nz);
        }

        // Across the axis a point goes from a to c(t) + k(t)·a, with t running from the wide end (0) to the narrow one (1);
        // along the axis it stays. The normal is a covector: it takes the inverse transpose of that map.
        private void Bend(ref float a, ref float b, float along, ref float na, ref float nb, ref float nAlong)
        {
            float sign = TowardsPlus ? 1f : -1f;
            float t = 0.5f + (sign * along);
            float lessA = 1f - ShareA, lessB = 1f - ShareB;
            float offA = _shiftA / ShiftSteps * 0.5f * lessA, offB = _shiftB / ShiftSteps * 0.5f * lessB;
            float kA = 1f - (lessA * t), kB = 1f - (lessB * t);
            float slopeA = sign * (offA - (lessA * a)), slopeB = sign * (offB - (lessB * b));
            a = (offA * t) + (kA * a);
            b = (offB * t) + (kB * b);
            na /= kA;
            nb /= kB;
            nAlong -= (slopeA * na) + (slopeB * nb);
        }

        private static byte QuantiseShare(float share)
        {
            if (float.IsNaN(share))
            {
                return (byte)ShareSteps;
            }

            float steps = (float)Math.Round(share * ShareSteps, MidpointRounding.AwayFromZero);
            return (byte)(steps < Smallest * ShareSteps ? Smallest * ShareSteps : steps > ShareSteps ? ShareSteps : steps);
        }

        private static sbyte QuantiseShift(float shift)
        {
            if (float.IsNaN(shift))
            {
                return 0;
            }

            float steps = (float)Math.Round(shift * ShiftSteps, MidpointRounding.AwayFromZero);
            return (sbyte)(steps < -ShiftSteps ? -ShiftSteps : steps > ShiftSteps ? ShiftSteps : steps);
        }

        public bool Equals(PartTaper other) => Key == other.Key;

        public override bool Equals(object? obj) => obj is PartTaper other && Equals(other);

        public override int GetHashCode() => Key.GetHashCode();

        public static bool operator ==(PartTaper left, PartTaper right) => left.Equals(right);

        public static bool operator !=(PartTaper left, PartTaper right) => !left.Equals(right);
    }
}

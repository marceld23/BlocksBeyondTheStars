// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>The cubes of a stock face that an expression moves (#4778), in the order <see cref="FaceExpressions.Boxes"/> fills them.
    /// Seven are drawn at rest; lids, corners of the mouth, its inside and the teeth only while a mood needs them.</summary>
    public enum FacePart : byte
    {
        EyeL,
        EyeR,
        PupilL,
        PupilR,
        BrowL,
        BrowR,
        Mouth,
        LidUpL,
        LidUpR,
        LidLowL,
        LidLowR,
        MouthL,
        MouthR,
        MouthIn,
        Teeth,
    }

    /// <summary>One cube of the face in units of the head (1 = its edge, the front at z 0.5): its middle, its size, its turn about the
    /// line of sight in degrees, and whether it is drawn.</summary>
    public struct FaceBox : IEquatable<FaceBox>
    {
        public float X, Y, Z, W, H, D, Roll;
        public bool Shown;

        public readonly float Front => Z + (D * 0.5f);

        public readonly bool Equals(FaceBox o)
            => X == o.X && Y == o.Y && Z == o.Z && W == o.W && H == o.H && D == o.D && Roll == o.Roll && Shown == o.Shown;

        public readonly override bool Equals(object? obj) => obj is FaceBox o && Equals(o);

        public readonly override int GetHashCode() => HashCode.Combine(X, Y, Z, W, H, D, Roll, Shown);
    }

    /// <summary>The face a person was born with: where eyes, brows and mouth sit, and what stands in the way of an expression. The
    /// little differences between two villagers come from the seed (#711); seed 0 is the plain face of players and machines.</summary>
    public readonly struct FaceShape
    {
        private readonly int _seed;

        private FaceShape(int seed, LowerFace lower, bool suited, bool glasses, float pupilW = 0f, float pupilH = 0.10f)
        {
            _seed = seed;
            (EyeX, EyeY, PupilW, PupilH, BrowW, MouthW, MouthY) = (0.11f, 0.075f, 0.085f, pupilH, 0.38f, 0.20f, -0.175f);
            float brow = 0.175f;
            if (seed != 0)
            {
                EyeX += Jitter(seed, 1) * 0.02f;
                EyeY += Jitter(seed, 2) * 0.02f;
                brow += Jitter(seed, 3) * 0.025f;
                BrowW += Jitter(seed, 4) * 0.06f;
                MouthW += Jitter(seed, 5) * 0.06f;
                MouthY += Jitter(seed, 6) * 0.015f;
                PupilW += Jitter(seed, 7) * 0.012f;
            }

            PupilW = pupilW > 0f ? pupilW : PupilW;
            Lower = lower;
            Suited = suited;
            Glasses = glasses;
            OneBrow = lower == LowerFace.Breather;
            float least = EyeY + FaceExpressions.EyeHalf + FaceExpressions.BrowHalfHeight + 0.005f;
            BrowY = OneBrow ? brow : Math.Max(glasses ? FaceExpressions.GlassesTop + FaceExpressions.BrowHalfHeight + 0.005f : brow, least);
        }

        public float EyeX { get; }

        public float EyeY { get; }

        public float PupilW { get; }

        public float PupilH { get; }

        /// <summary>The middle of a resting brow; a villager's never touches the eye under it.</summary>
        public float BrowY { get; }

        /// <summary>From the outer end of one brow to the other's.</summary>
        public float BrowW { get; }

        public float MouthW { get; }

        public float MouthY { get; }

        /// <summary>What sits under the eyes: it limits how wide and how far the mouth may open.</summary>
        public LowerFace Lower { get; }

        /// <summary>The visor band of a space suit hangs over the forehead: the brows can hardly rise.</summary>
        public bool Suited { get; }

        /// <summary>The frame of a pair of glasses, or the ring of a robot eye, lies where the brows would be: they sit above it.</summary>
        public bool Glasses { get; }

        /// <summary>A player's face: at rest the two brows read as the one bar they always were (nobody's skin changes).</summary>
        public bool OneBrow { get; }

        public static FaceShape For(int seed, LowerFace lower, bool suited = false, bool glasses = false) => new FaceShape(seed, lower, suited, glasses);

        /// <summary>This face behind glasses.</summary>
        public FaceShape BehindGlasses() => new FaceShape(_seed, Lower, Suited, glasses: true, PupilW, PupilH);

        /// <summary>This face with a machine's wide pupils.</summary>
        public FaceShape WithPupils(float width, float height) => new FaceShape(_seed, Lower, Suited, Glasses, width, height);

        /// <summary>A steady number from -1 to 1 for a pair of seed and salt, the same on every machine: a villager keeps its face.</summary>
        public static float Jitter(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(salt * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return ((h & 0xFFFF) / 32767.5f) - 1f;
            }
        }
    }

    /// <summary>What a face does, apart from whose face it is: all zeros is the face at rest. Lengths in units of the head.</summary>
    public struct FacePose : IEquatable<FacePose>
    {
        /// <summary>How far each brow goes up.</summary>
        public float BrowL, BrowR;

        /// <summary>How each brow leans, in degrees: positive = the inner end up (worried), negative = down (annoyed).</summary>
        public float TiltL, TiltR;

        /// <summary>How far the brows move to each other.</summary>
        public float BrowIn;

        /// <summary>The share of the eye the upper and the lower lid cover; 1 above = shut.</summary>
        public float LidUp, LidLow;

        /// <summary>How much higher the eye opens, above and below.</summary>
        public float Wide;

        /// <summary>Where the pupils go, and how much smaller they are (a share).</summary>
        public float GazeX, GazeY, PupilLess;

        /// <summary>The mouth: wider (a share, negative = narrower), to the side, its middle down (a smile), its corners down.</summary>
        public float MouthWider, MouthShift, Smile, CornerL, CornerR;

        /// <summary>How high the mouth stands open, and whether the teeth show (0 or 1, half = they show).</summary>
        public float Open, Teeth;

        public static FacePose Lerp(in FacePose a, in FacePose b, float k) => new FacePose
        {
            BrowL = Mix(a.BrowL, b.BrowL, k),
            BrowR = Mix(a.BrowR, b.BrowR, k),
            TiltL = Mix(a.TiltL, b.TiltL, k),
            TiltR = Mix(a.TiltR, b.TiltR, k),
            BrowIn = Mix(a.BrowIn, b.BrowIn, k),
            LidUp = Mix(a.LidUp, b.LidUp, k),
            LidLow = Mix(a.LidLow, b.LidLow, k),
            Wide = Mix(a.Wide, b.Wide, k),
            GazeX = Mix(a.GazeX, b.GazeX, k),
            GazeY = Mix(a.GazeY, b.GazeY, k),
            PupilLess = Mix(a.PupilLess, b.PupilLess, k),
            MouthWider = Mix(a.MouthWider, b.MouthWider, k),
            MouthShift = Mix(a.MouthShift, b.MouthShift, k),
            Smile = Mix(a.Smile, b.Smile, k),
            CornerL = Mix(a.CornerL, b.CornerL, k),
            CornerR = Mix(a.CornerR, b.CornerR, k),
            Open = Mix(a.Open, b.Open, k),
            Teeth = Mix(a.Teeth, b.Teeth, k),
        };

        /// <summary>The furthest any value of the two poses lies apart (an angle counts a hundredth).</summary>
        public static float Apart(in FacePose a, in FacePose b)
        {
            float brows = Math.Max(Math.Max(Math.Abs(a.BrowL - b.BrowL), Math.Abs(a.BrowR - b.BrowR)), Math.Abs(a.BrowIn - b.BrowIn));
            float tilt = Math.Max(Math.Abs(a.TiltL - b.TiltL), Math.Abs(a.TiltR - b.TiltR)) * 0.01f;
            float eyes = Math.Max(Math.Max(Math.Abs(a.LidUp - b.LidUp), Math.Abs(a.LidLow - b.LidLow)), Math.Abs(a.Wide - b.Wide));
            float gaze = Math.Max(Math.Max(Math.Abs(a.GazeX - b.GazeX), Math.Abs(a.GazeY - b.GazeY)), Math.Abs(a.PupilLess - b.PupilLess));
            float mouth = Math.Max(Math.Max(Math.Abs(a.MouthWider - b.MouthWider), Math.Abs(a.MouthShift - b.MouthShift)), Math.Abs(a.Smile - b.Smile));
            float corners = Math.Max(Math.Abs(a.CornerL - b.CornerL), Math.Abs(a.CornerR - b.CornerR));
            float open = Math.Max(Math.Abs(a.Open - b.Open), Math.Abs(a.Teeth - b.Teeth));
            return Math.Max(Math.Max(Math.Max(brows, tilt), Math.Max(eyes, gaze)), Math.Max(Math.Max(mouth, corners), open));
        }

        /// <summary>This pose with the mouth of another one.</summary>
        public readonly FacePose WithMouthOf(in FacePose o)
        {
            var p = this;
            (p.MouthWider, p.MouthShift, p.Smile, p.CornerL, p.CornerR, p.Open, p.Teeth)
                = (o.MouthWider, o.MouthShift, o.Smile, o.CornerL, o.CornerR, o.Open, o.Teeth);
            return p;
        }

        /// <summary>This pose with the brows of another one.</summary>
        public readonly FacePose WithBrowsOf(in FacePose o)
        {
            var p = this;
            (p.BrowL, p.BrowR, p.TiltL, p.TiltR, p.BrowIn) = (o.BrowL, o.BrowR, o.TiltL, o.TiltR, o.BrowIn);
            return p;
        }

        public readonly bool Equals(FacePose o)
            => BrowL == o.BrowL && BrowR == o.BrowR && TiltL == o.TiltL && TiltR == o.TiltR && BrowIn == o.BrowIn && LidUp == o.LidUp
               && LidLow == o.LidLow && Wide == o.Wide && GazeX == o.GazeX && GazeY == o.GazeY && PupilLess == o.PupilLess
               && MouthWider == o.MouthWider && MouthShift == o.MouthShift && Smile == o.Smile && CornerL == o.CornerL
               && CornerR == o.CornerR && Open == o.Open && Teeth == o.Teeth;

        public readonly override bool Equals(object? obj) => obj is FacePose o && Equals(o);

        public readonly override int GetHashCode() => HashCode.Combine(BrowL, BrowR, TiltL, LidUp, GazeX, MouthWider, Smile, Open);

        private static float Mix(float a, float b, float k) => a + ((b - a) * k);
    }
}

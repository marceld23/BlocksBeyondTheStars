// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The joint angles that stand a leg on a spot — solved in the leg's own swinging plane. The older solver
    /// (<c>CreatureIk.SolveTwoBone</c>) points the leg at the target with a turn about the upright axis: with the foot in front
    /// of the hip that turn is 180°, so knee, sole and toes flipped round every time the foot passed under the body. Here the
    /// leg only rolls outward and pitches forward or back; the knee always folds the way it was built.
    /// <para>The frame is the hip's rest frame: the leg hangs along −Y, +Z is forward, +X the animal's right. The hip takes
    /// <c>roll about Z</c>, then <c>pitch about X</c> (+ swings the leg back); the knee takes <c>pitch about X</c>.</para>
    /// Unity-free, covered by plain .NET tests.
    /// </summary>
    public readonly struct CreatureLegSolve
    {
        /// <summary>Outward tilt of the leg (degrees about Z).</summary>
        public readonly float RollDeg;

        /// <summary>Swing of the thigh (degrees about X, + = back).</summary>
        public readonly float PitchDeg;

        /// <summary>Fold of the knee (degrees about X, signed by the way this knee bends).</summary>
        public readonly float KneeDeg;

        private const float MaxReach = 0.98f; // a locked knee looks like a stilt
        private const double Deg = 180.0 / Math.PI;

        public CreatureLegSolve(float rollDeg, float pitchDeg, float kneeDeg)
        {
            RollDeg = rollDeg;
            PitchDeg = pitchDeg;
            KneeDeg = kneeDeg;
        }

        /// <summary>The angles that put the sole at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
        /// <param name="x">To the animal's right.</param>
        /// <param name="y">Up — negative for a foot below its hip.</param>
        /// <param name="z">Forward.</param>
        /// <param name="upper">Length of the thigh.</param>
        /// <param name="lower">Length of the shin.</param>
        /// <param name="kneeSign">+1 folds the shin back (a front leg), −1 forward (a hind leg).</param>
        public static CreatureLegSolve At(float x, float y, float z, float upper, float lower, int kneeSign)
        {
            double u = Math.Max(1e-4, upper);
            double l = Math.Max(1e-4, lower);
            double full = u + l;
            int sign = kneeSign >= 0 ? 1 : -1;

            // A foot is never drawn above its hip: a block edge right beside a small animal would turn the leg inside out.
            double down = Math.Max(-y, full * 0.12);
            double roll = Math.Atan2(x, down);
            double hang = Math.Sqrt(((double)x * x) + (down * down));
            double pitch = Math.Atan2(-z, hang);
            double d = Math.Sqrt((hang * hang) + ((double)z * z));
            d = Math.Min(d, full * MaxReach);
            d = Math.Max(d, Math.Abs(u - l) + (full * 0.02));

            double thigh = Math.Acos(Limit(((u * u) + (d * d) - (l * l)) / (2.0 * u * d)));
            double fold = Math.PI - Math.Acos(Limit(((u * u) + (l * l) - (d * d)) / (2.0 * u * l)));
            return new CreatureLegSolve((float)(roll * Deg), (float)((pitch - (sign * thigh)) * Deg), (float)(sign * fold * Deg));
        }

        /// <summary>How far the hips come down when the body tips or leans by <paramref name="deg"/> degrees: the hips
        /// <paramref name="hipReach"/> away from its middle rise on one side, and their feet must still reach the ground. Four
        /// fifths of the rise; a leg has the rest to spare. The animator lowers the body by it, and
        /// <see cref="CreatureGrazeReach"/> counts on it.</summary>
        public static float TipRoom(float hipReach, float deg) => (float)(0.8 * hipReach * Math.Abs(Math.Sin(deg / Deg)));

        /// <summary>The way from this pose to another, <paramref name="t"/> 0 … 1.</summary>
        public CreatureLegSolve Toward(CreatureLegSolve other, float t) => new CreatureLegSolve(
            RollDeg + ((other.RollDeg - RollDeg) * t),
            PitchDeg + ((other.PitchDeg - PitchDeg) * t),
            KneeDeg + ((other.KneeDeg - KneeDeg) * t));

        /// <summary>Where the sole ends up with these angles — the check the tests run, and the way back from a pose to a
        /// place.</summary>
        public (float X, float Y, float Z) Foot(float upper, float lower)
        {
            double p = PitchDeg / Deg;
            double k = (PitchDeg + KneeDeg) / Deg;
            double hang = (upper * Math.Cos(p)) + (lower * Math.Cos(k));
            double z = -((upper * Math.Sin(p)) + (lower * Math.Sin(k)));
            double r = RollDeg / Deg;
            return ((float)(hang * Math.Sin(r)), (float)(-hang * Math.Cos(r)), (float)z);
        }

        private static double Limit(double v) => v < -1.0 ? -1.0 : v > 1.0 ? 1.0 : v;
    }
}

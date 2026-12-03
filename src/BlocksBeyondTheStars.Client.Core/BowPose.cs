// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The geometry of a drawn bow (#4184, the energy bow), Unity-free so the headless suite pins it: where the string
    /// of energy runs on a bow model, where it is held while drawn, where the arrow of light lies, how the string
    /// swings out after the release, and how the first-person view brings the bow up to aim.
    /// <para><b>The model's frame</b> is every held model's: metres, built along +Z from the palm at the origin. A bow's
    /// stave runs along Z (upper limb +Z, lower limb −Z), both limbs bend toward +Y, and +Y is the side of the string
    /// and of the archer. The arrow points along −Y, away from the archer.</para>
    /// <para><b>The string</b> has no box in the model: it runs between the centres of the two parts that reach farthest
    /// along +Z and −Z (the emitters on the limb tips), straight at rest. Drawn, it is held at the nock — a little above
    /// the fist, so the arrow passes over the hand and beside the stave — pulled toward the archer by up to
    /// <see cref="MaxPull"/>.</para>
    /// </summary>
    public static class BowPose
    {
        /// <summary>How far (model metres) the string is pulled toward the archer at a full draw.</summary>
        public const float MaxPull = 0.24f;

        /// <summary>How far above the middle of the string (model metres, along +Z) it is held: the arrow lies above the
        /// fist on the grip.</summary>
        public const float NockRise = 0.085f;

        /// <summary>The length of the arrow of light (model metres).</summary>
        public const float ArrowLength = 0.5f;

        /// <summary>The arrow's head lies this far (model metres, along X) beside the bow's plane: it passes the stave on
        /// the inner side instead of running through it.</summary>
        public const float ArrowSide = -0.038f;

        /// <summary>Seconds the string swings after a release before it stands still again.</summary>
        public const float SnapSeconds = 0.32f;

        /// <summary>How far the released string swings through its rest line, as a share of the draw it was let go at.</summary>
        public const float SnapShare = 0.12f;

        private const float SnapReturnSeconds = 0.012f; // the string is back at its rest line within two frames
        private const float SnapHertz = 13f;
        private const float SnapDecaySeconds = 0.075f;

        /// <summary>The two ends of the string on a bow model: the centres of the parts whose far faces reach farthest
        /// along +Z (<paramref name="upper"/>) and −Z (<paramref name="lower"/>). False for a model without parts or
        /// with a single one (nothing to string).</summary>
        public static bool Tips(IReadOnlyList<HeldItemShapes.Part>? parts, out Vector3 upper, out Vector3 lower)
        {
            upper = lower = default;
            if (parts == null || parts.Count < 2)
            {
                return false;
            }

            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var p in parts)
            {
                float half = Math.Abs(p.Size.Z) * 0.5f;
                if (p.Position.Z + half > top)
                {
                    top = p.Position.Z + half;
                    upper = p.Position;
                }

                if (p.Position.Z - half < bottom)
                {
                    bottom = p.Position.Z - half;
                    lower = p.Position;
                }
            }

            return upper != lower;
        }

        /// <summary>Where the string is held at <paramref name="draw"/> (0 = at rest, on the straight line between the
        /// tips; 1 = fully drawn; more or less than that is the released string swinging through).</summary>
        public static Vector3 Nock(Vector3 upper, Vector3 lower, float draw)
        {
            var mid = (upper + lower) * 0.5f;
            return new Vector3(mid.X, mid.Y + (MaxPull * draw), mid.Z + NockRise);
        }

        /// <summary>The head of the arrow lying on a string held at <paramref name="nock"/>.</summary>
        public static Vector3 ArrowHead(Vector3 nock) => new Vector3(nock.X + ArrowSide, nock.Y - ArrowLength, nock.Z);

        /// <summary>The draw the eye sees for a measured <paramref name="charge"/> (0..1): the string comes back fast at
        /// first and slows into the full draw, like an arm does. 0 at 0, 1 at 1, never past either.</summary>
        public static float Shown(float charge)
        {
            float c = charge < 0f || float.IsNaN(charge) ? 0f : charge > 1f ? 1f : charge;
            return 1f - ((1f - c) * (1f - c));
        }

        /// <summary>The released string, <paramref name="seconds"/> after it was let go at the (shown) draw
        /// <paramref name="releasedDraw"/>: the draw to hold it at now. It starts where it was held, shoots back to its
        /// rest line, swings through it and back a few times, each swing smaller (a negative value is the string in
        /// front of its rest line), and stands still (0) from <see cref="SnapSeconds"/> on.</summary>
        public static float Snap(float seconds, float releasedDraw)
        {
            if (seconds < 0f || seconds >= SnapSeconds || float.IsNaN(seconds))
            {
                return 0f;
            }

            double back = Math.Exp(-seconds / SnapReturnSeconds);
            double swing = SnapShare * Math.Sin(2.0 * Math.PI * SnapHertz * seconds) * Math.Exp(-seconds / SnapDecaySeconds);
            double fade = 1.0 - (seconds / SnapSeconds); // … and reaches rest exactly at the end
            return (float)(releasedDraw * (back - swing) * fade);
        }

        /// <summary>How big the arrow of a shot at <paramref name="charge"/> (0..1) flies, as a factor on the weapon's
        /// effect size (#4185): a tap's arrow is small and thin (0.7), a full draw's bigger and brighter (1.2).</summary>
        public static float ArrowSize(float charge)
        {
            float c = charge < 0f || float.IsNaN(charge) ? 0f : charge > 1f ? 1f : charge;
            return 0.7f + (0.5f * c);
        }

        /// <summary>
        /// First person: what bringing the bow up to aim adds to its rest pose at <paramref name="raise"/> 0..1 — the
        /// shift (camera space, metres: toward the middle, up, and out as the bow arm stretches — which also keeps the
        /// string hand from filling the view), the turn (degrees, added to the rest turn: the stave comes fully upright
        /// and turns just far enough that the arrow — which lies beside the stave, a few degrees across it
        /// (<see cref="ArrowSide"/>) — points level at the crosshair) and the cant (degrees round the view axis, the top
        /// of the bow leaning toward the middle).
        /// </summary>
        public static (Vector3 Shift, Vector3 Turn, float Cant) Aim(float raise)
        {
            float r = raise < 0f || float.IsNaN(raise) ? 0f : raise > 1f ? 1f : raise;
            float k = r * r * (3f - (2f * r));
            return (new Vector3(-0.10f, 0.07f, 0.06f) * k, new Vector3(-12f, 10f, 0f) * k, 10f * k);
        }

        /// <summary>How far (model metres, toward the archer along +Y) the string hand's fist sits behind the nock: the
        /// fingers hook the string, the arrow's end shows in front of them.</summary>
        public const float HandBehindNock = 0.03f;

        /// <summary>Seconds the bow stays up at the aim after a release (the follow-through) before it sinks to rest.</summary>
        public const float AimHoldSeconds = 0.25f;

        /// <summary>First person: the bow's small tip forward after a release, 0..1, <paramref name="seconds"/> after
        /// the string was let go — up fast, gone by <see cref="AimHoldSeconds"/>; 0 outside.</summary>
        public static float FollowThrough(float seconds)
        {
            if (!(seconds > 0f && seconds < AimHoldSeconds))
            {
                return 0f;
            }

            float t = seconds / AimHoldSeconds;
            return (float)Math.Sin(Math.Min(1.0, t * 3.0) * Math.PI * 0.5) * (1f - t);
        }
    }
}

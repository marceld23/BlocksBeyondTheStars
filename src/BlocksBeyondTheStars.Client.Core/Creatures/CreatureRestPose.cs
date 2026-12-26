// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How far a creature's body goes down when it lies down, perches or flattens itself (#4419, player report 2026-12-16:
    /// "some are still sitting in the ground"). The server stands a sleeper exactly on its ground; the client drew it sunk
    /// in, with two lowerings on top of each other: the whole figure went down by 12 % of its size while asleep (from the
    /// time sleepers still stood), and since #1674 the body also lies down by a share of the leg length — a share that knew
    /// neither the first lowering nor the long legs of the random proportions, so the belly of nearly every sleeping walker
    /// and crawler ended up to a third of a block inside the ground.
    /// <para>Now only the lying-down lowers the body, and never further than the body's own clearance: the height of its
    /// lowest part above the ground where the feet stand — the belly, a hanging tail, the chin of a head lowered to its
    /// resting pitch — less a small margin (<see cref="LieDownLimit"/>, measured once on the built creature). The legs fold up
    /// as the body comes down, so they do not count.</para>
    /// Unity-free so the rule is covered by plain .NET tests; <c>CreatureBuilder</c> measures and <c>CreatureAnimator</c>
    /// poses.
    /// </summary>
    public static class CreatureRestPose
    {
        /// <summary>Share of the leg length a lying walker or crawler lowers its body by (before the clearance limit).</summary>
        public const float LieShare = 0.6f;

        /// <summary>The same for a giant: a titan or a creature past the giant size kneels less deep.</summary>
        public const float GiantLieShare = 0.4f;

        /// <summary>Share of the leg length a perched bird settles by.</summary>
        public const float PerchShare = 0.04f;

        /// <summary>#2009: share of the leg length an ambusher flattens itself by.</summary>
        public const float LurkShare = 0.3f;

        /// <summary>How far a lying foot stands out from under its hip, to the side its knee goes, as a share of the leg: with
        /// the foot straight below the hip the knee of a body this low would be in the ground.</summary>
        public const float LieReach = 0.25f;

        /// <summary>The gap the lowest part keeps above the ground: a share of the body unit, at least 2 cm — enough that
        /// the body's slow breathing (a 2 % stretch) never touches the ground.</summary>
        public static float Margin(float unit) => Math.Max(0.02f, 0.04f * unit);

        /// <summary>How far the body may go down before its lowest part (at <paramref name="lowestPartY"/> above the ground,
        /// legs left out) reaches the ground, less <see cref="Margin"/>. Never negative: a body already at the ground stays up.</summary>
        public static float LieDownLimit(float lowestPartY, float unit)
            => Math.Max(0f, lowestPartY - Margin(unit));

        /// <summary>How far the body is lowered: lying down (<paramref name="rest"/> 0 → 1), perched, lurking
        /// (<paramref name="lurk"/> 0 → 1) — together never further than <paramref name="limit"/>.</summary>
        public static float BodyDrop(float rest, bool perched, float lurk, float legLength, bool giant, float limit)
        {
            float drop = rest * legLength * (giant ? GiantLieShare : LieShare);
            if (perched)
            {
                drop += legLength * PerchShare;
            }

            drop += lurk * legLength * LurkShare;
            return Math.Min(drop, Math.Max(0f, limit));
        }

        /// <summary>Where a lying foot goes, forward (+) or back (−) of where it stands. The leg itself is solved from there like
        /// a standing one, so the sole is on the ground whatever the body's height, and the knee folds the way it was built
        /// (<paramref name="kneeSign"/>). The fixed angles used before (thigh 70°, knee 105°, the thigh's side taken from the
        /// row) put the feet of a body with room 16 % of the leg into the ground, left them in the air under a body without,
        /// and stood the shins of two-legged figures and of the back rows of many-leggers upright behind the back.</summary>
        /// <param name="hipHeight">The hip above the ground now: a body that had no room to come down keeps its legs nearly
        /// stretched, and its feet go out only as far as they still reach the ground.</param>
        public static float FootShift(float rest, float legLength, float hipHeight, int kneeSign)
        {
            float stretched = 0.97f * legLength;
            float reach = (float)Math.Sqrt(Math.Max(0f, (stretched * stretched) - (hipHeight * hipHeight)));
            return rest * Math.Min(legLength * LieReach, reach) * (kneeSign >= 0 ? 1f : -1f);
        }
    }
}

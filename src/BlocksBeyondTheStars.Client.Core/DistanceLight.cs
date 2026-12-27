// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a world's day level (<c>Shared.World.SunDistance</c>, #4720) may do to its light. The level belongs to the DAY and
    /// must never add up with a storm, a cold world and a red star to a dusk at noon, so the rule reads the light that is there:
    /// where it is plentiful the level counts in full, a dimming stops at <see cref="DayFloor"/>, and light that is already below
    /// the floor — a full storm, a snow world under a red star, the evening, the night — stays exactly as it is.
    /// </summary>
    public static class DistanceLight
    {
        /// <summary>The linear luma of the world light under which distance takes nothing away: about a full storm under a sun-like
        /// star, the light the school playtest led to (#1457). The shaders begin to show a night (its glow in the haze, stars in the
        /// water) below 0.35, and a sun-like noon is <see cref="DarkLightRules.NoonLuma"/>.</summary>
        public const float DayFloor = 0.50f;

        /// <summary>The most a near world's day is lifted to: beyond it pale ground would only burn out.</summary>
        public const float DayCeiling = 1f;

        /// <summary>The luma at which a brighter day sets in: a night is not brighter on a near world.</summary>
        private const float BrightFrom = 0.15f;

        /// <summary>The factor on the linear light (and on the sky) for a day level and the light's own linear luma.</summary>
        public static float Share(float dayLevel, float luma)
        {
            if (!(dayLevel > 0f) || !(luma > 0f))
            {
                return 1f; // an environment without a level, or no light at all
            }

            if (dayLevel <= 1f)
            {
                return luma <= DayFloor ? 1f : Math.Max(luma * dayLevel, DayFloor) / luma;
            }

            float t = Math.Min(1f, Math.Max(0f, (luma - BrightFrom) / (DayFloor - BrightFrom)));
            float lifted = luma * (1f + ((dayLevel - 1f) * t * t * (3f - (2f * t))));
            return Math.Min(lifted, Math.Max(luma, DayCeiling)) / luma;
        }
    }
}

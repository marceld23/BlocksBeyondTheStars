// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>The feet of somebody who turns on the spot: small steps instead of a figure that spins on a plate.</summary>
    public static class TurnSteps
    {
        /// <summary>A slower turn is a shift of the weight, without steps (degrees per second).</summary>
        public const float From = 40f;

        /// <summary>The walking speed (blocks per second) whose steps fit a turn at <paramref name="degreesPerSecond"/>; 0 = the feet
        /// stay.</summary>
        public static float Speed(float degreesPerSecond)
        {
            float rate = Math.Abs(degreesPerSecond);
            return !(rate >= From) ? 0f : 0.35f + (0.4f * Math.Min(1f, (rate - From) / 160f)); // NaN = no turn
        }
    }
}

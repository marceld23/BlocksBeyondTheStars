// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a drifting spore starts. Spores are the one weather that rises: they come up from a few metres below the eye. On flat
    /// ground that is inside the ground, so nobody standing on it ever saw one. Where the ground is higher than that start, a
    /// spore now rises from the ground itself, or from a crown or a roof on it. Unity-free; <c>WeatherFx3D</c> moves the spores.
    /// </summary>
    public static class SporeRise
    {
        /// <summary>A spore that rises from the ground starts this high above it at most (m): never in a block, never in mid-air.</summary>
        public const float Lift = 0.4f;

        /// <summary>No start in this column.</summary>
        public const int None = int.MinValue;

        /// <summary>The lowest cell of a column a spore can rise from under the open sky: <paramref name="low"/> where that is open, else
        /// the cell on top of the ground. <see cref="None"/> where the ground reaches above <paramref name="high"/> or
        /// something lies over it (a cave, a room, a parked ship).</summary>
        /// <param name="open">True for a cell with nothing but air from there up to the sky.</param>
        /// <param name="solid">True for a block.</param>
        public static int Start(Func<int, int, int, bool> open, Func<int, int, int, bool> solid, int x, int z, int low, int high)
        {
            if (open(x, low, z))
            {
                return low;
            }

            if (high <= low || solid(x, high, z))
            {
                return None;
            }

            int y = high;
            while (y > low && !solid(x, y - 1, z))
            {
                y--;
            }

            return y > low && open(x, y, z) ? y : None;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a falling or blown weather drop stops (#4350). A drop used to be checked only where it ended up after the frame,
    /// so a fast one — a meteor streak moves 2 to 5 m per frame, more in a slow frame — jumped over a ceiling one block thick
    /// and kept falling inside the room. Now every cell it passes counts. Unity-free; <c>WeatherFx3D</c> moves the drops.
    /// </summary>
    public static class WeatherDropPath
    {
        /// <summary>True when something stops the drop between two points; <paramref name="share"/> is how far it got
        /// (0 = at its start, 1 = all the way). The start cell counts too: a block may have been placed on the drop.</summary>
        public static bool Blocked(Func<int, int, int, bool> blocking, float fromX, float fromY, float fromZ,
            float toX, float toY, float toZ, out float share)
        {
            if (blocking((int)Math.Floor(fromX), (int)Math.Floor(fromY), (int)Math.Floor(fromZ)))
            {
                share = 0f;
                return true;
            }

            if (!VoxelRay.Cast(blocking, fromX, fromY, fromZ, toX, toY, toZ, out var hit))
            {
                share = 1f;
                return false;
            }

            float dx = toX - fromX, dy = toY - fromY, dz = toZ - fromZ;
            share = Math.Min(1f, hit.Distance / (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz)));
            return true;
        }
    }
}

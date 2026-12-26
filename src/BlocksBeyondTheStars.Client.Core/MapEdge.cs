// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a marker goes that lies outside the square the planet map shows (#4667): on the map's border, in the direction of
    /// the thing. A landing pad and your own ship stay findable that way. Both use this one rule, so a far ship is pinned over
    /// its far pad and the pad's ring never stands there alone.
    /// </summary>
    public static class MapEdge
    {
        /// <summary>How far from the middle a pinned marker sits, in parts of the map's side (0.5 = on the very border).</summary>
        public const float Reach = 0.47f;

        /// <summary>Moves a spot (0..1 across the map, 0.5 / 0.5 = the player) from outside the map onto its border. A spot on
        /// the map stays as it is.</summary>
        /// <returns>Whether the spot was outside.</returns>
        public static bool Pin(ref float u, ref float v)
        {
            if (u >= 0f && u <= 1f && v >= 0f && v <= 1f)
            {
                return false;
            }

            float du = u - 0.5f, dv = v - 0.5f;
            float scale = Reach / System.Math.Max(System.Math.Abs(du), System.Math.Abs(dv)); // outside = more than 0.5, never 0
            u = 0.5f + (du * scale);
            v = 0.5f + (dv * scale);
            return true;
        }
    }
}

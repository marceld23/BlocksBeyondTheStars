// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Whether a ship shelters who is aboard (#4784). "Aboard" only says that the ship gives air. In a ship with a cabin it also
    /// means a roof, a metal room and lamps; in a ship with an open cockpit (<see cref="OpenSeat"/>) the pilot sits and stands
    /// under the open sky: the sun, the rain, the wind and the quiet of an airless world reach them like next to the ship.
    /// </summary>
    public static class ShipShelter
    {
        /// <summary>Aboard and under a roof: a closed cabin, or any place that counts as aboard without an open cockpit.</summary>
        public static bool InCabin(bool aboard, bool openCockpit) => aboard && !openCockpit;

        /// <summary>Whether a block of the hull stands in this column at or above <paramref name="y"/>, up to <paramref name="top"/>
        /// (hull cells). A ship with a cabin roofs its whole box; an open one only what lies under its blocks.</summary>
        public static bool RoofedAt(IReadOnlyDictionary<Vector3i, BlockId> hull, int x, int y, int z, int top)
        {
            for (; y <= top; y++)
            {
                if (hull.TryGetValue(new Vector3i(x, y, z), out var block) && !block.IsAir)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

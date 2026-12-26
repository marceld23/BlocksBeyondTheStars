// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which way an animal faces when it first appears. An animal that has not taken a step yet has no heading on the server
    /// (it sends 0), and one that sleeps from its first second on never takes one — so every sleeper of a herd lay with its head
    /// to the north. Without a heading each animal gets its own from its id: the same on every client and after a
    /// reconnect, and nothing has to be sent.
    /// </summary>
    public static class CreatureStartHeading
    {
        /// <summary>2³² divided by the golden ratio: spreads ids that differ by one evenly over the whole circle.</summary>
        private const uint Spread = 2654435769u;

        /// <summary>The heading in radians (direction x = cos, z = sin): the server's when it has one, else the animal's own.</summary>
        public static float Of(float serverFacing, string? id)
        {
            if (serverFacing != 0f)
            {
                return serverFacing;
            }

            uint mixed = unchecked((uint)NpcLooks.StableHash(id) * Spread);
            return (float)(mixed / 4294967296.0 * (2.0 * Math.PI));
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Whether the roof over the player's head is a cave's (#4500, Justus: "I built a house, but when I go inside it makes
    /// these dripping sounds!"). The cave bed (<c>amb_cave</c>, water drips) used to play under ANY roof on a planet — the
    /// sky test only asks whether something stands overhead — so a house, a city's buildings, a police station and even a tree
    /// crown dripped like a cave. Now the first non-air block above the head decides: natural ground (block category
    /// <c>terrain</c> or <c>ore</c>, the rule <c>DugCells.Counts</c> uses for natural cells, liquids included) is a cave; a
    /// built ceiling (<c>building</c>, <c>light</c>, <c>door</c>, <c>machine</c>) or leaves (<c>flora</c>) are not — there
    /// the weather or biome bed plays on, muffled as through a roof (#2805). A roof built of stone blocks still sounds like
    /// a cave: a placed stone and a natural one look the same to the client.
    /// </summary>
    public static class CaveCeiling
    {
        /// <summary>How far up the scan looks — the same reach as the open-sky test (<c>GameBootstrap.ComputeExposedToSky</c>).</summary>
        public const int Reach = 50;

        /// <summary>Whether a block of <paramref name="category"/> overhead makes a cave ceiling.</summary>
        public static bool IsNaturalGround(string? category) => category is "terrain" or "ore";

        /// <summary>Walks up from <paramref name="fromY"/> to <paramref name="toY"/> and judges the first non-air block:
        /// true when it is natural ground. <paramref name="categoryAt"/> returns null for air and the block's category
        /// otherwise (an unknown block: an empty string — not natural). Open sky all the way up is no cave.</summary>
        public static bool IsCave(int fromY, int toY, Func<int, string?> categoryAt)
        {
            for (int y = fromY; y <= toY; y++)
            {
                string? category = categoryAt(y);
                if (category is null)
                {
                    continue; // air
                }

                return IsNaturalGround(category);
            }

            return false;
        }
    }
}

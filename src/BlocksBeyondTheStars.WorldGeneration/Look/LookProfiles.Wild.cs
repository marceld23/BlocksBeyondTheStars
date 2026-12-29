// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of lodge, bandit camp and pioneer outpost.</summary>
internal static partial class LookProfiles
{
    /// <summary>Little by rule: a canopy over a door in a hard wall. What makes these three is their own lists (<see cref="WildLooks"/>).
    /// The limits are those of a small site.</summary>
    public static LookProfile Wild { get; } = new() { Canopies = true, MaxCells = 300, MaxAdded = 80 };
}

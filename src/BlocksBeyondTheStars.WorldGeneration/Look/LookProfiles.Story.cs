// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of vaults, core chambers and the story places.</summary>
internal static partial class LookProfiles
{
    /// <summary>The rule does the roofs that end in whole courses (Mirun's huts). What is round, broken or inside a room the builders form
    /// themselves (<see cref="StoryForms"/>); a cell that has a form is left alone here.</summary>
    public static LookProfile Story { get; } = new()
    {
        RoofEdges = true,
        HouseRuns = true,
        MaxCells = 300,
        MaxAdded = 80,
    };
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of monuments.</summary>
internal static partial class LookProfiles
{
    public static LookProfile Monument { get; } = new()
    {
        RoofEdges = true,
        HouseRuns = true,
        KeepRows = 0,
        MarkerRing = 1,
        RuinEdges = 0.9,
        Rubble = 0.75,
        MaxCells = 300,
        MaxAdded = 80,
        MaxPerChunk = 200,
    };

    /// <summary>Bones: round, so their edges are cut on every side.</summary>
    public static LookProfile Fossil { get; } = Monument with { ThinRims = true, UnderSides = true, UprightEdges = true, ShortRun = 1 };
}

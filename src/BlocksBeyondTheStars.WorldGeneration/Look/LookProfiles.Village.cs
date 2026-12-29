// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of villages, hamlets and small towns: planned, from whole templates and from code.</summary>
internal static partial class LookProfiles
{
    public static LookProfile Village { get; } = new();

    /// <summary>The house a village builds from code: a box with a rim or a stepped roof over an empty attic.</summary>
    public static LookProfile CodeHouse { get; } = new()
    {
        RoofEdges = true,
        ThinRims = true,
        FillSteps = true,
        HollowRoofs = true,
        HouseRuns = true,
        PlainRimShare = 0.35,
        Sills = true,
        MaxCells = 120,
        MaxAdded = 60,
    };
}

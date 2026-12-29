// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of fallen settlements, ancient ruins and labyrinths.</summary>
internal static partial class LookProfiles
{
    /// <summary>What is broken here breaks so in every fallen building (<see cref="Fallen"/>).</summary>
    public static LookProfile Ruin { get; } = new() { RuinEdges = 0.9, Rubble = 0.75, MaxPerChunk = 200 };

    /// <summary>Only the heads of the pillars and what broke high up: the walls stay walls, and <see cref="LookProfile.RuinKeepRows"/>
    /// keeps the guard against new ways up (<see cref="RuinClimb"/>) awake.</summary>
    public static LookProfile Maze { get; } = new()
    {
        RoofEdges = true,
        HouseRuns = true,
        ExtraBlocks = new[] { "maze_stone_carved", "carved_obsidian" },
        NeverBlocks = new[] { "maze_stone", "basalt" },
        RuinEdges = 0.9,
        Rubble = 0.75,
        RuinKeepRows = 3,
        MaxPerChunk = 200,
    };
}

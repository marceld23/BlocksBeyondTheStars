// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of landmarks, guide towers and the buildings of the lost civilizations (#4815).</summary>
internal static partial class LookProfiles
{
    /// <summary>The dye of the lowest course of iron or steel walls: darker than the gunmetal of the Service.</summary>
    private const int WorksBase = 0x2E3238;

    /// <summary>Stone that carries pictures or signs closes a wall, but is never cut itself.</summary>
    private static readonly string[] CarvedWalls = { "carved_obsidian", "glyph_stone", "glyph_stone_band", "maze_stone_carved" };

    /// <summary>A giant: long roof edges, the lower edges of what hangs over, and upright edges, so an octagon tower turns round. Its steps
    /// are terraces and stay steps.</summary>
    public static LookProfile Landmark { get; } = new()
    {
        RoofEdges = true,
        ThinRims = true,
        UnderSides = true,
        UprightEdges = true,
        EntranceRing = 3,
        ExtraBlocks = CarvedWalls,
        NeverBlocks = new[] { "glyph_stone", "glyph_stone_band", "maze_stone_carved", "burger_cheese" },
        MaxCells = 6000,
        MaxAdded = 60,
    };

    /// <summary>A giant that is a works or a headquarters: vents, pipes and masts on its flat roofs, a dark base under iron walls. A hand
    /// list asks for it by name.</summary>
    public static LookProfile Works { get; } = Landmark with
    {
        BaseDye = WorksBase,
        PartsInGroup = false,
        Parts = new[]
        {
            new LookPart(BlockShape.HullVent, 1.0, 14), new LookPart(BlockShape.PipeRun, 0.6, 10), new LookPart(BlockShape.Antenna, 0.2, 4),
        },
    };

    /// <summary>A round giant that always lies in ruins, thousands of broken edges on it: most of them stay whole, and its cornices come
    /// from a hand list. A hand list asks for it by name.</summary>
    public static LookProfile FallenGiant { get; } = new() { RuinEdges = 0.36, Rubble = 0.5, MaxCells = 6000, MaxPerChunk = 200 };

    /// <summary>A guide tower: its lattice of single blocks becomes beams and posts.</summary>
    public static LookProfile GuideTower { get; } = Landmark with { StrutsAsBeams = true };

    /// <summary>The look of a landmark or a site of a lost civilization. Its props (a statue, a heap of remains) are figures and stay.</summary>
    public static LookProfile OfLandmark(StructureTemplate t) => t.PropPool.Length > 0 ? new LookProfile() : Landmark;
}

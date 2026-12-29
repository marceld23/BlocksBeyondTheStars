// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of villages, hamlets and small towns: planned, from whole templates and from code.</summary>
internal static partial class LookProfiles
{
    /// <summary>The dye of a town house's lowest course: a dark, warm grey its iron keeps its pattern in.</summary>
    private const int TownBase = 0x5A5F66;

    /// <summary>Crystal stands in the walls, crowns and spires of every alien house and is its whole roof.</summary>
    private static readonly string[] HouseBlocks = { "crystal" };

    /// <summary>A village house: smooth gable, hip and shed roofs, sloped awnings, sills; a flat roof stays flat with a cut rim. Spires,
    /// crowns, the stakes of an armory and the top of a bell tower end in a point.</summary>
    public static LookProfile Village { get; } = new()
    {
        RoofEdges = true,
        ThinRims = true,
        FillSteps = true,
        FillDeepTreads = true,
        HollowRoofs = true,
        HouseRuns = true,
        Awnings = true,
        Battlements = true,
        Sills = true,
        Bands = true,
        Tips = BlockShape.Pyramid,
        ExtraBlocks = HouseBlocks,
        MinCells = 30,
        MaxCells = 120,
        MaxAdded = 60,
    };

    /// <summary>The house a village builds from code: a box with a rim or a stepped roof over an empty attic.</summary>
    public static LookProfile CodeHouse { get; } = Village with { Tips = BlockShape.Cube };

    /// <summary>A town house: a rim cut in the town's colour (one in three keeps a plain one with a coping), or a band of plates under a
    /// fence or battlements; a canopy over the street door, a dark base.</summary>
    public static LookProfile Town { get; } = Village with
    {
        FillDeepTreads = false,
        Tips = BlockShape.Cube,
        PlainRimShare = 0.34,
        Canopies = true,
        BaseDye = TownBase,
    };

    private static readonly LookPart Vent = new(BlockShape.HullVent, 8, 2);
    private static readonly LookPart Pipe = new(BlockShape.PipeRun, 6, 1);
    private static readonly LookPart Mast = new(BlockShape.Antenna, 5, 1);

    /// <summary>What stands on the flat roofs of a town, so that no two houses beside each other need look alike.</summary>
    private static readonly LookProfile[] TownRoofs =
    {
        Town with { Parts = new[] { Vent, Pipe } },
        Town with { Parts = new[] { Mast } },
        Town with { Parts = new[] { Pipe, Vent, Mast } },
        Town,
    };

    /// <summary>A bell tower, a hall, a clock: no parts on its roof, and a point on top.</summary>
    private static readonly LookProfile TownLandmark = Town with { Tips = BlockShape.Pyramid };

    /// <summary>What a whole settlement with these <paramref name="modules"/> (null = a house from code) may have at most. The limits of a
    /// hamlet or village are meant for twelve buildings, those of a town for twenty; a larger one gets as much again for each further
    /// building, so that its houses need not lose their sills. Fields, gardens and pens do not count.</summary>
    public static LookProfile Whole(string tier, IEnumerable<StructureTemplate?> modules)
    {
        var all = Whole(tier);
        int meant = tier switch { "hamlet" or "village" => 12, "town" => 20, _ => int.MaxValue };
        int buildings = modules.Count(m => m?.Function is not (StructureRoles.Field or StructureRoles.Garden or StructureRoles.Pen));
        return buildings <= meant ? all : all with { MaxCells = all.MaxCells * buildings / meant, MaxAdded = all.MaxAdded * buildings / meant };
    }

    /// <summary>The look of one house of a settlement: <paramref name="module"/> is null for a house from code, <paramref name="seed"/>
    /// is the house's own. A village may build its walls of the block of its ground, <paramref name="surface"/>: laid as a wall it takes a
    /// form even where it is grass, sand or snow, or the houses with a flat roof would stay as they are on most planets.</summary>
    public static LookProfile House(StructureTemplate? module, string tier, long seed, string surface = "")
    {
        if (tier is "village" or "hamlet")
        {
            var profile = module is null ? CodeHouse : Village;
            return surface.Length == 0 ? profile : profile with { ExtraBlocks = new[] { "crystal", "carbon", surface } };
        }

        if (tier != "town")
        {
            return Settlement(tier);
        }

        return module is not null && StructureRoles.IsLandmark(module.Function) ? TownLandmark
            : TownRoofs[StableHashing.Index("look:roof", seed, TownRoofs.Length)];
    }
}

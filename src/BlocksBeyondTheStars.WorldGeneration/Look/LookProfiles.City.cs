// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of cities (#4810): planned ones, the walled city of the G.D.S. and the districts of a metropolis. High houses stay
/// calm: a cut parapet or a coping, a canopy over the street door, few plates, small parts on the roof.</summary>
internal static partial class LookProfiles
{
    /// <summary>The dye of a city house's lowest course where it is iron or steel.</summary>
    private const int CityBase = 0x5A5F66;

    /// <summary>A house of this many rows is a high one: no sill under its many windows.</summary>
    private const int HighHouse = 16;

    /// <summary>A house on a street of a city.</summary>
    public static LookProfile City { get; } = new()
    {
        RoofEdges = true,
        ThinRims = true,
        PlainRimShare = 0.34,
        FillSteps = true,
        HollowRoofs = true,
        HouseRuns = true,
        Awnings = true,
        Battlements = true,
        Sills = true,
        Bands = true,
        Canopies = true,
        BaseDye = CityBase,
        Parts = new LookPart[] { new(BlockShape.HullVent, 8, 2), new(BlockShape.PipeRun, 5, 1) },
        ExtraBlocks = new[] { "crystal" },
        MinCells = 30,
        MaxCells = 120,
        MaxAdded = 60,
    };

    /// <summary>What stands between the houses of a composed city, its wall and the towers of the wall: only their tops are cut.</summary>
    public static LookProfile CityWall { get; } = new() { RoofEdges = true, ThinRims = true, HouseRuns = true };

    private static readonly LookPart[][] CityRoofs =
    {
        new LookPart[] { new(BlockShape.HullVent, 8, 2), new(BlockShape.PipeRun, 5, 1) },
        new LookPart[] { new(BlockShape.Antenna, 5, 1), new(BlockShape.HullVent, 5, 1) },
        new LookPart[] { new(BlockShape.PipeRun, 8, 2) },
        new LookPart[] { new(BlockShape.HullVent, 8, 3) },
    };

    /// <summary>The look of one house of a city; <paramref name="seed"/> is the house's own and picks what stands on its roof, so
    /// neighbours differ.</summary>
    public static LookProfile CityHouse(long seed) => City with { Parts = CityRoofs[StableHashing.Index("look:roof", seed, CityRoofs.Length)] };

    /// <summary>
    /// The look of house <paramref name="n"/> of the <paramref name="houses"/> in a metropolis district, <paramref name="rows"/> high;
    /// together they keep to what a district may have. Where many stand close, none gets a band of plates, and only every fourth a line
    /// of sills round its roof.
    /// </summary>
    public static LookProfile DistrictHouse(int n, int houses, int rows, long seed)
    {
        const int MostCells = 300, MostAdded = 150;
        if (houses < 4)
        {
            return CityHouse(seed) with { Sills = rows < HighHouse, MaxCells = MostCells / houses, MaxAdded = MostAdded / houses };
        }

        bool lined = n % 4 == 0;
        return CityHouse(seed) with { Bands = false, Sills = lined, MinCells = 0, MaxCells = MostCells / houses, MaxAdded = lined ? 32 : 16 };
    }
}

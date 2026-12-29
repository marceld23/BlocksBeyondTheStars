// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a plot-grid settlement and of a whole template (<see cref="StructureLook"/>), and what planned settlements share
/// with them.</summary>
public static partial class SettlementGenerator
{
    /// <summary>A building of a plot grid: its corner, its size, its module (null = from code) and its own seed.</summary>
    private readonly record struct GridHouse(int X, int Z, int Width, int Length, StructureTemplate? Module, long Seed);

    private static LookPlan? PlanLook(VoxelGrid grid, List<GridHouse>? houses, IReadOnlyList<SettlementMarker> markers, string tier, string surface,
        bool ruined, GameContent content)
    {
        if (houses is null)
        {
            return null;
        }

        var regions = new List<LookRegion>();
        foreach (var house in houses)
        {
            var mask = house.Module is { } module ? LookMask.For(module, 0, content) : null;
            regions.Add(new LookRegion(house.X, 0, house.Z, house.X + house.Width - 1, grid.H - 1, house.Z + house.Length - 1,
                LookProfiles.Of(mask, LookProfiles.House(house.Module, tier, house.Seed, surface), ruined), house.Seed, mask ?? new LookMask()));
            if (house.Module is null && tier != "city" && !regions[^1].Profile.IsEmpty)
            {
                PointTheRoof(regions[^1], regions[^1].Mask!, grid);
            }
        }

        return PlanHouses(grid, markers, content, regions, LookGround.Row(0), LookProfiles.Whole(tier, houses.Select(h => h.Module)));
    }

    /// <summary>The look of a whole template that stands <paramref name="turns"/> quarter turns round.</summary>
    private static LookPlan PlanLook(VoxelGrid grid, StructureTemplate authored, int turns, bool ruined, IReadOnlyList<SettlementMarker> markers,
        GameContent content)
    {
        var mask = LookMask.For(authored, turns, content);
        long seed = WorldGenerator.StableHash("look:" + authored.Key);
        var profile = LookProfiles.Of(mask, LookProfiles.House(authored, authored.Tier, seed), ruined);
        var region = LookRegion.Whole(grid, profile, seed, mask ?? new LookMask());
        return PlanHouses(grid, markers, content, new[] { region }, LookGround.Row(0), profile);
    }

    /// <summary>The look of the houses of a settlement, one region each, every region with a mask of its own.</summary>
    internal static LookPlan PlanHouses(VoxelGrid grid, IReadOnlyList<SettlementMarker> markers, GameContent content, IReadOnlyList<LookRegion> houses,
        in LookGround ground, LookProfile all)
    {
        var guarded = new List<SettlementMarker>(markers.Count);
        foreach (var m in markers)
        {
            bool keeps = true;
            foreach (var house in houses)
            {
                if (house.Mask is { } mask && !house.Profile.IsEmpty && house.Contains(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z))
                {
                    keeps &= KeepsRing(house, mask, grid, m);
                }
            }

            if (keeps)
            {
                guarded.Add(m);
            }
        }

        foreach (var house in houses)
        {
            if (house.Mask is { } mask && !house.Profile.IsEmpty)
            {
                FlatEavesBehindAwnings(house, mask, grid);
            }
        }

        return StructureLook.Plan(grid, guarded, content, houses, ground, all);
    }
}

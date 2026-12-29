// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a composed city (<see cref="StructureLook"/>): every house, tower and authored district is a building of its own,
/// the wall and the lamps between them are one more.</summary>
public static partial class CityGenerator
{
    private static LookRegion LookOf(StructureTemplate module, int x, int z, int height, long seed, GameContent content)
    {
        var mask = LookMask.For(module, 0, content);
        return new LookRegion(x, 0, z, x + module.Width - 1, height - 1, z + module.Length - 1, LookProfiles.Of(mask, LookProfiles.City), seed, mask);
    }

    /// <summary>A building from code, <paramref name="fp"/> blocks square.</summary>
    private static LookRegion LookOf(int x, int z, int fp, int height, long seed)
        => new(x, 0, z, x + fp - 1, height - 1, z + fp - 1, LookProfiles.City, unchecked((long)StableHashing.Mixed($"look:house:{x}:{z}", seed)));

    private static void LayLook(VoxelGrid grid, List<LookRegion> looks, IReadOnlyList<SettlementMarker> markers, LookGround ground,
        IReadOnlyList<OpenZone> openZones, long seed, GameContent content)
    {
        foreach (var zone in openZones)
        {
            grid.KeepBox(zone.MinX, 1, zone.MinZ, zone.MaxX, grid.H - 1, zone.MaxZ); // another stamper's ground
        }

        looks.Add(LookRegion.Rest(grid.W, grid.H, grid.L, looks, LookProfiles.City, seed));
        StructureLook.Plan(grid, markers, content, looks, ground, LookProfiles.Whole(Tier)).Lay(grid);
    }
}

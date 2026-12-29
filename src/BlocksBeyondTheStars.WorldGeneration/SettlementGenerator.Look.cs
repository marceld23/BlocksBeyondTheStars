// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a plot-grid settlement and of a whole template (<see cref="StructureLook"/>).</summary>
public static partial class SettlementGenerator
{
    private static LookRegion LookOf(StructureTemplate module, int x, int z, int height, bool ruined, long seed, GameContent content)
    {
        var mask = LookMask.For(module, 0, content);
        return new LookRegion(x, 0, z, x + module.Width - 1, height - 1, z + module.Length - 1,
            LookProfiles.Of(mask, LookProfiles.Settlement(module.Tier), ruined), seed, mask);
    }

    /// <summary>A building from code, <paramref name="fp"/> blocks square.</summary>
    private static LookRegion LookOf(LookProfile profile, int x, int z, int fp, int height, bool ruined, long seed)
        => new(x, 0, z, x + fp - 1, height - 1, z + fp - 1, LookProfiles.Of(null, profile, ruined), seed);

    private static LookPlan? PlanLook(VoxelGrid grid, List<LookRegion>? looks, IReadOnlyList<SettlementMarker> markers, string tier, GameContent content)
        => looks is null ? null : StructureLook.Plan(grid, markers, content, looks, LookGround.Row(0), LookProfiles.Whole(tier));

    /// <summary>The look of a whole template that stands <paramref name="turns"/> quarter turns round.</summary>
    private static LookPlan PlanLook(VoxelGrid grid, StructureTemplate authored, int turns, bool ruined, IReadOnlyList<SettlementMarker> markers,
        GameContent content)
    {
        var mask = LookMask.For(authored, turns, content);
        return StructureLook.Plan(grid, markers, content, LookProfiles.Of(mask, LookProfiles.Settlement(authored.Tier), ruined), LookGround.Row(0),
            WorldGenerator.StableHash("look:" + authored.Key), mask);
    }
}

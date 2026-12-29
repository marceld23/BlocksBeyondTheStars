// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a landmark as two steps of its build: planned on the intact grid, laid on what the ruin pass left (#4815).</summary>
internal static class LandmarkLook
{
    /// <summary>The look of the intact grid, null when <paramref name="kind"/> is null (a world without it).</summary>
    public static LookPlan? Plan(StructureTemplate t, int turns, VoxelGrid grid, List<SettlementMarker> markers, int groundRow, bool ruined,
        long seed, GameContent content, LookProfile? kind)
    {
        if (kind is null)
        {
            return null;
        }

        var mask = LookMask.For(t, turns, content);
        return StructureLook.Plan(grid, markers, content, LookProfiles.Of(mask, kind, ruined), LookGround.Row(groundRow), seed, mask);
    }

    /// <summary>Lays it over the finished walls. <paramref name="dress"/> comes later and wins.</summary>
    public static void Lay(LookPlan? plan, VoxelGrid grid, List<SettlementMarker> markers, int groundRow, bool ruined, LayoutDress? dress)
    {
        if (ruined)
        {
            plan?.LayRuin(grid, markers, LookGround.Row(groundRow), dress);
        }
        else
        {
            plan?.Lay(grid);
        }
    }
}

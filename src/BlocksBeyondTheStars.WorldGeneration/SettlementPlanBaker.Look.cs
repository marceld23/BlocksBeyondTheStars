// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a planned settlement (<see cref="StructureLook"/>): every lot is a building of its own.</summary>
internal sealed partial class PlanBake
{
    /// <summary>Rows over a module's own box that a coping or an antenna may take.</summary>
    private const int LookHeadRoom = 2;

    private LookGround LookFloor => LookGround.Columns(_floors, _w, _l);

    /// <summary>The look of the settlement as it stands before a fall; null when it has none.</summary>
    private LookPlan? PlanLook(VoxelGrid grid)
    {
        if (!_look)
        {
            return null;
        }

        var regions = new List<LookRegion>();
        var modules = new List<StructureTemplate>();
        foreach (var lot in _plan.Lots)
        {
            if (lot.Module.Length > 0 && SettlementPlanner.ModuleByKey(_pool, lot.Module) is { } module)
            {
                var mask = LookMask.For(module, lot.Turns, _content, lot.Mirrored && _plan.IsLively);
                long seed = unchecked((long)StableHashing.Mixed($"look:lot:{lot.X}:{lot.Z}", _seed));
                modules.Add(module);
                regions.Add(new LookRegion(lot.X, lot.Y, lot.Z, lot.X + lot.W - 1, lot.Y + module.Height - 1 + LookHeadRoom, lot.Z + lot.L - 1,
                    LookProfiles.Of(mask, LookProfiles.House(module, _tier, seed, _surface), _ruined), seed, mask ?? new LookMask()));
            }
        }

        _keep.ForEach(i => grid.Keep[i] = true);
        return SettlementGenerator.PlanHouses(grid, _markers, _content, regions, LookFloor, LookProfiles.Whole(_tier, modules));
    }
}

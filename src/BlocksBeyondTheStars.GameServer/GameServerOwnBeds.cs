// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The facade of the players' own beds (#4744): <see cref="OwnBedSystem"/> has the rules and the state.</summary>
public sealed partial class GameServer : IOwnBedHost
{
    Vector3i? IOwnBedHost.BedHeadAt(Vector3i cell)
    {
        int circ = _world.Circumference;
        if (IsBedHeadAt(cell))
        {
            return WorldConstants.CanonicalBlock(cell, circ);
        }

        // The foot half: its head lies one block on.
        if (FurnitureShapes.TryBedPartnerOffset(_world.GetShapeIfLoaded(cell), out int dx, out int dz)
            && new Vector3i(cell.X + dx, cell.Y, cell.Z + dz) is var head && IsBedHeadAt(head))
        {
            return WorldConstants.CanonicalBlock(head, circ);
        }

        return null;
    }

    bool IOwnBedHost.IsHomeBed(Vector3i head, string playerId)
        => _world.Planet?.Void != true && !IsPlayerStationWorld(_world.LocationId)
            && !IsSettlementProtected(head, _world.GetBlockIfLoaded(head)) && BaseCountingCell(head, playerId) is not null;

    bool IOwnBedHost.OwnOrAllied(string ownerId, string playerId) => OwnOrAllied(ownerId, playerId);

    void IOwnBedHost.RecountBeds(string body)
    {
        foreach (var b in _bases)
        {
            if (b.Planet == body && _baseIndex.TryGetValue(b.Id, out var idx))
            {
                idx.Dirty = true;
            }
        }
    }

    void IOwnBedHost.SettleAround(Vector3i head, string playerId)
    {
        if (BaseCountingCell(head, playerId) is { } b)
        {
            UpdateBaseResidents(b);
        }
    }

    string IOwnBedHost.BedKey(Vector3i head) => BedCellKey(head);

    bool IOwnBedHost.TryParseBed(string text, out Vector3i head) => TryParseBedCell(text, out head);

    /// <summary>Who leaves a base with more residents than room. First whoever lost the bed in this scan, then one without a
    /// bed, always from the highest slot down and the founding settler (slot 0) last. Whoever had to give the bed to a player
    /// (#4744) is spared while somebody else sleeps rough: they get another bed or wait for one.</summary>
    private static BaseResidentRecord NextToLeave(List<BaseResidentRecord> plan, HashSet<int> lostBed, HashSet<int> gaveBed)
        => plan.Where(r => r.Slot != 0).OrderBy(r => lostBed.Contains(r.Slot) ? 0 : r.Bed.Length > 0 ? 3 : gaveBed.Contains(r.Slot) ? 2 : 1)
            .ThenByDescending(r => r.Slot).FirstOrDefault() ?? plan[0];
}

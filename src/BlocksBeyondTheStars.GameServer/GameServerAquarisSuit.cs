// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The full Aquaris armour on the server (#4930): with the head under water the wearer uses half the air
/// (<see cref="AquarisSuitRules.AirUse"/>). Swimming and seeing further are the client's part. On land, above the atmosphere,
/// on a spacewalk, in toxic air and in every other liquid nothing changes. The set check (one pass over the item table) runs
/// only for a player whose head is under.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The suit's share of the air use right now: 1 for everybody but a diver in the full armour.</summary>
    private float SuitAirUse(PlayerState p, bool submerged)
        => submerged && HeadInWater(p) && SuitEquipment.AquarisSuitComplete(_content.Items.Values, key => Wears(p, key))
            ? AquarisSuitRules.AirUse
            : 1f;

    /// <summary>Whether the liquid around the head is water. Only asked with the head under, so the cell is wet.</summary>
    private bool HeadInWater(PlayerState p)
    {
        var head = new Vector3i(
            (int)System.Math.Floor(p.Position.X), (int)System.Math.Floor(p.Position.Y + 1.5f), (int)System.Math.Floor(p.Position.Z));
        var block = _world.GetBlock(head);
        return AquarisSuitRules.IsWater(block.IsAir ? null : _world.Definition(block), wet: true);
    }
}

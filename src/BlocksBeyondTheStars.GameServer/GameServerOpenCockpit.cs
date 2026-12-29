// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The everyday rules of a ship with an open cockpit (#4784, <see cref="Shared.Definitions.ShipDefinition.OpenCockpit"/>).
/// Most of a flight needs none: at the helm and inside the design box the ship feeds the suit exactly like a cabin, standing
/// up in the cockpit is the walkable interior every ship has, and stepping off the hull is the spacewalk. What differs is here:
/// nobody can come aboard for a visit (one seat, one place to stand), no animal hides in a hold without a cabin, there is no
/// heal tank a story could send the pilot to, and some lines are worded for a seat instead of a cabin.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whether this ship of a player has an open cockpit. A ship built block by block never has one.</summary>
    private bool HasOpenCockpit(ShipState? ship) => ship is { IsCustom: false } && _content.GetShip(ship.ShipType) is { OpenCockpit: true };

    /// <summary>The seat of an open ship and the block under it (a crash spares both); nothing for any other ship.</summary>
    private IEnumerable<Vector3i> OpenCockpitSeatCells(SpaceStructure design, ShipState ship)
        => !HasOpenCockpit(ship)
            ? Enumerable.Empty<Vector3i>()
            : design.Shapes.Where(s => FurnitureShapes.IsSeat(ShapeCode.ShapeOf(s.Value)))
                .SelectMany(s => new[] { s.Key, new Vector3i(s.Key.X, s.Key.Y - 1, s.Key.Z) });

    /// <summary>The line for a pilot who leaves the seat in space: into the cabin, or up on their feet in an open cockpit.</summary>
    private string SteppedInsideLine(PlayerSession session)
        => HasOpenCockpit(ShipOf(session)) ? "@srv.misc.stood_up" : "@srv.misc.stepped_inside";

    /// <summary>The line for a pilot on a part of their floating ship without ship air: an extension that leaks, or the
    /// outside of an open ship, where there is nothing to seal.</summary>
    private string NoShipAirLine(PlayerSession session)
        => HasOpenCockpit(ShipOf(session)) ? "@srv.ship.open_outside" : "@srv.ship.extension_unsealed";
}

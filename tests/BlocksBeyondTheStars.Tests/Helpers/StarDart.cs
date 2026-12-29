// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The shipped ship with an open cockpit (#4784), for the tests that fly it. Not a test class.</summary>
internal static class StarDart
{
    public const string Key = "star_dart";

    /// <summary>Builds the Star Dart for this pilot through the real way (its blueprint known, no material cost) and makes
    /// it the active ship. Returns the fleet id of the ship flown until now.</summary>
    public static string Fly(SvGameServer server, PlayerSession pilot)
    {
        string before = pilot.ActiveShipId;
        string id = Build(server, pilot);
        Assert.True(server.SwitchShip(id));
        Assert.Equal(Key, ShipOf(pilot).ShipType);
        return before;
    }

    /// <summary>Builds the Star Dart and leaves the active ship as it is. Returns the fleet id of the new ship.</summary>
    public static string Build(SvGameServer server, PlayerSession pilot)
    {
        pilot.State.UnlockedBlueprints.Add("ship_star_dart");
        bool free = pilot.State.InstantBuild;
        pilot.State.InstantBuild = true;
        var (ok, id) = server.CraftShip(pilot.State.PlayerId, Key);
        pilot.State.InstantBuild = free;
        Assert.True(ok, id);
        return id;
    }

    public static ShipState ShipOf(PlayerSession pilot) => pilot.Ships[pilot.ActiveShipId];

    /// <summary>The world place of the free cell between the seat and the helm of a parked Star Dart.</summary>
    public static Vector3f PlaceIn(SvGameServer server, string playerId)
    {
        var (origin, _) = server.LandedShipBoundsForTest(playerId);
        return new Vector3f(origin.X + 1.5f, origin.Y + 2f, origin.Z + 9.5f);
    }
}

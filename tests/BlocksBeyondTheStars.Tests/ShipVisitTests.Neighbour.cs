// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4897: two friends floated side by side, each inside their own ship, and the docking key did nothing. The server
/// names the ship beside the own floating one, the asker hears that the request went out, and the way over opens from inside.</summary>
public sealed partial class ShipVisitTests
{
    /// <summary>One look of the server (once a second).</summary>
    private static void Look(Docked d) => d.Server.Tick(1.1);

    private static (string Id, string Ship) Beside(Docked d, PlayerSession who)
    {
        var last = To<ShipNeighbour>(d.T, who).LastOrDefault() ?? new ShipNeighbour();
        var now = d.Server.NeighbourForTest(who);
        Assert.Equal((now.PlayerId, now.Name, now.Ship), (last.PlayerId, last.Name, last.Ship)); // what it remembers is what it sent
        return (last.PlayerId, last.Ship);
    }

    [Fact]
    public void InsideTheOwnFloatingShip_ThePlayerHearsWhoIsInDockingRange()
    {
        var d = TwoDockedShips("neighbour_range", dock: false);
        Look(d);
        Assert.Equal(("Guest", NeighbourShips.Flying), Beside(d, d.Host));
        Assert.Empty(To<ShipNeighbour>(d.T, d.Guest)); // at the helm the flight view shows it

        d.T.Sent.Clear();
        Look(d);
        Assert.Empty(To<ShipNeighbour>(d.T, d.Host)); // nothing new

        d.Server.ShipMove("Guest", 300f, 0f, 0f);
        Look(d);
        Assert.Equal((string.Empty, string.Empty), Beside(d, d.Host));

        d.Server.ShipMove("Guest", 12f, 0f, 0f);
        Look(d);
        Assert.Equal("Guest", Beside(d, d.Host).Id);
        d.Server.ExitShipToFlight("Host");
        d.Server.Tick(0.1); // at the helm again: at once
        Assert.Equal(string.Empty, Beside(d, d.Host).Id);
    }

    [Fact]
    public void TheNearestPilotCounts_ButOnceDocked_OnlyThePartner_AndATakenPortNever()
    {
        var d = TwoDockedShips("neighbour_third", third: true, dock: false); // Guest at 12, Carl at -20
        Look(d);
        Assert.Equal("Guest", Beside(d, d.Host).Id);

        d.Server.RequestDock("Carl", "Host");
        Assert.True(d.Server.AreDocked("Carl", "Host"));
        Look(d);
        Assert.Equal("Carl", Beside(d, d.Host).Id); // the friend, though Guest is nearer

        d.Server.EnterShipInterior("Guest");
        Look(d);
        Assert.Equal(string.Empty, Beside(d, d.Guest).Id); // both others are taken
    }

    [Fact]
    public void FromInsideTheOwnShip_BothDock_AndOneGoesOver()
    {
        var d = TwoDockedShips("neighbour_over", dock: false, mode: DockingMode.RequestRequired);
        d.Server.EnterShipInterior("Guest");
        Look(d);
        Assert.Equal(("Host", NeighbourShips.Parked), Beside(d, d.Guest));

        d.Server.RequestDock("Guest", Beside(d, d.Guest).Id);
        Assert.Contains(To<ServerMessage>(d.T, d.Guest), m => m.Text == "@srv.dock.request_sent:Host");
        Assert.Contains(To<DockRequestNotice>(d.T, d.Host), n => n.Requester == "Guest");
        d.Server.RespondDock("Host", "Guest", accept: true);
        Assert.True(d.Server.AreDocked("Guest", "Host"));
        Look(d);
        Assert.Equal(("Host", NeighbourShips.Parked), Beside(d, d.Guest));

        Visit(d);
        Look(d);
        Assert.Equal(string.Empty, Beside(d, d.Guest).Id); // a guest is over there already
        Assert.Equal(string.Empty, Beside(d, d.Host).Id); // and nobody is left in the other ship
    }

    [Fact]
    public void WithAFriendAtTheHelm_TheWayOverIsClosed_AndOpensWhenTheyWalkAboutToo()
    {
        var d = TwoDockedShips("neighbour_helm", hostInside: false);
        d.Server.EnterShipInterior("Guest");
        Look(d);
        Assert.Equal(("Host", NeighbourShips.Flying), Beside(d, d.Guest));

        d.Server.EnterShipInterior("Host");
        Look(d);
        Assert.Equal(("Host", NeighbourShips.Parked), Beside(d, d.Guest));
        Visit(d);
    }

    [Fact]
    public void WithoutDocking_NobodyIsNamed()
    {
        var d = TwoDockedShips("neighbour_off", dock: false, mode: DockingMode.Off);
        Look(d);
        Assert.Empty(To<ShipNeighbour>(d.T, d.Host));
    }

    [Fact]
    public void ABumpSnapshot_ListsNobodyFromAnotherShip()
    {
        // Every interior uses the same coordinates, so a friend in the next ship stood "1.4 blocks away" in the report.
        var d = TwoDockedShips("neighbour_bump", dock: true);
        d.Server.EnterShipInterior("Guest");
        d.Guest.State.Position = d.Host.State.Position;
        Assert.DoesNotContain("Host", d.Server.BumpNearbyPlayerNamesForTest(d.Guest));

        Visit(d);
        d.Guest.State.Position = d.Host.State.Position;
        Assert.Contains("Host", d.Server.BumpNearbyPlayerNamesForTest(d.Guest));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4320: the space side of the player (<see cref="SpaceClientState"/>, moved out of GameBootstrap) — the flight entry latch
/// and the transit, the ship designs, the warp flashes, repairs, trade, the dock and visit predicates and the refusal counters.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class SpaceClientStateTests
{
    private static SpaceClientState Flying(SpaceState? state = null)
    {
        var space = new SpaceClientState();
        state ??= new SpaceState();
        space.LatchEntry(state);
        space.OnSpaceState(state);
        space.EnterSpace(state);
        return space;
    }

    [Fact]
    public void Entry_TheLaunchFlagIsLatchedOnEntryOnly()
    {
        var space = new SpaceClientState();
        var first = new SpaceState { SkipLaunch = true, FromAir = true };
        Assert.True(space.LatchEntry(first));
        Assert.False(space.InSpace); // not in space until the state is taken
        space.OnSpaceState(first);
        space.EnterSpace(first);
        Assert.True(space.InSpace);
        Assert.Same(first, space.Space);

        Assert.False(space.LatchEntry(new SpaceState { SkipLaunch = false })); // a later update re-latches nothing
        Assert.True(space.SpaceSkipLaunch);
        Assert.True(space.SpaceFromAir);
    }

    [Fact]
    public void Transit_FollowsEveryUpdate_NotLatched()
    {
        var space = Flying(new SpaceState { AutomaticTransit = true, TransitDestinationBodyId = "sys0-p1" });
        Assert.True(space.SpaceAutomaticTransit);
        Assert.Equal("sys0-p1", space.SpaceTransitDestination);

        space.OnSpaceState(new SpaceState { AutomaticTransit = false, TransitDestinationBodyId = null! }); // a refused landing
        Assert.False(space.SpaceAutomaticTransit);
        Assert.Equal(string.Empty, space.SpaceTransitDestination);
    }

    [Fact]
    public void Closed_LeavesSpace_AndTheNextStateEntersAgain()
    {
        var space = Flying();
        space.OnSpaceClosed();
        Assert.False(space.InSpace);
        Assert.Null(space.Space);
        Assert.True(space.LatchEntry(new SpaceState()));
    }

    [Fact]
    public void Designs_TheOwnShip_AndOtherPilotsByTheirId()
    {
        var space = new SpaceClientState();
        var own = new SpaceShipDesign { Kind = "ship", Id = "ship:me" };
        var unnamed = new SpaceShipDesign { Kind = string.Empty, Id = "x" };
        var friend = new SpaceShipDesign { Kind = "ship_remote", Id = "ship:friend" };
        var trader = new SpaceShipDesign { Kind = "ship_remote", Id = "ship:npc:7" };
        space.OnDesignReady(own);
        Assert.Same(own, space.ShipDesign);
        space.OnDesignReady(unnamed); // no kind is the own ship too
        Assert.Same(unnamed, space.ShipDesign);

        space.OnDesignReady(friend);
        space.OnDesignReady(trader);
        space.OnDesignReady(new SpaceShipDesign { Kind = "ship_remote", Id = "station:1" }); // not a pilot's
        space.OnDesignReady(new SpaceShipDesign { Kind = "asteroid", Id = "ship:rock" });
        Assert.Same(friend, space.RemoteShipDesignFor("friend"));
        Assert.Same(trader, space.RemoteShipDesignFor("npc:7"));
        Assert.Null(space.RemoteShipDesignFor("rock"));
        Assert.Null(space.RemoteShipDesignFor(string.Empty));
        Assert.Same(unnamed, space.ShipDesign);
    }

    [Fact]
    public void WarpFlashes_OnlyInSpace_TheOldestDroppedPastTheCap()
    {
        var space = new SpaceClientState();
        space.OnSpaceWarp(new SpaceWarpFx());
        Assert.Empty(space.PendingWarpFx);

        space = Flying();
        var flashes = Enumerable.Range(0, SpaceClientState.WarpFxCap + 2).Select(_ => new SpaceWarpFx()).ToArray();
        foreach (var f in flashes)
        {
            space.OnSpaceWarp(f);
        }

        Assert.Equal(SpaceClientState.WarpFxCap, space.PendingWarpFx.Count);
        Assert.Same(flashes[2], space.PendingWarpFx[0]);
    }

    [Fact]
    public void WarpFlashes_SurviveTheFlightClosingAndAWorldReset()
    {
        // Today's behaviour: only the flight view drains the queue — neither leaving space nor a world change clears it.
        var space = Flying();
        space.OnSpaceWarp(new SpaceWarpFx());
        space.OnSpaceClosed();
        space.OnWorldReset(null);
        Assert.Single(space.PendingWarpFx);
    }

    [Fact]
    public void Repairs_AClaimedWreckAndAnIntactShipShowNothing()
    {
        var space = new SpaceClientState();
        var wreck = new WreckRepairStatus { Claimed = false };
        space.OnWreckRepair(wreck);
        Assert.Same(wreck, space.Wreck);
        space.OnWreckRepair(new WreckRepairStatus { Claimed = true });
        Assert.Null(space.Wreck);

        // #4438: a wreck in space — its card closes when the pilot flies off (that wreck's card only) or leaves space.
        var drifting = new WreckRepairStatus { WreckId = "w1", Remaining = 3 };
        space.OnWreckRepair(drifting);
        Assert.False(SpaceClientState.ReadyToClaimInSpace(space.Wreck));
        space.OnWreckRepair(new WreckRepairStatus { WreckId = "w2", Closed = true });
        Assert.Same(drifting, space.Wreck);
        space.OnWreckRepair(new WreckRepairStatus { WreckId = "w1", Closed = true });
        Assert.Null(space.Wreck);
        space.OnWreckRepair(new WreckRepairStatus { WreckId = "w1", Claimable = true });
        Assert.True(SpaceClientState.ReadyToClaimInSpace(space.Wreck));
        space.OnSpaceClosed();
        Assert.Null(space.Wreck);
        var planet = new WreckRepairStatus();
        space.OnWreckRepair(planet);
        space.OnSpaceClosed();
        Assert.Same(planet, space.Wreck); // a planet wreck's card is not the flight's
        Assert.False(SpaceClientState.ReadyToClaimInSpace(space.Wreck));

        var damaged = new ShipRepairStatus { NeedsRepair = true };
        space.OnShipRepair(damaged);
        Assert.Same(damaged, space.ShipRepair);
        space.OnShipRepair(new ShipRepairStatus { NeedsRepair = false });
        Assert.Null(space.ShipRepair);
    }

    [Fact]
    public void Trade_AnInvitationWaitsUntilTheTradeOpensOrCloses()
    {
        var space = new SpaceClientState();
        space.OnTradeRequested(new TradeRequestNotice { Requester = "Ann" });
        Assert.Equal("Ann", space.PendingTradeFrom);

        var trade = new TradeUpdate();
        space.OnTradeUpdated(trade);
        Assert.True(space.TradeActive);
        Assert.Same(trade, space.Trade);
        Assert.Equal(string.Empty, space.PendingTradeFrom);

        space.OnTradeRequested(new TradeRequestNotice { Requester = "Bob" });
        space.OnTradeClosed();
        Assert.False(space.TradeActive);
        Assert.Null(space.Trade);
        Assert.Equal(string.Empty, space.PendingTradeFrom);
    }

    [Fact]
    public void Dock_DockedAndVisitsNeedTheServersWord()
    {
        var space = new SpaceClientState();
        Assert.False(space.Docked);
        Assert.False(space.VisitsSupported);

        space.OnDockRequested(new DockRequestNotice { Requester = "Ann" });
        Assert.Equal("Ann", space.PendingDockFrom);

        space.OnDockStatus(new DockStatus { Docked = true, CanVisit = false }); // an older server
        Assert.True(space.Docked);
        Assert.False(space.VisitsSupported);
        space.OnDockStatus(new DockStatus { Docked = true, CanVisit = true });
        Assert.True(space.VisitsSupported);
        space.OnDockStatus(new DockStatus { Docked = false, CanVisit = true });
        Assert.False(space.Docked);
        Assert.False(space.VisitsSupported);
    }

    [Fact]
    public void Visit_EveryWorldResetNamesTheHostOrClearsIt()
    {
        var space = new SpaceClientState();
        space.OnWorldReset("friend");
        Assert.True(space.Visiting);
        Assert.Equal("friend", space.VisitingHost);
        space.OnWorldReset(null);
        Assert.False(space.Visiting);
        Assert.Equal(string.Empty, space.VisitingHost);
    }

    [Fact]
    public void Refusals_CountUpSeparately()
    {
        var space = new SpaceClientState();
        space.OnVisitRefused();
        space.OnLandRefused();
        space.OnLandRefused();
        Assert.Equal(1, space.VisitRefusals);
        Assert.Equal(2, space.LandRefusals);
    }

    [Fact]
    public void Lists_TheShipsAndTheCombatStatusAreTaken()
    {
        var space = new SpaceClientState();
        var ships = new[] { new NetOwnedShip() };
        space.OnOwnedShips(new OwnedShips { Ships = ships });
        Assert.Same(ships, space.OwnedShips);
        var combat = new ShipCombatStatus();
        space.OnShipCombat(combat);
        Assert.Same(combat, space.ShipCombat);
    }
}

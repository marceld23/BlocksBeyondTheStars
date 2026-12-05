// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Which counter a market intent reaches (#4231, #4233): a vendor in reach, a trade machine in its box, the ship's own
/// console — each with its own place key and purse kind — and the barter's refusals where none serves; plus the ledger
/// surviving a restart (#4230).
/// </summary>
public sealed class MarketPlacesServerTests : IDisposable
{
    private readonly MarketTestWorld _w = new();

    [Fact]
    public void TheShipsConsole_TradesAboard_OnePursePerPlayer_AndNowhereElse()
    {
        var p = _w.Player("Ann");
        Assert.Equal("@need_station:market", _w.Quote(p).Refusal); // off the ship, nobody around

        p.State.AboardShip = true;
        var quote = _w.Quote(p);
        Assert.Equal(string.Empty, quote.Refusal);
        Assert.Equal(MarketCounters.ConsoleTheme, quote.Theme);
        Assert.Equal(("console|" + p.State.PlayerId, MarketPurses.Console), _w.Place(p));
        Assert.Equal(MarketPurses.Of(_w.Content.Market, MarketPurses.Console), quote.PurseMax);
    }

    [Fact]
    public void AVendor_IsReachedByItsId_WithinReach_OrRefusedLikeTheBarter()
    {
        var p = _w.Player("Ann");
        int vendor = _w.Vendor("miners");

        var place = _w.Server.MarketPlaceForTest(p.State.PlayerId, vendor);
        Assert.StartsWith("npc|", place.Key, StringComparison.Ordinal); // a vendor of no known settlement
        Assert.EndsWith("|miners", place.Key, StringComparison.Ordinal);
        Assert.Equal(MarketPurses.Village, place.Kind);

        Assert.Equal("@srv.craft.wrong_vendor", _w.Quote(p, vendor + 1000).Refusal); // a vendor that is not here
        Assert.Equal("@srv.craft.wrong_vendor", _w.Buy(p, vendor + 1000, "iron_ore", 6).Reason);

        p.State.Position = new Vector3f(MarketTestWorld.Spot.X + 40, MarketTestWorld.Spot.Y, MarketTestWorld.Spot.Z);
        Assert.Equal("@need_station:market", _w.Quote(p, vendor).Refusal); // walked away
        Assert.Empty(_w.Quote(p, vendor).Offers);
    }

    [Fact]
    public void AShopOnlyKeeper_ServesOnlyACustomerInsideTheShop()
    {
        var p = _w.Player("Ann");
        int grocer = _w.Vendor("grocer", job: "grocer");

        var quote = _w.Quote(p, grocer);

        Assert.Equal("@srv.craft.shop_only", quote.Refusal);
        Assert.Empty(quote.Offers);
        Assert.Equal("@srv.craft.shop_only", _w.Buy(p, grocer, "bread", 3).Reason);
    }

    [Fact]
    public void ATradeMachine_IsItsOwnCounter_ByItsCell_AndOnlyTheReturnMachineBuys()
    {
        var p = _w.Player("Ann");
        _w.Give(p, "iron_ingot", 5);
        var cell = new Vector3i((int)MarketTestWorld.Spot.X + 2, (int)MarketTestWorld.Spot.Y, (int)MarketTestWorld.Spot.Z);
        _w.Server.World.SetBlock(cell, _w.Content.GetBlock("vending_machine")!.NumericId);

        var vending = _w.Quote(p, machine: "grocer");
        Assert.Equal(string.Empty, vending.Refusal);
        Assert.NotEmpty(vending.Offers);
        Assert.Empty(vending.Buys); // a vending machine takes nothing in
        var place = _w.Place(p, machine: "grocer");
        Assert.Equal(MarketPurses.Machine, place.Kind);
        Assert.StartsWith("machine|", place.Key, StringComparison.Ordinal);
        Assert.EndsWith("|" + cell.X + "|" + cell.Y + "|" + cell.Z, place.Key, StringComparison.Ordinal);

        Assert.Equal("@need_station:market", _w.Quote(p, machine: "returns").Refusal); // no return machine here
        _w.Server.World.SetBlock(cell + new Vector3i(0, 0, 2), _w.Content.GetBlock("return_machine")!.NumericId);
        var returns = _w.Quote(p, machine: "returns");
        Assert.Equal(string.Empty, returns.Refusal);
        Assert.Equal(MarketPurses.Of(_w.Content.Market, MarketPurses.Machine), returns.PurseMax);

        p.State.AboardShip = true; // aboard, the ship's console trades — never a machine outside
        Assert.Equal("@need_station:market", _w.Quote(p, machine: "grocer").Refusal);
    }

    [Fact]
    public void AMachineTrade_RaisesTheTradeEvent_ButNobodyRemembersIt()
    {
        var p = _w.Player("Ann");
        var cell = new Vector3i((int)MarketTestWorld.Spot.X + 2, (int)MarketTestWorld.Spot.Y, (int)MarketTestWorld.Spot.Z);
        _w.Server.World.SetBlock(cell, _w.Content.GetBlock("vending_machine")!.NumericId);
        var events = new MarketTestWorld.TradeEvents();
        _w.Server.AddGameEventListener(GameEventKeys.TradeBarter, events);
        var lot = _w.Quote(p, machine: "grocer").Offers.First(o => o.Left > 0);
        int memories = p.State.NpcMemory.Count;

        var result = _w.Buy(p, 0, lot.Item, lot.Lot, machine: "grocer");

        Assert.True(result.Success, result.Reason);
        Assert.Single(events.Seen);
        Assert.Equal(memories, p.State.NpcMemory.Count);
    }

    [Fact]
    public void ALandedTradersPilot_IsAVisitorCounter_KeyedByTheVisit()
    {
        var p = _w.Player("Ann");
        string body = p.CurrentLocationId;
        Assert.True(_w.Server.LandTraderForTest(body));
        _w.Server.Tick(0.1);
        var at = _w.Server.LandedTraderPilotPosForTest(body);
        Assert.NotNull(at);
        int pilot = _w.Server.LandedTraderPilotIdForTest(body);
        p.State.Position = new Vector3f(at!.Value.X, at.Value.Y, at.Value.Z + 1f);

        var place = _w.Server.MarketPlaceForTest(p.State.PlayerId, pilot);

        Assert.Equal(string.Empty, place.Refusal);
        Assert.StartsWith("visit|landed|" + body + "|", place.Key, StringComparison.Ordinal);
        Assert.Equal(MarketPurses.Visitor, place.Kind);
        Assert.Equal(place, _w.Server.MarketPlaceForTest(p.State.PlayerId, pilot)); // the same visit, the same key
    }

    [Fact]
    public void ThePurseKind_FollowsTheSettlementsSize()
    {
        Assert.Equal(MarketPurses.Hamlet, GameServer.GameServer.SettlementPurseKind("hamlet"));
        Assert.Equal(MarketPurses.Village, GameServer.GameServer.SettlementPurseKind("village"));
        Assert.Equal(MarketPurses.Town, GameServer.GameServer.SettlementPurseKind("town"));
        Assert.Equal(MarketPurses.City, GameServer.GameServer.SettlementPurseKind("city"));
        Assert.Equal(MarketPurses.City, GameServer.GameServer.SettlementPurseKind(BlocksBeyondTheStars.WorldGeneration.CityGenerator.Tier));
        Assert.Equal(MarketPurses.Village, GameServer.GameServer.SettlementPurseKind(null));
    }

    [Fact]
    public void TheLedger_SurvivesARestart()
    {
        string root = _w.Root;
        var p = _w.Player("Ann");
        int vendor = _w.Vendor("miners");
        var lot = _w.Quote(p, vendor).Offers.First(o => o.Left > 1);
        var place = _w.Place(p, vendor);
        Assert.True(_w.Buy(p, vendor, lot.Item, lot.Lot).Success);
        double level = _w.Server.MarketLevelForTest(place.Key, lot.Item, lot.Normal);
        double purse = _w.Server.MarketPurseForTest(place.Key, place.Kind);
        _w.Server.SaveAllForTest();
        _w.Server.Stop();
        _w.Repo.Dispose();

        using var again = new MarketTestWorld(root: root);
        Assert.Equal(level, again.Server.MarketLevelForTest(place.Key, lot.Item, lot.Normal), 3);
        Assert.Equal(purse, again.Server.MarketPurseForTest(place.Key, place.Kind), 3);
    }

    public void Dispose() => _w.Dispose();
}

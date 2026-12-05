// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Buying for credits on the server (#4231): the quote shows what the next lot costs and the server charges exactly that;
/// the stock falls, a share of the price flows into the purse, the wallet pays — and every number of the intent is clamped
/// and every rule checked by the server (the lot on today's offer, the stock, the wallet, the room).
/// </summary>
public sealed class MarketBuyServerTests : IDisposable
{
    private const string Theme = "miners";

    private readonly MarketTestWorld _w = new();

    private MarketOfferLine FirstLot(MarketQuote quote) => quote.Offers.First(o => o.Left > 1);

    [Fact]
    public void TheQuote_ShowsTheCounter_ItsPurse_AndTodaysLots_PricedLikeTheSharedMath()
    {
        var p = _w.Player("Ann");
        int vendor = _w.Vendor(Theme);

        var quote = _w.Quote(p, vendor);

        Assert.Equal(string.Empty, quote.Refusal);
        Assert.Equal(Theme, quote.Theme);
        Assert.False(quote.Free); // survival: the lots cost credits
        Assert.Equal(vendor, quote.VendorId);
        Assert.Equal(_w.Server.MarketDayForTest, quote.Day);
        Assert.Equal(MarketPurses.Of(_w.Content.Market, MarketPurses.Village), quote.PurseMax);
        Assert.Equal(quote.PurseMax, quote.Purse); // nobody traded here yet: full
        Assert.NotEmpty(quote.Offers);
        var rules = _w.Content.Market.Rules;
        foreach (var o in quote.Offers)
        {
            Assert.Equal(MarketMath.BuyPrice(o.UnitBase, o.Level, o.Normal, o.Lot, 0, rules), o.Price);
            Assert.Equal(o.Price, o.FullPrice); // no flowers, no discount
            Assert.Equal((int)Math.Floor((o.Level + 1e-9) / o.Lot), o.Left);
        }
    }

    [Fact]
    public void Buying_ChargesTheQuotedPrice_LowersTheStock_AndFillsThePurseByItsShare()
    {
        var p = _w.Player("Ann");
        int vendor = _w.Vendor(Theme);
        var place = _w.Place(p, vendor);
        _w.Server.SetMarketPurseForTest(place.Key, place.Kind, 100);
        var lot = FirstLot(_w.Quote(p, vendor));

        var result = _w.Buy(p, vendor, lot.Item, lot.Lot);

        Assert.True(result.Success, result.Reason);
        Assert.Equal(lot.Lot, result.Units);
        Assert.Equal(-lot.Price, result.Credits);
        Assert.Equal(1000 - lot.Price, _w.Credits(p));
        Assert.Equal(lot.Lot, _w.Holding(p, lot.Item));
        Assert.Equal(lot.Level - lot.Lot, _w.Server.MarketLevelForTest(place.Key, lot.Item, lot.Normal), 6);
        double share = _w.Content.Market.Rules.PurseShareOfSpending;
        Assert.Equal(100 + lot.Price * share, _w.Server.MarketPurseForTest(place.Key, place.Kind), 6);
        Assert.Equal(_w.Credits(p), _w.Transport.To<InventoryUpdate>(p).Last().Credits);

        var after = _w.Quote(p, vendor).Offers.First(o => o.Item == lot.Item && o.Lot == lot.Lot);
        Assert.True(after.Price >= lot.Price, "a lower stock never makes the next lot cheaper");
    }

    [Fact]
    public void TwoPlayers_ShareOneStockAndOnePurse()
    {
        var ann = _w.Player("Ann");
        var ben = _w.Player("Ben");
        int vendor = _w.Vendor(Theme);
        var lot = FirstLot(_w.Quote(ann, vendor));

        Assert.True(_w.Buy(ann, vendor, lot.Item, lot.Lot).Success);

        var seenByBen = _w.Quote(ben, vendor).Offers.First(o => o.Item == lot.Item && o.Lot == lot.Lot);
        Assert.Equal(lot.Level - lot.Lot, seenByBen.Level, 6);
        Assert.Equal(_w.Place(ann, vendor), _w.Place(ben, vendor));
    }

    [Fact]
    public void TheCountIsClamped_AndTheStockLimitsAPurchase()
    {
        var p = _w.Player("Ann", credits: GameServer.GameServer.MaxCredits);
        int vendor = _w.Vendor(Theme);
        var lot = FirstLot(_w.Quote(p, vendor));
        var place = _w.Place(p, vendor);
        _w.Server.SetMarketLevelForTest(place.Key, lot.Item, lot.Lot * 2, lot.Normal); // two lots left

        Assert.Equal("@srv.market.not_enough_stock", _w.Buy(p, vendor, lot.Item, lot.Lot, count: 3).Reason);
        Assert.Equal("@srv.market.not_enough_stock", _w.Buy(p, vendor, lot.Item, lot.Lot, count: int.MaxValue).Reason);
        Assert.Equal(GameServer.GameServer.MaxCredits, _w.Credits(p));

        var negative = _w.Buy(p, vendor, lot.Item, lot.Lot, count: -50); // clamped up to one lot
        Assert.True(negative.Success, negative.Reason);
        Assert.Equal(lot.Lot, negative.Units);
        Assert.True(_w.Buy(p, vendor, lot.Item, lot.Lot).Success);
        Assert.Equal("@srv.market.sold_out", _w.Buy(p, vendor, lot.Item, lot.Lot).Reason);
    }

    [Fact]
    public void ASoldOutLot_IsRefused_AndRecoversOverTheDays()
    {
        var p = _w.Player("Ann", credits: GameServer.GameServer.MaxCredits);
        int vendor = _w.Vendor(Theme);
        var lot = FirstLot(_w.Quote(p, vendor));
        var place = _w.Place(p, vendor);
        _w.Server.SetMarketLevelForTest(place.Key, lot.Item, 0, lot.Normal);

        var refused = _w.Buy(p, vendor, lot.Item, lot.Lot);
        Assert.Equal("@srv.market.sold_out", refused.Reason);
        Assert.Equal(GameServer.GameServer.MaxCredits, _w.Credits(p));
        Assert.Equal(0, _w.Holding(p, lot.Item));

        _w.Server.AdvanceSystemDaysForTest(40); // RecoveryPerDay closes the gap; after 40 days it is back
        Assert.Equal(lot.Normal, _w.Server.MarketLevelForTest(place.Key, lot.Item, lot.Normal), 6);
        Assert.False(_w.Server.MarketLedgerHasForTest(place.Key, lot.Item)); // a recovered entry leaves the store
    }

    [Fact]
    public void Refusals_NotEnoughCredits_NotOffered_UnknownGood_NoRoom_ChangeNothing()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        var lot = FirstLot(_w.Quote(p, vendor));

        Assert.Equal("@srv.market.no_credits", _w.Buy(p, vendor, lot.Item, lot.Lot).Reason);
        Assert.Equal("@srv.market.not_offered", _w.Buy(p, vendor, "medpack", 1).Reason);
        Assert.Equal("@srv.market.not_offered", _w.Buy(p, vendor, lot.Item, lot.Lot + 1).Reason); // a lot size it does not sell
        Assert.Equal("@srv.market.unknown_item", _w.Buy(p, vendor, "no_such_item", 1).Reason);
        Assert.Equal("@srv.market.unknown_item", _w.Buy(p, vendor, lot.Item + "#dye=red", lot.Lot).Reason);

        _w.Server.SetCreditsForTest(p.State.PlayerId, 100000);
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, new ItemStack("stone", _w.Content.MaxStackOf("stone")));
        }

        Assert.Equal("@inventory_full", _w.Buy(p, vendor, lot.Item, lot.Lot).Reason);
        Assert.Equal(100000, _w.Credits(p));
        Assert.Equal(lot.Level, _w.Quote(p, vendor).Offers.First(o => o.Item == lot.Item && o.Lot == lot.Lot).Level, 6);
    }

    [Fact]
    public void TheFlowerDiscount_LowersThePrice_TheFullPriceStaysBeside()
    {
        var p = _w.Player("Ann");
        p.State.Equipment.SetSlot((int)EquipSlot.Head, new ItemStack("flower_wreath", 1));
        p.State.Equipment.SetSlot((int)EquipSlot.Chest, new ItemStack("flower_bracelets", 1));
        int vendor = _w.Vendor(Theme);
        var lot = _w.Quote(p, vendor).Offers.OrderByDescending(o => o.FullPrice).First();

        Assert.True(lot.Price < lot.FullPrice);
        Assert.Equal(MarketMath.BuyPrice(lot.UnitBase, lot.Level, lot.Normal, lot.Lot, SuitEquipment.MaxTraderDiscount, _w.Content.Market.Rules), lot.Price);
        var result = _w.Buy(p, vendor, lot.Item, lot.Lot);
        Assert.Equal(-lot.Price, result.Credits);
    }

    [Fact]
    public void ATradeOffTheShip_RaisesTheTutorialsTradeEvent_WithTheGoodAndTheUnits()
    {
        var p = _w.Player("Ann");
        int vendor = _w.Vendor(Theme);
        var events = new MarketTestWorld.TradeEvents();
        _w.Server.AddGameEventListener("trade:*", events);
        var lot = FirstLot(_w.Quote(p, vendor));

        _w.Buy(p, vendor, lot.Item, lot.Lot);

        Assert.Equal(new[] { ("Ann", GameEventKeys.TradeBarter, lot.Item, lot.Lot) }, events.Seen);
    }

    [Fact]
    public void CreativeMode_EveryPriceIsZero_BuyingIsFree_AndMovesNothing()
    {
        var p = _w.Player("Ann", credits: 0);
        p.State.ModeOverride = PlayerModeOverride.Creative;
        int vendor = _w.Vendor(Theme);
        var quote = _w.Quote(p, vendor);
        Assert.All(quote.Offers, o => Assert.Equal(0, o.Price));
        var lot = FirstLot(quote);
        var place = _w.Place(p, vendor);

        var result = _w.Buy(p, vendor, lot.Item, lot.Lot);

        Assert.True(result.Success, result.Reason);
        Assert.Equal(0, result.Credits);
        Assert.Equal(lot.Lot, _w.Holding(p, lot.Item));
        Assert.False(_w.Server.MarketLedgerHasForTest(place.Key, lot.Item));
        Assert.Equal(0, _w.Server.MarketLedgerCountForTest);
    }

    /// <summary>#4248: the quote itself says that it is free — the screen previews larger amounts from the lots' curve
    /// numbers, and those still hold the survival price. A free lot carries no "dear today" either.</summary>
    [Fact]
    public void CreativeMode_TheQuoteSaysItIsFree_AndCarriesNoTrend()
    {
        var builder = _w.Player("Ann", credits: 0);
        builder.State.ModeOverride = PlayerModeOverride.Creative;
        var miner = _w.Player("Ben");
        int vendor = _w.Vendor(Theme);
        var lot = FirstLot(_w.Quote(miner, vendor));
        var place = _w.Place(miner, vendor);
        _w.Server.SetMarketLevelForTest(place.Key, lot.Item, lot.Lot, lot.Normal); // one lot left: dear for a paying player

        var paid = _w.Quote(miner, vendor);
        var free = _w.Quote(builder, vendor);

        Assert.False(paid.Free);
        Assert.Equal(1, paid.Offers.First(o => o.Item == lot.Item && o.Lot == lot.Lot).Trend);

        Assert.True(free.Free);
        Assert.Equal(paid.Offers.Select(o => (o.Item, o.Lot)), free.Offers.Select(o => (o.Item, o.Lot))); // the same lots
        Assert.All(free.Offers, o =>
        {
            Assert.Equal(0, o.Price);
            Assert.Equal(0, o.FullPrice);
            Assert.Equal(0, o.Trend);
        });
        Assert.True(free.Offers.First(o => o.Item == lot.Item && o.Lot == lot.Lot).UnitBase > 0); // the survival price stays in the curve numbers
    }

    public void Dispose() => _w.Dispose();
}

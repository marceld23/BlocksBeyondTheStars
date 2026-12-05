// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Selling for credits on the server (#4232): a counter pays for the plain goods it buys from its purse, at today's rate
/// and a falling price as its stock rises; a low purse buys what it can pay for and the rest stays with the player; the
/// goods it never takes are refused with a reason — and a buy-and-sell-back never gains anything.
/// </summary>
public sealed class MarketSellServerTests : IDisposable
{
    private const string Theme = "miners";

    private readonly MarketTestWorld _w = new();

    /// <summary>A plain good the miners buy (one of their buy groups) that the market values.</summary>
    private string Good()
    {
        var market = _w.Content.Market;
        var counter = MarketCounters.Of(market, Theme)!;
        return MarketCounters.BuyList(market, counter).OrderBy(k => k, StringComparer.Ordinal)
            .First(k => _w.Content.GetItem(k) is not null && _w.Content.MarketValues.Has(k) && !market.NeverBought.Contains(k));
    }

    [Fact]
    public void Selling_PaysTheQuotedRate_RaisesTheStock_AndEmptiesThePurseByThePayout()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        string good = Good();
        _w.Give(p, good, 10);
        var line = _w.Quote(p, vendor).Buys.Single(b => b.Item == good);
        var place = _w.Place(p, vendor);
        var rules = _w.Content.Market.Rules;
        int expected = MarketMath.SellPayout(line.UnitBase, line.Level, line.Normal, 4, rules);

        var result = _w.Sell(p, vendor, good, 4);

        Assert.True(result.Success, result.Reason);
        Assert.Equal(string.Empty, result.Reason);
        Assert.Equal(4, result.Units);
        Assert.Equal(expected, result.Credits);
        Assert.Equal(expected, _w.Credits(p));
        Assert.Equal(6, _w.Holding(p, good));
        Assert.Equal(line.Level + 4, _w.Server.MarketLevelForTest(place.Key, good, line.Normal), 6);
        int max = MarketPurses.Of(_w.Content.Market, place.Kind);
        Assert.Equal(max - expected, _w.Server.MarketPurseForTest(place.Key, place.Kind), 6);

        var next = _w.Quote(p, vendor).Buys.Single(b => b.Item == good);
        Assert.True(next.Price <= line.Price, "a fuller stock never pays more");
    }

    [Fact]
    public void ALowPurse_BuysWhatItCanPayFor_TheRestStays_AndAnEmptyPurseRefuses()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        string good = Good();
        _w.Give(p, good, 40);
        var place = _w.Place(p, vendor);
        var line = _w.Quote(p, vendor).Buys.Single(b => b.Item == good);
        int purse = Math.Max(1, MarketMath.SellPayout(line.UnitBase, line.Level, line.Normal, 3, _w.Content.Market.Rules));
        _w.Server.SetMarketPurseForTest(place.Key, place.Kind, purse);

        var partial = _w.Sell(p, vendor, good, 40);

        Assert.True(partial.Success, partial.Reason);
        Assert.Equal("@srv.market.partial", partial.Reason);
        Assert.InRange(partial.Units, 1, 39);
        Assert.True(partial.Credits <= purse);
        Assert.Equal(40 - partial.Units, _w.Holding(p, good));

        _w.Server.SetMarketPurseForTest(place.Key, place.Kind, 0);
        var refused = _w.Sell(p, vendor, good, 1);
        Assert.Equal("@srv.market.purse_empty", refused.Reason);
        Assert.Equal(40 - partial.Units, _w.Holding(p, good));
    }

    [Fact]
    public void TheCountIsClamped_ToWhatThePlayerHolds()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        string good = Good();
        _w.Give(p, good, 2);

        var result = _w.Sell(p, vendor, good, int.MaxValue);
        Assert.True(result.Success, result.Reason);
        Assert.Equal(2, result.Units);
        Assert.Equal(0, _w.Holding(p, good));

        Assert.Equal("@srv.market.not_held", _w.Sell(p, vendor, good, -5).Reason);
    }

    [Fact]
    public void GoodsTheCounterDoesNotTake_AreRefused_WithTheirReason()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        var market = _w.Content.Market;
        string neverBought = market.NeverBought.First(k => _w.Content.GetItem(k) is not null);
        string notTheirs = _w.Content.MarketValues.All.Keys.OrderBy(k => k, StringComparer.Ordinal)
            .First(k => _w.Content.GetItem(k) is not null && !market.NeverBought.Contains(k)
                        && MarketCounters.PayUnitBase(market, _w.Content.MarketValues, Theme, k, false, 1.0) <= 0);
        string unvalued = _w.Content.Items.Keys.OrderBy(k => k, StringComparer.Ordinal)
            .First(k => !_w.Content.MarketValues.Has(k) && !market.NeverBought.Contains(k));

        Assert.Equal("@srv.market.never_bought", _w.Sell(p, vendor, neverBought, 1).Reason);
        Assert.Equal("@srv.market.not_bought", _w.Sell(p, vendor, notTheirs, 1).Reason);
        Assert.Equal("@srv.market.no_value", _w.Sell(p, vendor, unvalued, 1).Reason);
        Assert.Equal("@srv.market.individual", _w.Sell(p, vendor, Good() + "#dye=red", 1).Reason);
        Assert.Equal("@srv.market.unknown_item", _w.Sell(p, vendor, "no_such_item", 1).Reason);
        Assert.Equal(0, _w.Credits(p));
    }

    [Fact]
    public void TheSoughtGood_IsListedFirst_AndPaysAtLeastItsShare()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        var quote = _w.Quote(p, vendor);
        var sought = quote.Buys.FirstOrDefault();
        Assert.NotNull(sought); // the sought good is listed even when the player holds none
        Assert.True(sought!.Sought);
        double full = _w.Content.MarketValues.Of(sought.Item) * _w.Content.Market.Rules.SoughtShare;
        Assert.True(sought.UnitBase >= full * MarketCounters.PayFactor(MarketCounters.Of(_w.Content.Market, Theme)) * (1 - _w.Content.Market.Rules.DayRateSwing) - 1e-9);
    }

    /// <summary>#4251: the place seeks two goods today — both listed first (also when the player holds neither), both marked,
    /// in the order of <see cref="MarketCounters.SoughtGoods"/>, and selling the everyday one pays its full value.</summary>
    [Fact]
    public void BothSoughtGoods_AreListedFirst_AndTheEverydayOnePaysFull()
    {
        var p = _w.Player("Ann", credits: 0);
        int vendor = _w.Vendor(Theme);
        var place = _w.Place(p, vendor);
        var expected = MarketCounters.SoughtGoods(_w.Content.Market, _w.Content.MarketValues, Theme, _w.Server.MarketSeedForTest, place.Key,
            _w.Server.MarketDayForTest);
        Assert.Equal(2, expected.Count);

        var quote = _w.Quote(p, vendor);
        Assert.Equal(expected, quote.Buys.Take(2).Select(b => b.Item));
        Assert.All(quote.Buys.Take(2), b => Assert.True(b.Sought));
        Assert.All(quote.Buys.Skip(2), b => Assert.False(b.Sought));

        string everyday = expected[1];
        _w.Give(p, everyday, 2);
        var line = _w.Quote(p, vendor).Buys.Single(b => b.Item == everyday);
        var market = _w.Content.Market;
        double full = _w.Content.MarketValues.Of(everyday) * market.Rules.SoughtShare * MarketCounters.PayFactor(MarketCounters.Of(market, Theme));
        Assert.True(line.UnitBase >= full * (1 - market.Rules.DayRateSwing) - 1e-9);
        var sold = _w.Sell(p, vendor, everyday, 2);
        Assert.True(sold.Success, sold.Reason);
        Assert.Equal(MarketMath.SellPayout(line.UnitBase, line.Level, line.Normal, 2, market.Rules), sold.Credits);
    }

    [Fact]
    public void BuyingAndSellingBack_NeverGainsAnything()
    {
        var p = _w.Player("Ann", credits: 1000);
        int vendor = _w.Vendor(Theme);
        foreach (var lot in _w.Quote(p, vendor).Offers.Where(o => o.Left > 0))
        {
            int before = _w.Credits(p);
            var bought = _w.Buy(p, vendor, lot.Item, lot.Lot);
            if (!bought.Success)
            {
                continue;
            }

            var sold = _w.Sell(p, vendor, lot.Item, bought.Units);
            Assert.True(_w.Credits(p) < before, $"{lot.Item}: bought for {-bought.Credits}, sold back for {sold.Credits}");
        }
    }

    /// <summary>Creative mode sells nothing: the server refuses the sale, and (#4248) the quote offers none — neither the
    /// good in the backpack nor the place's sought good — where a paying player's quote lists it.</summary>
    [Fact]
    public void CreativeMode_SellingIsRefused()
    {
        var p = _w.Player("Ann", credits: 0);
        p.State.ModeOverride = PlayerModeOverride.Creative;
        var paying = _w.Player("Ben");
        int vendor = _w.Vendor(Theme);
        string good = Good();
        _w.Give(p, good, 3);
        _w.Give(paying, good, 3);
        Assert.Contains(_w.Quote(paying, vendor).Buys, b => b.Item == good);
        var quote = _w.Quote(p, vendor);
        Assert.True(quote.Free);
        Assert.Empty(quote.Buys);

        Assert.Equal("@srv.market.creative", _w.Sell(p, vendor, good, 3).Reason);
        Assert.Equal(3, _w.Holding(p, good));
        Assert.Equal(0, _w.Credits(p));
    }

    public void Dispose() => _w.Dispose();
}

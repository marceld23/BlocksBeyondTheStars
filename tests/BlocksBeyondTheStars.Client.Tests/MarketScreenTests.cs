// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4235 — the credit trade screen's logic (<see cref="MarketScreen"/>): a previewed sum is exactly the shared price rule the
/// server settles with (<see cref="MarketMath"/>), a row reads sold out / not affordable / purse empty when it is, the
/// quantity buttons stay within what is possible, a purse that covers only part says so, and a quote goes stale on a new day
/// or after a few seconds.
/// </summary>
public sealed class MarketScreenTests
{
    private static readonly MarketRules Rules = new();

    private static MarketOfferLine Offer(double level, double normal = 48, int lot = 4, int left = 10, double unitBase = 10)
        => new() { Item = "iron_ore", Lot = lot, Left = left, UnitBase = unitBase, Level = level, Normal = normal };

    private static MarketBuyLine Buy(double level, double normal = 48, double unitBase = 7, bool sought = false, int trend = 0)
        => new() { Item = "iron_ore", UnitBase = unitBase, Level = level, Normal = normal, Sought = sought, Trend = trend };

    private static MarketQuote Quote(int purse, params MarketBuyLine[] buys)
    {
        var q = new MarketQuote { VendorId = 7, Day = 3, Purse = purse, PurseMax = 400 };
        q.Buys.AddRange(buys);
        return q;
    }

    [Theory]
    [InlineData(48, 0.0)]
    [InlineData(12, 0.0)]   // a low stock: dear
    [InlineData(100, 0.25)] // a full store, with the flower discount
    [InlineData(30, 0.1)]
    [InlineData(0, 0.0)]    // an empty store: capped at the low factor
    public void TheBuyPreview_IsTheSharedRule_ForEveryCount(double level, double discount)
    {
        var line = Offer(level);
        for (int lots = 1; lots <= 8; lots++)
        {
            Assert.Equal(MarketMath.BuyPrice(10, level, 48, lots * 4, discount, Rules), MarketScreen.BuyTotal(line, lots, discount, Rules));
        }

        Assert.Equal(MarketMath.BuyPrice(10, level, 48, 4, 0, Rules), MarketScreen.BuyFullTotal(line, 1, Rules));
        Assert.Equal(0, MarketScreen.BuyTotal(line, 0, discount, Rules));
    }

    [Theory]
    [InlineData(48, 0.0, 120)]
    [InlineData(12, 0.0, 400)]
    [InlineData(100, 0.25, 55)]
    [InlineData(30, 0.1, 10_000)]
    public void MaxLots_IsTheLargestCount_TheWalletCovers_InStock(double level, double discount, int credits)
    {
        var line = Offer(level, left: 6);
        int max = MarketScreen.MaxLotsAffordable(line, credits, discount, Rules);
        Assert.InRange(max, 0, 6);
        if (max > 0)
        {
            Assert.True(MarketScreen.BuyTotal(line, max, discount, Rules) <= credits);
        }

        if (max < 6)
        {
            Assert.True(MarketScreen.BuyTotal(line, max + 1, discount, Rules) > credits);
        }
    }

    [Fact]
    public void ABuyRow_ReadsSoldOut_CannotAfford_OrCanBuy()
    {
        var line = Offer(48);
        int oneLot = MarketScreen.BuyTotal(line, 1, 0, Rules);
        Assert.Equal(MarketBuyState.CanBuy, MarketScreen.BuyState(line, oneLot, 0, Rules));
        Assert.Equal(MarketBuyState.CannotAfford, MarketScreen.BuyState(line, oneLot - 1, 0, Rules));
        Assert.Equal(MarketBuyState.SoldOut, MarketScreen.BuyState(Offer(48, left: 0), 10_000, 0, Rules));
        Assert.Equal(0, MarketScreen.MaxLotsAffordable(Offer(48, left: 0), 10_000, 0, Rules));
        Assert.Equal(MarketScreen.MaxLotsPerTrade, MarketScreen.MaxLotsAffordable(Offer(10_000, lot: 1, left: 500, unitBase: 0.01), 1_000_000, 0, Rules));
    }

    [Fact]
    public void TheQuantity_StepsWithinWhatIsPossible()
    {
        Assert.Equal(2, MarketScreen.Step(1, 1, 5));
        Assert.Equal(5, MarketScreen.Step(5, 1, 5));
        Assert.Equal(1, MarketScreen.Step(1, -1, 5));
        Assert.Equal(1, MarketScreen.Step(3, 1, 0)); // nothing possible: still one lot's price on show
        Assert.Equal(3, MarketScreen.Clamp(9, 3));

        Assert.Equal(1, MarketScreen.SellQuantity(MarketSellChoice.One, 32));
        Assert.Equal(10, MarketScreen.SellQuantity(MarketSellChoice.Ten, 32));
        Assert.Equal(7, MarketScreen.SellQuantity(MarketSellChoice.Ten, 7));
        Assert.Equal(32, MarketScreen.SellQuantity(MarketSellChoice.All, 32));
        Assert.Equal(1, MarketScreen.SellQuantity(MarketSellChoice.All, 0));
    }

    [Theory]
    [InlineData(48)]
    [InlineData(10)]
    [InlineData(120)]
    public void TheSellPreview_IsTheSharedRule(double level)
    {
        var line = Buy(level);
        for (int units = 0; units <= 40; units += 5)
        {
            Assert.Equal(MarketMath.SellPayout(7, level, 48, units, Rules), MarketScreen.SellPayout(line, units, Rules));
        }
    }

    [Fact]
    public void APurseThatCoversOnlyPart_SaysHowManyTheVendorTakes()
    {
        var line = Buy(48);
        var rich = Quote(10_000, line);
        Assert.Equal(32, MarketScreen.SellAll(rich, line, 32, Rules));
        Assert.False(MarketScreen.PurseCoversPart(rich, line, 32, Rules));
        Assert.Equal(MarketSellState.CanSell, MarketScreen.SellState(rich, line, 32, Rules));

        var poor = Quote(30, line);
        int take = MarketScreen.SellAll(poor, line, 32, Rules);
        Assert.Equal(MarketMath.UnitsPayable(30, 7, 48, 48, 32, Rules), take);
        Assert.InRange(take, 1, 31);
        Assert.True(MarketScreen.SellPayout(line, take, Rules) <= 30);
        Assert.True(MarketScreen.SellPayout(line, take + 1, Rules) > 30);
        Assert.True(MarketScreen.PurseCoversPart(poor, line, 32, Rules));
        Assert.Equal(take, MarketScreen.SellQuantity(MarketSellChoice.All, take));

        Assert.Equal(MarketSellState.PurseEmpty, MarketScreen.SellState(Quote(0, line), line, 32, Rules));
        Assert.Equal(MarketSellState.NotHeld, MarketScreen.SellState(rich, line, 0, Rules));
        Assert.False(MarketScreen.PurseCoversPart(rich, line, 0, Rules));
    }

    [Fact]
    public void TheMarks_NameTheTrend_AndSoughtComesFirst()
    {
        Assert.Equal(MarketScreen.CheapTodayKey, MarketScreen.BuyMarkKey(new MarketOfferLine { Trend = -1 }));
        Assert.Equal(MarketScreen.DearTodayKey, MarketScreen.BuyMarkKey(new MarketOfferLine { Trend = 1 }));
        Assert.Equal(string.Empty, MarketScreen.BuyMarkKey(new MarketOfferLine()));

        Assert.Equal(MarketScreen.PaysWellKey, MarketScreen.SellMarkKey(Buy(48, trend: 1)));
        Assert.Equal(MarketScreen.PaysLittleKey, MarketScreen.SellMarkKey(Buy(48, trend: -1)));
        Assert.Equal(MarketScreen.SoughtKey, MarketScreen.SellMarkKey(Buy(48, sought: true, trend: -1)));
        Assert.Equal(string.Empty, MarketScreen.SellMarkKey(Buy(48)));
    }

    [Fact]
    public void AQuote_GoesStale_OnANewDay_OrAfterAFewSeconds()
    {
        var q = Quote(100);
        Assert.True(MarketScreen.IsStale(null, 3, 0, 0));
        Assert.False(MarketScreen.IsStale(q, 3, 10.0, 11.0));
        Assert.True(MarketScreen.IsStale(q, 4, 10.0, 10.5)); // a new market day
        Assert.True(MarketScreen.IsStale(q, 3, 10.0, 10.0 + MarketScreen.AskInterval));

        Assert.False(MarketScreen.ShouldAsk(q, 4, 10.0, lastAsked: 9.0, now: 10.5)); // asked a moment ago
        Assert.True(MarketScreen.ShouldAsk(q, 4, 10.0, lastAsked: 7.0, now: 10.5));
        Assert.False(MarketScreen.ShouldAsk(q, 3, 10.0, lastAsked: 7.0, now: 11.0)); // fresh
        Assert.True(MarketScreen.ShouldAsk(null, 3, 0, lastAsked: -100, now: 0));
    }

    [Fact]
    public void AQuote_BelongsOnlyToItsCounter()
    {
        var q = new MarketQuote { VendorId = 0, MachineTheme = "grocer" };
        Assert.True(MarketScreen.BelongsTo(q, 0, "grocer"));
        Assert.True(MarketScreen.BelongsTo(q, 0, "Grocer"));
        Assert.False(MarketScreen.BelongsTo(q, 0, string.Empty));
        Assert.False(MarketScreen.BelongsTo(q, 5, "grocer"));
        Assert.True(MarketScreen.BelongsTo(new MarketQuote(), 0, null));
        Assert.False(MarketScreen.BelongsTo(null, 0, string.Empty));
    }

    [Fact]
    public void ThePurse_IsShownUnlessTheCounterOnlySells()
    {
        Assert.True(MarketScreen.ShowPurse(Quote(100)));
        Assert.False(MarketScreen.ShowPurse(new MarketQuote()));
        Assert.True(MarketScreen.ShowPurse(new MarketQuote { Buys = { Buy(48) } }));
        Assert.Equal(0.25, MarketScreen.Discount(25));
        Assert.Equal(0.0, MarketScreen.Discount(-3));
    }

    [Fact]
    public void Held_CountsThePlainItem_InBackpackAndHold()
    {
        var personal = new[] { new NetItemStack { Item = "iron_ore", Count = 5 }, new NetItemStack { Item = "iron_ore#t3f6fb0", Count = 9 } };
        var cargo = new[] { new NetItemStack { Item = "iron_ore", Count = 2 } };
        Assert.Equal(7, MarketScreen.Held(personal, cargo, "iron_ore"));
        Assert.Equal(5, MarketScreen.Held(personal, null, "iron_ore"));
        Assert.Equal(0, MarketScreen.Held(null, null, "iron_ore"));
    }

    [Fact]
    public void TheSignature_ChangesWithWhatTheScreenShows()
    {
        var a = Quote(100, Buy(48));
        a.Offers.Add(Offer(48));
        string before = MarketScreen.Signature(a);
        Assert.Equal(before, MarketScreen.Signature(a));
        a.Offers[0].Left = 9;
        Assert.NotEqual(before, MarketScreen.Signature(a));
        string mid = MarketScreen.Signature(a);
        a.Purse = 90;
        Assert.NotEqual(mid, MarketScreen.Signature(a));
        Assert.Equal(string.Empty, MarketScreen.Signature(null));
    }
}

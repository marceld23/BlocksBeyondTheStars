// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Blocks Restaurant's menu (#4217) and Blocks King's two new drinks (#4218): the <c>fries</c> counter sells fries
/// (a single portion and a big one, cheaper per piece), a burger and two juices for credits, at the keeper and at the order
/// kiosk alike; the kiosk is a trade machine like the vending machine; fries are a lighter meal than a burger; Blocks King
/// also pours iced tea and berry juice. None of the new lots travels with the merchant, so the merchant's daily mix never
/// carries them.
/// </summary>
public sealed class FriesMenuTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static MarketDefinition Market => Content.Market;

    private static MarketCounter Counter(string theme) => Assert.IsType<MarketCounter>(MarketCounters.Of(Market, theme));

    private static double LotBase(MarketOffer offer) => MarketCounters.LotBase(offer, Content.MarketValues);

    [Fact]
    public void Fries_AreALighterMealThanABurger_NamedInEnglishAndGerman()
    {
        var fries = Content.GetItem("fries")!;
        var burger = Content.GetItem("burger")!;
        Assert.Equal(burger.Category, fries.Category);
        Assert.InRange(fries.ConsumeHunger, 1f, burger.ConsumeHunger - 1f);
        Assert.InRange(fries.ConsumeHealth, 1f, burger.ConsumeHealth - 1f);
        Assert.Equal("Fries", TestLocales.Load("en")["item.fries.name"]);
        Assert.Equal("Pommes", TestLocales.Load("de")["item.fries.name"]);
        Assert.True(TestLocales.Load("en").ContainsKey("item.fries.desc") && TestLocales.Load("de").ContainsKey("item.fries.desc"));
    }

    [Fact]
    public void TheFriesMenu_SellsFries_ABigPortion_ABurger_AndTwoJuices()
    {
        var menu = Counter("fries").Sells;
        Assert.Equal(5, menu.Count);
        Assert.All(menu, o =>
        {
            Assert.NotNull(Content.GetItem(o.Item));
            Assert.True(Content.MarketValues.Has(o.Item), o.Item + " has no value");
            Assert.True(o.Exclusive, o.Item + " must not travel with the merchant");
        });
        Assert.Equal(new[] { "berry_juice", "burger", "fries", "fruit_juice" },
            menu.Select(o => o.Item).ToHashSet(StringComparer.Ordinal).OrderBy(i => i, StringComparer.Ordinal));

        var portions = menu.Where(o => o.Item == "fries").OrderBy(o => o.Count).ToList();
        Assert.Equal(2, portions.Count);
        Assert.True(portions[1].Count > portions[0].Count);
        Assert.True(LotBase(portions[1]) / portions[1].Count < LotBase(portions[0]) / portions[0].Count, "the big portion is cheaper per piece");

        var kingsBurger = Counter("burgers").Sells.First(o => o.Item == "burger" && o.Count == 1);
        Assert.Equal(LotBase(kingsBurger), LotBase(menu.Single(o => o.Item == "burger")));
        Assert.True(TestLocales.Load("en").ContainsKey("ui.vendor.theme.fries") && TestLocales.Load("de").ContainsKey("ui.vendor.theme.fries"));
    }

    [Fact]
    public void BlocksKing_AlsoPoursIcedTeaAndBerryJuice_NoDearerThanItsShake()
    {
        var king = Counter("burgers").Sells;
        var shake = king.Single(o => o.Item == "milkshake");
        foreach (string drink in new[] { "iced_tea", "berry_juice" })
        {
            var lot = king.Single(o => o.Item == drink);
            Assert.Equal(1, lot.Count);
            Assert.True(LotBase(lot) <= LotBase(shake));
            Assert.True(Content.GetItem(drink)!.Drink);
        }

        for (long day = 0; day < 7; day++)
        {
            var list = MarketCounters.OffersFor(Market, "burgers", day).Select(o => o.Offer.Item).ToList();
            Assert.Contains("iced_tea", list);
            Assert.Contains("berry_juice", list);
            Assert.Contains("burger", list);
        }
    }

    /// <summary>Both sell the same menu: the kiosk's theme is the keeper's, so both serve the one <c>fries</c> counter.</summary>
    [Fact]
    public void TheKiosk_SellsExactlyTheKeepersMenu()
    {
        string kioskTheme = Content.GetBlock("order_kiosk")!.TradeTheme!;
        Assert.Same(Counter("fries"), MarketCounters.Of(Market, kioskTheme));
        for (long day = 0; day < 7; day++)
        {
            var keeper = MarketCounters.OffersFor(Market, "fries", day).Select(o => (o.Offer.Item, o.Offer.Count)).ToList();
            var kiosk = MarketCounters.OffersFor(Market, kioskTheme, day).Select(o => (o.Offer.Item, o.Offer.Count)).ToList();
            Assert.Equal(keeper, kiosk);
            Assert.Equal(5, kiosk.Count);
        }
    }

    [Fact]
    public void TheOrderKiosk_IsAMachineLikeTheVendingMachine_ThatDropsItself_AndIsNeverCraftedOrSold()
    {
        var kiosk = Content.GetBlock("order_kiosk")!;
        var model = Content.GetBlock("vending_machine")!;
        Assert.Equal("fries", kiosk.TradeTheme);
        Assert.Equal((model.Category, model.TileKind, model.Facing), (kiosk.Category, kiosk.TileKind, kiosk.Facing));
        Assert.Equal(model.Faces!.Select(f => (f.Side, f.Tile)), kiosk.Faces!.Select(f => (f.Side, f.Tile)));
        Assert.True(kiosk.Emission > 0f);
        Assert.NotEqual(model.Color, kiosk.Color);
        Assert.Contains(kiosk.Drops, d => d.Item == "order_kiosk" && d.Count == 1);
        Assert.Equal("order_kiosk", Content.GetItem("order_kiosk")!.PlacesBlock);
        Assert.DoesNotContain(Content.Recipes.Values, r => r.Outputs.Any(o => o.Item == "order_kiosk"));
        Assert.DoesNotContain(Market.Counters.Values.SelectMany(c => c.Sells), o => o.Item == "order_kiosk");
        foreach (string code in new[] { "en", "de" })
        {
            var table = TestLocales.Load(code);
            foreach (string key in new[] { "block.order_kiosk.name", "item.order_kiosk.name", "item.order_kiosk.desc" })
            {
                Assert.True(table.ContainsKey(key), $"{code} lacks {key}");
            }
        }
    }

    /// <summary>The travelling merchant never carries the new lots: the whole <c>fries</c> menu and Blocks King's two juices
    /// are exclusive, so no day's mix holds one.</summary>
    [Fact]
    public void TheMerchantsDailyMix_NeverCarriesTheNewLots()
    {
        var kingsJuices = Counter("burgers").Sells.Where(o => o.Item is "iced_tea" or "berry_juice").ToList();
        Assert.Equal(2, kingsJuices.Count);
        Assert.All(kingsJuices, o => Assert.True(o.Exclusive, o.Item));
        for (long day = 0; day < 120; day++)
        {
            var mix = MarketCounters.MixedOffers(Market, day);
            Assert.DoesNotContain(mix, m => m.Theme == "fries");
            Assert.DoesNotContain(mix, m => kingsJuices.Contains(m.Offer));
        }
    }

    [Fact]
    public void AnOrderKiosk_SellsFries_WithoutTheKeeper_AndNothingOfAnotherTheme()
    {
        using var w = new MarketTestWorld("kiosk");
        var p = w.Player("Hungry");

        Assert.Equal("@need_station:market", w.Quote(p, machine: "fries").Refusal); // nothing around

        var spot = MarketTestWorld.Spot;
        w.Server.World.SetBlock(new Vector3i((int)spot.X + 2, (int)spot.Y, (int)spot.Z), Content.GetBlock("order_kiosk")!.NumericId);
        var quote = w.Quote(p, machine: "fries");
        Assert.Equal(string.Empty, quote.Refusal);
        Assert.Equal("fries", quote.Theme);
        var big = quote.Offers.Single(o => o.Item == "fries" && o.Lot == 4);

        var bought = w.Buy(p, 0, "fries", 4, machine: "fries");
        Assert.True(bought.Success, bought.Reason);
        Assert.Equal(4, w.Holding(p, "fries"));
        Assert.Equal(1000 - big.Price, w.Credits(p));

        Assert.Equal("@srv.market.not_offered", w.Buy(p, 0, "berries", 6, machine: "fries").Reason); // the grocer's goods
        Assert.Equal("@srv.market.not_offered", w.Buy(p, 0, "iced_tea", 1, machine: "fries").Reason); // nor Blocks King's
        Assert.Equal(0, w.Holding(p, "berries"));
        Assert.Equal(0, w.Holding(p, "iced_tea"));
        Assert.NotEqual(string.Empty, w.Quote(p, machine: "grocer").Refusal); // a fries kiosk is no vending machine
    }
}

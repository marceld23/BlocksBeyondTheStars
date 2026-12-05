// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Blocks Restaurant's menu (#4217) and Blocks King's two new drinks (#4218): the <c>fries</c> theme sells fries
/// (a single portion and a big one, cheaper per piece), a burger and two juices for ore — the game has no money — at the keeper
/// and at the order kiosk alike; the kiosk is a trade machine like the vending machine; fries are a lighter meal than a burger;
/// Blocks King now also pours iced tea and berry juice. None of the new rows travels with the merchant, so the merchant's daily
/// mix stays what it was.
/// </summary>
public sealed class FriesMenuTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static IEnumerable<RecipeDefinition> Recipes => Content.Recipes.Values;

    private static readonly string[] NewRows =
    {
        "market_fries_single", "market_fries_big", "market_fries_burger", "market_fries_berry_juice", "market_fries_fruit_juice",
        "market_burger_iced_tea", "market_burger_berry_juice",
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_fries_menu_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private static List<RecipeDefinition> Theme(string theme) => Recipes.Where(r => MarketStock.IsTrade(r) && r.MarketTheme == theme).ToList();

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
    public void TheFriesMenu_SellsFries_ABigPortion_ABurger_AndTwoJuices_ForOre()
    {
        var menu = Theme("fries");
        Assert.Equal(5, menu.Count);
        Assert.All(menu, r =>
        {
            Assert.All(r.Inputs.Concat(r.Outputs), a => Assert.NotNull(Content.GetItem(a.Item)));
            Assert.All(r.Inputs, i => Assert.Contains(i.Item, new[] { "copper_ore", "iron_ore" })); // the burger shop's own prices
            Assert.True(r.MarketExclusive, r.Key + " must not travel with the merchant");
        });
        var got = menu.SelectMany(r => r.Outputs.Select(o => o.Item)).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(new[] { "berry_juice", "burger", "fries", "fruit_juice" }, got.OrderBy(i => i, StringComparer.Ordinal));

        var single = Content.Recipes["market_fries_single"];
        var big = Content.Recipes["market_fries_big"];
        Assert.Equal(single.Inputs[0].Item, big.Inputs[0].Item);
        double PerFry(RecipeDefinition r) => r.Inputs[0].Count / (double)r.Outputs.Single(o => o.Item == "fries").Count;
        Assert.True(PerFry(big) < PerFry(single), "the big portion is cheaper per piece");

        var king = Content.Recipes["market_burger_single"];
        Assert.Equal(king.Inputs.Select(i => (i.Item, i.Count)), Content.Recipes["market_fries_burger"].Inputs.Select(i => (i.Item, i.Count)));
        Assert.True(TestLocales.Load("en").ContainsKey("ui.vendor.theme.fries") && TestLocales.Load("de").ContainsKey("ui.vendor.theme.fries"));
    }

    [Fact]
    public void BlocksKing_NowAlsoPoursIcedTeaAndBerryJuice_PricedLikeItsShake()
    {
        var shake = Content.Recipes["market_burger_shake"];
        foreach (var (key, drink) in new[] { ("market_burger_iced_tea", "iced_tea"), ("market_burger_berry_juice", "berry_juice") })
        {
            var r = Content.Recipes[key];
            Assert.Equal("burgers", r.MarketTheme);
            Assert.Equal(drink, Assert.Single(r.Outputs).Item);
            Assert.Equal(shake.Inputs[0].Item, Assert.Single(r.Inputs).Item);
            Assert.True(r.Inputs[0].Count <= shake.Inputs[0].Count);
            Assert.True(Content.GetItem(drink)!.Drink);
        }

        for (long day = 0; day < 7; day++)
        {
            var list = MarketStock.ListFor(Recipes, "burgers", day).SelectMany(r => r.Outputs.Select(o => o.Item)).ToList();
            Assert.Contains("iced_tea", list);
            Assert.Contains("berry_juice", list);
            Assert.Contains("burger", list);
        }
    }

    /// <summary>Both sell the same menu: the kiosk's list is exactly the keeper's own goods (the keeper also has the deals
    /// every vendor posts, which a machine never has).</summary>
    [Fact]
    public void TheKiosk_SellsExactlyTheKeepersMenu()
    {
        for (long day = 0; day < 7; day++)
        {
            var keeper = MarketStock.ListFor(Recipes, "fries", day).Where(r => r.MarketTheme.Length > 0).Select(r => r.Key).ToList();
            var kiosk = MarketStock.MachineListFor(Recipes, Content.GetBlock("order_kiosk")!.TradeTheme, day).Select(r => r.Key).ToList();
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
        Assert.DoesNotContain(Recipes, r => r.Outputs.Any(o => o.Item == "order_kiosk"));
        foreach (string code in new[] { "en", "de" })
        {
            var table = TestLocales.Load(code);
            foreach (string key in new[] { "block.order_kiosk.name", "item.order_kiosk.name", "item.order_kiosk.desc" })
            {
                Assert.True(table.ContainsKey(key), $"{code} lacks {key}");
            }
        }
    }

    /// <summary>The travelling merchant's mix of every day is what it was before the seven new rows: they are all
    /// <c>marketExclusive</c>, so neither the burger shop's draw nor the order of the themes moves.</summary>
    [Fact]
    public void TheMerchantsDailyMix_IsUnchangedByTheNewRows()
    {
        Assert.All(NewRows, k => Assert.True(Content.Recipes[k].MarketExclusive, k));
        var before = Recipes.Where(r => !NewRows.Contains(r.Key)).ToList();
        for (long day = 0; day < 120; day++)
        {
            Assert.Equal(MarketStock.MixedOffers(before, day).Select(r => r.Key), MarketStock.MixedOffers(Recipes, day).Select(r => r.Key));
        }
    }

    [Fact]
    public void AnOrderKiosk_SellsFries_WithoutTheKeeper_AndNothingOfAnotherTheme()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "kiosk"));
        _repos.Add(repo);
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = "kiosk",
            Seed = 77,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceLodges = false,
        }, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var p = server.AddLocalPlayer("Hungry");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0.5f, 200, 0.5f);
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.Inventory.Add("copper_ore", 6, 999);
        p.State.Inventory.Add("iron_ore", 4, 999);

        server.Craft("Hungry", "market_fries_single"); // nothing around
        Assert.Equal(0, p.State.Inventory.CountOf("fries"));

        server.World.SetBlock(new Vector3i(2, 200, 0), Content.GetBlock("order_kiosk")!.NumericId);
        Assert.True(server.TradeMachineServesForTest("Hungry", "market_fries_big"));
        server.Craft("Hungry", "market_fries_big");
        Assert.Equal(4, p.State.Inventory.CountOf("fries"));
        Assert.Equal(3, p.State.Inventory.CountOf("copper_ore"));

        server.Craft("Hungry", "market_grocer_berries"); // the grocer's goods: not at a fries kiosk
        Assert.Equal(0, p.State.Inventory.CountOf("berries"));
        server.Craft("Hungry", "market_burger_iced_tea"); // nor Blocks King's
        Assert.Equal(0, p.State.Inventory.CountOf("iced_tea"));
        server.Stop();
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4228 — <c>data/market.json</c> and the values worked out from it (<see cref="MarketValues"/>): the scale, the tech
/// tiers, the guards against a loop that prints money, and the counters' assortments and buy lists.
/// </summary>
public sealed class MarketDataTests
{
    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Shared);

    private static GameContent Content => Shipped.Value;

    private static MarketDefinition Market => Content.Market;

    private static MarketValues Values => Content.MarketValues;

    [Fact]
    public void TheShippedMarket_IsSound()
    {
        // Loading validated it already; asked again here so a problem names itself instead of failing every test.
        Assert.Empty(MarketCounters.Problems(Market, Values, key => Content.GetItem(key) is not null, SuitEquipment.MaxTraderDiscount));
        Assert.NotEmpty(Market.Counters);
        Assert.True(Values.All.Count > 300, $"only {Values.All.Count} goods have a value");
    }

    /// <summary>The scale and a handful of worked-out values, pinned so a drift is seen: iron ore is 10 credits, and a
    /// crafted good is its ingredients times its tier's factor, compounding along the chain.</summary>
    [Theory]
    [InlineData("iron_ore", 10)]
    [InlineData("copper_ore", 20)]
    [InlineData("titanium_ore", 45)]
    [InlineData("gold_ore", 230)]
    [InlineData("iron_plate", 25)]
    [InlineData("titanium_plate", 100)]
    [InlineData("circuit_board", 470)]
    [InlineData("medpack", 30)]
    [InlineData("gauss_pistol", 160)]
    [InlineData("laser_pistol", 600)]
    [InlineData("plasma_blaster", 2550)]
    [InlineData("scrap_rifle", 110)] // #4920
    [InlineData("gauss_rifle", 720)]
    [InlineData("laser_rifle", 1150)]
    [InlineData("plasma_rifle", 2550)]
    public void PinnedValues(string item, double credits)
        => Assert.Equal(credits, Values.Of(item));

    [Fact]
    public void ComplexityMakesAGoodDearer_InJumpsAlongTheTechTree()
    {
        // The three sidearms sit one blueprint under the other: each is worth a multiple of the one before.
        Assert.True(Values.Of("laser_pistol") > 3 * Values.Of("gauss_pistol"));
        Assert.True(Values.Of("plasma_blaster") > 3 * Values.Of("laser_pistol"));
        Assert.True(Values.TierOf("gauss_pistol") < Values.TierOf("laser_pistol"));
        Assert.True(Values.TierOf("laser_pistol") < Values.TierOf("plasma_blaster"));

        // The factors rise from tier to tier — building it yourself pays off more the higher the tier.
        Assert.Equal(Market.TierFactors.OrderBy(f => f), Market.TierFactors);
        Assert.True(Market.TierFactors[0] > 1.0);
        Assert.True(Market.TierFactors[^1] >= 2 * Market.TierFactors[0]);
    }

    [Fact]
    public void BlueprintDepth_CountsThePrerequisiteChain()
    {
        var blueprints = new Dictionary<string, BlueprintDefinition>
        {
            ["a"] = new() { Key = "a" },
            ["b"] = new() { Key = "b", Prerequisites = { "a" } },
            ["c"] = new() { Key = "c", Prerequisites = { "a", "b" } },
            ["loop1"] = new() { Key = "loop1", Prerequisites = { "loop2" } },
            ["loop2"] = new() { Key = "loop2", Prerequisites = { "loop1" } },
        };

        Assert.Equal(0, MarketValues.BlueprintDepth(null, blueprints));
        Assert.Equal(0, MarketValues.BlueprintDepth("unknown", blueprints));
        Assert.Equal(1, MarketValues.BlueprintDepth("a", blueprints));
        Assert.Equal(2, MarketValues.BlueprintDepth("b", blueprints));
        Assert.Equal(3, MarketValues.BlueprintDepth("c", blueprints));
        Assert.InRange(MarketValues.BlueprintDepth("loop1", blueprints), 1, 3); // a cycle in the data ends
    }

    /// <summary>No recipe multiplies value beyond its tier's factor — so buying ingredients, crafting and selling pays at
    /// most what the tier is meant to pay, also where the output's value is hand-set. (The tolerance is the rounding of
    /// values to readable prices.)</summary>
    [Fact]
    public void NoRecipe_MultipliesValueBeyondItsTierFactor()
    {
        var free = new HashSet<string>(Market.Free);
        var offenders = new List<string>();
        foreach (var recipe in Content.Recipes.Values)
        {
            if (recipe.Station is CraftingStation.Market or CraftingStation.Transmuter || recipe.Inputs.Count == 0)
            {
                continue;
            }

            double cost = 0;
            bool known = true;
            foreach (var input in recipe.Inputs)
            {
                var candidates = new[] { input.Item }.Concat(Content.GroupMembersOf(input)).Distinct().ToList();
                if (candidates.Any(free.Contains))
                {
                    continue;
                }

                var valued = candidates.Where(Values.Has).Select(Values.Of).ToList();
                if (valued.Count == 0)
                {
                    known = false;
                    break;
                }

                cost += valued.Min() * input.Count;
            }

            if (!known || cost <= 0 || recipe.Outputs.Any(o => !Values.Has(o.Item)))
            {
                continue;
            }

            double worth = recipe.Outputs.Sum(o => Values.Of(o.Item) * o.Count);
            int units = recipe.Outputs.Sum(o => o.Count);
            double factor = MarketValues.TierFactor(Market, MarketValues.BlueprintDepth(recipe.RequiredBlueprint, Content.Blueprints));
            if (worth > (cost * factor * 1.12) + (0.5 * units))
            {
                offenders.Add($"{recipe.Key}: {cost:0.##} in, {worth:0.##} out (factor {factor})");
            }
        }

        Assert.True(offenders.Count == 0, "Recipes that multiply value beyond their tier:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void TheMatterForge_NeverGivesAGoodItsValue_AndWaterIsFree()
    {
        Assert.False(Values.Has("water"));
        Assert.False(Values.Has("ice"));
        Assert.False(Values.Has("matter_dust")); // only the forge makes it, out of terrain
        Assert.Equal(-1, Values.TierOf("iron_ore")); // hand-set, although the forge can synthesise it
    }

    [Fact]
    public void Terrain_HasAValue_ButNobodyBuysIt()
    {
        foreach (string block in new[] { "stone", "sand", "dirt", "basalt" })
        {
            Assert.True(Values.Has(block));
            foreach (string theme in Market.Counters.Keys.Append(MarketStock.MixedTheme))
            {
                Assert.Equal(0, MarketCounters.BuyShare(Market, Values, theme, block));
            }
        }
    }

    [Fact]
    public void SpecialistsBuyTheirTrade_TheGeneralTraderEverythingElse_ForLess()
    {
        var rules = Market.Rules;
        Assert.Equal(rules.SpecialistShare, MarketCounters.BuyShare(Market, Values, "miners", "iron_ore"));
        Assert.Equal(0, MarketCounters.BuyShare(Market, Values, "miners", "creature_meat"));
        Assert.Equal(rules.SpecialistShare, MarketCounters.BuyShare(Market, Values, "settlers", "creature_meat"));
        Assert.Equal(rules.GeneralShare, MarketCounters.BuyShare(Market, Values, "traders", "creature_meat"));
        Assert.Equal(rules.SpecialistShare, MarketCounters.BuyShare(Market, Values, "traders", "gold_ingot"));
        Assert.Equal(rules.GeneralShare, MarketCounters.BuyShare(Market, Values, MarketStock.MixedTheme, "iron_ore"));
        Assert.Equal(0, MarketCounters.BuyShare(Market, Values, "miners", "no_such_item"));
        Assert.Equal(0, MarketCounters.BuyShare(Market, Values, "no_such_theme", "iron_ore"));
        Assert.True(rules.GeneralShare < rules.SpecialistShare);
    }

    /// <summary>Whatever a counter sells: bought with the full flower discount and sold straight back to the same counter,
    /// at any stock level, it never pays — checked through the very functions the server prices with.</summary>
    [Fact]
    public void BuyingAtACounterAndSellingStraightBack_NeverPays()
    {
        var rules = Market.Rules;
        foreach (var (theme, counter) in Market.Counters)
        {
            foreach (var offer in counter.Sells)
            {
                double normal = MarketCounters.NormalStock(Market, Values, counter, offer.Item);
                foreach (double dayRate in new[] { 1 - rules.DayRateSwing, 1.0, 1 + rules.DayRateSwing })
                {
                    double charge = MarketCounters.ChargeUnitBase(Market, Values, theme, offer, dayRate);
                    double pay = MarketCounters.PayUnitBase(Market, Values, theme, offer.Item, sought: false, dayRate);
                    foreach (double ratio in new[] { 0.3, 0.6, 1.0, 1.5, 2.5 })
                    {
                        double level = Math.Max(offer.Count, Math.Round(normal * ratio));
                        int paid = MarketMath.BuyPrice(charge, level, normal, offer.Count, SuitEquipment.MaxTraderDiscount, rules);
                        int got = MarketMath.SellPayout(pay, level - offer.Count, normal, offer.Count, rules);
                        Assert.True(got <= paid, $"{theme}: {offer.Count}x {offer.Item} at level {level}/{normal}, day rate {dayRate}: paid {paid}, got back {got}");
                    }
                }
            }
        }
    }

    [Fact]
    public void ASoughtGood_IsNeverOneThePlaceSells_AndComesFromItsBuyList()
    {
        foreach (var (theme, counter) in Market.Counters)
        {
            var sold = counter.Sells.Select(o => o.Item).ToHashSet();
            var buys = MarketCounters.BuyList(Market, counter);
            for (long day = 0; day < 60; day++)
            {
                string sought = MarketCounters.SoughtGood(Market, Values, theme, 4711, "place:" + theme, day);
                if (sought.Length == 0)
                {
                    continue;
                }

                Assert.DoesNotContain(sought, sold);
                Assert.Contains(sought, buys);
                Assert.Equal(sought, MarketCounters.SoughtGood(Market, Values, theme, 4711, "place:" + theme, day)); // stable
                double pay = MarketCounters.PayUnitBase(Market, Values, theme, sought, sought: true, 1.0);
                Assert.Equal(Values.Of(sought) * Market.Rules.SoughtShare * MarketCounters.PayFactor(counter), pay, 9);
            }
        }
    }

    /// <summary>#4251: a place seeks a second, everyday good — from the cheaper half (by value) of what it buys, for the
    /// general trader of every found good — never one it sells, never terrain or a free good, never the same as the first
    /// pick, and stable for a place and a day.</summary>
    [Fact]
    public void TheEverydaySoughtGood_IsACheapGoodThePlaceBuys_AndNeverItsOwn()
    {
        int seen = 0;
        foreach (var (theme, counter) in Market.Counters)
        {
            var sold = counter.Sells.Select(o => o.Item).ToHashSet();
            var pool = MarketCounters.BuyList(Market, counter);
            if (counter.BuysAll)
            {
                pool.UnionWith(Market.Values.Keys);
            }

            var priced = pool.Where(i => Values.Has(i) && !sold.Contains(i) && !Market.NeverBought.Contains(i) && !Market.Free.Contains(i))
                .Select(i => Values.Of(i)).OrderBy(v => v).ToList();
            for (long day = 0; day < 60; day++)
            {
                var goods = MarketCounters.SoughtGoods(Market, Values, theme, 4711, "place:" + theme, day);
                Assert.InRange(goods.Count, 0, 2);
                Assert.Equal(goods.Count, goods.Distinct().Count());
                Assert.Equal(goods, MarketCounters.SoughtGoods(Market, Values, theme, 4711, "place:" + theme, day)); // stable
                if (goods.Count < 2)
                {
                    continue;
                }

                seen++;
                string everyday = goods[1];
                Assert.Equal(MarketCounters.SoughtGood(Market, Values, theme, 4711, "place:" + theme, day), goods[0]);
                Assert.DoesNotContain(everyday, sold);
                Assert.DoesNotContain(everyday, Market.NeverBought);
                Assert.DoesNotContain(everyday, Market.Free);
                Assert.True(MarketCounters.BuyShare(Market, Values, theme, everyday) > 0, $"{theme} does not buy {everyday}");
                Assert.True(Values.Of(everyday) <= priced[(priced.Count - 1) / 2] + 1e-9,
                    $"{theme}: {everyday} ({Values.Of(everyday)}) is not in the cheaper half");
                double pay = MarketCounters.PayUnitBase(Market, Values, theme, everyday, sought: true, 1.0);
                Assert.Equal(Values.Of(everyday) * Market.Rules.SoughtShare * MarketCounters.PayFactor(counter), pay, 9);
            }
        }

        Assert.True(seen > 100, "most counters seek two goods a day");
        Assert.Empty(MarketCounters.SoughtGoods(Market, Values, MarketStock.MixedTheme, 4711, "merchant", 3)); // the merchant seeks nothing
    }

    /// <summary>#4251: the general trader's everyday good comes from every found good, so it is an everyday one — berries,
    /// wood, an ore — and not one of the five valuables of its buy list.</summary>
    [Fact]
    public void TheGeneralTrader_SeeksEverydayGoods_NotOnlyValuables()
    {
        var valuables = Market.Groups["valuables"].ToHashSet();
        var picks = new HashSet<string>();
        for (long day = 0; day < 60; day++)
        {
            picks.Add(MarketCounters.EverydaySoughtGood(Market, Values, "traders", 4711, "village", day, besides: string.Empty));
        }

        Assert.True(picks.Count > 10, string.Join(", ", picks));
        Assert.True(picks.Count(p => !valuables.Contains(p)) > picks.Count / 2, string.Join(", ", picks));
        Assert.All(picks, p => Assert.True(Values.Of(p) <= 30, $"{p} is worth {Values.Of(p)}"));
    }

    [Fact]
    public void NormalStock_FollowsTheBudget_WithinItsBounds()
    {
        var miners = Market.Counters["miners"];
        Assert.Equal(48, MarketCounters.NormalStock(Market, Values, miners, "iron_ore")); // 480 / 10
        Assert.Equal(Market.Rules.StockMin, MarketCounters.NormalStock(Market, Values, null, "diamond_ore")); // 480 / 150 → the minimum
        Assert.Equal(Market.Rules.StockMax, MarketCounters.NormalStock(Market, Values, null, "stone")); // 480 / 0.6 → the maximum

        // A lot that names its stock keeps it; a station's exchange holds twice as much.
        Assert.Equal(1, MarketCounters.NormalStock(Market, Values, Market.Counters["traders"], "access_code"));
        Assert.Equal(2 * 48, MarketCounters.NormalStock(Market, Values, Market.Counters["ore_exchange"], "iron_ore"));
    }

    [Fact]
    public void TheTravellingMerchant_CarriesOneLotFromEachOfFourTrades_NeverAnExclusiveOne()
    {
        for (long day = 0; day < 40; day++)
        {
            var mix = MarketCounters.MixedOffers(Market, day);
            Assert.Equal(MarketStock.MixedThemeCount, mix.Count);
            Assert.Equal(mix.Count, mix.Select(m => m.Theme).Distinct().Count());
            Assert.All(mix, m => Assert.False(m.Offer.Exclusive));
            Assert.All(mix, m => Assert.NotEqual(MarketCounters.ConsoleTheme, m.Theme));
            Assert.Equal(mix.Select(m => (m.Theme, m.Offer.Item)), MarketCounters.MixedOffers(Market, day).Select(m => (m.Theme, m.Offer.Item)));
        }

        Assert.Equal(MarketCounters.MixedOffers(Market, 3).Count, MarketCounters.OffersFor(Market, MarketStock.MixedTheme, 3).Count);
    }

    [Fact]
    public void ARotatingLot_IsInStockOnlyOnItsDays()
    {
        var bed = Market.Counters["medics"].Sells.Single(o => o.Item == "bed");
        Assert.Equal(2, bed.Rotation);
        int daysInStock = Enumerable.Range(0, 20).Count(day => MarketCounters.OfferedOnDay("medics", bed, day));
        Assert.Equal(10, daysInStock);

        var medpack = Market.Counters["medics"].Sells.Single(o => o.Item == "medpack");
        Assert.All(Enumerable.Range(0, 20), day => Assert.True(MarketCounters.OfferedOnDay("medics", medpack, day)));
    }

    [Fact]
    public void ABlueprintForSale_CostsAMultipleOfItsMaterials_AndNeverLessThanTheFloor()
    {
        var rules = Market.Rules;
        foreach (var blueprint in Content.Blueprints.Values)
        {
            int price = MarketCounters.BlueprintPrice(Market, Values, blueprint);
            Assert.True(price >= rules.BlueprintPriceMin, $"{blueprint.Key}: {price}");
            double worth = Values.Of(blueprint.UnlockCost) * rules.BlueprintPriceFactor;
            if (worth > rules.BlueprintPriceMin * 1.1)
            {
                Assert.InRange(price, worth * 0.9, worth * 1.1);
            }
        }
    }

    [Fact]
    public void EveryPurseKind_HasItsSize()
    {
        foreach (string kind in new[]
                 {
                     MarketPurses.Lodge, MarketPurses.Merchant, MarketPurses.Hamlet, MarketPurses.Village, MarketPurses.Town, MarketPurses.City,
                     MarketPurses.Station, MarketPurses.TradeStation, MarketPurses.Visitor, MarketPurses.Base, MarketPurses.Machine, MarketPurses.Console,
                 })
        {
            Assert.True(MarketPurses.Of(Market, kind) > 0, kind);
        }

        Assert.Equal(0, MarketPurses.Of(Market, "no_such_place"));
        Assert.True(MarketPurses.Of(Market, MarketPurses.Hamlet) < MarketPurses.Of(Market, MarketPurses.City));
    }

    [Fact]
    public void TheValidation_TurnsAwayWhatAHandEditedFileCouldGetWrong()
    {
        var items = new HashSet<string> { "iron_ore", "iron_plate" };
        var market = new MarketDefinition
        {
            Values = { ["iron_ore"] = 10, ["no_such_item"] = 5 },
            Groups = { ["ores"] = new List<string> { "iron_ore", "iron_plate" } },
            Counters =
            {
                ["miners"] = new MarketCounter
                {
                    Sells = { new MarketOffer { Item = "iron_ore", Count = 4, Price = 20 }, new MarketOffer { Item = "iron_plate" } },
                    Buys = { "@ores", "@nothing", "iron_plate" },
                },
                ["greedy"] = new MarketCounter { Sells = { new MarketOffer { Item = "iron_ore" } }, Buys = { "iron_ore" }, Share = 0.9 },
            },
        };
        var values = MarketValues.Build(market, Array.Empty<RecipeDefinition>(), new Dictionary<string, BlueprintDefinition>(), _ => Array.Empty<string>());

        var problems = MarketCounters.Problems(market, values, items.Contains, 0.25);

        Assert.Contains(problems, p => p.Contains("unknown item 'no_such_item'"));
        Assert.Contains(problems, p => p.Contains("'iron_plate' has no value"));
        Assert.Contains(problems, p => p.Contains("'@nothing'"));
        Assert.Contains(problems, p => p.Contains("priced 20, below its value 40"));
        Assert.Contains(problems, p => p.Contains("sells 'iron_plate'"));
        Assert.Contains(problems, p => p.Contains("'greedy'") && p.Contains("sold back"));
    }

    [Fact]
    public void AMarketlessContent_HasNoValuesAndNoCounters()
    {
        Assert.False(MarketValues.Empty.Has("iron_ore"));
        Assert.Equal(0, MarketValues.Empty.Of("iron_ore"));
        var empty = new MarketDefinition();
        Assert.Empty(MarketCounters.OffersFor(empty, "miners", 0));
        Assert.Empty(MarketCounters.MixedOffers(empty, 0));
        Assert.Equal(string.Empty, MarketCounters.SoughtGood(empty, MarketValues.Empty, "miners", 1, "p", 0));
    }

    [Theory]
    [InlineData(0.44, 0.4)]
    [InlineData(2.94, 2.9)]
    [InlineData(7.4, 7)]
    [InlineData(23, 25)]
    [InlineData(97, 95)]
    [InlineData(468, 470)]
    [InlineData(2562, 2550)]
    [InlineData(0.01, 0.1)]
    public void Nice_RoundsToAReadablePrice(double raw, double expected)
        => Assert.Equal(expected, MarketValues.Nice(raw), 9);
}

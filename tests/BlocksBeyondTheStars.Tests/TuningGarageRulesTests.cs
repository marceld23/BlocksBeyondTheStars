// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The shared rules of the tuning garage (#4214, <see cref="TuningGarage"/>): which nine modules a garage may fit, the four a
/// console offers (stable per cell, spread evenly over the cells), the credit price (the value of the build cost × 1.5, #4233 —
/// every part valued), the reach box and
/// the ship's distance — plus the console block and its texts.
/// </summary>
public sealed class TuningGarageRulesTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private static readonly string[] NineModules =
    {
        "afterburner", "hull_plating", "ion_pulse", "maneuvering_thrusters", "point_defense", "radar_array", "scatter_cannon",
        "shield_generator", "tractor_beam",
    };

    private static IEnumerable<ShipModuleDefinition> Modules => Content.ShipModules.Values;

    [Fact]
    public void ExactlyTheNineModules_AreFlaggedForTheGarage_AndEachIsARealBuildableModule()
    {
        Assert.Equal(NineModules, TuningGarage.TuningModules(Modules).Select(m => m.Key).ToArray());
        foreach (string key in NineModules)
        {
            var m = Content.GetShipModule(key)!;
            Assert.True(m.Tuning, key);
            Assert.False(m.Mandatory, key);
            Assert.False(string.IsNullOrEmpty(m.RequiredBlueprint), key + " has a blueprint the garage stands in for");
            Assert.NotEmpty(m.BuildCost);
            Assert.Empty(m.Replaces); // no upgrade chain: fitting it never skips a tier
            Assert.DoesNotContain(Modules, other => other.Replaces.Contains(key));
        }

        Assert.False(Content.GetShipModule("workshop")!.Tuning); // the default is off
    }

    [Fact]
    public void AConsole_OffersFourDistinctTuningModules_TheSameEveryTime_InKeyOrder()
    {
        for (int x = -50; x <= 50; x += 7)
        {
            for (int z = -40; z <= 40; z += 9)
            {
                var offers = TuningGarage.Offers(Modules, x, 64, z);
                Assert.Equal(TuningGarage.OffersPerConsole, offers.Count);
                Assert.Equal(offers.Count, offers.Distinct().Count());
                Assert.All(offers, k => Assert.Contains(k, NineModules));
                Assert.Equal(offers.OrderBy(k => k, System.StringComparer.Ordinal), offers);
                Assert.Equal(offers, TuningGarage.Offers(Modules, x, 64, z));
                Assert.Equal(offers, TuningGarage.Offers(Modules.Reverse().ToList(), x, 64, z)); // the data file's order does not matter
                Assert.All(offers, k => Assert.True(TuningGarage.IsOffered(Modules, k, x, 64, z)));
            }
        }
    }

    [Fact]
    public void TheOffers_DifferBetweenCells_AndEveryModuleIsOfferedAboutEquallyOften()
    {
        var counts = NineModules.ToDictionary(k => k, _ => 0);
        var sets = new HashSet<string>();
        int cells = 0;
        for (int x = 0; x < 30; x++)
        {
            for (int z = 0; z < 30; z++)
            {
                var offers = TuningGarage.Offers(Modules, x * 13 - 200, 60 + (x + z) % 9, z * 11 - 150);
                sets.Add(string.Join(",", offers));
                foreach (string k in offers)
                {
                    counts[k]++;
                }

                cells++;
            }
        }

        double expected = cells * TuningGarage.OffersPerConsole / (double)NineModules.Length; // 400 for 900 cells
        Assert.All(counts, kv => Assert.InRange(kv.Value, expected * 0.85, expected * 1.15));
        Assert.True(sets.Count >= 100, $"only {sets.Count} different offer sets over {cells} cells (126 exist)");

        // Next-door cells are no copies of each other: most neighbours along x differ.
        int differ = Enumerable.Range(0, 100).Count(x => !TuningGarage.Offers(Modules, x, 64, 0).SequenceEqual(TuningGarage.Offers(Modules, x + 1, 64, 0)));
        Assert.True(differ >= 80, $"only {differ} of 100 neighbours differ");
    }

    [Fact]
    public void FewerTuningModulesThanOffers_AreAllOffered_AndAPickAcrossTheSeam_MatchesTheCanonicalCell()
    {
        var three = new[] { "radar_array", "afterburner", "ion_pulse" }.Select(k => Content.GetShipModule(k)!).ToList();
        Assert.Equal(new[] { "afterburner", "ion_pulse", "radar_array" }, TuningGarage.Offers(three, 5, 64, 5));
        Assert.Empty(TuningGarage.Offers(new List<ShipModuleDefinition>(), 5, 64, 5));

        Assert.Equal(TuningGarage.Offers(Modules, 3, 64, 7), TuningGarage.OffersForSceneCell(Modules, 3 + 1024, 64, 7, 1024));
        Assert.Equal(TuningGarage.Offers(Modules, 1020, 64, 7), TuningGarage.OffersForSceneCell(Modules, -4, 64, 7, 1024));
    }

    [Fact]
    public void EveryTuningModulesBuildCost_IsFullyValued_SoTheCreditPriceCoversEveryPart()
    {
        // #4233: the garage charges the VALUE of the build cost × 1.5 — a part without a market value would count 0 and make
        // the module cheaper than building it. Every part of every tuning module must carry a value.
        var unvalued = NineModules
            .SelectMany(key => Content.GetShipModule(key)!.BuildCost.Select(part => (key, part.Item)))
            .Where(p => !Content.MarketValues.Has(p.Item))
            .Select(p => p.key + ": " + p.Item)
            .ToList();
        Assert.Empty(unvalued);
    }

    [Fact]
    public void TheCreditPrice_IsTheValueOfTheBuildCostTimesOneAndAHalf_AboveTheValueOfBuildingIt()
    {
        foreach (string key in NineModules)
        {
            var m = Content.GetShipModule(key)!;
            double worth = Content.MarketValues.Of(m.BuildCost);
            int price = TuningGarage.CreditPrice(m, Content.MarketValues);
            Assert.Equal(System.Math.Max(1, (int)System.Math.Round(MarketValues.Nice(worth * TuningGarage.PriceFactor), System.MidpointRounding.AwayFromZero)), price);
            Assert.True(price > worth, $"{key}: the garage must cost more than the value of building it ({price} vs {worth})");
        }

        // a module whose build cost has no value has no price; the module's own cost is untouched by pricing
        var bare = new ShipModuleDefinition { Key = "bare", BuildCost = new List<ItemAmount> { new("no_such_item", 3) } };
        Assert.Equal(0, TuningGarage.CreditPrice(bare, Content.MarketValues));
        Assert.Equal(0, TuningGarage.CreditPrice(Content.GetShipModule("afterburner")!, MarketValues.Empty));
        Assert.Equal(18, Content.GetShipModule("afterburner")!.BuildCost[0].Count);
    }

    [Fact]
    public void TheReach_IsTheTradeMachinesBox_AndTheShipRange_Is256Horizontally_RoundTheSeam()
    {
        Assert.True(TuningGarage.InReach(0.5, 200.2, 0.5, 3, 202, -3, 0));
        Assert.False(TuningGarage.InReach(0.5, 200.2, 0.5, 4, 200, 0, 0));
        Assert.False(TuningGarage.InReach(0.5, 200.2, 0.5, 0, 203, 0, 0));
        Assert.True(TuningGarage.InReach(1023.5, 64, 0.5, 1, 64, 0, 1024));

        Assert.Equal(256, TuningGarage.ShipRange);
        Assert.True(TuningGarage.ShipInRange(0, 0, 0.5 + 255, 0.5, 0));
        Assert.True(TuningGarage.ShipInRange(0, 0, 0.5 + 180, 0.5 + 180, 0)); // ≈ 254.6
        Assert.False(TuningGarage.ShipInRange(0, 0, 0.5 + 257, 0.5, 0));
        Assert.False(TuningGarage.ShipInRange(0, 0, 0.5 + 190, 0.5 + 190, 0)); // ≈ 268.7
        Assert.True(TuningGarage.ShipInRange(10, 0, 4096 - 100.0, 0.5, 4096)); // 110 the short way round the seam
        Assert.False(TuningGarage.ShipInRange(10, 0, 4096 - 100.0, 0.5, 0));
    }

    [Fact]
    public void TheConsole_IsAMachineBlockWithAPictureFront_NoTradeTheme_ThatNobodyCarriesHome_AndItsTexts()
    {
        var block = Content.GetBlock(TuningGarage.ConsoleBlock)!;
        Assert.Equal("machine", block.Category);
        Assert.Equal("picture", block.TileKind);
        Assert.Equal("toward", block.Facing);
        Assert.True(string.IsNullOrEmpty(block.TradeTheme)); // not a trade machine
        Assert.Empty(block.Drops); // a garage stays where a city built it: no drop, no recipe, no trade
        Assert.Equal(TuningGarage.ConsoleBlock, Content.GetItem(TuningGarage.ConsoleBlock)!.PlacesBlock);
        Assert.DoesNotContain(Content.Recipes.Values, r => r.Outputs.Any(o => o.Item == TuningGarage.ConsoleBlock));

        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        string[] keys =
        {
            "block.tuning_console.name", "item.tuning_console.name", "item.tuning_console.desc",
            "srv.garage.not_offered", "srv.garage.ship_away", "srv.garage.fitted",
            "ui.garage.title", "ui.garage.hint", "ui.garage.materials", "ui.garage.fit", "ui.garage.fitted", "ui.garage.ship_away",
            "ui.garage.interact",
        };
        foreach (string k in keys)
        {
            Assert.True(en.ContainsKey(k), $"en lacks {k}");
            Assert.True(de.ContainsKey(k), $"de lacks {k}");
        }

        Assert.Contains("{name}", en["srv.garage.fitted"]);
        Assert.Contains("{name}", de["srv.garage.fitted"]);
    }
}

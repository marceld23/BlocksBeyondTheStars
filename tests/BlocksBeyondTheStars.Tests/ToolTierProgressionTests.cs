// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Guards the drill-tier bootstrap. Tier-2 ore (titanium, cobalt, tungsten, platinum, uranium, neodymium)
/// can only be mined with the Tier-2 <c>titanium_drill</c>. So the FIRST titanium_drill must be craftable
/// without mining any Tier-2 ore — otherwise the whole Tier-2 economy is unreachable in survival. (It used
/// to require <c>carbide</c>, which needs tungsten+platinum, which need the titanium_drill: a hard deadlock.
/// The drill now uses iron plates instead; carbide stays the gate for the advanced tools you reach afterwards.)
/// </summary>
public sealed class ToolTierProgressionTests
{
    private readonly GameContent _c = TestContent.Shared;

    /// <summary>Items reachable WITHOUT mining any Tier-2 ore: basic-drill block drops + fauna + starter kit,
    /// what the ship's trade console sells for credits (aboard, from the start: titanium ore among it — the credits come
    /// from selling Tier-1 ore), grown by every Hand / Workshop / Refinery recipe (all available before a Tier-2 drill —
    /// the refinery unlocks from Tier-1 materials).</summary>
    private HashSet<string> ReachableWithoutTier2Mining()
    {
        var available = new HashSet<string> { "creature_meat", "toxic_gland", "basic_drill", "hand_scanner", "scrap_pistol" };
        foreach (var b in _c.Blocks.Values.Where(b => b.MinToolTier <= 1))
        {
            foreach (var d in b.Drops) available.Add(d.Item);
        }

        foreach (var offer in MarketCounters.Of(_c.Market, MarketCounters.ConsoleTheme)!.Sells)
        {
            available.Add(offer.Item);
        }

        var stations = new[] { CraftingStation.Hand, CraftingStation.Workshop, CraftingStation.Refinery };
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var r in _c.Recipes.Values.Where(r => stations.Contains(r.Station)))
            {
                if (r.Inputs.All(i => available.Contains(i.Item)))
                {
                    foreach (var o in r.Outputs)
                    {
                        changed |= available.Add(o.Item);
                    }
                }
            }
        }

        return available;
    }

    [Fact]
    public void FirstTier2Drill_IsCraftable_WithoutTier2Mining()
    {
        var reachable = ReachableWithoutTier2Mining();
        Assert.True(reachable.Contains("titanium_drill"),
            "the first titanium_drill (only Tier-2 miner) can't be built without already mining Tier-2 ore — "
            + "progression deadlock. Its recipe must not depend on tungsten/platinum/carbide.");
    }

    [Fact]
    public void TitaniumDrillRecipe_DoesNotDependOnTier2Materials()
    {
        var r = _c.Recipes["titanium_drill"];
        string[] tier2Only = { "carbide", "tungsten_ingot", "platinum_ingot", "cobalt_ingot", "uranium", "neodymium" };
        var offenders = r.Inputs.Select(i => i.Item).Intersect(tier2Only).ToList();
        Assert.True(offenders.Count == 0,
            "titanium_drill must not require Tier-2-mined materials: " + string.Join(", ", offenders));
    }

    /// <summary>#4827: the first titanium drill needs no trip to another world. Everything for its blueprint, the drill
    /// itself and the forge its plates come from is on the start world or at the ship's trade console — no nickel, which the
    /// start world does not have, and so no steel.</summary>
    [Fact]
    public void FirstTitaniumDrill_ComesFromTheStartWorldAndTheTradeConsole()
    {
        var start = _c.GetPlanet(new ServerConfig().StartPlanet)!;
        var veins = _c.Planets.Values.SelectMany(p => p.Ores).Select(o => o.Block).ToHashSet();
        var here = start.Ores.Select(o => o.Block).ToHashSet();
        Assert.DoesNotContain("nickel_ore", here); // the reason for the rule; a start world with nickel would make this test empty

        var makers = new Dictionary<string, string>(); // item -> where it comes from
        foreach (var b in _c.Blocks.Values.Where(b => b.MinToolTier <= 1 && (!veins.Contains(b.Key) || here.Contains(b.Key))))
        {
            foreach (var d in b.Drops)
            {
                makers.TryAdd(d.Item, "block " + b.Key);
            }
        }

        // Blocks somebody built (steel walls and the like) are no source: what a natural world lacks is out.
        string[] notHere = { "nickel_ore", "nickel_ingot", "steel" };
        foreach (string item in notHere)
        {
            makers.Remove(item);
        }

        // The console sells nickel ore since #4865, but the drill has to be built without it: nickel is left out here too.
        foreach (var offer in MarketCounters.Of(_c.Market, MarketCounters.ConsoleTheme)!.Sells.Where(o => !notHere.Contains(o.Item)))
        {
            makers.TryAdd(offer.Item, "trade console");
        }
        var drill = _c.Recipes["titanium_drill"];
        var wanted = drill.Inputs.Concat(_c.Blueprints[drill.RequiredBlueprint!].UnlockCost).Concat(_c.Recipes["forge"].Inputs)
            .Select(i => i.Item).Distinct();
        foreach (string item in wanted)
        {
            Assert.True(CanMake(item, makers, new HashSet<string>()), $"{item} is not to be had on '{start.Key}' or at the console");
        }
    }

    /// <summary>Whether the item is there, or a Hand / Workshop / Refinery recipe without a blueprint makes it of things that
    /// are — down the recipe tree, never through nickel or steel.</summary>
    private bool CanMake(string item, IReadOnlyDictionary<string, string> sources, HashSet<string> onTheWay)
    {
        if (sources.ContainsKey(item))
        {
            return true;
        }

        if (!onTheWay.Add(item))
        {
            return false;
        }

        bool made = _c.Recipes.Values.Any(r => r.Station is CraftingStation.Hand or CraftingStation.Workshop or CraftingStation.Refinery
            && string.IsNullOrEmpty(r.RequiredBlueprint) && r.Outputs.Any(o => o.Item == item)
            && r.Inputs.All(i => CanMake(i.Item, sources, onTheWay)));
        onTheWay.Remove(item);
        return made;
    }

    /// <summary>The fix must not orphan carbide — it still gates the advanced tools you build after the
    /// titanium_drill (those genuinely sit behind Tier-2 mining, so requiring carbide there is correct).</summary>
    [Fact]
    public void Carbide_StillGatesTheAdvancedTools()
    {
        bool consumed = _c.Recipes.Values.Any(r => r.Inputs.Any(i => i.Item == "carbide"));
        Assert.True(consumed, "carbide is now unused — it should still gate diamond_drill / mining_beam / terrain_blaster");
    }
}

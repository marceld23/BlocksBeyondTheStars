// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Horizon-2 material economy (#1106–#1108): reactor fuel is the one-time build cost of the big things,
/// every metal has at least three uses across at least two stations, and the interior-decor blocks worldgen
/// builds with are craftable. All three are content guards — the numbers are data, the shape is what's pinned.
/// </summary>
public sealed class MaterialEconomyTests
{
    private readonly GameContent _c = TestContent.Shared;

    /// <summary>The metals the roadmap's H2 target names — each ore family must matter past its first use.</summary>
    private static readonly string[] Metals =
    {
        "aluminium_ingot", "tin_ingot", "nickel_ingot", "cobalt_ingot", "platinum_ingot", "lead_ingot", "zinc_ingot",
        "tungsten_ingot", "lithium", "neodymium", "light_alloy", "biofuel", "magnet",
    };

    /// <summary>The worldgen-only interior blocks that became craftable (#1108). <c>data_cache</c> stays loot-only.</summary>
    private static readonly string[] Decor =
    {
        "light_white", "light_red", "light_green", "light_blue", "strip_light_cyan", "strip_light_warm", "force_field",
        "medbay_panel", "lab_panel", "cargo_floor", "engine_panel", "engine_nozzle", "factory_terminal",
        "factory_pipe", "machine_block",
        "cushion", "table_lamp", "floor_lamp", "ceiling_lamp", "wall_lamp", // #4335 / #4339: the furnishings
        "stove", "fridge", "wardrobe", "toilet", "sink", "bathtub", // #4340: kitchen, bath and wardrobe
        "neon_tube", "light_panel", "ring_lamp", "light_switch", "holo_computer", // #4583, #4586, #4587
    };

    /// <summary>Every place a material is consumed, tagged with the station that consumes it: recipe inputs
    /// (their crafting station), ship craft costs (the shipyard), module build costs (the module bay) and the vendors'
    /// buy lists (the market) unless <paramref name="withVendors"/> is false.</summary>
    private Dictionary<string, List<(string Where, string Station)>> Uses(bool withVendors = true)
    {
        var uses = new Dictionary<string, List<(string Where, string Station)>>();
        void Add(string item, string where, string station)
        {
            if (!uses.TryGetValue(item, out var list)) uses[item] = list = new List<(string Where, string Station)>();
            list.Add((where, station));
        }

        foreach (var r in _c.Recipes.Values)
        {
            foreach (var i in r.Inputs) Add(i.Item, r.Key, r.Station.ToString().ToLowerInvariant());
        }

        foreach (var s in _c.Ships.Values)
        {
            foreach (var i in s.CraftCost) Add(i.Item, "ship:" + s.Key, "shipyard");
        }

        foreach (var m in _c.ShipModules.Values)
        {
            foreach (var i in m.BuildCost) Add(i.Item, "module:" + m.Key, "module_bay");
        }

        // A vendor whose counter names a good in its buy list (not the general trader's "everything else") takes it for
        // credits — what the barter's "sell" deals at the market station were before #4240.
        foreach (var counter in withVendors ? _c.Market.Counters : new Dictionary<string, MarketCounter>())
        {
            foreach (var item in MarketCounters.BuyList(_c.Market, counter.Value).OrderBy(i => i, System.StringComparer.Ordinal))
            {
                if (MarketCounters.BuyShare(_c.Market, _c.MarketValues, counter.Key, item) > 0) Add(item, "sold:" + counter.Key, "market");
            }
        }

        return uses;
    }

    [Fact]
    public void EveryH2Metal_HasThreeUses_AcrossTwoStations()
    {
        var uses = Uses();
        var failures = new List<string>();
        foreach (var metal in Metals)
        {
            var list = uses.TryGetValue(metal, out var l) ? l : new List<(string Where, string Station)>();
            int stations = list.Select(u => u.Station).Distinct().Count();
            if (list.Count < 3 || stations < 2)
            {
                failures.Add($"{metal}: {list.Count} uses / {stations} stations ({string.Join(", ", list.Select(u => u.Where))})");
            }
        }

        Assert.True(failures.Count == 0, "H2 metals short of 3 uses across 2 stations:\n" + string.Join("\n", failures));
    }

    // ---------------------------------------------------------------- #1200: the generalised economy guard

    /// <summary>Everything an ore block drops (the raw resources a drill brings home).</summary>
    private HashSet<string> OreDrops()
        => _c.Blocks.Values.Where(b => b.Category == "ore").SelectMany(b => b.Drops).Select(d => d.Item).ToHashSet();

    /// <summary>Items a smelt produces: a recipe with ONE input that is an <c>*_ore</c> drop, at a real crafting
    /// station (the market trades for credits and has no recipe since #4240, the factory's raw-ore tier is the bulk
    /// shortcut — neither is a smelt),
    /// whose output is a material/component rather than a placeable or a consumable. That is the ingot/plate/wire
    /// set plus lithium, uranium, neodymium, sulfur and diamond — not carbon composite, seeds or a ladder.</summary>
    private HashSet<string> Smeltables()
    {
        var ores = OreDrops();
        return _c.Recipes.Values
            .Where(r => r.Station is not (CraftingStation.Market or CraftingStation.Factory)
                && r.Inputs.Count == 1 && r.Inputs[0].Item.EndsWith("_ore", System.StringComparison.Ordinal)
                && ores.Contains(r.Inputs[0].Item))
            .SelectMany(r => r.Outputs).Select(o => o.Item)
            .Where(o => !ores.Contains(o) && _c.GetItem(o) is { } item
                && item.Category is ItemCategory.Material or ItemCategory.Component
                && string.IsNullOrEmpty(item.PlacesBlock))
            .ToHashSet();
    }

    private static string Describe(List<(string Where, string Station)> list)
        => $"{list.Count} uses / {list.Select(u => u.Station).Distinct().Count()} stations ({string.Join(", ", list.Select(u => u.Where))})";

    /// <summary>No ore is a dead end: every raw drop feeds at least two recipes at two different stations, so a
    /// vein is never "mine it for the one smelt and forget it". Before #1200 eleven ores fed only their own smelt.</summary>
    [Fact]
    public void EveryOreDrop_HasTwoConsumers_AcrossTwoStations()
    {
        var uses = Uses();
        var failures = new List<string>();
        foreach (var ore in OreDrops().OrderBy(o => o))
        {
            var list = uses.TryGetValue(ore, out var l) ? l : new List<(string Where, string Station)>();
            if (list.Count < 2 || list.Select(u => u.Station).Distinct().Count() < 2)
            {
                failures.Add($"{ore}: {Describe(list)}");
            }
        }

        Assert.True(failures.Count == 0, "ore drops short of 2 consumers across 2 stations:\n" + string.Join("\n", failures));
    }

    /// <summary>Every smelted material matters past its first use: three consumers across two stations (the H2
    /// rule, now applied to the whole smelt set instead of a hand-picked list).</summary>
    [Fact]
    public void EverySmeltable_HasThreeUses_AcrossTwoStations()
    {
        var uses = Uses();
        var smeltables = Smeltables();
        Assert.True(smeltables.Count >= 15, "the smelt set looks wrong: " + string.Join(", ", smeltables.OrderBy(s => s)));

        var failures = new List<string>();
        foreach (var item in smeltables.OrderBy(s => s))
        {
            var list = uses.TryGetValue(item, out var l) ? l : new List<(string Where, string Station)>();
            if (list.Count < 3 || list.Select(u => u.Station).Distinct().Count() < 2)
            {
                failures.Add($"{item}: {Describe(list)}");
            }
        }

        Assert.True(failures.Count == 0, "smeltables short of 3 uses across 2 stations:\n" + string.Join("\n", failures));
    }

    /// <summary>A station with fewer than three recipes is scenery. The hand and the market are exempt (free
    /// crafting has its own rules; the market trades for credits and has no recipe at all, #4240). The campfire, algae tank and detoxifier were the last one-recipe
    /// stations until #1203 filled them — no station is exempt any more.</summary>
    [Fact]
    public void EveryCraftingStation_HasThreeRecipes()
    {
        var counts = _c.Recipes.Values.GroupBy(r => r.Station).ToDictionary(g => g.Key, g => g.Count());
        var failures = new List<string>();
        foreach (var station in System.Enum.GetValues<CraftingStation>())
        {
            if (station is CraftingStation.Hand or CraftingStation.Market)
            {
                continue;
            }

            int count = counts.TryGetValue(station, out var c) ? c : 0;
            const int minimum = 3;
            if (count < minimum)
            {
                failures.Add($"{station}: {count} recipes (wants {minimum})");
            }
        }

        Assert.True(failures.Count == 0, "stations short of recipes:\n" + string.Join("\n", failures));
    }

    /// <summary>Every material is consumed somewhere, and the only components nobody consumes are the END products
    /// on this list (worn gear, the ship's own gadgets, keys). A new material or component that lands here without a
    /// sink is a design gap, not a whitelist candidate.</summary>
    [Fact]
    public void EveryMaterial_IsConsumed_AndOnlyEndProductComponentsAreNot()
    {
        // Making things only: a vendor buying worn armour does not make it less of an end product.
        var uses = Uses(withVendors: false);
        foreach (var bp in _c.Blueprints.Values)
        {
            foreach (var i in bp.UnlockCost)
            {
                uses.TryAdd(i.Item, new List<(string Where, string Station)>());
            }
        }

        var deadMaterials = _c.Items.Values
            .Where(i => i.Category == ItemCategory.Material && !uses.ContainsKey(i.Key))
            .Select(i => i.Key).OrderBy(k => k).ToList();
        Assert.True(deadMaterials.Count == 0, "materials nobody consumes: " + string.Join(", ", deadMaterials));

        var endProducts = new[]
        {
            // #2995: the suit teleporter is no end product any more — the Quantum Teleporter is built from it.
            "ai_memory_fragment", "access_code", "quantum_teleporter", "oxygen_extractor", "stealth_suit", "armor_chest",
            "armor_legs", "helmet", "oxygen_tank_3", "suit_liner_3", "suit_lamp", "radar_scanner", "galaxy_radio",
            "climbing_claws", // #2192: the top climbing module (the gloves go into it)
            // #2294-#2297 the second suit tier (the boots are no end product any more: the spring boots take them, and the grav boots the spring boots, #4918).
            "titan_helmet", "titan_chest", "titan_legs", "titan_boots", "grav_boots", "suit_battery",
            "rocket_glider", // #4919: the jetpack and the glider go into it
            // #4531: bionics and cyberware — a tier II part is not made from the tier I one, so every part is an end product.
            "night_eyes_1", "night_eyes_2", "eagle_eyes_1", "eagle_eyes_2", "hyper_lung_1", "hyper_lung_2", "toxin_filter_1",
            "toxin_filter_2", "heat_skin_1", "cold_skin_1", "climate_skin_2", "reflex_booster_1", "reflex_booster_2",
            "synth_muscles_1", "synth_muscles_2", "cyber_legs_1", "cyber_legs_2",
            // #2201/#2204/#2206: used up in the bio lab, which computes its results and has no recipes to list them in.
            "bio_sample", "mineral_sample", "prep_coating",
            // #2633/#3341: an old station log and a G.D.S. log are read (inventory, Codex), never used up.
            "derelict_log", "gds_log",
            // #3035: a name tag is used up on a companion, which no recipe lists.
            "name_tag",
            // #4620: a door key is linked to a door and kept, never used up.
            "door_key",
            // #3099: the storage bag is carried and opened, never used up.
            "storage_bag",
            // #3290-#3292: the guardian armour, the robber disguise and the flower set are worn, never used up.
            "guardian_helmet", "guardian_chest", "guardian_legs", "guardian_boots", "robber_mask", "robber_jacket", "flower_wreath", "flower_bracelets",
            // #3337/#3339: the Ressaw diving suit and the Ressaw lamp are worn, never used up.
            "ressaw_helmet", "ressaw_suit", "ressaw_leggings", "ressaw_boots", "ressaw_lamp",
            // #4928/#4930: the Aquaris light stones and the Aquaris armour are worn, never used up.
            "aquaris_light", "aquaris_helmet", "aquaris_chest", "aquaris_legs", "aquaris_boots",
            // #4446: the DISTRU protective suit is worn, never used up.
            "distru_helmet", "distru_suit", "distru_leggings", "distru_boots",
            // #3352-#3354 the Sounders: the Song Discs are played in a Song Spindle and worn in the socket, the obsidian armour worn.
            "song_disc_beginning", "song_disc_builders", "song_disc_hearing", "song_disc_hunger", "song_disc_great_song",
            "song_disc_voices", "song_disc_calm", "song_disc_light", "song_disc", "obsidian_helmet", "obsidian_chest", "obsidian_legs", "obsidian_boots",
            // #3894: the crossing disc is worn in the socket; ECHO's memory core is a keepsake. The hacking chip was on this list
            // until #4925: a Language Memory takes one.
            "song_disc_crossing", "echo_memory_core",
            // #4925: handed to the woken Grand Technician (the server takes it, no recipe does).
            "language_memory",
            // #4249: a sign is put up on a wall or a block (the server takes it, no recipe does) and comes back when taken
            // down. A blank poster (#4145) too, but since #4584 the photo frame's recipe uses one as well.
            "sign",
            // #4258: and the holo sign, the same sign in light.
            "holo_sign",
            // #4337/#4338: the flat screen, the holo screen and the item frame — hung up, back when taken down.
            "flat_screen", "holo_screen", "item_frame",
            // #4584/#4585: hung on a wall by the server, and given back when they come down.
            "photo_frame", "pinboard",
            // #4504: the Guardian speeder plan teaches its blueprint when found or used (the server takes it, no recipe does).
            "guardian_speeder_plan",
        };
        var unconsumedComponents = _c.Items.Values
            .Where(i => i.Category == ItemCategory.Component && !uses.ContainsKey(i.Key))
            .Select(i => i.Key).OrderBy(k => k).ToList();
        Assert.Equal(endProducts.OrderBy(k => k), unconsumedComponents);
    }

    [Fact]
    public void RefineryVariants_OutYieldTheWorkshop_AndTheWorkshopFallbackStays()
    {
        // (refinery recipe, output) — the same alloy at the workshop must yield strictly less per craft of the
        // same metal input, and the workshop recipe must still exist (nothing gets gated behind the refinery).
        foreach (var (key, item, metal) in new[]
                 {
                     ("refine_bronze", "bronze", "tin_ingot"), ("refine_brass", "brass", "zinc_ingot"),
                     ("refine_steel", "steel", "nickel_ingot"), ("magnet_sintered", "magnet", "neodymium"),
                     ("refine_light_alloy", "light_alloy", "aluminium_ingot"),
                 })
        {
            var refined = _c.Recipes[key];
            Assert.Equal(CraftingStation.Refinery, refined.Station);
            var workshop = _c.Recipes.Values.Single(r => r.Station == CraftingStation.Workshop
                && r.Outputs.Any(o => o.Item == item) && r.Inputs.Any(i => i.Item == metal));
            double refinedPerMetal = (double)refined.Outputs.First(o => o.Item == item).Count / refined.Inputs.First(i => i.Item == metal).Count;
            double workshopPerMetal = (double)workshop.Outputs.First(o => o.Item == item).Count / workshop.Inputs.First(i => i.Item == metal).Count;
            Assert.True(refinedPerMetal > workshopPerMetal, $"{key} must out-yield {workshop.Key} per {metal}");
        }
    }

    private Dictionary<string, double> RawCostPerOutput(string outputItem, string[] recipeKeys)
    {
        var recipesByOutput = recipeKeys.Select(key => _c.Recipes[key])
            .ToDictionary(recipe => recipe.Outputs.Single().Item);
        var costs = new Dictionary<string, double>();

        void Expand(string item, double amount)
        {
            if (!recipesByOutput.TryGetValue(item, out var recipe))
            {
                costs[item] = costs.GetValueOrDefault(item) + amount;
                return;
            }

            double crafts = amount / recipe.Outputs.Single().Count;
            foreach (var input in recipe.Inputs)
            {
                Expand(input.Item, crafts * input.Count);
            }
        }

        Expand(outputItem, 1);
        return costs;
    }

    [Fact]
    public void FactoryRecipes_StayWithinTwiceTheirReferenceRawMaterialCost_OrAreExplicitlyExempt()
    {
        var referenceChains = new Dictionary<string, string[]>
        {
            // #2016: the six pre-#1200 outliers, each at 1.5× the refinery chain (metal panel 1.75×).
            ["factory_iron_plate"] = new[] { "iron_plate", "refine_iron" },
            ["factory_metal_panel"] = new[] { "metal_panel", "iron_plate", "refine_iron" },
            ["factory_steel"] = new[] { "refine_steel", "refine_iron", "nickel_ingot" },
            ["factory_cable"] = new[] { "cable", "refine_copper" },
            ["factory_carbon_composite"] = new[] { "carbon_composite" },
            ["factory_energy_cell"] = new[] { "energy_cell_1", "cable", "refine_copper", "carbon_composite" },
            ["factory_circuit_board"] = new[] { "circuit_board", "refine_gold", "refine_silver" },
            ["factory_polymer"] = new[] { "polymer", "carbon_composite", "sulfur" },
            ["factory_titanium_plate"] = new[] { "titanium_plate" },
            ["factory_light_alloy"] = new[] { "refine_light_alloy", "aluminium_ingot" },
            ["factory_bronze"] = new[] { "refine_bronze", "tin_ingot", "refine_copper" },
            ["factory_brass"] = new[] { "refine_brass", "zinc_ingot", "refine_copper" },
            ["factory_carbide"] = new[] { "carbide", "tungsten_ingot", "platinum_ingot" },
            ["factory_magnet"] = new[] { "magnet_sintered", "neodymium", "refine_iron" },
            ["factory_diamond"] = new[] { "diamond" },
            ["factory_reactor_fuel"] = new[] { "reactor_fuel", "uranium", "lead_ingot" },
            // #2067: Toxica-Maxima's factories wash tainted ore in bulk; the decontaminator's wash is the reference (2 + 1 carbon → 2).
            ["factory_clean_iron_ore"] = new[] { "clean_iron_ore" },
            ["factory_clean_copper_ore"] = new[] { "clean_copper_ore" },
            ["factory_clean_titanium_ore"] = new[] { "clean_titanium_ore" },
            ["factory_clean_diamond_ore"] = new[] { "clean_diamond_ore" },
        };
        // Diamond compression adds carbon as a catalyst; its diamond-ore cost is still directly comparable.
        var extraCatalysts = new Dictionary<string, string[]> { ["factory_diamond"] = new[] { "carbon" } };

        // These shortcuts use different raw-material families, so a like-for-like ratio does not exist.
        // (The pre-#1200 outliers that used to be exempt here were brought into the 2× bound by #2016.)
        var noComparableChain = new[] { "factory_glass", "factory_power_cell" };

        var factoryKeys = _c.Recipes.Values.Where(recipe => recipe.Station == CraftingStation.Factory)
            .Select(recipe => recipe.Key).OrderBy(key => key);
        var coveredKeys = referenceChains.Keys.Concat(noComparableChain).OrderBy(key => key);
        Assert.Equal(factoryKeys, coveredKeys);

        foreach (var (factoryKey, recipeKeys) in referenceChains)
        {
            var factory = _c.Recipes[factoryKey];
            var output = factory.Outputs.Single();
            var referenceCosts = RawCostPerOutput(output.Item, recipeKeys);
            var comparedInputs = factory.Inputs.Where(input => referenceCosts.ContainsKey(input.Item)).ToList();
            Assert.NotEmpty(comparedInputs);
            var unmatchedInputs = factory.Inputs.Where(input => !referenceCosts.ContainsKey(input.Item))
                .Select(input => input.Item).OrderBy(item => item);
            var allowedCatalysts = extraCatalysts.TryGetValue(factoryKey, out var catalysts)
                ? catalysts.OrderBy(item => item)
                : Enumerable.Empty<string>();
            Assert.Equal(allowedCatalysts, unmatchedInputs);

            foreach (var input in comparedInputs)
            {
                double factoryCost = (double)input.Count / output.Count;
                double referenceCost = referenceCosts[input.Item];
                Assert.True(factoryCost <= 2 * referenceCost,
                    $"{factoryKey} costs {factoryCost} {input.Item} per {output.Item}; reference chain costs {referenceCost}");
            }
        }
    }

    [Fact]
    public void ReactorFuel_IsAOneTimeBuildCost_OfAtLeastFourBigThings_AndNeverARecipeInput()
    {
        var uses = Uses();
        var sinks = uses.TryGetValue("reactor_fuel", out var l) ? l : new List<(string Where, string Station)>();
        // Capital ships and the jump generator / heavy cannon ignite their reactors once — build costs only.
        Assert.True(sinks.Count >= 4, "reactor_fuel sinks: " + string.Join(", ", sinks.Select(s => s.Where)));
        Assert.Contains(sinks, s => s.Where == "ship:thunderbolt");
        Assert.Contains(sinks, s => s.Where == "ship:hammerhead");
        Assert.Contains(sinks, s => s.Where == "ship:deathblock");
        Assert.Contains(sinks, s => s.Where == "module:jump_generator");
        // Decided (#1106, variant A): fuel is never a recurring consumable — no crafting recipe eats it.
        Assert.DoesNotContain(sinks, s => s.Station is not ("shipyard" or "module_bay"));
    }

    [Fact]
    public void DecorBlocks_HaveAnItem_ARecipe_AndDropThemselves()
    {
        foreach (var key in Decor)
        {
            var block = _c.GetBlock(key);
            Assert.NotNull(block);
            Assert.True(block!.Mineable, $"{key} must be mineable so a placed one can be taken back");
            Assert.Contains(block.Drops, d => d.Item == key);
            var item = _c.GetItem(key);
            Assert.True(item is not null && item.PlacesBlock == key, $"{key} needs an item that places it");
            Assert.Contains(_c.Recipes.Values, r => r.Outputs.Any(o => o.Item == key));
        }

        // The data cache is the deliberate exception: a loot block, never a build block.
        Assert.Null(_c.GetItem("data_cache"));
    }

    [Fact]
    public void DecorItems_AreNamedInBothLanguages()
    {
        var en = _c.CreateLocalizer(GameLocale.English);
        var de = _c.CreateLocalizer(GameLocale.German);
        foreach (var key in Decor)
        {
            Assert.True(en.Has($"item.{key}.name"), key);
            Assert.True(de.Has($"item.{key}.name"), key);
        }
    }

    /// <summary>The landmarks' building materials (#3483, and the #3498 blocks that shipped found-only): every one is
    /// made at the workbench, drops itself and is named in both languages. Dripstone is a found material and stays
    /// without a recipe.</summary>
    [Fact]
    public void LandmarkBuildingMaterials_AreMadeAtTheWorkbench_DripstoneIsFoundOnly()
    {
        var en = _c.CreateLocalizer(GameLocale.English);
        var de = _c.CreateLocalizer(GameLocale.German);
        foreach (var key in new[]
                 {
                     "travertine", "blackened_sandstone", "verdigris_copper", "burger_lettuce", "burger_tomato", "burger_bun_sesame",
                     "mine_track", "mine_cart", "burger_bun", "burger_patty", "burger_cheese",
                 })
        {
            var block = _c.GetBlock(key);
            Assert.True(block is not null && block.Mineable && block.Drops.Any(d => d.Item == key), $"{key} must drop itself");
            Assert.True(block!.Shapeable && block.Tintable, $"{key} must take a form and a dye like every cube material");
            Assert.Equal(key, _c.GetItem(key)?.PlacesBlock);
            Assert.Contains(_c.Recipes.Values, r => r.Station == CraftingStation.Workshop && r.Outputs.Any(o => o.Item == key));
            Assert.True(en.Has($"block.{key}.name") && de.Has($"block.{key}.name"), key);
        }

        Assert.DoesNotContain(_c.Recipes.Values, r => r.Station != CraftingStation.Market && r.Outputs.Any(o => o.Item == "dripstone"));
    }
}

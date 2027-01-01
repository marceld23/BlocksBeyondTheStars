// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Task 5 crafting/materials integrity: the recipe/material/tech graph must have no broken references, no
/// unobtainable inputs and no dead-end intermediates, every planet must be able to reach the key `cable`
/// component, and the new metals must mine + smelt + get used.
/// </summary>
public sealed class CraftingConsistencyTests
{
    private readonly GameContent _c = TestContent.Shared;

    /// <summary>Items a player can come by: block drops + recipe outputs + what vendors sell + a few creature drops.</summary>
    private HashSet<string> Obtainable()
    {
        // Runtime drops with no data-side source: fauna drops (procedural species), the toxic berries a toxic
        // flora species swaps in for its berries when broken (#1203 gives them a detoxifier sink), and the contaminated
        // meat of Toxica-Maxima's animals (#2069; the decontaminator washes it).
        var set = new HashSet<string> { "creature_meat", "toxic_gland", "toxic_berries", "toxic_meat" };
        foreach (var b in _c.Blocks.Values)
        {
            foreach (var d in b.Drops) set.Add(d.Item);
        }

        // #2038: a toxic species swaps ANY drop x for toxic_x when such an item exists (GameServer.ToxicCounterpart) —
        // the berries as before, and the four fruits of a toxic tree.
        foreach (var drop in set.ToList())
        {
            if (_c.GetItem("toxic_" + drop) != null) set.Add("toxic_" + drop);
        }

        foreach (var r in _c.Recipes.Values)
        {
            foreach (var o in r.Outputs) set.Add(o.Item);
        }

        // #4240: what a vendor sells for credits (data/market.json → counters.*.sells) — the trade source that replaced
        // the barter recipes' outputs.
        foreach (var offer in _c.Market.Counters.Values.SelectMany(c => c.Sells)) set.Add(offer.Item);

        // #3290/#3291: what a defeated enemy drops (data/enemies.json) — the guardian set's robot metal, the robbers' cloth.
        foreach (var e in _c.Enemies)
        {
            foreach (var tier in e.Tiers.Values)
            {
                foreach (var l in tier.Loot) set.Add(l.Item);
                foreach (var rare in tier.RareLoot) set.Add(rare.Item); // #3894: the hunter's hacking chip
            }
        }

        // #3894: code-granted — the sleeper of a guard post hands over his rusted Guardian plasma, the one ingredient of the
        // Guardian laser that no recipe or drop makes.
        set.Add("guardian_plasma_rusted");

        // #3294: code-granted — the finale's reward crate holds the robot core (GameServerGuardianReward), the hunter robot's
        // one ingredient that no recipe or drop makes.
        set.Add("robot_core");

        // #4534: code-granted — a defeated giant drops its memory core; the symbiosis core has a second recipe without one.
        set.Add("guardian_giant_core");

        // #3315/#3322: data-granted — door 24 of the Advent calendar (data/festival_calendars.json) holds the star bell
        // that calls Rudolpho; nothing crafts or drops it.
        foreach (var calendar in _c.FestivalCalendars)
        {
            foreach (var special in calendar.Specials)
            {
                foreach (var item in special.Items) set.Add(item.Item);
            }
        }

        return set;
    }

    /// <summary>Items consumed somewhere: recipe inputs + blueprint/module/ship build costs.</summary>
    private HashSet<string> Consumed()
    {
        var set = new HashSet<string>();
        foreach (var r in _c.Recipes.Values)
        {
            foreach (var i in r.Inputs) set.Add(i.Item);
        }

        foreach (var bp in _c.Blueprints.Values)
        {
            foreach (var i in bp.UnlockCost) set.Add(i.Item);
        }

        foreach (var m in _c.ShipModules.Values)
        {
            foreach (var i in m.BuildCost) set.Add(i.Item);
        }

        foreach (var s in _c.Ships.Values)
        {
            foreach (var i in s.CraftCost) set.Add(i.Item);
        }

        return set;
    }

    [Fact]
    public void EveryRecipeReference_IsARealItem()
    {
        var bad = new List<string>();
        foreach (var r in _c.Recipes.Values)
        {
            foreach (var ia in r.Inputs.Concat(r.Outputs))
            {
                if (_c.GetItem(ia.Item) is null)
                {
                    bad.Add($"{r.Key}:{ia.Item}");
                }
            }
        }

        Assert.True(bad.Count == 0, "recipe references to non-existent items: " + string.Join(", ", bad));
    }

    [Fact]
    public void EveryRecipeInput_IsObtainable()
    {
        var obtainable = Obtainable();
        var bad = _c.Recipes.Values
            .SelectMany(r => r.Inputs.Select(i => (r.Key, i.Item)))
            .Where(x => !obtainable.Contains(x.Item))
            .Select(x => $"{x.Key}:{x.Item}")
            .Distinct().ToList();

        Assert.True(bad.Count == 0, "recipe inputs with no source (not mined / dropped / crafted): " + string.Join(", ", bad));
    }

    [Fact]
    public void BlockDrops_AndItemPlacesBlock_AllResolve()
    {
        foreach (var b in _c.Blocks.Values)
        {
            foreach (var d in b.Drops)
            {
                Assert.True(_c.GetItem(d.Item) is not null, $"block {b.Key} drops missing item {d.Item}");
            }
        }

        foreach (var it in _c.Items.Values.Where(i => !string.IsNullOrEmpty(i.PlacesBlock)))
        {
            Assert.True(_c.GetBlock(it.PlacesBlock!) is not null, $"item {it.Key} places missing block {it.PlacesBlock}");
        }
    }

    [Fact]
    public void EveryPlanetWithOres_CanReachCable()
    {
        // cable = copper_wire (from copper_ore) + silicate, so a world must mine both to progress.
        foreach (var p in _c.Planets.Values.Where(p => p.Ores.Count > 0))
        {
            var ores = p.Ores.Select(o => o.Block).ToHashSet();
            // #2066: Toxica-Maxima's copper is tainted — the decontaminator (and the planet's factories) wash it into copper ore.
            Assert.True(ores.Contains("copper_ore") || ores.Contains("tainted_copper_ore"), $"planet {p.Key} has ores but no copper_ore → can't reach cable");
            Assert.True(ores.Contains("silicate"), $"planet {p.Key} has ores but no silicate → can't reach cable");
        }
    }

    [Fact]
    public void NewMetals_Mine_Smelt_AndGetUsed()
    {
        string[] ores =
        {
            "gold_ore", "silver_ore", "aluminium_ore", "tin_ore", "nickel_ore", "cobalt_ore", "lithium_ore",
            "uranium_ore", "platinum_ore", "lead_ore", "zinc_ore", "tungsten_ore", "sulfur_ore", "neodymium_ore",
        };
        var obtainable = Obtainable();
        foreach (var ore in ores)
        {
            Assert.True(_c.GetBlock(ore) is not null, $"{ore} should be a mineable block");
            Assert.True(obtainable.Contains(ore), $"{ore} should drop from its block");
        }

        // Every new refined material + alloy/component must be consumed somewhere (no dead-ends).
        string[] intermediates =
        {
            "gold_ingot", "silver_ingot", "aluminium_ingot", "tin_ingot", "nickel_ingot", "cobalt_ingot",
            "platinum_ingot", "lead_ingot", "zinc_ingot", "tungsten_ingot", "lithium", "uranium", "neodymium",
            "sulfur", "steel", "bronze", "brass", "circuit_board", "power_cell", "reactor_fuel", "carbide",
            "magnet", "light_alloy",
            // New tiers / functional sinks (Materialvielfalt): each must be made AND consumed somewhere.
            "diamond", "polymer", "biofuel", "bronze_gear", "brass_fitting",
            // The oil products (#2107): refined from oil and consumed by the drill / vehicle tier.
            "lubricant",
        };
        var consumed = Consumed();
        var deadEnds = intermediates.Where(m => !consumed.Contains(m)).ToList();
        Assert.True(deadEnds.Count == 0, "new materials never consumed (dead-ends): " + string.Join(", ", deadEnds));

        // And each is obtainable (has a recipe producing it).
        var unbuildable = intermediates.Where(m => !obtainable.Contains(m)).ToList();
        Assert.True(unbuildable.Count == 0, "new materials with no recipe to make them: " + string.Join(", ", unbuildable));
    }

    /// <summary>
    /// Guard against dead items: every defined item must be reachable in-game — mined/dropped, crafted, a
    /// fauna drop, granted in the starter kit, or dropped by structure loot. This is what would have caught
    /// the unobtainable plant_seed / crystal_seed (defined items with no source).
    /// </summary>
    [Fact]
    public void EveryItem_IsObtainable_OrIntentionallyGranted()
    {
        // Items handed out by code rather than a recipe/drop (so legitimately not in Obtainable()).
        // hand_scanner left this list with #798: it gained a rebuild recipe because the advanced
        // scanner consumes it as an upgrade input.
        var granted = new HashSet<string>
        {
            "basic_drill", "scrap_pistol", // starter hotbar kit
            "ai_memory_fragment",          // VEGA data-terminal structure loot
            "toxic_berries",               // runtime poison variant of a toxic flora's berries
            "spoiled_food", "derelict_log", // #2633: a derelict station's old supply crates (GameServerDerelictCrates)
            "gds_log",                     // #3341: a buried G.D.S. ruin's crates (GameServerGdsCaches)
            "guardian_giant_core",         // #3685: a defeated guardian giant's loot crate (one per fighter)
            // The bio lab (#2201–#2209): samples come with a harvest, everything else is made in the lab, which
            // computes its results from the samples and has no recipes.
            "bio_sample", "mineral_sample", "seedling",
            "prep_injector", "prep_gel", "prep_bar", "prep_capsule", "prep_coating",
            // #3352: the Sounders' Song Discs come from the story (the Singing Shrine, the relic caches' story loot, the sound
            // chambers, the alien flight recorder) and the relic caches' rare finds — handed out in code, not by a recipe.
            "song_disc", "song_disc_beginning", "song_disc_builders", "song_disc_hearing", "song_disc_hunger",
            "song_disc_great_song", "song_disc_voices",
            // #3894: ECHO's memory core is taken from the bridge of an escort cruiser's wreck — by the story, in code.
            "echo_memory_core",
            // #4214: the tuning garage's console has no source in survival ON PURPOSE. A city builds it, and the block drops
            // nothing: a console carried home would be a garage without a city, and setting it down again would roll its
            // four offers anew. The item is there for creative building and for admins.
            "tuning_console",
            // #4504: the Guardian speeder plan lies in the back-room chest of an old SPS garage (a landmark chest marker,
            // data/landmarks/sps_garage.json) — the only place it comes from.
            "guardian_speeder_plan",
        };

        var obtainable = Obtainable();
        var dead = _c.Items.Keys
            .Where(k => !obtainable.Contains(k) && !granted.Contains(k))
            .OrderBy(k => k)
            .ToList();

        Assert.True(dead.Count == 0, "items with no in-game source (dead items): " + string.Join(", ", dead));
    }

    [Fact]
    public void Seeds_AreCraftable()
    {
        // plant_seed / crystal_seed were dead (placeable but unobtainable); a hand recipe now sources them.
        // berry_seed (#627) joins them: sown from berries so a player can start their own greenhouse bed.
        // grain_seed / shroom_seed (#1204): the two further crops, sown the same way. Then the growth forms (generation 62).
        foreach (var seed in new[]
        {
            "plant_seed", "crystal_seed", "berry_seed", "grain_seed", "shroom_seed",
            "orb_seed", "tuft_seed", "ledgevine_cutting", "coral_fragment", "blossomvine_cutting",
        })
        {
            Assert.Contains(_c.Recipes.Values, r => r.Outputs.Any(o => o.Item == seed));
        }
    }

    /// <summary>
    /// #798: tiered devices are UPGRADES — the recipe consumes the previous tier, so the obsolete
    /// item never piles up as dead weight. Each consumed predecessor must itself be craftable
    /// (never a starter-kit-only item like basic_drill/scrap_pistol), or losing the upgraded item
    /// would strand the whole chain forever.
    /// </summary>
    [Fact]
    public void UpgradeRecipes_ConsumePredecessor_AndPredecessorIsCraftable()
    {
        var chains = new (string Upgrade, string Predecessor)[]
        {
            ("thermal_binoculars", "binoculars"),
            ("suit_liner_2", "suit_liner_1"),
            ("suit_liner_3", "suit_liner_2"),
            ("system_radio", "comm_radio"),
            ("galaxy_radio", "system_radio"),
            ("advanced_scanner", "hand_scanner"),
            ("oxygen_tank_2", "oxygen_tank_1"),
            ("oxygen_tank_3", "oxygen_tank_2"),
            ("vibro_knife", "machete"),
            ("plasma_sword", "vibro_knife"),
            ("guardian_sword", "vibro_knife"), // #3290: the red-bladed sibling of the plasma sword
            ("laser_pistol", "gauss_pistol"),
            ("plasma_blaster", "laser_pistol"),
            ("atom_blaster", "laser_pistol"), // #4446: the DISTRU-Corporation's green laser
            ("spring_boots", "boots"), // #2295
            ("grav_boots", "spring_boots"), // #4918
            ("rocket_glider", "jetpack"), ("rocket_glider", "glider"), // #4919
        };

        foreach (var (upgrade, predecessor) in chains)
        {
            // Crafting recipes only: an arms dealer may SELL a finished weapon (2026-09 professions) — buying it for
            // credits is the deliberate shortcut past the upgrade chain (data/market.json, not a recipe).
            var recipes = _c.Recipes.Values.Where(r => r.Station != BlocksBeyondTheStars.Shared.Definitions.CraftingStation.Market && r.Outputs.Any(o => o.Item == upgrade)).ToList();
            Assert.True(recipes.Count > 0, $"{upgrade} has no recipe");
            foreach (var r in recipes)
            {
                Assert.True(r.Inputs.Any(i => i.Item == predecessor && i.Count == 1),
                    $"upgrade recipe {r.Key} must consume 1x {predecessor}");
            }

            Assert.True(_c.Recipes.Values.Any(r => r.Outputs.Any(o => o.Item == predecessor)),
                $"{predecessor} is consumed by an upgrade but has no recipe of its own");
        }
    }

    [Fact]
    public void DeadStations_AreGone()
    {
        // Lab / MachineRoom were dead (no module, no recipe); ensure no recipe references them either.
        Assert.DoesNotContain(_c.Recipes.Values, r => r.Station.ToString() is "Lab" or "MachineRoom");
    }

    [Fact]
    public void BlueprintGraph_PrereqsResolve_NoCycles_CostsClimbAlongChains()
    {
        // Every prerequisite must be a real blueprint.
        var badRefs = _c.Blueprints.Values
            .SelectMany(bp => bp.Prerequisites.Select(pre => (bp.Key, pre)))
            .Where(x => _c.GetBlueprint(x.pre) is null)
            .Select(x => $"{x.Key}:{x.pre}")
            .ToList();
        Assert.True(badRefs.Count == 0, "blueprint prerequisites referencing non-existent blueprints: " + string.Join(", ", badRefs));

        // The prerequisite graph must be acyclic, or a chain could never be researched.
        var visiting = new HashSet<string>();
        var done = new HashSet<string>();
        bool HasCycle(string key)
        {
            if (done.Contains(key)) return false;
            if (!visiting.Add(key)) return true;
            bool cycle = _c.GetBlueprint(key) is { } bp && bp.Prerequisites.Any(HasCycle);
            visiting.Remove(key);
            done.Add(key);
            return cycle;
        }

        Assert.DoesNotContain(_c.Blueprints.Keys, k => HasCycle(k));

        // Research pacing (#767): every blueprint carries a knowledge cost, and a blueprint is never
        // cheaper than what it builds on — the ladder must climb along every prerequisite chain.
        var free = _c.Blueprints.Values.Where(bp => bp.KnowledgeCost <= 0).Select(bp => bp.Key).ToList();
        Assert.True(free.Count == 0, "blueprints without a knowledge cost: " + string.Join(", ", free));

        var inverted = _c.Blueprints.Values
            .SelectMany(bp => bp.Prerequisites.Select(pre => (Child: bp, Parent: _c.GetBlueprint(pre)!)))
            .Where(x => x.Child.KnowledgeCost < x.Parent.KnowledgeCost)
            .Select(x => $"{x.Child.Key}({x.Child.KnowledgeCost}) < {x.Parent.Key}({x.Parent.KnowledgeCost})")
            .ToList();
        Assert.True(inverted.Count == 0, "blueprints cheaper than their prerequisites: " + string.Join(", ", inverted));
    }
}

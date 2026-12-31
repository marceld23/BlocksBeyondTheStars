// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4867: the parts list behind "Now", VEGA's tips and the pinned card.</summary>
public sealed class GuidedPathPlannerTests
{
    private readonly GameContent _c = TestContent.Shared;

    private GuidedPathPlanner Planner => _c.PathPlanner;

    /// <summary>Every part comes after what it is made of, the target last.</summary>
    [Fact]
    public void TheTitaniumDrill_ListsItsPartsInMakingOrder()
    {
        var plan = Planner.ForTarget(PathTargets.Craft("titanium_drill"));

        var order = plan.Parts.Select(p => p.Item).ToList();
        Assert.Equal("titanium_drill", order[^1]);
        Assert.Equal(PathPartKind.Target, plan.Target!.Kind);
        Assert.True(order.IndexOf("iron_ingot") < order.IndexOf("iron_plate"));
        Assert.True(order.IndexOf("titanium_ingot") < order.IndexOf("titanium_plate") || !order.Contains("titanium_ingot"));
        Assert.Contains(plan.Materials, m => m.Item == "titanium_ore" && m.Need > 0);
        Assert.DoesNotContain(plan.Parts, p => p.Kind == PathPartKind.Material);
    }

    /// <summary>What two parts share is added up before it is rounded to whole crafts.</summary>
    [Fact]
    public void Needs_AreSummedBeforeRounding()
    {
        foreach (string module in new[] { "radar_array", "jump_generator" })
        {
            var plan = Planner.ForTarget(PathTargets.Module(module));
            foreach (var part in plan.Parts.Where(p => p.Kind == PathPartKind.Part))
            {
                int direct = _c.GetShipModule(module)!.BuildCost.Where(c => c.Item == part.Item).Sum(c => c.Count);
                int forOthers = plan.Parts.Where(p => p.Kind == PathPartKind.Part).Sum(user =>
                {
                    var recipe = _c.GetRecipe(user.Key)!;
                    int perCraft = recipe.Outputs.Single(o => o.Item == user.Item).Count;
                    return recipe.Inputs.Where(i => i.Item == part.Item).Sum(i => i.Count) * ((user.Need + perCraft - 1) / perCraft);
                });
                Assert.Equal(direct + forOthers, part.Need);
            }
        }
    }

    /// <summary>What the player has is taken off, and with it everything only that part would have needed.</summary>
    [Fact]
    public void WhatThePlayerHas_ShortensThePlan()
    {
        var bag = new Dictionary<string, int> { ["titanium_plate"] = 100, ["cable"] = 1 };
        var plan = Planner.ForTarget(PathTargets.Craft("titanium_drill"), 1, a => bag.GetValueOrDefault(a.Item));

        var plates = plan.Parts.Single(p => p.Item == "titanium_plate");
        Assert.Equal(0, plates.Missing);
        Assert.Equal(plates.Need, plates.Have); // never "100 of 4"
        Assert.DoesNotContain(plan.Materials, m => m.Item == "titanium_ore");
        var cable = plan.Parts.Single(p => p.Item == "cable");
        Assert.Equal(1, cable.Have);
        Assert.True(cable.Missing > 0);
    }

    /// <summary>An ingredient behind a blueprint of its own is one line: the player usually has it, and its parts would bury
    /// the plan.</summary>
    [Fact]
    public void EarlierGear_IsOneLine()
    {
        var plan = Planner.ForTarget(PathTargets.Craft("laser_pistol"));
        Assert.Equal(PathPartKind.Gear, plan.Parts.Single(p => p.Item == "gauss_pistol").Kind);
    }

    [Fact]
    public void ThePlan_NamesTheForgeForTheFirstPlate()
    {
        Assert.Contains(CraftingStation.Refinery, Planner.ForTarget(PathTargets.Craft("titanium_drill")).Stations);
        Assert.Empty(Planner.ForTarget(PathTargets.Craft("titanium_drill"), 1, _ => 1000).Stations); // nothing left to make but the drill
    }

    /// <summary>Every blueprint has a plan that ends, or opens only a function.</summary>
    [Fact]
    public void EveryBlueprint_HasAPlan()
    {
        foreach (var bp in _c.Blueprints.Values)
        {
            string? target = Planner.TargetOf(bp.Key);
            var unlocks = BlueprintUnlocks.For(_c, bp.Key);
            Assert.Equal(unlocks.Items.Count + unlocks.Modules.Count + unlocks.Ships.Count > 0, target is not null);
            if (target is null)
            {
                continue;
            }

            var plan = Planner.ForTarget(target);
            Assert.Equal(PathTargets.Parse(target).Key, plan.Target!.Key);
            Assert.True(plan.Parts.Count <= 20, $"{bp.Key}: {plan.Parts.Count} parts");
            Assert.Equal(plan.Parts.Count, plan.Parts.Select(p => p.Item + p.Group).Distinct().Count());
            Assert.All(plan.Parts.Concat(plan.Materials), p => Assert.True(p.Need > 0, bp.Key + ": " + p.Item));
        }
    }

    [Fact]
    public void AnUnknownTarget_IsAnEmptyPlan_NotAnError()
    {
        Assert.Same(GuidedPlan.Empty, Planner.ForTarget("craft:does_not_exist"));
        Assert.Same(GuidedPlan.Empty, Planner.ForTarget("dance:tango"));
        Assert.Same(GuidedPlan.Empty, Planner.ForTarget(""));
        Assert.Same(GuidedPlan.Empty, Planner.ForTarget(null));
    }

    /// <summary>The number of a target is what is still to do: what the player has was taken off before.</summary>
    [Fact]
    public void AFoundThing_IsAMaterial()
    {
        var plan = Planner.ForTarget(PathTargets.Item("neodymium_ore"), 2, _ => 1);
        var ore = Assert.Single(plan.Materials);
        Assert.Equal((2, 0, 2), (ore.Need, ore.Have, ore.Missing));
        Assert.Empty(plan.Parts);
    }

    /// <summary>A converter can turn other ore into titanium ore. Nobody who has to fetch ore is sent there.</summary>
    [Fact]
    public void Ore_IsDugUp_WhateverAConverterCanDo()
    {
        Assert.Contains(_c.Recipes.Values, r => r.Inputs.Count > 0 && r.Outputs.Exists(o => o.Item == "titanium_ore"));

        var plan = Planner.ForTarget(PathTargets.Item("titanium_ore"), 4);

        Assert.Null(Planner.RecipeFor("titanium_ore"));
        Assert.Empty(plan.Parts);
        Assert.Equal(4, Assert.Single(plan.Materials).Need);
    }

    /// <summary>Several targets are one plan: their needs add up before they are rounded to whole crafts, and what the player has
    /// is taken off once.</summary>
    [Fact]
    public void SeveralTargets_AreOnePlan_OutOfOneStock()
    {
        var drill = (PathTargets.Craft("titanium_drill"), 1);
        var radar = (PathTargets.Module("radar_array"), 1);
        int NeedOf(GuidedPlan plan, string item) => plan.Parts.Concat(plan.Materials).Where(p => p.Item == item).Sum(p => p.Need);

        var both = Planner.ForTargets(new (string?, int)[] { drill, radar, ("dance:tango", 1) });
        Assert.Equal(new[] { "titanium_drill", "radar_array" }, both.Parts.Where(p => p.Kind == PathPartKind.Target).Select(p => p.Key));
        Assert.Equal(PathPartKind.Target, both.Parts[^2].Kind);
        Assert.Equal(NeedOf(Planner.ForTarget(drill.Item1), "cable") + NeedOf(Planner.ForTarget(radar.Item1), "cable"), NeedOf(both, "cable"));

        int cables = NeedOf(both, "cable");
        var some = Planner.ForTargets(new (string?, int)[] { drill, radar }, a => a.Item == "cable" ? cables - 1 : 0);
        Assert.Equal(1, some.Parts.Single(p => p.Item == "cable").Missing);

        // Five ore still to find: the two the player has are counted there already, so the plate's ore comes on top.
        var ore = Planner.ForTargets(new (string?, int)[] { (PathTargets.Item("iron_ore"), 5), (PathTargets.Item("iron_plate"), 1) }, a => a.Item == "iron_ore" ? 2 : 0);
        Assert.Equal(5 + NeedOf(Planner.ForTarget(PathTargets.Item("iron_plate")), "iron_ore"), ore.Materials.Single(m => m.Item == "iron_ore").Missing);
        Assert.Same(GuidedPlan.Empty, Planner.ForTargets(System.Array.Empty<(string?, int)>()));
    }

    [Fact]
    public void Runs_BecomePieces_OnlyForARecipe()
    {
        int perRun = _c.GetRecipe("copper_wire")!.Outputs.Single().Count;
        Assert.True(perRun > 1);
        Assert.Equal(3 * perRun, Planner.PiecesOf(PathTargets.Craft("copper_wire"), 3));
        Assert.Equal(3, Planner.PiecesOf(PathTargets.Item("copper_wire"), 3));
        Assert.Equal(1, Planner.PiecesOf(PathTargets.Module("radar_array"), 0));
        Assert.Equal(2, Planner.PiecesOf("craft:does_not_exist", 2));
    }
}

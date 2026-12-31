// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4869: the pages "My path", "Build" and "Later" over the real content. The rule that matters most: together they are the
/// page "All" — sorting must never lose a card.
/// </summary>
public sealed class GuidedMenuTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly MenuTab[] Tabs = { MenuTab.Crafting, MenuTab.Tech, MenuTab.Ship };

    /// <summary>A player at the start of a section, with the lists the server sends for it.</summary>
    private static GuidedPathState At(string section, params NetPathOrder[] orders)
    {
        var path = Content.GuidedPath;
        int at = path.Sections.FindIndex(s => s.Id == section);
        return new GuidedPathState
        {
            Available = true,
            Guided = true,
            Section = section,
            Orders = orders,
            Helpful = at < 0 ? Array.Empty<string>() : path.Sections[at].Gear.Select(PathTargets.Research).ToArray(),
            Earlier = path.Sections.Take(Math.Max(0, at)).SelectMany(s => s.Gear).Select(PathTargets.Research).ToArray(),
        };
    }

    private static NetPathOrder Order(string step, params string[] targets) => new()
    {
        PackId = "vega_protocol",
        ChapterId = "c",
        StepId = step,
        TextKey = "step." + step,
        Targets = targets,
        Counts = targets.Select(_ => 1).ToArray(),
    };

    private static PathMenuInput Player(GuidedPathState state, string[]? known = null, (string Item, int Count)[]? has = null,
        string[]? modules = null, string[]? ships = null, Func<CraftingStation, bool>? station = null)
    {
        var researched = new HashSet<string>(known ?? Array.Empty<string>());
        var backpack = (has ?? Array.Empty<(string, int)>()).Select((h, i) => new NetItemStack { Slot = i, Item = h.Item1, Count = h.Item2 }).ToArray();
        var gate = new CraftGateInput(Content, false, researched, backpack, Array.Empty<NetItemStack>(), Array.Empty<NetItemStack>(), false, 36, 0,
            _ => true, station ?? (_ => true));
        return new PathMenuInput(state, Content, gate, b => HiddenBlueprints.IsShown(b, researched, Array.Empty<string>()))
        {
            FittedModules = modules ?? Array.Empty<string>(),
            OwnedShips = ships ?? Array.Empty<string>(),
        };
    }

    private static List<PathCard> CardsOf(MenuTab tab, string page, PathMenuInput input)
        => GuidedMenu.Groups(tab, page, input).SelectMany(g => g.Cards).ToList();

    /// <summary>What the page "All" of a tab lists.</summary>
    private static HashSet<string> AllOf(MenuTab tab, PathMenuInput input) => (tab switch
    {
        MenuTab.Crafting => Content.Recipes.Values
            .Where(r => r.Outputs.Count > 0 && HiddenBlueprints.IsRecipeShown(r, Content, input.Gate.UnlockedBlueprints, Array.Empty<string>()))
            .Select(r => "Recipe/" + r.Key),
        MenuTab.Tech => Content.Blueprints.Values.Where(input.Shown).Select(b => "Blueprint/" + b.Key),
        _ => Content.ShipModules.Values.Where(m => !m.Mandatory && (!m.BuiltIn || input.FittedModules.Contains(m.Key))).Select(m => "Module/" + m.Key)
            .Concat(Content.Ships.Values.Where(s => !string.IsNullOrEmpty(s.RequiredBlueprint)).Select(s => "Ship/" + s.Key)),
    }).ToHashSet();

    private static void AssertNothingIsLost(PathMenuInput input)
    {
        foreach (var tab in Tabs)
        {
            var cards = GuidedMenu.Pages.SelectMany(p => CardsOf(tab, p, input)).Select(c => c.Kind + "/" + c.Key).ToList();
            Assert.Equal(cards.Count, cards.Distinct().Count());
            Assert.True(AllOf(tab, input).SetEquals(cards), tab + " in " + input.State.Section);
        }
    }

    [Fact]
    public void ThePages_TogetherAreAll_InEverySection()
    {
        foreach (var section in Content.GuidedPath.Sections)
        {
            var orders = new[] { Order("a", PathTargets.Module("radar_array"), PathTargets.Item("titanium_plate")), Order("b", PathTargets.Ship("star_dart")) };
            AssertNothingIsLost(Player(At(section.Id, orders)));
            AssertNothingIsLost(Player(At(section.Id), known: section.Gear.Concat(section.Gifts).ToArray(), modules: new[] { "radar_array" },
                has: new[] { ("oxygen_tank_2", 1), ("iron_plate", 500) }));
        }

        var done = At("after");
        done.QuestsThrough = Content.GuidedPath.Quests.Select(q => q.Id).ToArray();
        AssertNothingIsLost(Player(done));
        AssertNothingIsLost(Player(done, known: Content.Blueprints.Values.Where(b => string.IsNullOrEmpty(b.HiddenUntil)).Select(b => b.Key).ToArray()));
        AssertNothingIsLost(Player(At("a_section_of_tomorrow", Order("a", "sing:a_song", "craft:no_such_recipe"))));
    }

    [Fact]
    public void Now_StaysShort_WhateverTheSection()
    {
        foreach (var section in Content.GuidedPath.Sections)
        {
            var input = Player(At(section.Id, Order("a", PathTargets.Module("radar_array")), Order("b", PathTargets.Ship("star_dart"))));
            foreach (var tab in Tabs)
            {
                int open = GuidedMenu.Groups(tab, GuidedMenuPages.Now, input).Where(g => g.OpenByDefault).Sum(g => g.Cards.Count);
                Assert.InRange(open, 0, 25);
            }
        }
    }

    [Fact]
    public void ATarget_ComesFirst_ThenWhatIsMissing_InMakingOrder_WithTheAmounts()
    {
        var input = Player(At("ch5", Order("radar", PathTargets.Module("radar_array"))), known: new[] { "radar_array" }, has: new[] { ("titanium_ore", 3) });
        var plan = Content.PathPlanner.ForTarget(PathTargets.Module("radar_array"), 1, a => CraftGate.Owned(a, input.Gate));

        var now = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input)[0];
        Assert.Equal(plan.Parts.Where(p => p.Kind != PathPartKind.Target && p.Missing > 0).Select(p => (p.Key, p.Need, p.Have)),
            now.Cards.Select(c => (c.Key, c.Need, c.Have)));
        Assert.Equal(plan.Materials.Where(p => p.Missing > 0).Select(p => p.Item).OrderBy(i => i), now.Collect.Select(p => p.Item).OrderBy(i => i));

        var module = Assert.Single(GuidedMenu.Groups(MenuTab.Ship, GuidedMenuPages.Now, input)[0].Cards);
        Assert.True(module.IsTarget);
        Assert.Equal("radar_array", module.Key);
    }

    [Fact]
    public void WhatThePlayerHasEnoughOf_IsFoldedAway()
    {
        var needed = Content.PathPlanner.ForTarget(PathTargets.Module("radar_array")).Parts.Where(p => p.Kind != PathPartKind.Target).ToList();
        var input = Player(At("ch5", Order("radar", PathTargets.Module("radar_array"))), known: new[] { "radar_array" },
            has: needed.Select(p => (p.Item, p.Need)).ToArray());

        var groups = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input);
        Assert.Empty(groups[0].Cards);
        Assert.Empty(groups[0].Collect);
        var enough = Assert.Single(groups, g => g.Kind == PathGroupKind.Enough);
        Assert.False(enough.OpenByDefault);
        Assert.NotEmpty(enough.Cards);
        Assert.All(enough.Cards, c => Assert.Equal(c.Need, c.Have));
    }

    [Fact]
    public void AMissingBlueprint_ComesBeforeEverything_WithTheOnesItBuildsOn()
    {
        var chained = Content.ShipModules.Values.First(m => !m.Mandatory && !m.BuiltIn && Content.GetBlueprint(m.RequiredBlueprint ?? string.Empty)
            is { Prerequisites.Count: > 0, HiddenUntil: null or "" });
        var input = Player(At("ch4", Order("a", PathTargets.Module(chained.Key))));

        var cards = GuidedMenu.Groups(MenuTab.Tech, GuidedMenuPages.Now, input)[0].Cards;
        Assert.Equal(chained.RequiredBlueprint, cards[^1].Key);
        foreach (var (card, i) in cards.Select((c, i) => (c, i)))
        {
            Assert.All(Content.GetBlueprint(card.Key)!.Prerequisites, p => Assert.InRange(cards.ToList().FindIndex(c => c.Key == p), 0, i - 1));
        }

        Assert.Equal((MenuTab.Tech, cards[0].Key), (GuidedMenu.NextPlace(input)!.Tab, GuidedMenu.NextPlace(input)!.Key));
    }

    [Fact]
    public void TheWayGoesOn_FromTheBlueprintOverThePartsToTheShip()
    {
        var state = At("ch5", Order("radar", PathTargets.Module("radar_array")));
        var parts = Content.PathPlanner.ForTarget(PathTargets.Module("radar_array")).Parts.Where(p => p.Kind != PathPartKind.Target).ToList();
        var all = parts.Select(p => (p.Item, p.Need)).ToArray();
        string[] known = parts.Where(p => p.Kind == PathPartKind.Gear).Select(p => Content.GetRecipe(p.Key)!.RequiredBlueprint!)
            .Append("radar_array").ToArray();

        Assert.Equal(MenuTab.Tech, GuidedMenu.NextPlace(Player(state))!.Tab);
        var make = GuidedMenu.NextPlace(Player(state, known: known))!;
        Assert.Equal((MenuTab.Crafting, PathCardKind.Recipe, parts[0].Key), (make.Tab, make.Kind, make.Key));
        var build = GuidedMenu.NextPlace(Player(state, known: known, has: all))!;
        Assert.Equal((MenuTab.Ship, PathCardKind.Module, "radar_array"), (build.Tab, build.Kind, build.Key));
        Assert.Null(GuidedMenu.NextPlace(Player(At("ch5"))));
        Assert.Null(GuidedMenu.NextPlace(Player(At("ch5", Order("find", PathTargets.Item("iron_ore"))))));
    }

    /// <summary>Iron ore can be won back in the detoxifier as well: still it is something to dig up, not to research.</summary>
    [Fact]
    public void Ore_IsCollected_NotResearched()
    {
        var order = Order("find", PathTargets.Item("iron_ore"));
        order.Counts[0] = 5;
        var input = Player(At("ch3", order), has: new[] { ("iron_ore", 2) });

        var now = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input)[0];
        Assert.Empty(now.Cards);
        Assert.Equal(("iron_ore", 5), (Assert.Single(now.Collect).Item, now.Collect[0].Missing)); // the count is what is still to do
        Assert.Empty(GuidedMenu.Groups(MenuTab.Tech, GuidedMenuPages.Now, input)[0].Cards);
        Assert.False(GuidedMenu.Asks("detoxifier", input.State, Content));
    }

    /// <summary>The first job of the crystal workshop asks for three things, and all three take a crystal.</summary>
    [Fact]
    public void SeveralTargetsOfAStep_ShareOneStock_AndTheirNeedsAddUp()
    {
        var job = Content.GuidedPath.Quests.SelectMany(q => q.Orders).First(o => o.Mission == "crystal_workshop_1");
        int Takes(string item) => job.Build.Sum(b => Content.GetRecipe(b)!.Inputs.Where(i => i.Item == item).Sum(i => i.Count));
        Assert.Equal((3, 3), (Takes("crystal"), Takes("glass")));

        var state = At("ch4", Order("job", job.Build.Select(PathTargets.Craft).ToArray()));
        var now = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, Player(state, known: new[] { "crystal_conduit" }, has: new[] { ("crystal", 1), ("glass", 1) }))[0];

        Assert.Equal(job.Build, now.Cards.Take(job.Build.Count).Select(c => c.Key)); // the things themselves first, then their parts
        Assert.All(now.Cards.Skip(job.Build.Count), c => Assert.False(c.IsTarget));
        Assert.Equal((3, 1), now.Collect.Where(p => p.Item == "crystal").Select(p => (p.Need, p.Have)).Single());
        var glass = now.Collect.Where(p => p.Item == "glass").Select(p => (p.Need, p.Have))
            .Concat(now.Cards.Where(c => !c.IsTarget && Content.GetRecipe(c.Key)!.Outputs[0].Item == "glass").Select(c => (c.Need, c.Have)));
        Assert.Equal((3, 1), Assert.Single(glass));
    }

    /// <summary>On foot the server sends no hold; the page counts it as the server does.</summary>
    [Fact]
    public void OnFoot_TheHoldCounts_ForAmountsAndForWhatThePlayerHas()
    {
        var cost = Content.GetShipModule("radar_array")!.BuildCost;
        var input = Player(At("training", Order("radar", PathTargets.Module("radar_array"))), known: new[] { "radar_array" });
        Assert.NotEmpty(GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input)[0].Cards);

        input.Hold = cost.Select(c => new NetItemStack { Item = c.Item, Count = c.Count }).Append(new NetItemStack { Item = "oxygen_tank_1", Count = 1 }).ToArray();
        var groups = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input);

        Assert.Empty(groups[0].Cards);
        Assert.Empty(groups[0].Collect);
        Assert.DoesNotContain(groups.Where(g => g.Kind == PathGroupKind.Helpful).SelectMany(g => g.Cards), c => c.Key == "oxygen_tank_1");
        Assert.Equal(MenuTab.Ship, GuidedMenu.NextPlace(input)!.Tab);
        Assert.Equal(0, CraftGate.Owned(cost[0].Item, input.Gate)); // the badges and the craft button still follow the live list
    }

    [Fact]
    public void AModuleTheShipHasNoUseFor_IsNotSuggested_ButNotLostEither()
    {
        var state = At("ch5");
        state.QuestsThrough = new[] { "ship" };
        string[] known = { "ai_core_mk2", "ai_core_mk3", "planet_scanner", "afterburner" };
        string[] Yard(PathMenuInput input) => GuidedMenu.Groups(MenuTab.Ship, GuidedMenuPages.Now, input)
            .Where(g => g.Key == "theme:shipyard").SelectMany(g => g.Cards).Select(c => c.Key).ToArray();

        Assert.Superset(new HashSet<string> { "ai_core_mk2", "planet_scanner", "afterburner" }, Yard(Player(state, known: known)).ToHashSet());

        var better = Player(state, known: known, modules: new[] { "ai_core_mk3", "guardian_scanner" });
        better.NoBoost = true;
        Assert.Empty(Yard(better).Intersect(new[] { "ai_core_mk2", "planet_scanner", "afterburner" }));
        AssertNothingIsLost(better);

        // Without its blueprint it is no "Build" card only because the ship carries a better one.
        Assert.DoesNotContain(CardsOf(MenuTab.Ship, GuidedMenuPages.Build, Player(state, modules: new[] { "guardian_scanner" })), c => c.Key == "planet_scanner");
    }

    [Fact]
    public void AStationOutOfReach_IsNamed()
    {
        var recipe = Content.Recipes.Values.First(r => r.Station == CraftingStation.Refinery && string.IsNullOrEmpty(r.RequiredBlueprint));
        var state = At("ch3", Order("a", PathTargets.Craft(recipe.Key)));

        Assert.Contains(CraftingStation.Refinery,
            GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, Player(state, station: s => s != CraftingStation.Refinery))[0].Stations);
        Assert.Empty(GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, Player(state))[0].Stations);
    }

    /// <summary>A <c>craft:</c> target counts runs; the plan has to be for what they make.</summary>
    [Fact]
    public void RunsOfARecipe_NeedTheMaterialOfAllTheirPieces()
    {
        var bulk = Content.Recipes.Values.First(r => r.Outputs is [{ Count: > 1 }] && r.Inputs.Count == 1 && string.IsNullOrEmpty(r.RequiredBlueprint)
            && Content.Sources.IsRaw(r.Inputs[0].Item) && r.Station is CraftingStation.Hand or CraftingStation.Workshop);
        var order = Order("a", PathTargets.Craft(bulk.Key));
        order.Counts[0] = 3;

        var now = GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, Player(At("ch3", order)))[0];
        Assert.Equal(3, now.Cards[0].Need);
        Assert.Equal(3 * bulk.Inputs[0].Count, Assert.Single(now.Collect).Need);
    }

    [Fact]
    public void TheLineShows_EvenWhenItAsksForNothingHere_AndHelpUnfoldsThen()
    {
        var groups = GuidedMenu.Groups(MenuTab.Tech, GuidedMenuPages.Now, Player(At("ch3", Order("walk"), Order("talk"))));

        var line = Assert.Single(groups, g => g.Kind == PathGroupKind.Now);
        Assert.Equal("step.walk", line.Order!.TextKey);
        Assert.Empty(line.Cards);
        Assert.True(Assert.Single(groups, g => g.Kind == PathGroupKind.Helpful).OpenByDefault);
        Assert.False(Assert.Single(groups, g => g.Kind == PathGroupKind.Earlier).OpenByDefault);

        var busy = GuidedMenu.Groups(MenuTab.Tech, GuidedMenuPages.Now, Player(At("ch3", Order("radar", PathTargets.Module("radar_array")))));
        Assert.False(Assert.Single(busy, g => g.Kind == PathGroupKind.Helpful).OpenByDefault);
    }

    [Fact]
    public void Helpful_LeavesOut_WhatThePlayerHasOrOutgrew_AndWhatWaitsForSomethingElse()
    {
        string[] Helpful(PathMenuInput input) => GuidedMenu.Groups(MenuTab.Crafting, GuidedMenuPages.Now, input)
            .Where(g => g.Kind == PathGroupKind.Helpful).SelectMany(g => g.Cards).Select(c => c.Key).ToArray();

        Assert.Contains("oxygen_tank_1", Helpful(Player(At("training"))));
        Assert.DoesNotContain("oxygen_tank_1", Helpful(Player(At("training"), has: new[] { ("oxygen_tank_1", 1) })));
        Assert.DoesNotContain("oxygen_tank_1", Helpful(Player(At("training"), has: new[] { ("oxygen_tank_2", 1) })));

        string[] Blueprints(string[] known) => GuidedMenu.Groups(MenuTab.Tech, GuidedMenuPages.Now, Player(At("ch6"), known: known))
            .Where(g => g.Kind == PathGroupKind.Helpful).SelectMany(g => g.Cards).Select(c => c.Key).ToArray();
        Assert.DoesNotContain("ion_pulse", Blueprints(Array.Empty<string>()));
        Assert.Contains("ion_pulse", Blueprints(new[] { "crystal_conduit" }));
    }

    [Fact]
    public void Later_SaysWhy_AndFromHowMuchKnowledgeOn()
    {
        var reasons = GuidedMenu.Reasons(Player(At("ch1")));

        Assert.Equal((PathReasonKind.ComesInChapter, 2), (reasons("titanium_drill")!.Kind, reasons("titanium_drill")!.Chapter));
        Assert.Equal((PathReasonKind.HelpsFromChapter, 3), (reasons("armor_chest")!.Kind, reasons("armor_chest")!.Chapter));
        Assert.Equal(PathReasonKind.ComesWith, reasons("ship_star_dart")!.Kind);
        Assert.Equal((PathReasonKind.BelongsTo, "path.theme.shipyard"), (reasons("ship_scout")!.Kind, reasons("ship_scout")!.NameKey));
        Assert.Null(reasons(null));
        Assert.Null(reasons("helmet")); // the section's own gear
        Assert.Null(GuidedMenu.Reasons(Player(At("ch1"), known: new[] { "titanium_drill" }))("titanium_drill"));

        foreach (var blueprint in Content.Blueprints.Values.Where(b => reasons(b.Key) != null))
        {
            Assert.InRange(reasons(blueprint.Key)!.Knowledge, blueprint.KnowledgeCost, int.MaxValue);
            Assert.All(blueprint.Prerequisites.Where(p => reasons(p) != null),
                p => Assert.InRange(reasons(blueprint.Key)!.Knowledge, reasons(p)!.Knowledge, int.MaxValue));
        }
    }

    [Fact]
    public void AKnownBlueprint_IsNeverLater_AndACardUnderLaterAlwaysHasItsReason()
    {
        string[] known = Content.Blueprints.Values.Where(b => string.IsNullOrEmpty(b.HiddenUntil)).Select(b => b.Key).Where((_, i) => i % 3 == 0).ToArray();
        var input = Player(At("ch2"), known: known);

        Assert.DoesNotContain(CardsOf(MenuTab.Tech, GuidedMenuPages.Later, input), c => known.Contains(c.Key));
        foreach (var tab in Tabs)
        {
            Assert.All(CardsOf(tab, GuidedMenuPages.Later, input), c => Assert.NotNull(c.Reason));
            Assert.All(CardsOf(tab, GuidedMenuPages.Build, input), c => Assert.Null(c.Reason));
        }
    }

    [Fact]
    public void AFinishedProject_OpensItsTheme()
    {
        var state = At("ch5");
        Assert.DoesNotContain(GuidedMenu.Groups(MenuTab.Ship, GuidedMenuPages.Now, Player(state)), g => g.Key == "theme:shipyard");

        state.QuestsThrough = new[] { "ship" };
        var yard = Assert.Single(GuidedMenu.Groups(MenuTab.Ship, GuidedMenuPages.Now, Player(state)), g => g.Key == "theme:shipyard");
        Assert.False(yard.OpenByDefault);
        Assert.Null(GuidedMenu.Reasons(Player(state))("ship_scout"));

        // The project is over and did not bring the ship: it only takes research now.
        Assert.Equal(PathReasonKind.None, GuidedMenu.Reasons(Player(state))("ship_star_dart")!.Kind);
    }

    [Fact]
    public void ASectionOfANewerServer_PromisesNoChapter()
    {
        var input = Player(At("a_section_of_tomorrow"));

        Assert.DoesNotContain(CardsOf(MenuTab.Tech, GuidedMenuPages.Later, input),
            c => c.Reason!.Kind is PathReasonKind.ComesInChapter or PathReasonKind.HelpsFromChapter);
    }

    [Fact]
    public void WhatTheStepNeeds_AndTheGear_Announce_ButOnlyTheStepAsks()
    {
        var state = At("ch3", Order("radar", PathTargets.Module("radar_array")));

        Assert.True(GuidedMenu.Asks("radar_array", state, Content));
        Assert.True(GuidedMenu.Announces("radar_array", state, Content));
        Assert.All(Content.GetBlueprint("radar_array")!.Prerequisites, p => Assert.True(GuidedMenu.Asks(p, state, Content)));
        Assert.True(GuidedMenu.Announces("terrain_scanner", state, Content));
        Assert.False(GuidedMenu.Asks("terrain_scanner", state, Content));
        Assert.False(GuidedMenu.Announces("matter_forge", state, Content));

        state.Guided = false;
        Assert.True(GuidedMenu.Asks("matter_forge", state, Content));
        Assert.True(GuidedMenu.Announces("matter_forge", null, Content));
    }

    [Fact]
    public void TheStepKey_ChangesWithTheStep_ButNotWithTheNextGoal()
    {
        Assert.Equal(string.Empty, GuidedMenu.StepKey(new GuidedPathState { Orders = new[] { Order("a") } }));
        Assert.NotEqual(GuidedMenu.StepKey(At("ch1", Order("a"))), GuidedMenu.StepKey(At("ch1", Order("b"))));

        var goal = Order(string.Empty);
        var other = Order(string.Empty);
        other.TextKey = "another";
        Assert.Equal(GuidedMenu.StepKey(At("ch1", goal)), GuidedMenu.StepKey(At("ch1", other)));
        Assert.NotEqual(string.Empty, GuidedMenu.StepKey(At("ch1")));
    }

    /// <summary>Every heading and reason the model can name exists in both languages.</summary>
    [Fact]
    public void EveryTitleAndReason_HasItsText()
    {
        var keys = new HashSet<string>(Tabs.SelectMany(t => GuidedMenu.Pages.Select(p => GuidedMenu.PageNameKey(t, p))));
        foreach (var section in Content.GuidedPath.Sections)
        {
            var input = Player(At(section.Id, Order("a", PathTargets.Module("radar_array")), Order("b", PathTargets.Ship("star_dart"))),
                has: new[] { ("iron_plate", 999) });
            foreach (var group in Tabs.SelectMany(t => GuidedMenu.Pages.SelectMany(p => GuidedMenu.Groups(t, p, input))))
            {
                keys.Add(group.TitleKey);
                keys.UnionWith(group.Cards.Select(c => c.Reason?.NameKey ?? string.Empty).Where(k => k.Length > 0));
            }
        }

        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var text = Content.CreateLocalizer(locale); // with the stories' own tables: a project bears its chapter's title
            Assert.Empty(keys.Where(k => !text.Has(k)));
        }
    }
}

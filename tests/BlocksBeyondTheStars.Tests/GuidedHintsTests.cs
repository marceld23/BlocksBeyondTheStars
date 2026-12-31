// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4871: for a guided player VEGA's tips, her course offers and the next goal stay on the path; for everybody else they
/// are what they were. The players here are in the training: its gear is the first section of <c>data/guided_path.json</c>.</summary>
public sealed class GuidedHintsTests : IDisposable
{
    private const string T = SvGameServer.OfficialTutorialPackId;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guided_hints_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    /// <summary>The real server with the running steps' targets set by the test. Everything else goes to the server.</summary>
    internal class HostWithTargets : DispatchProxy
    {
        internal SvGameServer Server { get; set; } = null!;

        internal List<GuidedTarget> Running { get; } = new();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod!.Name == nameof(IGuidedPathHost.RunningTargetsOf) ? Running.ToList() : targetMethod.Invoke(Server, args);
    }

    private (GuidedPathSystem Path, List<GuidedTarget> Running) PathWithTargets(SvGameServer server)
    {
        var host = DispatchProxy.Create<IGuidedPathHost, HostWithTargets>();
        ((HostWithTargets)(object)host).Server = server;
        return (new GuidedPathSystem(host, _content), ((HostWithTargets)(object)host).Running);
    }

    private (SvGameServer Server, RecordingTransport Transport) World(GameContent? content = null, Action<ServerConfig>? configure = null)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = "w",
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceFactories = false,
        };
        WorldModes.Apply(config.Rules, WorldModes.Explorer, WorldModes.Explorer);
        config.Rules.FreeSpaceFlight = true;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "w"));
        _repos.Add(repo);
        var server = new SvGameServer(config, content ?? _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    /// <summary>A player on foot with empty hands who knows no blueprint.</summary>
    private static PlayerSession Join(SvGameServer server, int conn, string name, bool guided)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = new[] { ClientFeatures.Packs1, ClientFeatures.Goals1, ClientFeatures.Path1 },
        }));
        var p = server.Sessions[conn];
        p.Throttles.MsgBudget = 60.0;
        server.GuidedPathForTest.Choose(p, guided);
        Assert.Equal(guided, server.GuidedPathForTest.GuidedFor(p));
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.UnlockedBlueprints.Clear();
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
        return p;
    }

    private static void Give(PlayerSession p, string item, int count) => p.State.Inventory.Add(item, count, 999);

    private void GiveFor(PlayerSession p, IEnumerable<ItemAmount> cost)
    {
        foreach (var c in cost)
        {
            Give(p, c.Item, c.Count);
        }
    }

    private string Name(string item) => _content.CreateLocalizer(Shared.Localization.GameLocale.English).Get(_content.GetItem(item)!.NameKey);

    private static bool Has(PlayerSession p, string milestone) => p.State.Milestones.Contains(milestone);

    // ---------------- The view ----------------

    [Fact]
    public void TheView_ListsRunningStepsFirst_ThenTheSectionsGear_WithEverythingThatLeadsThere()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        var (path, running) = PathWithTargets(server);
        running.Add(new GuidedTarget("module:jump_generator", "jump_generator", 1));

        var view = path.ViewOf(p)!;

        Assert.Equal(1, view.Running);
        Assert.Equal("module:jump_generator", view.Targets[0].Target);
        var gear = _content.GuidedPath.Sections[0].Gear;
        Assert.Equal(gear, view.Targets.Skip(1).Select(t => t.Blueprint));
        Assert.Equal(0, view.Blueprints["radar_array"]); // comes before the generator's own
        Assert.Equal(1, view.Blueprints["jump_generator"]);
        Assert.All(gear, bp => Assert.Contains(bp, view.Blueprints.Keys));
        Assert.DoesNotContain("titanium_drill", view.Blueprints.Keys);
        Assert.Equal("module:jump_generator", view.Materials["titanium_ore"]);
        Assert.True(view.Recipes["gauss_pistol"] > view.Recipes["titanium_plate"]);
    }

    [Fact]
    public void TheView_IsBuiltAgainOnlyWhenSomethingChanged_AndAFreePlayerHasNone()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        var (path, running) = PathWithTargets(server);
        var first = path.ViewOf(p);
        Give(p, "iron_plate", 5); // what they own is not in it
        Assert.Same(first, path.ViewOf(p));

        running.Add(new GuidedTarget("craft:iron_plate", null, 1));
        var second = path.ViewOf(p);
        Assert.NotSame(first, second);
        p.State.UnlockedBlueprints.Add("paint_tool");
        Assert.DoesNotContain("paint_tool", path.ViewOf(p)!.Blueprints.Keys);

        path.Choose(p, guided: false);
        Assert.Null(path.ViewOf(p));
    }

    /// <summary>A step counts the runs of a recipe, the planner pieces.</summary>
    [Fact]
    public void ATargetsRuns_BecomePieces()
    {
        var (server, _) = World();
        var (path, _) = PathWithTargets(server);
        var smelt = _content.GetRecipe("iron_ingot")!;
        Assert.True(smelt.Outputs[0].Count > 1);
        var ore = Assert.Single(path.PlanOf(new GuidedTarget("craft:iron_ingot", null, 2)).Materials);
        Assert.Equal(2 * smelt.Inputs[0].Count, ore.Need);
    }

    // ---------------- The tips ----------------

    [Fact]
    public void TheResearchTip_NamesOnlyWhatIsOnThePath()
    {
        var (server, _) = World();
        var guided = Join(server, 1, "Ada", guided: true);
        var free = Join(server, 2, "Ben", guided: false);
        foreach (var p in new[] { guided, free })
        {
            p.State.KnowledgePoints = 500;
            Give(p, "data_fragment", 9);
            Give(p, "iron_plate", 40);
        }

        Assert.Equal("titanium_drill", server.NextBlueprintTipForTest(free));

        var gear = _content.GuidedPath.Sections[0].Gear;
        var named = new List<string>();
        while (server.NextBlueprintTipForTest(guided) is { } next)
        {
            Assert.Contains(next, gear);
            named.Add(next);
            guided.State.UnlockedBlueprints.Add(next);
        }

        Assert.Equal(gear.Where(named.Contains), named); // the file's order
        Assert.Contains("oxygen_tank_1", named);
    }

    /// <summary>The Ion Pulse builds on a blueprint VEGA hands out in the crystal workshop: until then it is not worked towards,
    /// and nobody is sent to pay for the gift. The menu goes by the same rule.</summary>
    [Fact]
    public void GearThatWaitsForAGift_SendsNobodyToBuyTheGift()
    {
        var content = TestContent.Fresh();
        content.GuidedPath.Sections[0].Gear = new List<string> { "hull_plating", "ship_cannon_1", "ion_pulse" };
        var (server, _) = World(content);
        var p = Join(server, 1, "Ada", guided: true);
        p.State.KnowledgePoints = 500;
        GiveFor(p, content.GetBlueprint("crystal_conduit")!.UnlockCost);
        p.State.UnlockedBlueprints.UnionWith(new[] { "comm_radio", "hull_plating" });
        Assert.Null(server.NextBlueprintTipForTest(p));
        var view = server.GuidedPathForTest.ViewOf(p)!;
        Assert.Contains("ship_cannon_1", view.Blueprints.Keys); // builds on gear of the path: that is fine
        Assert.DoesNotContain("crystal_conduit", view.Blueprints.Keys);

        p.State.UnlockedBlueprints.UnionWith(new[] { "ship_cannon_1", "crystal_conduit" });
        GiveFor(p, content.GetBlueprint("ion_pulse")!.UnlockCost);
        Assert.Equal("ion_pulse", server.NextBlueprintTipForTest(p));
    }

    [Fact]
    public void GearThePlayerHasAlready_IsNoReasonToResearch()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        p.State.KnowledgePoints = 500;
        GiveFor(p, _content.GetBlueprint("boots")!.UnlockCost);
        p.State.Equipment.SetSlot(0, new ItemStack("titan_boots", 1));
        Assert.NotEqual("boots", server.NextBlueprintTipForTest(p));
        p.State.Equipment.SetSlot(0, null);
        p.State.UnlockedBlueprints.UnionWith(new[] { "oxygen_tank_1", "gauss_pistol", "paint_tool", "climbing_gloves", "field_kitchen" });
        Assert.Equal("boots", server.NextBlueprintTipForTest(p));
    }

    [Fact]
    public void TheOreTip_NamesTheTargetOfThePath_ElseVegaIsSilent()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        Assert.Equal(Name("paint_tool"), server.NeededForForTest(p, "iron_ore"));
        Assert.Null(server.NeededForForTest(p, "titanium_ore"));

        Give(p, "paint_tool", 1);
        Give(p, "climbing_gloves", 1);
        Assert.NotEqual(Name("paint_tool"), server.NeededForForTest(p, "iron_ore")); // the next thing on the path
        Assert.NotNull(server.NeededForForTest(p, "iron_ore"));
    }

    [Fact]
    public void TheCraftTip_NamesATarget_OrAPartAndWhatItIsFor()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        p.State.UnlockedBlueprints.Add("paint_tool");
        GiveFor(p, _content.GetRecipe("medpack")!.Inputs);
        Assert.Equal(("carbon_composite", Name("climbing_gloves")), server.CraftTipForTest(p)); // not the medpack: useful, but not on the path

        Give(p, "iron_ingot", 2);
        Assert.Equal(("iron_plate", Name("paint_tool")), server.CraftTipForTest(p));
        GiveFor(p, _content.GetRecipe("paint_tool")!.Inputs);
        Assert.Equal(("paint_tool", string.Empty), server.CraftTipForTest(p));
    }

    [Fact]
    public void APart_IsSpokenWithWhatItIsFor()
    {
        var (server, transport) = World();
        var p = Join(server, 1, "Ada", guided: true);
        foreach (string step in new[] { "b3.1", "b4.1", "b4.2" })
        {
            p.State.Milestones.Add(StoryPackKeys.StepDone(T, step));
        }

        p.State.Milestones.Add(StoryPackKeys.ChapterDone(T, "b2"));
        Assert.True(server.OpportunityTipsOpenForTest(p));
        p.State.UnlockedBlueprints.Add("paint_tool");
        Give(p, "iron_ingot", 2);
        for (int i = 0; i < 40 && !transport.LineKeys(p).Contains(SvGameServer.CraftableForLine); i++)
        {
            server.SkipVegaTipCooldownsForTest(p.State.PlayerId);
            p.State.Position = new Vector3f(0.5f, 120f, 0.5f);
            server.TickForTest(1.0);
        }

        var line = Assert.Single(transport.To<ShipAiLine>(p), l => l.LineKey == SvGameServer.CraftableForLine);
        Assert.Equal(Name("iron_plate") + "\u001f" + Name("paint_tool"), line.LineArg);
        foreach (var lang in new[] { Shared.Localization.GameLocale.English, Shared.Localization.GameLocale.German })
        {
            string text = _content.CreateLocalizer(lang).Get(SvGameServer.CraftableForLine);
            Assert.True(text.Contains("{0}", StringComparison.Ordinal) && text.Contains("{1}", StringComparison.Ordinal), text);
        }
    }

    // ---------------- What waits ----------------

    [Fact]
    public void AHint_WaitsForItsSection_AndACourseForItsProject()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        var free = Join(server, 2, "Ben", guided: false);
        var path = server.GuidedPathForTest;
        Assert.True(path.HoldsHint(p, "scanner_unknown"));
        Assert.True(path.HoldsCourse(p, "c2"));
        Assert.True(path.HoldsCourse(p, "c8"));
        Assert.True(path.HoldsMission(p, "crystal_workshop_1"));
        Assert.False(path.HoldsHint(p, "tier_gate"));
        Assert.False(path.HoldsCourse(p, "c1"));
        Assert.False(path.HoldsHint(free, "scanner_unknown") || path.HoldsCourse(free, "c8") || path.HoldsMission(free, "crystal_workshop_1"));

        p.State.Milestones.Add(SvGameServer.PathSectionPrefix + "ch5"); // came that far once
        Assert.False(path.HoldsHint(p, "scanner_unknown") || path.HoldsCourse(p, "c2"));
        Assert.True(path.HoldsCourse(p, "c5")); // from chapter 6
        Assert.True(path.HoldsCourse(p, "c8")); // a project, not a section
    }

    [Theory]
    [InlineData("active")]
    [InlineData("done")]
    [InlineData("skipped")]
    public void AProjectThatBegan_FreesWhatWaitedForIt(string how)
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        p.State.Milestones.Add(how switch
        {
            "active" => StoryPackKeys.ChapterActive(T, "c8"),
            "done" => StoryPackKeys.ChapterDone(T, "c8"),
            _ => StoryPackKeys.ChapterSkipped(T, "c8"),
        });
        var path = server.GuidedPathForTest;
        Assert.False(path.HoldsCourse(p, "c8") || path.HoldsHint(p, "crystal_mined") || path.HoldsMission(p, "crystal_workshop_1"));
        Assert.True(path.HoldsHint(p, "first_sample")); // another project's
    }

    /// <summary>The comm radio opens the crystal course for everybody else at once. Held, nothing is spent: neither the hint nor the
    /// offer, and a switch to free brings it.</summary>
    [Fact]
    public void AHeldCourse_IsOfferedAfterASwitchToFree_AndAHeldHintLeavesNoMark()
    {
        var (server, transport) = World();
        server.SetDayFractionForTest(0.5);
        var p = Join(server, 1, "Ada", guided: true);
        server.SkipTutorialForTest(p);
        Assert.Contains(StoryPackKeys.Done(T), p.State.Milestones);
        p.State.Milestones.Add(StoryPackKeys.ChapterOffered(T, "c15"));
        p.State.KnowledgePoints = 100;
        p.State.AboardShip = true;
        GiveFor(p, _content.GetBlueprint("comm_radio")!.UnlockCost);
        server.UnlockBlueprint(p.State.PlayerId, "comm_radio");
        Assert.Contains("comm_radio", p.State.UnlockedBlueprints);
        p.State.AboardShip = false;

        p.Story.StoryPackPlaySeconds += 200;
        server.TickStoryPacksForTest(p);
        Assert.DoesNotContain("vega.hint.crystal_researchable", transport.LineKeys(p));
        Assert.False(Has(p, "vega:hint:crystal_researchable"));
        Assert.False(Has(p, StoryPackKeys.ChapterOffered(T, "c8")) || Has(p, StoryPackKeys.ChapterDeclined(T, "c8")));

        server.GuidedPathForTest.Choose(p, guided: false);
        p.Story.StoryPackPlaySeconds += 200;
        server.TickStoryPacksForTest(p);
        Assert.True(Has(p, StoryPackKeys.ChapterOffered(T, "c8")));
    }

    /// <summary>A course that sends the player to research something later than chapter 1 has to wait; and a hint such a course
    /// teaches either waits too or is about something the player has in front of them.</summary>
    [Fact]
    public void TheHoldLists_CoverEveryCourseThatRunsAhead()
    {
        var early = _content.GuidedPath.Sections.Take(2).SelectMany(s => s.Gear).ToHashSet(StringComparer.Ordinal);
        var courses = _content.Stories[T].Chapters.Where(c => c.Optional).ToList();
        foreach (var course in courses)
        {
            var later = course.Steps.Where(st => st.Objective?.Event == GameEventKeys.ResearchAny && !string.IsNullOrEmpty(st.Objective.Arg)
                && !early.Contains(st.Objective.Arg)).ToList();
            Assert.True(later.Count == 0 || _content.GuidedPath.HoldCourses.ContainsKey(course.Id),
                $"course {course.Id} asks for {string.Join(", ", later.Select(st => st.Objective.Arg))}: put it into holdCourses of data/guided_path.json");
        }

        // They speak at something the player does, meets or built; the course adds nothing they would miss.
        var atItsMoment = new HashSet<string>(StringComparer.Ordinal)
        {
            "data_cache_near", "blueprint_affordable", "scanner_idle", "jump_ready", "wormhole", "wreck_signal", "debris_signal", "hull_low",
            "crystal_first", "crystal_door", "crystal_mechanics", "crystal_phase", "factory_near", "plant_refused", "bio_lab_unlocked", "first_analysis", "bio_lab_tabs",
        };
        var loose = courses.Where(c => _content.GuidedPath.HoldCourses.ContainsKey(c.Id)).SelectMany(c => c.Steps).SelectMany(st => st.HintRefs ?? new List<string>())
            .Where(h => !_content.GuidedPath.HoldHints.ContainsKey(h) && !atItsMoment.Contains(h)).Distinct().ToList();
        Assert.True(loose.Count == 0, "hints of a held course that would speak without it: " + string.Join(", ", loose));
        Assert.All(_content.GuidedPath.HoldCourses.Keys, id => Assert.Contains(courses, c => c.Id == id));
    }

    // ---------------- The next goal ----------------

    [Fact]
    public void TheNextGoal_NamesTheNextPart_AndStaysTheSameWhileItFillsUp()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        string target = PathTargets.Craft("paint_tool");

        var before = server.NextGoalFactsForTest(p).PathPart!.Value;
        Assert.Equal((target, Name("paint_tool"), 0), (before.Target, before.Name, before.Have));
        var first = _content.GetBlueprint("paint_tool")!.UnlockCost[0];
        Assert.Equal((Name(first.Item), first.Count), (before.Part, before.Need));

        Give(p, first.Item, 1);
        Assert.Equal(1, server.NextGoalFactsForTest(p).PathPart!.Value.Have);
        Give(p, first.Item, first.Count);
        var after = server.NextGoalFactsForTest(p);
        Assert.Equal(target, after.PathPart!.Value.Target);
        Assert.NotEqual(before.Part, after.PathPart!.Value.Part);

        var goal = NextGoalRules.Candidates(after).Single(g => g.Rank == NextGoalRank.PathPart);
        Assert.Equal(("path:" + target, NextGoalRules.PathGetKey), (goal.Id, goal.Key));
    }

    [Fact]
    public void TheNextGoal_ResearchesAndMakesOnlyWhatIsOnThePath()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        var free = Join(server, 2, "Ben", guided: false);
        foreach (var who in new[] { p, free })
        {
            who.State.AboardShip = true;
            who.State.KnowledgePoints = 500;
            Give(who, "data_fragment", 9);
            Give(who, "iron_plate", 40);
        }

        Assert.Equal("titanium_drill", server.NextGoalFactsForTest(free).Blueprint!.Value.Id);
        Assert.Null(server.NextGoalFactsForTest(free).PathPart);
        Assert.Equal("oxygen_tank_1", server.NextGoalFactsForTest(p).Blueprint!.Value.Id);

        p.State.UnlockedBlueprints.UnionWith(new[] { "titanium_drill", "paint_tool" });
        GiveFor(p, _content.GetRecipe("titanium_drill")!.Inputs);
        Assert.NotEqual("titanium_drill", server.NextGoalFactsForTest(p).Craft?.Id);
        GiveFor(p, _content.GetRecipe("paint_tool")!.Inputs);
        var facts = server.NextGoalFactsForTest(p);
        Assert.Equal("paint_tool", facts.Craft!.Value.Id);
        Assert.Null(facts.PathPart); // one thing at a time
    }

    [Fact]
    public void AModuleWithEverythingThere_IsToBeFitted_AndTheForgeComesFirstWhereItIsMissing()
    {
        var content = TestContent.Fresh();
        content.GuidedPath.Sections[0].Gear = new List<string> { "cargo_expansion_1", "titanium_drill" };
        var (server, _) = World(content);
        var p = Join(server, 1, "Ada", guided: true);
        p.State.AboardShip = true;
        p.State.UnlockedBlueprints.UnionWith(new[] { "cargo_expansion_1", "titanium_drill" });
        GiveFor(p, content.GetShipModule("cargo_hold_1")!.BuildCost);

        var part = server.NextGoalFactsForTest(p).PathPart!.Value;
        Assert.Equal(("module:cargo_hold_1", string.Empty), (part.Target, part.Part));
        Assert.Equal(NextGoalRules.PathFitKey, NextGoalRules.Candidates(server.NextGoalFactsForTest(p)).Single(g => g.Rank == NextGoalRank.PathPart).Key);

        // Fitted in any ship: the next target. Its plates need a forge, and the ore is there already.
        p.Ships[p.ActiveShipId].Modules.Add("cargo_hold_1");
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        GiveFor(p, content.GetRecipe("titanium_drill")!.Inputs.Where(i => i.Item != "titanium_plate"));
        Give(p, "titanium_ore", 8);
        part = server.NextGoalFactsForTest(p).PathPart!.Value;
        Assert.Equal((Name("titanium_drill"), Name("forge"), 0, 1), (part.Name, part.Part, part.Have, part.Need));
    }

    [Fact]
    public void WithAllGearOfTheSection_TheUsualGoalsTakeOver_AndTheJumpGeneratorWaits()
    {
        var content = TestContent.Fresh();
        content.GuidedPath.Sections[0].Gear = new List<string> { "paint_tool" };
        var (server, _) = World(content);
        var p = Join(server, 1, "Ada", guided: true);
        var free = Join(server, 2, "Ben", guided: false);
        foreach (var who in new[] { p, free })
        {
            Give(who, "paint_tool", 1);
            foreach (var body in server.Galaxy.Systems.Single(s => s.Bodies.Any(b => b.Id == who.CurrentLocationId)).Bodies)
            {
                who.State.LandedBodies.Add(body.Id);
            }
        }

        var facts = server.NextGoalFactsForTest(p);
        Assert.Null(facts.PathPart);
        Assert.Null(facts.JumpBlueprint);
        Assert.False(facts.NeedsJumpGenerator);
        Assert.NotNull(server.NextGoalFactsForTest(free).JumpBlueprint);

        p.State.UnlockedBlueprints.Add("jump_generator"); // known: then it may be named
        Assert.True(server.NextGoalFactsForTest(p).NeedsJumpGenerator);
    }

    [Fact]
    public void ThePathsPart_ComesAfterMissionsAndCrafting_BeforePlaces_AndNeverAsADutyInASandbox()
    {
        var facts = new NextGoalFacts
        {
            Craft = new GoalThing("c", "Drill"),
            PathPart = new GoalPart("module:radar_array", "Radar", "Neodymium", 1, 2),
            World = new GoalThing("w", "World"),
        };
        var goals = NextGoalRules.Candidates(facts);
        Assert.Equal(new[] { NextGoalRules.CraftHandKey, NextGoalRules.PathGetKey, NextGoalRules.WorldKey }, goals.Take(3).Select(g => g.Key));
        Assert.Equal((1, 2, "Radar\u001fNeodymium"), (goals[1].Progress, goals[1].Target, goals[1].Arg));
        facts.Relaxed = true;
        Assert.DoesNotContain(NextGoalRules.Candidates(facts), g => g.Rank == NextGoalRank.PathPart);
    }

    /// <summary>Story off, an older client: nobody is guided, whatever they chose.</summary>
    [Fact]
    public void WhereThePathIsNotInForce_NothingIsHeldOrFiltered()
    {
        var (server, _) = World();
        var p = Join(server, 1, "Ada", guided: true);
        server.SetActiveStoryForTest(StoryRegistry.NoneStoryId);
        var path = server.GuidedPathForTest;
        Assert.True(path.SettingGuided(p));
        Assert.Null(path.ViewOf(p));
        Assert.False(path.HoldsCourse(p, "c8") || path.HoldsHint(p, "first_sample"));
        Assert.Null(server.NextGoalFactsForTest(p).PathPart);
    }
}

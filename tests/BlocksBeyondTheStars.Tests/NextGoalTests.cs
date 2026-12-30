// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4839: a player always knows what to do next. The walk goes through every state of a world — each part of the training, each
/// chapter of the story, the wait before "The Guardian", the finale and the time after it, no story at all — in every world mode,
/// for a player on foot, one in space and one on a station, in a world without a village. It fails when a state has no
/// goal, when the goal has no English or German text, or when the player could not follow it there (<see cref="AssertPossible"/>).
/// Nobody in the walk holds a mission: where missions are handed in, their goods, their enemies, the other side of a gate, villages
/// and jumps have a test each in <c>NextGoalTests.Places.cs</c>; the order and the holding in <see cref="NextGoalRulesTests"/>.
/// </summary>
public sealed partial class NextGoalTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string T = SvGameServer.OfficialTutorialPackId;

    private static readonly Lazy<Dictionary<string, string>> En = new(() => Texts("en"));
    private static readonly Lazy<Dictionary<string, string>> De = new(() => Texts("de"));

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_next_goal_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    /// <summary>Every text a client can show: the game's own and the ones the stories bring.</summary>
    private static Dictionary<string, string> Texts(string language)
    {
        var options = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var all = new Dictionary<string, string>(StringComparer.Ordinal);
        var files = Directory.GetDirectories(Path.Combine(TestPaths.DataDir(), "stories")).Select(d => Path.Combine(d, "locales", language + ".json"))
            .Append(Path.Combine(TestPaths.DataDir(), "locales", language + ".json"));
        foreach (string file in files.Where(File.Exists))
        {
            foreach (var (key, text) in JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file), options)!)
            {
                all[key] = text;
            }
        }

        return all;
    }

    private (SvGameServer Server, RecordingTransport Transport) World(string name, Action<ServerConfig>? configure = null)
    {
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 8,
            PlaceStarterShip = false,
            World = new WorldDescription { SpaceStations = Frequency.Frequent },
        }.Lean();
        config.Rules.FreeSpaceFlight = true;
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static void NoStory(ServerConfig c) => c.Rules.StoryId = StoryRegistry.NoneStoryId;

    private static PlayerSession Join(SvGameServer server, int conn, string name, bool goals = true)
    {
        var features = new List<string> { ClientFeatures.Packs1, ClientFeatures.Cutscenes1 };
        if (goals)
        {
            features.Add(ClientFeatures.Goals1);
        }

        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = features.ToArray(),
        }));
        return server.Sessions[conn];
    }

    private static string Id(PlayerSession p) => p.State.PlayerId;

    private static void Deliver(SvGameServer server, PlayerSession who, object message)
    {
        who.Throttles.MsgBudget = 60.0; // a test sends faster than a hand
        server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));
    }

    private static string Key(SvGameServer server, PlayerSession p)
    {
        server.LookAtNextGoalAgainForTest(p);
        return server.ObjectiveKeyForTest(Id(p)) ?? string.Empty;
    }

    /// <summary>Past the hold: the most important goal has the line.</summary>
    private static string SettledKey(SvGameServer server, PlayerSession p)
    {
        _ = Key(server, p);
        server.AdvanceUptimeForTest(NextGoalRules.HoldSeconds + 1.0);
        return Key(server, p);
    }

    private static void Dock(SvGameServer server, PlayerSession p)
    {
        server.EnterSpace(Id(p), skipLaunch: true);
        var station = server.SpaceEntitiesFor(Id(p)).First(e => e.Kind == CombatEntityKind.SpaceStation);
        server.ShipMove(Id(p), station.Position.X, station.Position.Y, station.Position.Z - 8f);
        server.BoardStation(Id(p), station.Id);
        Assert.True(server.InStation(Id(p)));
    }

    // ---------------- What every state is checked for ----------------

    /// <summary>The player has a goal, its text exists in both languages, and it can be done here.</summary>
    private void AssertHasGoal(SvGameServer server, PlayerSession p, string state)
    {
        string key = Key(server, p);
        Assert.True(key.Length > 0, $"{state}: no goal on the objective line");
        Assert.True(En.Value.ContainsKey(key), $"{state}: '{key}' has no English text");
        Assert.True(De.Value.ContainsKey(key), $"{state}: '{key}' has no German text");
        if (server.ObjectiveSourceForTest(Id(p)) == ObjectiveSources.Goal)
        {
            AssertPossible(server, p, p.Story.NextGoal.Goal!.Value, state);
        }
        else if (key.StartsWith("story.vega.obj.", StringComparison.Ordinal))
        {
            bool fight = key.EndsWith("machines", StringComparison.Ordinal);
            Assert.False(fight && server.RulesForTest.PlanetEnemies == AlienActivity.Off, $"{state}: '{key}' asks to fight in a world without machines");
        }
    }

    private void AssertPossible(SvGameServer server, PlayerSession p, NextGoal goal, string state)
    {
        string what = goal.Id.Contains(':', StringComparison.Ordinal) ? goal.Id[(goal.Id.IndexOf(':', StringComparison.Ordinal) + 1)..] : string.Empty;
        string here = server.Galaxy.Systems.SelectMany(s => s.Bodies).FirstOrDefault(b => b.Id == p.CurrentLocationId)?.SystemId ?? string.Empty;
        bool possible = goal.Key switch
        {
            NextGoalRules.WorldKey => server.Galaxy.Systems.SelectMany(s => s.Bodies).Single(b => b.Id == what) is var body
                && server.RulesForTest.FreeSpaceFlight && (body.Id != p.CurrentLocationId || server.InSpace(Id(p))) && !p.State.LandedBodies.Contains(body.Id) && (here.Length == 0 || body.SystemId == here),
            NextGoalRules.SystemKey => here.Length == 0 || server.HasJumpLaneForTest(here, what),
            NextGoalRules.BlueprintKey => !p.State.UnlockedBlueprints.Contains(what) && _content.Blueprints[what].KnowledgeCost <= p.State.KnowledgePoints,
            NextGoalRules.CraftKey or NextGoalRules.CraftHandKey => _content.Recipes[what] is var recipe
                && (string.IsNullOrEmpty(recipe.RequiredBlueprint) || p.State.UnlockedBlueprints.Contains(recipe.RequiredBlueprint)),
            NextGoalRules.StationKey => server.InStation(Id(p)),
            NextGoalRules.VillageKey => server.SettlementCount > 0 && !server.InSpace(Id(p)),
            NextGoalRules.OfferKey => server.MissionDefForTest(what) is not null && p.State.Missions.All(m => m.MissionId != what),
            NextGoalRules.TrainingKey => server.InSpace(Id(p)),
            NextGoalRules.FreeKey => goal.Id == "free",
            NextGoalRules.JumpBlueprintKey => !p.State.UnlockedBlueprints.Contains(what)
                && _content.Blueprints[what].Prerequisites.All(p.State.UnlockedBlueprints.Contains),
            NextGoalRules.JumpGeneratorKey => p.State.UnlockedBlueprints.Contains("jump_generator"),
            NextGoalRules.HomeKey => true, // a base core has no blueprint
            _ => p.State.Missions.Any(m => m.MissionId == what),
        };
        Assert.True(possible, $"{state}: the goal {goal.Key} ({goal.Id}) cannot be done here");
    }

    // ---------------- The walk ----------------

    public static TheoryData<string> Modes()
    {
        var modes = new TheoryData<string>();
        foreach (string mode in WorldModes.All)
        {
            modes.Add(mode);
        }

        modes.Add("peaceful");
        return modes;
    }

    private static void ApplyMode(ServerConfig c, string mode)
    {
        if (mode == "peaceful")
        {
            c.Rules.PlanetEnemies = AlienActivity.Off;
            c.Rules.Bandits = AlienActivity.Off;
            c.Rules.SpaceCombat = SpaceCombatMode.Off;
        }
        else
        {
            WorldModes.Apply(c.Rules, mode, WorldModes.Explorer);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void EveryChapterOfTheStory_AndAWorldWithoutOne_AlwaysHaveAGoal(string mode)
    {
        var (server, _) = World("walk_" + mode, c => ApplyMode(c, mode));
        var players = new List<(string Where, PlayerSession Who)>
        {
            ("on foot", Join(server, 1, "Ann")), ("in space", Join(server, 2, "Ben")), ("on a station", Join(server, 3, "Cleo")),
        };
        server.EnterSpace(Id(players[1].Who), skipLaunch: true);
        Dock(server, players[2].Who);

        void Check(string state)
        {
            foreach (var (where, who) in players)
            {
                AssertHasGoal(server, who, $"{mode}, {state}, {where}");
            }
        }

        Check("the story has not started");
        server.SetActiveStoryForTest(StoryRegistry.NoneStoryId);
        Check("no story");
        server.SetActiveStoryForTest(V);
        foreach (var (_, who) in players)
        {
            server.StartStoryTrackForTest(who);
        }

        int beats = _content.Stories[V].Beats.Count;
        for (int guard = 0; server.StorySnapshot.BeatsRevealed < beats && guard < 150; guard++)
        {
            Check($"story beat {server.StorySnapshot.BeatsRevealed}, step {guard}");
            server.AdminAdvanceStory(1);
        }

        server.AdminRevealFinale();
        players.Add(("joined later", Join(server, 4, "Dora")));
        server.StartStoryTrackForTest(players[^1].Who);
        Check("the finale is open");
        server.WinDuelForTest();
        server.MarkGuardianDefeatedForTest();
        Check("the story is won");
    }

    /// <summary>Every part of the training and the gaps between them, with a flight in the walking lesson; then every
    /// course, and the moment after the training.</summary>
    [Theory]
    [MemberData(nameof(Modes))]
    public void EveryPartOfTheTraining_HasAGoal_AlsoInTheAir(string mode)
    {
        var (server, _) = World("training_" + mode, c =>
        {
            ApplyMode(c, mode);
            c.Rules.TutorialPolicy = new GameRules().TutorialPolicy;
        });
        var p = Join(server, 1, "Rookie");
        Assert.Equal("b1.1", server.ChipStepForTest(p, T));
        AssertHasGoal(server, p, "first lesson");

        server.EnterSpace(Id(p), skipLaunch: true);
        server.TickStoryPacksForTest(p);
        Assert.Equal(NextGoalRules.TrainingKey, Key(server, p)); // the walking lesson waits: before, the line was empty
        Assert.Equal(ObjectiveSources.Tutorial, server.ObjectiveSourceForTest(Id(p)));
        server.LeaveSpace(Id(p));
        server.TickStoryPacksForTest(p);

        var pack = _content.Stories[T];
        for (int i = 0; i < 120 && !p.State.Milestones.Contains(StoryPackKeys.Done(T)); i++)
        {
            AssertHasGoal(server, p, $"training step {server.ChipStepForTest(p, T) ?? "between two lessons"}");
            SkipStepOnTheLine(server, p);
            server.TickStoryPacksForTest(p);
        }

        Assert.Contains(StoryPackKeys.Done(T), p.State.Milestones);
        AssertHasGoal(server, p, "the training is over");
        foreach (var course in pack.Chapters.Where(c => c.Optional))
        {
            Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.StartChapter, ChapterId = course.Id });
            for (int i = 0; i <= course.Steps.Count; i++)
            {
                AssertHasGoal(server, p, $"course {course.Id}, {i}");
                SkipStepOnTheLine(server, p);
                server.TickStoryPacksForTest(p);
            }
        }
    }

    /// <summary>The Journal's "Switch off" in the middle of a lesson: the lesson leaves the line, a goal takes it.</summary>
    [Theory]
    [InlineData(V)]
    [InlineData(StoryRegistry.NoneStoryId)]
    public void ATrainingSwitchedOffMidway_LeavesAGoal(string story)
    {
        var (server, _) = World("off_midway_" + story, c =>
        {
            c.Rules.StoryId = story;
            c.Rules.TutorialPolicy = new GameRules().TutorialPolicy;
        });
        var p = Join(server, 1, "Rookie");
        for (int i = 0; i < 6; i++)
        {
            SkipStepOnTheLine(server, p);
            server.TickStoryPacksForTest(p);
        }

        Assert.NotNull(server.ChipStepForTest(p, T));
        Assert.DoesNotContain(StoryPackKeys.Done(T), p.State.Milestones);
        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.OptOut });
        server.TickStoryPacksForTest(p);
        Assert.Null(server.ChipStepForTest(p, T));
        AssertHasGoal(server, p, "training switched off midway");
        Assert.NotEqual(ObjectiveSources.Tutorial, server.ObjectiveSourceForTest(Id(p)));
        server.EnterSpace(Id(p), skipLaunch: true);
        AssertHasGoal(server, p, "training switched off midway, in space");
        Assert.NotEqual(NextGoalRules.TrainingKey, Key(server, p)); // nothing waits any more
    }

    /// <summary>A course that waits for another one says which: before, it had no step on the line and the player read nothing
    /// about it. When that course cannot be started, the line names the blueprint that opens the way.</summary>
    [Theory]
    [InlineData("c6", "c6.5")]
    [InlineData("c14", "c14.5")]
    public void ACourseThatWaits_NamesTheCourseThatComesFirst(string course, string waitsAt)
    {
        var (server, _) = World("waits_" + course, c => c.Rules.TutorialPolicy = new GameRules().TutorialPolicy);
        var p = Join(server, 1, "Ann");
        server.SkipTutorialForTest(p);
        void Start(string id) => Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.StartChapter, ChapterId = id });
        p.State.TrackedStoryId = T; // the player follows the course, not VEGA's story
        Start(course);
        for (int i = 0; i < 12 && server.ChipStepForTest(p, T) is not null; i++)
        {
            Assert.NotEqual(waitsAt, server.ChipStepForTest(p, T));
            SkipStepOnTheLine(server, p);
            server.TickStoryPacksForTest(p);
        }

        AssertWaitsFor(NextGoalRules.CourseKey, "story.tutorial.ch.c1");

        Start("c1");
        Assert.StartsWith("c1.", server.ChipStepForTest(p, T), StringComparison.Ordinal); // it can be started, and takes the line itself
        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.SkipChapter, ChapterId = "c1" });
        server.TickStoryPacksForTest(p);
        if (course == "c6")
        {
            Assert.Equal(waitsAt, server.ChipStepForTest(p, T));
            return;
        }

        // The factory course also needs the Crystal workshop, and that one is locked until its radio is researched.
        AssertWaitsFor(NextGoalRules.CourseBlueprintKey, _content.Blueprints["comm_radio"].NameKey);
        p.State.UnlockedBlueprints.Add("comm_radio");
        AssertWaitsFor(NextGoalRules.CourseKey, "story.tutorial.ch.c8");

        void AssertWaitsFor(string key, string nameKey)
        {
            Assert.Equal((key, ObjectiveSources.Tutorial), (Key(server, p), server.ObjectiveSourceForTest(Id(p))));
            Assert.Equal(En.Value[nameKey], server.ObjectiveArgForTest(Id(p)));
            var row = server.StoryPackStatesForTest(p).Packs.Single(x => x.Id == T).Chapters.Single(c => c.Id == course);
            Assert.Equal(new[] { nameKey }, row.RequiresKeys); // the Journal says it too
        }
    }

    /// <summary>A hint is not said once and then never again: by itself after a while without progress, each time later, and at
    /// once on the Journal's button. Progress starts the wait anew.</summary>
    [Fact]
    public void AHint_ComesAgain_ByItselfAndWhenAskedFor()
    {
        const string Hint = "story.tutorial.b1.walk.hint";
        var (server, transport) = World("hints", c => c.Rules.TutorialPolicy = new GameRules().TutorialPolicy);
        var p = Join(server, 1, "Rookie");
        int Said() => transport.To<ShipAiLine>(p).Count(l => l.LineKey == Hint);
        int first = _content.Stories[T].Escalate.HintAfter!.Value;

        server.TickStoryPacksForTest(p, first + 1);
        Assert.Equal(1, Said());
        server.TickStoryPacksForTest(p, (int)SvGameServer.HintRepeatSeconds - 10);
        Assert.Equal(1, Said());
        server.TickStoryPacksForTest(p, 20);
        Assert.Equal(2, Said());
        server.TickStoryPacksForTest(p, (int)SvGameServer.HintRepeatSeconds + 20); // the next one waits twice as long
        Assert.Equal(2, Said());
        server.TickStoryPacksForTest(p, (int)SvGameServer.HintRepeatSeconds);
        Assert.Equal(3, Said());

        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.ShowHint, StepId = "b1.1" });
        Assert.Equal(4, Said());
        Assert.Equal("b1.1", server.ChipStepForTest(p, T)); // asking changes nothing
        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.ShowHint, StepId = "b3.1" }); // not up yet
        Assert.Equal(4, Said());
        Assert.DoesNotContain(transport.To<ShipAiLine>(p), l => l.LineKey.StartsWith("story.tutorial.b3.", StringComparison.Ordinal));
    }

    private static void SkipStepOnTheLine(SvGameServer server, PlayerSession p)
    {
        if (server.ChipStepForTest(p, T) is { } step)
        {
            Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.SkipStep, StepId = step });
        }
    }

    [Fact]
    public void ASkippedTraining_AndAWorldWhereNobodyFliesFreely_HaveAGoalToo()
    {
        var (server, _) = World("skipped", c =>
        {
            NoStory(c);
            c.Rules.TutorialPolicy = new GameRules().TutorialPolicy;
            c.Rules.FreeSpaceFlight = false;
        });
        var p = Join(server, 1, "Rookie");
        server.SkipTutorialForTest(p);
        AssertHasGoal(server, p, "skipped, no free flight");
        Assert.Null(server.NextGoalFactsForTest(p).World); // no goal in the sky where the ship does not fly
    }

    [Fact]
    public void AFallenPlayer_ReadsHowToGetBack_AndNothingElse()
    {
        var (server, _) = World("fallen", c => WorldModes.Apply(c.Rules, WorldModes.Hard, WorldModes.Explorer));
        var ann = Join(server, 1, "Ann");
        var ben = Join(server, 2, "Ben");
        server.StartStoryTrackForTest(ann);
        server.KillPlayerForTest(Id(ann));
        Assert.True(server.IsFallenForTest(Id(ann)));

        Assert.Equal(NextGoalRules.FallenWaitKey, Key(server, ann)); // Ben still stands
        Assert.Equal(new[] { (NextGoalRules.FallenWaitKey, ObjectiveSources.Rescue) }, server.ObjectiveOrderForTest(ann));

        server.KillPlayerForTest(Id(ben));
        Assert.Contains(Key(server, ann), new[] { NextGoalRules.FallenSoonKey, NextGoalRules.FallenShipKey });
        AssertHasGoal(server, ben, "both fell");
        server.RestartFallenForTest(Id(ann));
        if (!server.IsFallenForTest(Id(ann)))
        {
            Assert.DoesNotContain("fallen", Key(server, ann), StringComparison.Ordinal);
        }
    }

    // ---------------- The goals are the real thing ----------------

    [Fact]
    public void TheMissionGoal_LeadsFromTheOffer_OverTheCount_ToTheReward()
    {
        var (server, _) = World("mission", NoStory);
        var p = Join(server, 1, "Ann");
        Assert.Equal(NextGoalRules.OfferKey, SettledKey(server, p));
        string id = p.Story.NextGoal.Goal!.Value.Id["offer:".Length..];
        Assert.Equal("first_iron", id);

        server.AcceptMission(Id(p), id);
        Assert.Equal(NextGoalRules.MissionMineKey, Key(server, p)); // taken: the offer is gone at once
        Assert.Equal((0, 10), server.ObjectiveCounterForTest(Id(p)));
        for (int i = 0; i < 10; i++)
        {
            server.SimulateMineForTest(p, "iron_ore");
        }

        Assert.Equal(NextGoalRules.HandInMenuKey, Key(server, p));
        server.TurnInMission(Id(p), id);
        Assert.NotEqual(NextGoalRules.HandInMenuKey, Key(server, p));
        AssertHasGoal(server, p, "after the hand-in");
    }

    [Fact]
    public void AGoalToResearchAndToCraft_IsAcceptedByTheServer()
    {
        var (server, _) = World("gear", NoStory);
        var p = Join(server, 1, "Ann");
        p.State.AboardShip = true;
        p.State.KnowledgePoints = 500;
        p.State.Inventory.Add("data_fragment", 5, 99);
        p.State.Inventory.Add("iron_plate", 40, 99);

        var plan = server.NextGoalFactsForTest(p).Blueprint;
        Assert.NotNull(plan);
        server.UnlockBlueprint(Id(p), plan!.Value.Id);
        Assert.Contains(plan.Value.Id, p.State.UnlockedBlueprints);

        foreach (var input in _content.Recipes.Values.First(r => r.RequiredBlueprint == plan.Value.Id).Inputs)
        {
            p.State.Inventory.Add(input.Item, input.Count, 99);
        }

        var thing = server.NextGoalFactsForTest(p).Craft;
        Assert.NotNull(thing);
        string item = _content.Recipes[thing!.Value.Id].Outputs[0].Item;
        int before = p.State.Inventory.CountOf(item);
        server.Craft(Id(p), thing.Value.Id);
        Assert.Equal(before + 1, p.State.Inventory.CountOf(item));
        Assert.NotEqual(thing.Value.Id, server.NextGoalFactsForTest(p).Craft?.Id); // what they have is no goal any more
    }

    [Fact]
    public void InASandbox_NothingIsADuty()
    {
        var (server, _) = World("sandbox", c =>
        {
            WorldModes.Apply(c.Rules, WorldModes.Sandbox, WorldModes.Explorer);
            NoStory(c);
        });
        var p = Join(server, 1, "Ann");
        var keys = server.ObjectiveOrderForTest(p).Select(o => o.Key).ToList();
        Assert.Equal(new[] { NextGoalRules.HomeKey }, keys);
    }

    // ---------------- Quiet, stable, and as it was for others ----------------

    [Fact]
    public void WhileNothingChanges_TheLineStays_AndVegaSaysNothing()
    {
        var (server, transport) = World("quiet", NoStory);
        var p = Join(server, 1, "Ann");
        string first = SettledKey(server, p);
        transport.Sent.Clear();
        for (int i = 0; i < 90; i++)
        {
            server.AdvanceUptimeForTest(1.0);
            Assert.Equal(first, server.ObjectiveKeyForTest(Id(p)));
        }

        Assert.Empty(transport.To<ShipAiLine>(p));
    }

    [Fact]
    public void AnOlderClient_KeepsItsEmptyLine()
    {
        var (server, _) = World("older", NoStory);
        var p = Join(server, 1, "Ann", goals: false);
        Assert.Equal(string.Empty, Key(server, p));
        Assert.Empty(server.ObjectiveOrderForTest(p));
    }

    [Fact]
    public void EveryGoalText_ExistsInBothLanguages_WithTheSameSlots()
    {
        var keys = NextGoalRules.AllKeys.Concat(En.Value.Keys.Where(k => k.StartsWith(NextGoalRules.Prefix, StringComparison.Ordinal))).Distinct();
        foreach (string key in keys)
        {
            Assert.True(En.Value.TryGetValue(key, out string? en), key + " (en)");
            Assert.True(De.Value.TryGetValue(key, out string? de), key + " (de)");
            foreach (string slot in new[] { "{0}", "{1}", "{key:UiMenu}", "{key:Interact}" })
            {
                Assert.True(en!.Contains(slot, StringComparison.Ordinal) == de!.Contains(slot, StringComparison.Ordinal), $"{key}: {slot}");
            }
        }
    }

    /// <summary>A path through the menu names the tabs as they are written on them.</summary>
    [Theory]
    [InlineData(NextGoalRules.HandInMenuKey, "ui.tab.logbook", "ui.tab.missions")]
    [InlineData(NextGoalRules.OfferKey, "ui.tab.logbook", "ui.tab.missions")]
    [InlineData(NextGoalRules.CourseKey, "ui.tab.logbook", "ui.tab.story")]
    [InlineData(NextGoalRules.CourseBlueprintKey, "ui.tab.tech")]
    [InlineData(NextGoalRules.BlueprintKey, "ui.tab.tech")]
    [InlineData(NextGoalRules.CraftHandKey, "ui.crafting.title")]
    [InlineData(NextGoalRules.HomeKey, "ui.crafting.title")]
    [InlineData(NextGoalRules.JumpBlueprintKey, "ui.tab.tech")]
    [InlineData(NextGoalRules.JumpGeneratorKey, "ui.tab.ship")]
    public void APathThroughTheMenu_UsesTheNamesOfTheTabs(string key, params string[] tabs)
    {
        Assert.All(tabs, tab => Assert.Contains($"→ “{En.Value[tab]}”", En.Value[key], StringComparison.Ordinal));
        Assert.All(tabs, tab => Assert.Contains($"→ „{De.Value[tab]}“", De.Value[key], StringComparison.Ordinal));
    }
}

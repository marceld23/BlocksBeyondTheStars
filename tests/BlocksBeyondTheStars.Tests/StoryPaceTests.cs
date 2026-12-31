// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The VEGA story's pace: repeatable deeds count only once somebody started the story (#4830); a new world has the later
/// thresholds and waits before "The Guardian" for a better drill or 70 points (#4831); the mission "Better Tools", the wait in
/// the Journal and on the objective line, and VEGA's word about "Start the story now" (#4832); every second machine counts in
/// Hard Survival (#4835). An older world keeps everything it had, and the arc reaches its end in every mode.
/// </summary>
public sealed class StoryPaceTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string Wait = "story.vega.wait.tools";
    private const string WaitChip = "story.vega.wait.tools.obj";
    private const string Tools = "m_tools";
    private const int GuardianBeat = 5;

    private static readonly int[] NewThresholds = { 0, 8, 20, 34, 48, 60, 74, 90, 108, 128, 151, 176, 204 };
    private static readonly int[] OldThresholds = { 0, 6, 14, 24, 36, 50, 66, 84, 104, 126, 150, 176, 204 };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_story_pace_" + Guid.NewGuid().ToString("N"));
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

    private SqliteWorldRepository Repo(string world)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        return repo;
    }

    private static ServerConfig Config(string world, Action<ServerConfig>? configure = null)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
        }.Lean();
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        configure?.Invoke(config);
        return config;
    }

    private (SvGameServer Server, RecordingTransport Transport) World(
        string world, Action<ServerConfig>? configure = null, bool older = false, GameContent? content = null)
    {
        var config = Config(world, configure);
        var repo = Repo(world);
        if (older)
        {
            repo.AsOlderPaceWorld(config);
        }

        var transport = new RecordingTransport();
        var server = new SvGameServer(config, content ?? _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private void Close(SvGameServer server)
    {
        server.Stop();
        _repos[^1].Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    private static PlayerSession Join(SvGameServer server, int conn, string name)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = new[] { ClientFeatures.Packs1, ClientFeatures.Cutscenes1 },
        }));
        return server.Sessions[conn];
    }

    /// <summary>Net fragments until the story's score is at least <paramref name="score"/> (three points each).</summary>
    private static void FragmentsTo(SvGameServer server, int score)
    {
        for (int i = server.StorySnapshot.Fragments; server.StorySnapshot.Fragments * 3 < score; i++)
        {
            server.RecordStoryFragmentForTest("pace_" + i);
        }
    }

    private static void Give(PlayerSession p, string item) => p.State.Inventory.SetSlot(3, new ItemStack(item, 1));

    private static void NoScenes(SvGameServer server, PlayerSession p)
    {
        for (int i = 0; i < 40 && (i < 4 || p.Story.CutsceneQueue.Count > 0); i++)
        {
            server.AdvanceUptimeForTest(SvGameServer.CutsceneCooldownSeconds);
            server.TickCutscenesForTest(p);
        }

        Assert.Empty(p.Story.CutsceneQueue);
    }

    /// <summary>Scenes over, then a while of quiet play: every mission of the chapter that is due was handed out.</summary>
    private static void Missions(SvGameServer server, PlayerSession p)
    {
        NoScenes(server, p);
        for (int i = 0; i < 6; i++)
        {
            server.AdvanceUptimeForTest(SvGameServer.BesideMissionQuietSeconds + 1.0);
            server.TickStoryMissionsForTest(p);
            server.TickSkyLightMissionsForTest(p); // the running steps' evidence
        }
    }

    // ---------------- Counting starts with the story (#4830) ----------------

    [Fact]
    public void UntilSomebodyStartsTheStory_MachinesAndMissionsAddNothing_FragmentsAndFirstsDo()
    {
        var (server, _) = World("nobody", Train); // in training: her own story has not started
        Join(server, 1, "Ann");
        Assert.False(server.StoryBegunForTest);

        server.RecordStoryMachineKillForTest();
        server.RecordStoryMilestoneForTest();
        Assert.Equal((0, 0), (server.StorySnapshot.Kills, server.StorySnapshot.Milestones));

        server.RecordStoryFragmentForTest("one");
        server.RecordStoryMilestoneForTest("first:thing");
        Assert.Equal((1, 1), (server.StorySnapshot.Fragments, server.StorySnapshot.Milestones));

        server.AdminAdvanceStory(1);
        Assert.Equal(2, server.StorySnapshot.Milestones);
        Assert.False(server.StoryBegunForTest); // an admin's help is no start
    }

    [Fact]
    public void ThePlayerWhoStartedTheStory_MayLeave_ItGoesOnCounting_AlsoAfterARestart()
    {
        var (server, _) = World("begun");
        var ann = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(ann);
        Assert.True(server.StoryBegunForTest);
        server.RecordStoryMachineKillForTest();
        server.DisconnectLocalPlayerForTest(ann.State.PlayerId);
        server.RecordStoryMachineKillForTest();
        server.RecordStoryMilestoneForTest();
        Assert.Equal((2, 1), (server.StorySnapshot.Kills, server.StorySnapshot.Milestones));
        Close(server);

        (server, _) = World("begun");
        Assert.True(server.StoryBegunForTest);
        server.RecordStoryMachineKillForTest();
        Assert.Equal(3, server.StorySnapshot.Kills);
    }

    /// <summary>A row from before the world remembered the start: past the first beat, or a saved player who started it.</summary>
    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, false, true)]
    [InlineData(1, true, true)]
    public void AnOlderSave_IsReadAsBegun_WhenTheStoryHadMoved(int beats, bool starter, bool begun)
    {
        string name = $"row_{beats}_{starter}";
        var (server, _) = World(name, older: true);
        Close(server);

        var repo = Repo(name);
        repo.Initialize();
        repo.SaveStoryState(new StoredStoryState { StoryId = V, Milestones = 1, BeatsRevealed = beats, Active = true });
        if (starter)
        {
            var player = new PlayerState { PlayerId = "ann", Name = "Ann" };
            player.Milestones.Add(StoryPackKeys.Started(V));
            repo.SavePlayer(player);
        }

        repo.Dispose();
        (server, _) = World(name, older: true);
        Assert.Equal(begun, server.StoryBegunForTest);
        server.RecordStoryMachineKillForTest();
        Assert.Equal(begun ? 1 : 0, server.StorySnapshot.Kills);
        Assert.Equal(1, server.StorySnapshot.Milestones); // nothing earned is taken away
    }

    // ---------------- The thresholds (#4831) ----------------

    [Fact]
    public void ANewWorldHasTheLaterThresholds_AnOlderOneItsOwn_AlsoAfterARestartAndAStorySwitch()
    {
        foreach (bool older in new[] { false, true })
        {
            var expected = older ? OldThresholds : NewThresholds;
            string name = older ? "older" : "newer";
            var (server, _) = World(name, older: older);
            Assert.Equal(expected, server.StoryThresholdsForTest);
            Assert.Equal(older ? 0 : WorldMetadata.CurrentPacingVersion, server.Metadata.PacingVersion);

            server.RecordStoryFragmentForTest("a");
            server.RecordStoryFragmentForTest("b"); // six points
            Assert.Equal(older ? 2 : 1, server.StorySnapshot.BeatsRevealed);
            server.SetActiveStoryForTest("none");
            Assert.Empty(server.StoryThresholdsForTest);
            server.SetActiveStoryForTest(V);
            Assert.Equal(expected, server.StoryThresholdsForTest);
            Close(server);

            (server, _) = World(name, older: older);
            Assert.Equal(expected, server.StoryThresholdsForTest);
            Assert.Equal(older ? 2 : 1, server.StorySnapshot.BeatsRevealed);
            Close(server);
        }
    }

    [Fact]
    public void APackWithoutASecondList_KeepsItsOwnInANewWorld()
    {
        var pack = new StoryDefinition { Id = "plain", Beats = { new StoryBeat { Threshold = 0 }, new StoryBeat { Threshold = 7 } } };
        Assert.Same(pack, pack.ForPace(true));
        Assert.Same(pack, pack.ForPace(false));

        var vega = _content.Stories[V];
        Assert.Same(vega, vega.ForPace(false));
        Assert.Equal(NewThresholds, vega.ForPace(true).Beats.Select(b => b.Threshold));
        Assert.Equal(OldThresholds, vega.Beats.Select(b => b.Threshold)); // the shared content is not touched
        Assert.Equal(vega.Beats.Select(b => b.TextKey), vega.ForPace(true).Beats.Select(b => b.TextKey));
        Assert.Equal(new[] { GuardianBeat }, vega.Beats.Where(b => b.WaitsFor is not null).Select(b => b.Index));
        Assert.Equal(GuardianBeat, vega.Chapters.Single(c => c.Id == "guardian").FromBeat);
    }

    [Fact]
    public void TheValidator_NamesAPaceThatCannotWork()
    {
        string raw = File.ReadAllText(Path.Combine(TestPaths.DataDir(), "stories", V, "story.json"));
        List<string> Errors(Action<StoryDefinition> change)
        {
            var def = System.Text.Json.JsonSerializer.Deserialize<StoryDefinition>(raw, ContentLoader.JsonOptions)!;
            change(def);
            return StoryPackValidator.Validate(def, StoryPackValidationTests.Context())
                .Where(i => i.Severity == StoryPackIssueSeverity.Error).Select(i => i.Path).ToList();
        }

        Assert.Empty(Errors(_ => { }));
        Assert.Equal(new[] { "beats[3].newThreshold" }, Errors(d => d.Beats[3].NewThreshold = 19)); // below the beat before it
        Assert.Equal(new[] { "beats[5].waitsFor" }, Errors(d => d.Beats[5].WaitsFor!.OrScore = 59)); // below its own threshold
        Assert.Equal(new[] { "beats[5].waitsFor" }, Errors(d => d.Beats[5].WaitsFor!.DrillTier = 0));
        Assert.Contains("beats[5].waitsFor", Errors(d => d.Beats[5].WaitsFor!.ChipKey = string.Empty)); // a wait nobody explains
        Assert.Contains("beats[5].waitsFor.textKey", Errors(d => d.Beats[5].WaitsFor!.TextKey = "story.vega.wait.nowhere"));
        Assert.Contains("beats[5].waitsFor", Errors(d => d.Beats[5].WaitsFor!.NoSettlementsChipKey = string.Empty)); // half a pair
        Assert.Empty(Errors(d => (d.Beats[5].WaitsFor!.NoSettlementsTextKey, d.Beats[5].WaitsFor!.NoSettlementsChipKey) = (string.Empty, string.Empty)));
    }

    // ---------------- The wait before "The Guardian" (#4831) ----------------

    [Fact]
    public void ANewWorldWaitsAtSixtyPoints_AndGoesOnAtSeventy()
    {
        var (server, _) = World("seventy");
        FragmentsTo(server, 57);
        Assert.Equal(GuardianBeat, server.StorySnapshot.BeatsRevealed);
        Assert.Null(server.StoryWaitingFor()); // the score is not there yet: nothing to wait for

        FragmentsTo(server, 69);
        var wait = server.StoryWaitingFor();
        Assert.NotNull(wait);
        Assert.Equal((GuardianBeat, 69, 70, Wait, WaitChip), (wait!.Beat.Index, wait.Score, wait.ScoreNeeded, wait.TextKey, wait.ChipKey));
        Assert.Equal(GuardianBeat, server.StorySnapshot.BeatsRevealed);

        FragmentsTo(server, 72);
        Assert.Equal(GuardianBeat + 1, server.StorySnapshot.BeatsRevealed);
        Assert.Null(server.StoryWaitingFor());
    }

    [Fact]
    public void AnOlderWorldNeverWaits()
    {
        var (server, _) = World("older_gate", older: true);
        FragmentsTo(server, 50);
        Assert.Equal(GuardianBeat + 1, server.StorySnapshot.BeatsRevealed);
        Assert.Null(server.StoryWaitingFor());
    }

    [Theory]
    [InlineData("titanium_drill", true)]
    [InlineData("diamond_drill", true)]
    [InlineData("basic_drill", false)]
    public void ADrillOfTitaniumTier_OpensTheWait_HoweverItCame(string item, bool opens)
    {
        Assert.Equal(opens, GearRules.IsDrillOfTier(_content.GetItem(item)));
        var (server, t) = World("drill_" + item);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 60);
        Assert.NotNull(server.StoryWaitingFor());
        Give(p, item);
        server.TickStoryPaceForTest(p);
        Assert.Equal(opens, server.StoryWaitingFor() is null);
        Assert.Equal(GuardianBeat + (opens ? 1 : 0), server.StorySnapshot.BeatsRevealed);
        if (opens)
        {
            Assert.Equal("guardian", server.WorldChapterIdForTest); // the normal way: chapter, scene, message
            Assert.Equal(GuardianBeat + 1, t.To<StoryStateMessage>(p).Last().BeatsRevealed);
        }
    }

    [Fact]
    public void ADrillOnceOwned_CountsForGood_AlsoWhenItsOwnerIsGone()
    {
        var (server, _) = World("drill_past");
        var p = Join(server, 1, "Ann");
        Give(p, "titanium_drill");
        server.TickStoryPaceForTest(p);
        p.State.Inventory.SetSlot(3, new ItemStack(string.Empty, 0));
        server.DisconnectLocalPlayerForTest(p.State.PlayerId);
        Close(server);

        (server, _) = World("drill_past");
        Assert.Equal(_content.GetItem("titanium_drill")!.Tool!.Tier, server.Metadata.BestDrillTier);
        FragmentsTo(server, 60);
        Assert.Equal(GuardianBeat + 1, server.StorySnapshot.BeatsRevealed);
        p = Join(server, 1, "Ann");
        Assert.True(server.EvaluateStoryConditionForTest("world:better_drill_owned", p));
        Assert.False(server.EvaluateStoryConditionForTest("world:better_drill_owned", Join(server, 2, "Ben")));
    }

    [Theory]
    [InlineData("sandbox")]
    [InlineData("creative")]
    [InlineData("dense")]
    [InlineData("blueprints")]
    public void AWorldThatHandsThingsOut_OrTellsItsStoryDensely_DoesNotWait_AlsoWhenItBecomesOneLater(string how)
    {
        void Open(SvGameServer s)
        {
            switch (how)
            {
                case "dense": s.Metadata.RulesOverride!.StoryDensity = StoryDensity.Dense; break;
                case "blueprints": s.Metadata.CreativeUnlockAllBlueprints = true; break;
                default: s.ApplyWorldModeForTest(how); break;
            }
        }

        // The rule changes while the story waits: it goes on within a second.
        var (server, _) = World("late_" + how);
        var p = Join(server, 1, "Ann");
        FragmentsTo(server, 60);
        server.TickStoryPaceForTest(p);
        Assert.Equal(GuardianBeat, server.StorySnapshot.BeatsRevealed);
        Open(server);
        server.TickStoryPaceForTest(p);
        Assert.True(server.StorySnapshot.BeatsRevealed > GuardianBeat);

        // It was so from the start: no wait at all.
        (server, _) = World("early_" + how);
        Open(server);
        FragmentsTo(server, 60);
        Assert.True(server.StorySnapshot.BeatsRevealed > GuardianBeat);
        Assert.Null(server.StoryWaitingFor());
    }

    [Theory]
    [InlineData(WorldModes.Explorer)]
    [InlineData(WorldModes.Adventure)]
    [InlineData(WorldModes.Hard)]
    public void TheOtherModes_Wait(string mode)
    {
        var (server, _) = World("waits_" + mode);
        server.ApplyWorldModeForTest(mode);
        FragmentsTo(server, 60);
        Assert.NotNull(server.StoryWaitingFor());
    }

    [Fact]
    public void AnAdminsFastForward_DoesNotWait()
    {
        var (server, _) = World("admin");
        FragmentsTo(server, 57);
        server.AdminAdvanceStory(2); // 61 points
        Assert.Equal(GuardianBeat + 1, server.StorySnapshot.BeatsRevealed);

        (server, _) = World("admin_finale");
        server.AdminRevealFinale();
        Assert.Equal(NewThresholds.Length, server.StorySnapshot.BeatsRevealed);
    }

    /// <summary>Sparse density stretches the way: the score the wait reads is the scaled one, like the thresholds'.</summary>
    [Fact]
    public void InAScaledWorld_TheSeventyPointsAreScaledLikeTheThresholds()
    {
        var (server, _) = World("sparse", c => c.Rules.StoryDensity = StoryDensity.Sparse);
        FragmentsTo(server, 93); // 60.45 scaled
        Assert.NotNull(server.StoryWaitingFor());
        FragmentsTo(server, 108); // 70.2 scaled
        Assert.Null(server.StoryWaitingFor());
        Assert.Equal(GuardianBeat + 1, server.StorySnapshot.BeatsRevealed);
    }

    // ---------------- Half count in Hard Survival (#4835) ----------------

    [Fact]
    public void InHardSurvival_EverySecondMachineCounts_AndAModeChangeOnlySwitchesTheRule()
    {
        var (server, t) = World("half");
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        server.RecordStoryMachineKillForTest();
        server.RecordStoryMachineKillForTest();
        Assert.Equal(2, server.StorySnapshot.Kills);

        server.ApplyWorldModeForTest(WorldModes.Hard);
        for (int i = 0; i < 6; i++)
        {
            server.RecordStoryMachineKillForTest();
        }

        Assert.Equal(5, server.StorySnapshot.Kills);
        Assert.Equal(8, t.To<StoryStateMessage>(p).Last().MachineKills); // the Journal counts every machine
        server.RecordStoryMachineKillForTest(); // the first of the next pair
        Close(server);

        (server, _) = World("half");
        server.RecordStoryMachineKillForTest(); // its second, after a restart
        Assert.Equal(6, server.StorySnapshot.Kills);

        server.ApplyWorldModeForTest(WorldModes.Explorer);
        server.RecordStoryMachineKillForTest();
        Assert.Equal(7, server.StorySnapshot.Kills);
    }

    [Fact]
    public void AnOlderWorldInHardSurvival_CountsEveryMachine()
    {
        var (server, _) = World("half_older", older: true);
        server.BeginStoryForTest();
        server.ApplyWorldModeForTest(WorldModes.Hard);
        server.RecordStoryMachineKillForTest();
        server.RecordStoryMachineKillForTest();
        Assert.Equal(2, server.StorySnapshot.Kills);
    }

    // ---------------- "Better Tools" (#4832) ----------------

    /// <summary>Every recipe the mission counts makes what its step asks for, and none is forgotten.</summary>
    [Fact]
    public void BetterTools_CountsEveryDrillOfTitaniumTier_AndEveryWayToAPlate()
    {
        var mission = _content.Stories[V].Chapters.Single(c => c.Id == "service").Missions.Single(m => m.Id == Tools);
        Assert.True(mission.Beside);
        Assert.False(mission.Keep);
        var drills = _content.Recipes.Values
            .Where(r => r.Outputs.Any(o => GearRules.IsDrillOfTier(_content.GetItem(o.Item))))
            .Select(r => r.Key).ToHashSet();
        var plates = _content.Recipes.Values.Where(r => r.Outputs.Any(o => o.Item == "titanium_plate")).Select(r => r.Key);
        Assert.Equal(drills, mission.Steps[1].Objective.Arg.Split('|').ToHashSet());

        // A running step is followed by carrying what one of its recipes makes first: every such drill and the plate are among them.
        var made = mission.Steps[0].Objective.Arg.Split('|').Select(r => _content.GetRecipe(r)!.Outputs[0].Item).ToHashSet();
        Assert.Contains("titanium_plate", made);
        Assert.All(_content.Items.Values.Where(i => GearRules.IsDrillOfTier(i)), i => Assert.Contains(i.Key, made));
        Assert.Equal(drills.Concat(plates).ToHashSet(), mission.Steps[0].Objective.Arg.Split('|').ToHashSet());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BetterTools_RunsBesideTheChaptersSearch_FirstThePlateThenTheDrill_AlsoInAnOlderWorld(bool older)
    {
        var (server, t) = World("tools_" + older, older: older);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 21); // chapter 2 in both
        Missions(server, p);
        var running = server.RunningMissionsForTest(p);
        Assert.Contains(Tools, running);
        string search = Assert.Single(running, m => m != Tools); // neither waits for the other

        server.RaiseGameEventForTest(p, GameEventKeys.CraftAny, "titanium_plate");
        server.TickStoryMissionsForTest(p);
        Assert.Contains("story.vega.m.tools.2.start", t.LineKeys(p));
        Assert.Contains(Tools, server.RunningMissionsForTest(p));

        server.RaiseGameEventForTest(p, GameEventKeys.CraftAny, "titanium_drill");
        server.TickStoryMissionsForTest(p);
        Assert.Contains("story.vega.m.tools.2.done", t.LineKeys(p));
        Assert.Contains(StoryPackKeys.ChapterDone(V, Tools), p.State.Milestones);
        Assert.Contains(search, server.RunningMissionsForTest(p));
    }

    /// <summary>#4838: a client of v2026.12.30 has none of these texts. It hears the sentence, and its objective line and Journal
    /// name the thing.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BetterTools_AndTheWait_AreReadableForAnOlderClient(bool current)
    {
        var (server, t) = World("tools_client_" + current);
        var p = Join(server, 1, "Ann");
        if (current)
        {
            p.ClientFeatures.Add(ClientFeatures.Goals1);
        }

        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.Contains(Tools, server.RunningMissionsForTest(p));
        Assert.Equal(!current, t.Lines(p, PlateLine).Single().Text.Length > 0);
        var mission = Journal(server, t, p).Missions.Single(m => m.Id == Tools);
        Assert.Equal(current ? "story.vega.m.tools.title" : "item.titanium_drill.name", mission.TitleKey);
        Assert.Equal(current ? "story.vega.m.tools.1.obj" : "item.titanium_plate.name", mission.Steps[0].Key);

        FragmentsTo(server, 60);
        Missions(server, p);
        Assert.NotNull(server.StoryWaitingFor());
        Assert.Equal(current ? Wait : "item.titanium_drill.name", Journal(server, t, p).Leads.Single(l => l.Type == "wait").Key);
        string chip = current ? WaitChip : "item.titanium_drill.name";
        Assert.Equal(chip, t.To<ShipAiLine>(p).Last().ObjectiveKey);
        Assert.Contains(t.To<ObjectiveList>(p).Last().Items, row => row.Key == chip);
    }

    /// <summary>The world story as the player's Journal gets it.</summary>
    private static NetStoryPack Journal(SvGameServer server, RecordingTransport t, PlayerSession p)
    {
        server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new StoryPackIntent { PackId = V, Action = StoryPackActions.RequestStates }));
        return t.To<StoryPackStates>(p).Last().Packs.Single(x => x.Id == V);
    }

    [Fact]
    public void WhoHasOrHadABetterDrill_NeverGetsBetterTools()
    {
        var (server, t) = World("tools_skip");
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        Give(p, "titanium_drill");
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.DoesNotContain(Tools, server.RunningMissionsForTest(p));
        Assert.DoesNotContain(t.LineKeys(p), k => k.StartsWith("story.vega.m.tools.", StringComparison.Ordinal));
        Assert.NotEmpty(server.RunningMissionsForTest(p));
    }

    [Fact]
    public void ADrillThatWasNotCrafted_FinishesBetterTools()
    {
        var (server, _) = World("tools_gift");
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.Contains(Tools, server.RunningMissionsForTest(p));
        Give(p, "titanium_drill");
        Missions(server, p);
        Assert.DoesNotContain(Tools, server.RunningMissionsForTest(p));
        Assert.Contains(StoryPackKeys.ChapterDone(V, Tools), p.State.Milestones);
    }

    private const string PlateLine = "story.vega.m.tools.1.start";
    private const string DrillLine = "story.vega.m.tools.2.start";

    private static bool ToolsStepDone(PlayerSession p, int step) => p.State.Milestones.Contains(StoryPackKeys.StepDone(V, $"{Tools}.{step}"));

    /// <summary>Puts one item into the backpack or into the hold of the active ship.</summary>
    private static void Put(PlayerSession p, string item, bool hold)
    {
        if (hold)
        {
            Assert.Equal(0, p.Ships[p.ActiveShipId].Cargo.Add(item, 1, 1));
        }
        else
        {
            Give(p, item);
        }
    }

    /// <summary>A player in chapter 2 whose "Better Tools" asks for the plate.</summary>
    private static PlayerSession LooksForAPlate(SvGameServer server, RecordingTransport t)
    {
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.Contains(PlateLine, t.LineKeys(p));
        Assert.False(ToolsStepDone(p, 1));
        return p;
    }

    [Fact]
    public void APlatePaidForAJob_FinishesThePlateStep_WhileItRuns()
    {
        var content = TestContent.Fresh();
        content.Missions["first_iron"].Rewards = new List<ItemAmount> { new("titanium_plate", 1) };
        var (server, t) = World("plate_reward", content: content);
        var p = LooksForAPlate(server, t);

        server.AcceptMission(p.State.PlayerId, "first_iron");
        p.State.Missions.Single(m => m.MissionId == "first_iron").ObjectiveProgress[0] = 10;
        server.TurnInMission(p.State.PlayerId, "first_iron");
        Assert.True(server.EvaluateStoryConditionForTest("world:titanium_plate_carried", p));

        server.TickSkyLightMissionsForTest(p); // one second later
        Assert.True(ToolsStepDone(p, 1));
        Assert.Contains(DrillLine, t.LineKeys(p));
        Assert.Contains(Tools, server.RunningMissionsForTest(p));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoHasAPlateAlready_IsNotSentForOne(bool hold)
    {
        var (server, t) = World("plate_there_" + hold);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        Assert.False(server.EvaluateStoryConditionForTest("world:titanium_plate_carried", p));
        Put(p, "titanium_plate", hold);
        Assert.True(server.EvaluateStoryConditionForTest("world:titanium_plate_carried", p));
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.DoesNotContain(PlateLine, t.LineKeys(p));
        Assert.Contains(DrillLine, t.LineKeys(p)); // the drill's line is the briefing
        Assert.True(ToolsStepDone(p, 1));
        Assert.False(ToolsStepDone(p, 2));
    }

    [Theory]
    [InlineData("titanium_drill", false)]
    [InlineData("diamond_drill", true)]
    public void ADrillGivenWhileTheDrillStepRuns_FinishesTheMission(string drill, bool hold)
    {
        var (server, t) = World("drill_given_" + drill);
        var p = LooksForAPlate(server, t);
        Give(p, "titanium_plate");
        server.TickSkyLightMissionsForTest(p);
        Assert.True(ToolsStepDone(p, 1));
        Assert.False(ToolsStepDone(p, 2));

        Put(p, drill, hold);
        server.TickSkyLightMissionsForTest(p);
        Assert.True(ToolsStepDone(p, 2));
        Assert.Contains("story.vega.m.tools.2.done", t.LineKeys(p));
        Assert.Contains(StoryPackKeys.ChapterDone(V, Tools), p.State.Milestones);
        Assert.DoesNotContain(Tools, server.RunningMissionsForTest(p));
    }

    [Fact]
    public void APlateUsedUp_DoesNotBringThePlateStepBack_AlsoAfterARestart()
    {
        var (server, t) = World("plate_spent");
        var p = LooksForAPlate(server, t);
        Give(p, "titanium_plate");
        server.TickSkyLightMissionsForTest(p);
        Assert.True(ToolsStepDone(p, 1));
        p.State.Inventory.SetSlot(3, new ItemStack(string.Empty, 0));
        Assert.False(server.EvaluateStoryConditionForTest("world:titanium_plate_carried", p));
        Missions(server, p);
        AssertDrillStepRuns(server, p);
        Assert.Single(t.LineKeys(p), k => k == PlateLine);
        Close(server);

        (server, t) = World("plate_spent");
        p = Join(server, 1, "Ann");
        Missions(server, p);
        AssertDrillStepRuns(server, p);
        Assert.DoesNotContain(PlateLine, t.LineKeys(p));
    }

    private static void AssertDrillStepRuns(SvGameServer server, PlayerSession p)
    {
        var steps = server.JournalMissionsForTest(p).Single(m => m.Id == Tools).Steps;
        Assert.Equal(new[] { StoryChapterStates.Done, StoryChapterStates.Active }, steps.Select(s => s.State));
    }

    /// <summary>An unfinished "Better Tools" goes when its chapter does: in an older world nothing waits for it.</summary>
    [Fact]
    public void AnUnfinishedBetterTools_HoldsNothingUp()
    {
        var (server, _) = World("tools_left", older: true);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 21);
        Missions(server, p);
        Assert.Contains(Tools, server.RunningMissionsForTest(p));
        FragmentsTo(server, 51);
        Assert.Equal("guardian", server.WorldChapterIdForTest);
        Missions(server, p);
        Assert.Equal(new[] { "m_runes" }, server.RunningMissionsForTest(p));
    }

    // ---------------- What the player sees while the story waits (#4832) ----------------

    [Fact]
    public void WhileTheStoryWaits_TheObjectiveLineAndTheJournalSaySo_AndStopWhenItGoesOn()
    {
        var (server, _) = World("wait_shown");
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 57);
        Assert.NotEqual(WaitChip, server.StoryObjectiveForTest(p).Key);
        Assert.DoesNotContain(server.JournalLeadsForTest(p), l => l.Type == "wait");

        FragmentsTo(server, 60);
        Assert.Equal((WaitChip, ObjectiveSources.Story), (server.StoryObjectiveForTest(p).Key, server.StoryObjectiveForTest(p).Source));
        var row = server.JournalLeadsForTest(p)[0];
        Assert.Equal(("wait", Wait, true), (row.Type, row.Key, row.Current));
        Assert.Single(server.JournalLeadsForTest(p), l => l.Current);

        Give(p, "titanium_drill");
        server.TickStoryPaceForTest(p);
        Assert.NotEqual(WaitChip, server.StoryObjectiveForTest(p).Key);
        Assert.DoesNotContain(server.JournalLeadsForTest(p), l => l.Type == "wait");
    }

    /// <summary>A world created without settlements has no monuments either, and its net fragments can all be found already:
    /// its texts name new star systems, which always count.</summary>
    [Fact]
    public void WithoutSettlements_TheWaitSendsNobodyToOne()
    {
        var (server, _) = World("wait_alone", c => c.World.Settlements = Frequency.Off);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        FragmentsTo(server, 60);
        var wait = server.StoryWaitingFor()!;
        Assert.Equal((Wait + "_alone", Wait + "_alone.obj"), (wait.TextKey, wait.ChipKey));
        Assert.Equal(wait.ChipKey, server.StoryObjectiveForTest(p).Key);
        Assert.Equal(wait.TextKey, server.JournalLeadsForTest(p)[0].Key);
        var en = _content.CreateLocalizer(GameLocale.English);
        foreach (string text in new[] { en.Get(wait.TextKey), en.Get(wait.ChipKey) })
        {
            Assert.Contains("systems", text, StringComparison.Ordinal);
            Assert.DoesNotContain("fragment", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("settlement", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("monument", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>"Better Tools" keeps running while the story waits, but one row of the Journal is marked: the wait.</summary>
    [Fact]
    public void WhileTheStoryWaits_OnlyTheWaitIsMarkedInTheJournal()
    {
        var (server, t) = World("wait_one_mark");
        var p = LooksForAPlate(server, t);
        Assert.Contains(server.JournalMissionsForTest(p).SelectMany(m => m.Steps), s => s.OnChip);
        FragmentsTo(server, 60);
        Assert.NotNull(server.StoryWaitingFor());
        Assert.Contains(Tools, server.RunningMissionsForTest(p));
        Assert.DoesNotContain(server.JournalMissionsForTest(p).SelectMany(m => m.Steps), s => s.OnChip);
        Assert.Equal("wait", Assert.Single(server.JournalLeadsForTest(p), l => l.Current).Type);

        Give(p, "titanium_plate"); // the mission goes on underneath
        server.TickSkyLightMissionsForTest(p);
        Assert.True(ToolsStepDone(p, 1));
    }

    [Fact]
    public void WhoHasNotStartedTheStory_IsToldNothingOfTheWait()
    {
        var (server, _) = World("wait_hidden", Train);
        var p = Join(server, 1, "Ann");
        FragmentsTo(server, 60);
        Assert.DoesNotContain(StoryPackKeys.Started(V), p.State.Milestones);
        Assert.NotNull(server.StoryWaitingFor());
        Assert.NotEqual(WaitChip, server.StoryObjectiveForTest(p).Key);
    }

    // ---------------- "Start the story now" (#4832) ----------------

    private static void Train(ServerConfig c) => c.Rules.TutorialPolicy = new GameRules().TutorialPolicy;

    /// <summary>Whole seconds of play; an active player looks around in each of them.</summary>
    private static void Play(SvGameServer server, PlayerSession p, int seconds, bool active = true)
    {
        for (int i = 0; i < seconds; i++)
        {
            server.AdvanceUptimeForTest(1.0);
            p.State.Yaw += active ? 1f : 0f;
            server.TickStoryPaceForTest(p);
        }
    }

    [Fact]
    public void WhoLeavesTheTrainingAlone_HearsOfStartTheStoryNow_Once()
    {
        var (server, t) = World("start_now", Train);
        var p = Join(server, 1, "Ann");
        NoScenes(server, p);
        Play(server, p, (int)SvGameServer.StoryStartHintAfterSeconds - 60);
        Assert.DoesNotContain(SvGameServer.StoryStartHintLine, t.LineKeys(p));
        Play(server, p, 200);
        Assert.Single(t.LineKeys(p), k => k == SvGameServer.StoryStartHintLine);
        Play(server, p, 2000);
        Assert.Single(t.LineKeys(p), k => k == SvGameServer.StoryStartHintLine);
    }

    /// <summary>The time without progress is saved with the player: two sessions of eight minutes are enough, and a third one
    /// hears nothing more.</summary>
    [Fact]
    public void ShortSessions_AddUp_UntilVegaMentionsStartTheStoryNow_Once()
    {
        int[] heard = { 0, 1, 0 };
        for (int session = 0; session < heard.Length; session++)
        {
            var (server, t) = World("start_now_sessions", Train);
            var p = Join(server, 1, "Ann");
            NoScenes(server, p);
            Play(server, p, 8 * 60);
            Assert.Equal(heard[session], t.LineKeys(p).Count(k => k == SvGameServer.StoryStartHintLine));
            server.DisconnectLocalPlayerForTest(p.State.PlayerId);
            Close(server);
        }
    }

    [Theory]
    [InlineData("away")]
    [InlineData("moved")]
    [InlineData("hurt")]
    [InlineData("no_story")]
    [InlineData("started")]
    public void VegaDoesNotMentionIt_When(string why)
    {
        var (server, t) = World("start_now_" + why, Train);
        var p = Join(server, 1, "Ann");
        NoScenes(server, p);
        if (why == "no_story")
        {
            server.SetActiveStoryForTest("none");
        }
        else if (why == "started")
        {
            server.StartStoryTrackForTest(p);
            NoScenes(server, p);
        }

        Play(server, p, 30);
        if (why == "moved")
        {
            // Ten minutes without a step, then one is done: the wait starts over.
            server.SetTrainingIdleForTest(p, SvGameServer.StoryStartHintAfterSeconds - 5);
            string step = server.ChipStepForTest(p, SvGameServer.OfficialTutorialPackId)!;
            server.HandlePayloadForTest(1, NetCodec.Encode(new StoryPackIntent
            {
                PackId = SvGameServer.OfficialTutorialPackId,
                Action = StoryPackActions.SkipStep,
                StepId = step,
            }));
            Assert.NotEqual(step, server.ChipStepForTest(p, SvGameServer.OfficialTutorialPackId));
            Play(server, p, 60);
        }
        else if (why == "hurt")
        {
            server.SetTrainingIdleForTest(p, SvGameServer.StoryStartHintAfterSeconds);
            for (int i = 0; i < 60; i++)
            {
                p.State.Health = 90f - i;
                Play(server, p, 1);
            }
        }
        else
        {
            Play(server, p, (int)SvGameServer.StoryStartHintAfterSeconds + 200, active: why != "away");
        }

        Assert.DoesNotContain(SvGameServer.StoryStartHintLine, t.LineKeys(p));
    }

    // ---------------- The whole arc ----------------

    /// <summary>Fragments, machines and missions as a player collects them, without ever owning a better drill: every world and
    /// mode gets to the last beat with the same score.</summary>
    [Theory]
    [InlineData(WorldModes.Sandbox, false)]
    [InlineData(WorldModes.Adventure, false)]
    [InlineData(WorldModes.Explorer, false)]
    [InlineData(WorldModes.Hard, false)]
    [InlineData(WorldModes.Creative, false)]
    [InlineData(WorldModes.Explorer, true)]
    [InlineData(WorldModes.Hard, true)]
    public void TheWholeArc_ReachesItsEnd(string mode, bool older)
    {
        var (server, _) = World($"arc_{mode}_{older}", older: older);
        server.ApplyWorldModeForTest(mode);
        var p = Join(server, 1, "Ann");
        server.StartStoryTrackForTest(p);
        int last = server.StoryThresholdsForTest.Count;
        int before = server.StorySnapshot.BeatsRevealed;
        for (int round = 0; round < 200 && server.StorySnapshot.BeatsRevealed < last; round++)
        {
            server.RecordStoryMachineKillForTest();
            server.RecordStoryMilestoneForTest();
            if (round % 3 == 0)
            {
                server.RecordStoryFragmentForTest("arc_" + round);
            }

            server.TickStoryPaceForTest(p);
            Assert.InRange(server.StorySnapshot.BeatsRevealed, before, last); // it never goes back
            before = server.StorySnapshot.BeatsRevealed;
        }

        Assert.Equal(last, server.StorySnapshot.BeatsRevealed);
        Assert.InRange(server.StoryProgressShownForTest, 204, 210);
        Assert.True(server.IsGuardianSystemRevealedForTest);
    }
}

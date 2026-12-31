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
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4895: while a story step asks to build something behind a blueprint, the objective line of a free player names
/// the blueprint, then the missing material, then the step — in the world story, its leads and the projects. Nothing changes
/// for the guided path, for older clients, for steps that need no blueprint, or for a blueprint the story still hides.</summary>
public sealed class StepNeedsTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string Q = SvGameServer.QuestPackId;
    private const string Research = "vega.goal.blueprint";
    private const string Get = "vega.goal.path_get";
    private const string Drill = "story.vega.m.tools.2.obj";

    private static readonly string[] Newest = { ClientFeatures.Packs1, ClientFeatures.Cutscenes1, ClientFeatures.Goals1, ClientFeatures.Path1 };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_step_needs_" + Guid.NewGuid().ToString("N"));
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

    private (SvGameServer Server, RecordingTransport Transport) World(string world, Action<ServerConfig>? configure = null)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
        }.Lean();
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        configure?.Invoke(config);
        var transport = new RecordingTransport();
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static PlayerSession Join(SvGameServer server, params string[] features)
    {
        server.HandlePayloadForTest(1, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Ann",
            Features = features.Length > 0 ? features : Newest,
        }));
        return server.Sessions[1];
    }

    private static void Settle(SvGameServer server, PlayerSession p)
    {
        for (int i = 0; i < 46; i++)
        {
            server.AdvanceUptimeForTest(Math.Max(SvGameServer.CutsceneCooldownSeconds, SvGameServer.BesideMissionQuietSeconds + 1.0));
            server.TickCutscenesForTest(p);
            server.TickStoryMissionsForTest(p);
        }
    }

    /// <summary>"Better Tools" asks for the drill, and nothing else of the chapter is on the line.</summary>
    private static PlayerSession WantsTheDrill(SvGameServer server, params string[] features)
    {
        var p = Join(server, features);
        server.StartStoryTrackForTest(p);
        for (int i = 0; server.StorySnapshot.Fragments * 3 < 21; i++)
        {
            server.RecordStoryFragmentForTest("needs_" + i);
        }

        Settle(server, p);
        foreach (string other in server.RunningMissionsForTest(p).Where(m => m != "m_tools").ToList())
        {
            Act(server, p, V, StoryPackActions.SkipChapter, other);
        }

        Settle(server, p);
        server.RaiseGameEventForTest(p, GameEventKeys.CraftAny, "titanium_plate");
        server.TickStoryMissionsForTest(p);
        return p;
    }

    private static void Act(SvGameServer server, PlayerSession p, string pack, string action, string chapter)
        => server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new StoryPackIntent { PackId = pack, Action = action, ChapterId = chapter }));

    private static (string? Key, string? Arg) Line(SvGameServer server) => (server.ObjectiveKeyForTest("Ann"), server.ObjectiveArgForTest("Ann"));

    private static string Two(string first, string second) => first + LineText.ArgSeparator + second;

    private static void Give(PlayerSession p, string item, int count) => p.State.Inventory.Add(item, count, 999);

    /// <summary>A bare pack, so the test alone decides what is there.</summary>
    private static void EmptyHands(PlayerSession p)
    {
        for (int i = 0; i < p.State.Inventory.Slots.Count; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        for (int i = 0; i < p.Ships[p.ActiveShipId].Cargo.Slots.Count; i++)
        {
            p.Ships[p.ActiveShipId].Cargo.SetSlot(i, null);
        }
    }

    [Fact]
    public void TheDrill_AsksForTheBlueprint_ThenForTheFirstMissingMaterial_ThenForTheDrill()
    {
        var (server, t) = World("drill");
        var p = WantsTheDrill(server);
        EmptyHands(p);
        Assert.Equal((Research, "Titanium Drill"), Line(server));
        Assert.Equal((0, 0), server.ObjectiveCounterForTest("Ann"));
        Assert.Equal((ObjectiveSources.Story, V), (server.ObjectiveSourceForTest("Ann"), server.ObjectivePackForTest("Ann")));

        p.State.UnlockedBlueprints.Add("titanium_drill");
        Assert.Equal((Get, Two("Titanium Drill", "Titanium Plate")), Line(server));
        Give(p, "titanium_plate", 1);
        Assert.Equal((1, 4), server.ObjectiveCounterForTest("Ann"));

        p.Ships[p.ActiveShipId].Cargo.Add("titanium_plate", 3, 999); // the hold counts
        Assert.Equal((Get, Two("Titanium Drill", "Cable")), Line(server));
        Give(p, "cable", 4);
        Give(p, "energy_cell_1", 2);
        Give(p, "iron_plate", 4);
        Assert.Equal((Drill, string.Empty), Line(server));

        // The Journal shows the step itself, whatever is missing.
        EmptyHands(p);
        Act(server, p, V, StoryPackActions.RequestStates, string.Empty);
        var mission = t.To<StoryPackStates>(p).Last().Packs.Single(x => x.Id == V).Missions.Single(m => m.Id == "m_tools");
        Assert.Contains(mission.Steps, step => step.Key == Drill);
    }

    [Fact]
    public void AnotherDrillThePlayerCanMake_KeepsTheStepsOwnText()
    {
        var (server, _) = World("other_drill");
        var p = WantsTheDrill(server);
        EmptyHands(p);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        p.State.UnlockedBlueprints.Add("mining_beam");
        foreach (var need in _content.GetRecipe("mining_beam")!.Inputs)
        {
            Give(p, need.Item, need.Count);
        }

        Assert.Equal((Drill, string.Empty), Line(server));
    }

    [Theory]
    [InlineData("guided")]
    [InlineData("creative")]
    [InlineData("old client")]
    public void TheGuidedPath_Creative_AndAnOlderClient_KeepTheStepsText(string who)
    {
        var (server, _) = World("keep_" + who[..3], c => c.Rules.GameMode = who == "creative" ? GameMode.Creative : c.Rules.GameMode);
        var p = who == "old client" ? WantsTheDrill(server, ClientFeatures.Packs1, ClientFeatures.Cutscenes1) : WantsTheDrill(server);
        EmptyHands(p);
        p.State.PathMode = who == "guided" ? PathModes.Guided : PathModes.Free;
        p.State.UnlockedBlueprints.Remove("titanium_drill");
        Assert.NotEqual(Research, Line(server).Key);
        Assert.NotEqual(Get, Line(server).Key);
    }

    [Fact]
    public void AClientThatKnowsNoMaterialText_HearsOfTheBlueprint_ThenTheStep()
    {
        var (server, _) = World("shipped");
        var p = WantsTheDrill(server, ClientFeatures.Packs1, ClientFeatures.Cutscenes1, ClientFeatures.Goals1); // v2026.12.31
        EmptyHands(p);
        Assert.Equal(Research, Line(server).Key);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        Assert.Equal(Drill, Line(server).Key);
    }

    /// <summary>A plate can be bought, earned or smelted: the step before the drill keeps its words.</summary>
    [Fact]
    public void AStepWithoutABlueprint_KeepsItsText()
    {
        var (server, _) = World("plate");
        var p = Join(server);
        server.StartStoryTrackForTest(p);
        EmptyHands(p);
        var step = server.StepLineForTest(p, V, "m_tools.1");
        Assert.Equal("story.vega.m.tools.1.obj", step.Key);
    }

    [Theory]
    [InlineData("m_radar.2", "radar_array")]
    [InlineData("m_jump.2", "jump_generator")]
    public void AShipModule_AsksForItsBlueprint_ThenForItsMaterial(string step, string module)
    {
        var (server, _) = World(module);
        var p = Join(server);
        server.StartStoryTrackForTest(p);
        EmptyHands(p);
        string plan = _content.GetShipModule(module)!.RequiredBlueprint!;
        var first = Prerequisites(plan).First();
        Assert.Equal((Research, En(_content.GetBlueprint(first)!.NameKey)), server.StepLineForTest(p, V, step));

        foreach (string known in Prerequisites(plan))
        {
            p.State.UnlockedBlueprints.Add(known);
        }

        var need = _content.GetShipModule(module)!.BuildCost[0];
        Assert.Equal((Get, Two(En(_content.GetShipModule(module)!.NameKey), En(_content.GetItem(need.Item)!.NameKey))), server.StepLineForTest(p, V, step));
    }

    /// <summary>The blueprint and everything before it, in the order it can be researched.</summary>
    private IEnumerable<string> Prerequisites(string blueprint)
        => _content.GetBlueprint(blueprint)!.Prerequisites.SelectMany(Prerequisites).Append(blueprint).Distinct();

    private string En(string key) => _content.CreateLocalizer(GameLocale.English).Get(key);

    [Fact]
    public void AProject_NamesWhatIsMissing_AndOneOfSeveralThingsThatCanBeMadeEndsTheSearch()
    {
        var (server, _) = World("project");
        var p = Join(server);
        EmptyHands(p);
        Assert.Equal(Research, server.StepLineForTest(p, Q, "matter.2").Key);
        p.State.UnlockedBlueprints.Add("matter_forge");
        Assert.Equal(Get, server.StepLineForTest(p, Q, "matter.2").Key);

        Assert.Equal(Get, server.StepLineForTest(p, Q, "matter.3").Key);
        foreach (var need in _content.GetRecipe("compact_sand")!.Inputs)
        {
            Give(p, need.Item, need.Count);
        }

        Assert.Equal("story.quests.matter.3.chip", server.StepLineForTest(p, Q, "matter.3").Key);
    }

    [Fact]
    public void ABlueprintTheStoryStillHides_IsNotNamed()
    {
        var (server, _) = World("hidden");
        var p = Join(server);
        EmptyHands(p);
        string hidden = _content.GetRecipe("song_disc_crossing")!.RequiredBlueprint!;
        Assert.DoesNotContain(hidden, p.State.UnlockedBlueprints);
        var line = server.StepLineForTest(p, "sounders", "s9.3");
        Assert.NotEqual(Research, line.Key);
        Assert.NotEqual(Get, line.Key);
    }
}

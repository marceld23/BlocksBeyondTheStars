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
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4895: while a story step asks to build something, the objective line names the blueprint, then the missing material,
/// then the step — in the world story, its leads and the projects. Since #4908 it goes all the way down, for guided players too:
/// a station nobody has yet, a place for it, the walk to it. Nothing changes in Creative, for older clients, or for a
/// blueprint the story still hides.</summary>
public sealed class StepNeedsTests : IDisposable
{
    private const string V = StoryRegistry.DefaultStoryId;
    private const string Q = SvGameServer.QuestPackId;
    private const string Research = "vega.goal.blueprint";
    private const string Get = "vega.goal.path_get";
    private const string MakeFirst = "vega.goal.path_make";
    private const string Place = "vega.goal.path_place";
    private const string FromHold = "vega.goal.mission_from_hold";
    private const string MakeHere = "vega.goal.craft";
    private const string Plate = "story.vega.m.tools.1.obj";
    private const string Drill = "story.vega.m.tools.2.obj";

    private static readonly string[] Shipped = { ClientFeatures.Packs1, ClientFeatures.Cutscenes1, ClientFeatures.Goals1, ClientFeatures.Path1 }; // v2027.1.1
    private static readonly string[] Newest = Shipped.Append(ClientFeatures.Goals2).ToArray();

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
        var p = WantsAPlate(server, features);
        server.RaiseGameEventForTest(p, GameEventKeys.CraftAny, "titanium_plate");
        server.TickStoryMissionsForTest(p);
        return p;
    }

    /// <summary>"Better Tools" asks for the plate, and nothing else of the chapter is on the line.</summary>
    private static PlayerSession WantsAPlate(SvGameServer server, params string[] features)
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

    /// <summary>A forge in the block grid, two steps from the player.</summary>
    private void Forge(SvGameServer server, PlayerSession p, bool there)
    {
        var at = new Vector3i((int)Math.Floor(p.State.Position.X) + 2, (int)Math.Floor(p.State.Position.Y), (int)Math.Floor(p.State.Position.Z));
        server.World.SetBlock(at, there ? _content.GetBlock("forge")!.NumericId : default);
    }

    /// <summary>#4908: every rung of the way to a plate, for a player who never had a forge. The goal stays in the sentence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePlate_LeadsToTheForge_ToItsPlace_AndBackToThePlate(bool guided)
    {
        var (server, _) = World("ladder_" + guided);
        var p = WantsAPlate(server);
        p.State.PathMode = guided ? PathModes.Guided : PathModes.Free;
        EmptyHands(p);
        p.State.AboardShip = false;
        Forge(server, p, false);
        var hold = p.Ships[p.ActiveShipId].Cargo;
        (string?, string?) For(string key, string what) => (key, Two("Titanium Plate", what));

        Assert.Equal(For(Get, "Stone"), Line(server));
        Assert.Equal((0, 6), server.ObjectiveCounterForTest("Ann"));
        Give(p, "stone", 6);
        Assert.Equal(For(Get, "Iron Plate"), Line(server));
        Assert.Equal((0, 4), server.ObjectiveCounterForTest("Ann"));
        hold.Add("iron_plate", 4, 999);
        Assert.Equal(For(MakeFirst, "Forge"), Line(server));
        Assert.Equal((0, 0), server.ObjectiveCounterForTest("Ann"));

        EmptyHands(p);
        p.State.AchievementCounters[AchievementCounters.Craft("forge")] = 1; // it was made
        hold.Add("forge", 1, 999);
        Assert.Equal(For(FromHold, "Forge"), Line(server));
        EmptyHands(p);
        Give(p, "forge", 1);
        Assert.Equal(For(Place, "Forge"), Line(server));

        EmptyHands(p);
        Forge(server, p, true);
        Assert.Equal(For(Get, "Titanium Ore"), Line(server));
        Assert.Equal((0, 2), server.ObjectiveCounterForTest("Ann"));
        hold.Add("titanium_ore", 2, 999);
        Assert.Equal(For(FromHold, "Titanium Ore"), Line(server));
        EmptyHands(p);
        Give(p, "titanium_ore", 2);
        Assert.Equal(For(MakeHere, "Forge"), Line(server));
        Forge(server, p, false); // walked away from it
        Assert.Equal(For(Place, "Forge"), Line(server));
        Assert.Equal((ObjectiveSources.Story, V), (server.ObjectiveSourceForTest("Ann"), server.ObjectivePackForTest("Ann")));

        // Bought, earned or made: whoever has a plate is through.
        Give(p, "titanium_plate", 1);
        server.TickStoryMissionsForTest(p);
        server.TickSkyLightMissionsForTest(p);
        Assert.Equal("Titanium Drill", Line(server).Arg!.Split(LineText.ArgSeparator)[0]); // its blueprint, or its next part
    }

    /// <summary>Aboard with the refinery module no forge is needed.</summary>
    [Fact]
    public void WithARefineryInTheShip_ThePlateAsksForTheOre_ThenSendsToTheRefinery()
    {
        var (server, _) = World("refinery");
        var p = WantsAPlate(server);
        EmptyHands(p);
        p.State.PathMode = PathModes.Guided;
        Assert.DoesNotContain("refinery", server.GuidedPathForTest.StateOf(p).Stations);
        p.Ships[p.ActiveShipId].Modules.Add("refinery");
        var told = server.GuidedPathForTest.StateOf(p);
        Assert.True(told.StationsTold);
        Assert.Contains("refinery", told.Stations); // the card on the screen must not ask for a forge ("0/1") on foot
        Assert.Equal((Get, Two("Titanium Plate", "Titanium Ore")), Line(server));
        p.Ships[p.ActiveShipId].Cargo.Add("titanium_ore", 2, 999);
        Assert.Equal((MakeHere, Two("Titanium Plate", "Refinery in your ship")), Line(server));
    }

    /// <summary>A self-built ship has no workshop, and a workbench is made at one: the line must not ask for the impossible.</summary>
    [Fact]
    public void WithoutAnyWorkshop_NoStationIsAskedFor_TheStepKeepsItsText()
    {
        var (server, _) = World("no_workshop");
        var p = WantsAPlate(server);
        EmptyHands(p);
        p.State.AboardShip = false;
        Forge(server, p, false);
        Assert.Equal(Get, Line(server).Key);
        Assert.NotEqual(0, p.Ships[p.ActiveShipId].Modules.RemoveAll(m => m == "workshop"));
        Give(p, "stone", 99);
        Give(p, "iron_plate", 99);
        Give(p, "iron_ore", 99);
        Give(p, "carbon", 99);
        Assert.Equal(Plate, Line(server).Key);
        Assert.Equal(Plate, server.StepLineForTest(p, V, "m_tools.1").Key);

        Give(p, "workbench", 1); // with one in the bag there is a way again
        Assert.Equal((Place, Two("Titanium Plate", "Workbench")), Line(server));
    }

    /// <summary>A client of v2027.1.1 does not know "make this first" and "place it": it reads a sentence it has.</summary>
    [Fact]
    public void AShippedClient_NeverGetsATextItLacks()
    {
        var (server, _) = World("ladder_old");
        var p = WantsAPlate(server, Shipped);
        EmptyHands(p);
        p.State.AboardShip = false;
        Forge(server, p, false);
        Give(p, "stone", 6);
        Give(p, "iron_plate", 4);
        Assert.Equal((Get, Two("Titanium Plate", "Forge")), Line(server));
        EmptyHands(p);
        Give(p, "forge", 1);
        Assert.Equal((Get, Two("Titanium Plate", "Titanium Ore")), Line(server)); // "you have everything" comes only once that is true
        Give(p, "titanium_ore", 2);
        Assert.Equal((MakeHere, Two("Titanium Plate", "Forge")), Line(server));
    }

    [Theory]
    [InlineData("creative")]
    [InlineData("old client")]
    public void Creative_AndAnOlderClient_KeepTheStepsText(string who)
    {
        var (server, _) = World("keep_" + who[..3], c => c.Rules.GameMode = who == "creative" ? GameMode.Creative : c.Rules.GameMode);
        var p = who == "old client" ? WantsTheDrill(server, ClientFeatures.Packs1, ClientFeatures.Cutscenes1) : WantsTheDrill(server);
        EmptyHands(p);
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

    /// <summary>A thing of the hand or the workshop with everything there needs no other words than the step's.</summary>
    [Fact]
    public void AStepThatCanBeDoneNow_KeepsItsText()
    {
        var (server, _) = World("plate");
        var p = Join(server);
        server.StartStoryTrackForTest(p);
        EmptyHands(p);
        Give(p, "titanium_block", 1); // the workshop takes it apart into plates
        Assert.Equal(Plate, server.StepLineForTest(p, V, "m_tools.1").Key);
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

        // The sand is there, so the line is about the sand: first the station, and with it aboard the way to it (#4908).
        string sand = En(_content.GetItem(_content.GetRecipe("compact_sand")!.Outputs[0].Item)!.NameKey);
        Assert.StartsWith(sand + LineText.ArgSeparator, server.StepLineForTest(p, Q, "matter.3").Arg, StringComparison.Ordinal);
        p.Ships[p.ActiveShipId].Modules.Add("transmuter");
        var make = server.StepLineForTest(p, Q, "matter.3");
        Assert.Equal(MakeHere, make.Key);
        Assert.StartsWith(sand + LineText.ArgSeparator, make.Arg, StringComparison.Ordinal);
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

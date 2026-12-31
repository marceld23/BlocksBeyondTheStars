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
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// VEGA's projects (#4876–#4881, <c>data/stories/quests</c>), played on the real server: each of the five to its end with both
/// kinds of stand-ins, the gifts of a finished step (once, silent, owed while the backpack is full), a running step's second
/// look every second, a project left and taken up again, and the client without <c>path1</c> that never hears of them.
/// </summary>
public sealed class QuestPackTests : IDisposable
{
    private const string Q = SvGameServer.QuestPackId;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_quests_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        CloseRepos();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private void CloseRepos()
    {
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        _repos.Clear();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    // ---------------- The bench ----------------

    /// <summary>A world without the training and without a world story, so a project is the only voice.</summary>
    private (SvGameServer Server, RecordingTransport Transport) World(string world, Action<ServerConfig>? configure = null, GameContent? content = null)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 11,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceBanditCamps = false,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        config.World.Wrecks = Frequency.Frequent;
        configure?.Invoke(config);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var server = new SvGameServer(config, content ?? _content, transport, repo);
        server.Start();
        return (server, transport);
    }

    private static readonly string[] Newest = { ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1, ClientFeatures.Path1 };

    /// <summary>What a shipped client of v2026.12.31 announces.</summary>
    private static readonly string[] Shipped = { ClientFeatures.Packs1, ClientFeatures.Choices1, ClientFeatures.Goals1 };

    private static PlayerSession Join(SvGameServer server, int conn = 1, string name = "Pilot", string[]? features = null)
    {
        server.HandlePayloadForTest(conn, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = features ?? Newest,
        }));
        return server.Sessions[conn];
    }

    private static void Deliver(SvGameServer server, PlayerSession who, object message)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));

    private static void Act(SvGameServer server, PlayerSession p, string action, string chapter)
        => Deliver(server, p, new StoryPackIntent { PackId = Q, Action = action, ChapterId = chapter });

    private static void Start(SvGameServer server, PlayerSession p, string chapter) => Act(server, p, StoryPackActions.StartChapter, chapter);

    private static void Event(SvGameServer server, PlayerSession p, string key, string arg = "", int amount = 1)
        => server.RaiseGameEventForTest(p, key, arg, amount);

    private static bool Has(PlayerSession p, string milestone) => p.State.Milestones.Contains(milestone);

    private static bool Done(PlayerSession p, string step) => Has(p, StoryPackKeys.StepDone(Q, step));

    private static bool Skipped(PlayerSession p, string step) => Has(p, StoryPackKeys.StepSkipped(Q, step));

    private static bool Through(PlayerSession p, string chapter) => Has(p, StoryPackKeys.ChapterDone(Q, chapter));

    private static bool Knows(PlayerSession p, string blueprint) => p.State.UnlockedBlueprints.Contains(blueprint);

    private static int Holds(PlayerSession p, string item)
        => p.State.Inventory.CountOf(item) + p.Ships[p.ActiveShipId].Cargo.CountOf(item);

    private static void Give(PlayerSession p, string item, int count) => p.State.Inventory.Add(item, count, 999);

    private static string? Step(SvGameServer server, PlayerSession p) => server.ChipStepForTest(p, Q);

    private static void MarkDone(PlayerSession p, params string[] steps)
    {
        foreach (string step in steps)
        {
            p.State.Milestones.Add(StoryPackKeys.StepDone(Q, step));
        }
    }

    private void Put(SvGameServer server, PlayerSession p, string block, int dx, int dz)
        => server.World.SetBlock(new Vector3i((int)p.State.Position.X + dx, (int)p.State.Position.Y, (int)p.State.Position.Z + dz),
            _content.GetBlock(block)!.NumericId);

    /// <summary>A player on foot in clear air, with a workbench in reach.</summary>
    private void OnFoot(SvGameServer server, PlayerSession p)
    {
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(30.5f, 120f, 30.5f);
        Put(server, p, "workbench", 1, 0);
    }

    /// <summary>Brings the player to a world whose star system has a wreck or a debris field left for them.</summary>
    private static CelestialBody ParkNearSalvage(SvGameServer server, PlayerSession p)
    {
        foreach (var system in server.Galaxy.Systems.OrderBy(s => s.Bodies.Any(b => b.Id == p.CurrentLocationId) ? 0 : 1))
        {
            var salvage = system.Bodies.FirstOrDefault(b => b.Kind == CelestialKind.Wreck);
            var anchor = system.Bodies.FirstOrDefault(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType));
            if (salvage is null || anchor is null)
            {
                continue;
            }

            if (p.CurrentLocationId != anchor.Id)
            {
                var ship = p.Ships[p.ActiveShipId];
                ship.Modules.Add("jump_generator");
                server.Travel(p.State.PlayerId, anchor.Id);
                Assert.Equal(anchor.Id, p.CurrentLocationId);
            }

            return salvage;
        }

        throw new Xunit.Sdk.XunitException("no system with a wreck in this galaxy");
    }

    private static void NothingToSalvage(SvGameServer server, PlayerSession p)
    {
        foreach (var body in server.Galaxy.Systems.SelectMany(s => s.Bodies).Where(b => b.Kind is CelestialKind.Wreck or CelestialKind.DebrisField))
        {
            p.State.LandedBodies.Add(body.Id); // visited: it raises no event for this player any more
        }
    }

    // ---------------- Bio research ----------------

    /// <summary>Mixes samples of one plant after the other until one mixture holds (some fall apart).</summary>
    private void MixUntilItHolds(SvGameServer server, RecordingTransport transport, PlayerSession p, string material)
    {
        foreach (var plant in _content.Blocks.Values.Where(b => b.Key.StartsWith("flora_", StringComparison.Ordinal)).OrderBy(b => b.Key, StringComparer.Ordinal))
        {
            uint seed = server.GiveFloraSampleForTest(p, plant.Key);
            if (seed == 0)
            {
                continue;
            }

            transport.Sent.Clear();
            server.BioLabForTest(p, new BioLabIntent { Action = BioLabIntent.Mix, Sample = seed, MaterialItem = material });
            if (transport.To<BioLabResult>(p).Any(r => r.Success))
            {
                return;
            }
        }

        Assert.Fail("no plant made a mixture that holds");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bio_PlaysThrough_WithAndWithoutAnimals(bool animals)
    {
        var (server, transport) = World("bio", c => c.Rules.CreatureAbundance = animals ? AlienActivity.Normal : AlienActivity.Off);
        var p = Join(server);
        OnFoot(server, p);
        Start(server, p, "bio");
        Assert.Contains("story.quests.bio.1.start", transport.LineKeys(p));

        Event(server, p, GameEventKeys.SampleTaken, "plant", 2);
        Assert.False(Knows(p, "bio_lab"));
        Event(server, p, GameEventKeys.ScanAny, "block", 3);
        Assert.True(Knows(p, "bio_lab"));
        Assert.Equal((2, 4, 2, 2), (Holds(p, "circuit_board"), Holds(p, "steel"), Holds(p, "crystal"), Holds(p, "polymer")));
        Assert.Contains("story.quests.bio.2.done", transport.LineKeys(p));
        Assert.Contains(transport.TextsTo(p), t => t.Contains("Bio Lab", StringComparison.Ordinal));

        Put(server, p, BioItems.Lab, 0, 1);
        server.BioLabForTest(p, new BioLabIntent { Action = BioLabIntent.Analyse, Sample = server.GiveFloraSampleForTest(p, "flora_bush") });
        Assert.Equal("bio.4", Step(server, p));
        MixUntilItHolds(server, transport, p, material: string.Empty);
        Assert.True(Knows(p, "detoxifier"));

        Assert.Equal(animals ? "bio.5" : "bio.5a", Step(server, p));
        Event(server, p, GameEventKeys.SampleTaken, animals ? "animal" : "plant");
        Assert.Equal(2, Holds(p, "salt"));

        Give(p, "metal_panel", 3);
        Give(p, "glass", 2);
        server.Craft("Pilot", "detoxifier");
        Assert.True(Knows(p, "bio_synthesis"));

        MixUntilItHolds(server, transport, p, material: string.Empty);
        Assert.False(Done(p, "bio.7")); // one sample alone is no mixture of two things
        MixUntilItHolds(server, transport, p, material: "salt");
        Assert.True(Done(p, "bio.7"));
        Assert.True(Through(p, "bio"));
    }

    // ---------------- A ship of your own ----------------

    [Fact]
    public void Ship_PlaysThrough_AndEndsWithTheSwitch()
    {
        var (server, transport) = World("ship", c => c.Rules.StoryId = StoryRegistry.DefaultStoryId);
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        ParkNearSalvage(server, p);
        Start(server, p, "ship");
        server.HandleEnterSpaceForTest("Pilot");
        Assert.Equal("ship.2", Step(server, p));

        // VEGA marks the nearest wreck or debris field as the flight target; flying up to it is the visit.
        transport.Sent.Clear();
        server.TickStoryPacksForTest(p, 7);
        var marker = Assert.Single(transport.Lines(p), l => l.LineKey == StoryNarratorLines.StepMarkedStation);
        var target = server.SpaceEntitiesFor("Pilot").Single(e => e.Id == marker.SpaceWaypointId);
        Assert.True(target.Kind is CombatEntityKind.Wreck or CombatEntityKind.DebrisField);
        Assert.Equal(target.Name, marker.LineArg);
        server.ShipMove("Pilot", target.Position.X, target.Position.Y, target.Position.Z - 30f);
        Assert.True(Done(p, "ship.2"));
        Assert.True(Knows(p, "docking_module"));

        p.State.AboardShip = true;
        Give(p, "iron_plate", 20);
        Give(p, "cable", 16);
        Give(p, "glass", 5);
        p.Ships[p.ActiveShipId].Modules.Add("workshop");
        Deliver(server, p, new BuildShipModuleIntent { ModuleKey = "docking_module" });
        Assert.True(Done(p, "ship.3"));
        Assert.Equal(4, Holds(p, "light_alloy"));

        Assert.Equal("ship.4", Step(server, p));
        server.RevealLoreForTest("Pilot", "wreck");
        Assert.True(Knows(p, "ship_star_dart"));

        var (boards, cells) = (Holds(p, "circuit_board"), Holds(p, "energy_cell_1")); // the wreck had salvage of its own
        Give(p, "titanium_plate", 13);
        Event(server, p, GameEventKeys.CraftAny, "titanium_plate", 13);
        Assert.Equal("ship.5", Step(server, p));
        Give(p, "titanium_plate", 1);
        Event(server, p, GameEventKeys.CraftAny, "factory_titanium_plate");
        Assert.Equal("ship.6", Step(server, p));
        Assert.Equal((boards + 2, cells + 3), (Holds(p, "circuit_board"), Holds(p, "energy_cell_1")));

        // Everything the ship costs came from the player and from VEGA: nothing is missing.
        Deliver(server, p, new CraftShipIntent { ShipType = StarDart.Key });
        Assert.Equal("ship.7", Step(server, p));
        Deliver(server, p, new SwitchShipIntent { ShipId = p.Ships.Single(s => s.Value.ShipType == StarDart.Key).Key });
        Assert.True(Through(p, "ship"));
        Assert.Contains("story.quests.ship.7.done", transport.LineKeys(p));
    }

    [Fact]
    public void Ship_WithoutSalvageHere_AndWithoutOldTexts_AsksForScans()
    {
        var (server, transport) = World("noship");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        NothingToSalvage(server, p);
        Start(server, p, "ship");
        Event(server, p, GameEventKeys.SpaceEnter, "launch");

        Assert.Equal("ship.2a", Step(server, p));
        Event(server, p, GameEventKeys.ScanAny, "block", 3);
        Assert.True(Knows(p, "docking_module"));
        Assert.Contains("story.quests.ship.2a.done", transport.LineKeys(p));

        Event(server, p, GameEventKeys.ModuleBuilt, "docking_module");
        Assert.Equal("ship.4a", Step(server, p)); // no world story, so there is no old text to find
        Event(server, p, GameEventKeys.ScanAny, "block");
        Assert.True(Knows(p, "ship_star_dart"));
        Assert.Equal("ship.5", Step(server, p));
    }

    [Fact]
    public void WhoIsInSpaceAlready_IsNotAskedToLaunch()
    {
        var (server, transport) = World("inspace");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        ParkNearSalvage(server, p);
        server.HandleEnterSpaceForTest("Pilot");
        Start(server, p, "ship");
        Assert.Equal("ship.2", Step(server, p));
        Assert.DoesNotContain("story.quests.ship.1.start", transport.LineKeys(p));
    }

    /// <summary>Texts at places this world never makes stay unread for good and do not count: those of the guide towers without
    /// towers, and without structures those of ruins, monuments and settlements too.</summary>
    [Theory]
    [InlineData(false, "sps_tower")]
    [InlineData(true, "sps_tower", "settlement", "ruin", "monument")]
    public void WhoHasReadEveryOldText_IsAskedToScanInstead(bool noStructures, params string[] unread)
    {
        var (server, transport) = World("readall" + noStructures, c =>
        {
            c.Rules.StoryId = StoryRegistry.DefaultStoryId;
            c.PlaceSpsTowers = noStructures;
            c.World.Settlements = noStructures ? Frequency.Off : c.World.Settlements;
        });
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        MarkDone(p, "ship.1", "ship.2", "ship.3");
        Start(server, p, "ship");
        server.TickStoryPacksForTest(p);
        Assert.Equal("ship.4", Step(server, p));

        foreach (var text in _content.Stories[StoryRegistry.DefaultStoryId].LoreSites.Where(l => !unread.Contains(l.Site)))
        {
            p.State.Milestones.Add("lore:" + text.Key);
        }

        server.TickStoryPacksForTest(p);
        Assert.Equal("ship.4a", Step(server, p));
        Assert.Contains("story.quests.ship.4a.start", transport.LineKeys(p));
        Event(server, p, GameEventKeys.ScanAny, "block");
        Assert.True(Knows(p, "ship_star_dart"));
    }

    [Fact]
    public void AWreckThatIsGoneMeanwhile_HandsOverToTheScans()
    {
        var (server, transport) = World("gone");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        ParkNearSalvage(server, p);
        Start(server, p, "ship");
        Event(server, p, GameEventKeys.SpaceEnter, "launch");
        server.TickStoryPacksForTest(p);
        Assert.Equal("ship.2", Step(server, p)); // it stays while there is one

        NothingToSalvage(server, p);
        server.TickStoryPacksForTest(p);

        Assert.True(Skipped(p, "ship.2"));
        Assert.False(Knows(p, "docking_module")); // skipping gives nothing — the stand-in does
        Assert.Equal("ship.2a", Step(server, p));
        Assert.Contains("story.quests.ship.2a.start", transport.LineKeys(p));
        Event(server, p, GameEventKeys.ScanAny, "block", 3);
        Assert.True(Knows(p, "docking_module"));
    }

    [Fact]
    public void TitaniumPlatesThatArriveAnotherWay_FinishTheStep_AndBringItsGift()
    {
        var (server, transport) = World("plates");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        MarkDone(p, "ship.1", "ship.2", "ship.3", "ship.4");
        Start(server, p, "ship");
        Event(server, p, GameEventKeys.CraftAny, "titanium_plate", 5);
        Assert.Equal("ship.5", Step(server, p));

        Give(p, "titanium_plate", 60);
        server.TickStoryPacksForTest(p, 3);

        Assert.True(Done(p, "ship.5"));
        Assert.Equal("ship.6", Step(server, p));
        Assert.Contains("story.quests.ship.5.done", transport.LineKeys(p));
        Assert.Equal((2, 3), (Holds(p, "circuit_board"), Holds(p, "energy_cell_1"))); // once, not once a second
    }

    [Fact]
    public void ARefusedShip_IsAnsweredInThePlayersLanguage()
    {
        var (server, transport) = World("refused");
        var p = Join(server);
        Deliver(server, p, new CraftShipIntent { ShipType = StarDart.Key });
        Assert.Equal("@srv.craft.blueprint_locked", transport.To<ActionRejected>(p).Last().Reason);

        p.State.UnlockedBlueprints.Add("ship_star_dart");
        Deliver(server, p, new CraftShipIntent { ShipType = StarDart.Key });
        Assert.Equal("@srv.craft.missing_materials", transport.To<ActionRejected>(p).Last().Reason);
    }

    [Fact]
    public void TheShip_NeedsADrillForTitanium_AndAWorldWithFlight()
    {
        var (server, _) = World("needs");
        var p = Join(server);
        Start(server, p, "ship");
        Assert.Null(Step(server, p));
        Assert.Equal(StoryChapterStates.Locked, Quests(server, p)!.Chapters.Single(c => c.Id == "ship").State);

        var (grounded, _) = World("grounded", c => c.Rules.FreeSpaceFlight = false);
        var q = Join(grounded);
        q.State.UnlockedBlueprints.Add("titanium_drill");
        Assert.DoesNotContain("ship", Quests(grounded, q)!.Chapters.Select(c => c.Id));
        Start(grounded, q, "ship");
        Assert.Null(Step(grounded, q));
    }

    // ---------------- A place for visitors ----------------

    [Fact]
    public void Station_PlaysThrough_WithBlocksSetOnASpacewalk()
    {
        var (server, _) = World("station");
        var p = Join(server);
        Start(server, p, "station");
        server.HandleEnterSpaceForTest("Pilot");
        p.State.InEva = true;
        p.State.InstantBuild = true;

        void Build(string station, int x, int y, string item) => server.HandleStructureEditForTest("Pilot",
            new StructureEditIntent { StructureId = station, X = x, Y = y, Z = 0, ItemKey = item });

        server.DeployStationCoreForTest("Pilot");
        Assert.Equal((10, 1), (Holds(p, "metal_panel"), Holds(p, "door_hinge")));
        string id = server.OwnedStationIdForTest("Pilot")!;
        for (int i = 1; i <= 11; i++)
        {
            Build(id, i, 0, "iron_wall");
        }

        Assert.False(Knows(p, "station_container"));
        Build(id, 0, 1, "door_slide");
        Assert.True(Done(p, "station.2"));
        Assert.True(Knows(p, "station_container"));

        Build(id, 1, 1, "station_container");
        Assert.True(Knows(p, "station_mission_board"));
        Build(id, 2, 1, "mission_board");
        Assert.True(Knows(p, "station_vendor"));
        Build(id, 3, 1, "station_vendor");
        Assert.True(Through(p, "station"));
    }

    [Fact]
    public void Station_BecomesABase_WithoutFreeFlight()
    {
        var (server, _) = World("base", c => c.Rules.FreeSpaceFlight = false);
        var p = Join(server);
        Start(server, p, "station");
        Assert.Equal("station.1a", Step(server, p));
        Event(server, p, GameEventKeys.BaseFounded, p.CurrentLocationId);
        Assert.Equal("station.2a", Step(server, p));
        Event(server, p, GameEventKeys.BuildAny, "stone", 10);
        Assert.True(Knows(p, "station_container"));
        Event(server, p, GameEventKeys.BuildAny, "station_container");
        Event(server, p, GameEventKeys.BuildAny, "mission_board");
        Event(server, p, GameEventKeys.BuildAny, "station_vendor");
        Assert.True(Through(p, "station"));
    }

    [Fact]
    public void ABlockSetOnASpacewalk_IsTold_ADoorToo()
    {
        var content = TestContent.Fresh();
        var step = content.Stories[Q].Chapters.Single(c => c.Id == "station").Steps.Single(s => s.Id == "station.3");
        step.Objective.Arg = string.Empty; // whichever block
        step.Objective.Required = 3;
        var (server, _) = World("walk", content: content);
        var p = Join(server);
        MarkDone(p, "station.1", "station.2");
        Start(server, p, "station");
        Assert.Equal("station.3", Step(server, p));
        server.HandleEnterSpaceForTest("Pilot");
        p.State.InEva = true;
        p.State.InstantBuild = true;
        server.DeployStationCoreForTest("Pilot");
        string id = server.OwnedStationIdForTest("Pilot")!;

        int Told() => p.State.StepProgress.GetValueOrDefault(StoryPackKeys.ProgressKey(Q, "station.3"));
        int before = Told();
        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = id, X = 1, Y = 0, Z = 0, ItemKey = "iron_wall" });
        Assert.Equal(before + 1, Told());
        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = id, X = 0, Y = 1, Z = 0, ItemKey = "door_slide" });
        Assert.Equal(before + 2, Told());
        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = id, X = 1, Y = 0, Z = 0, ItemKey = "iron_wall" });
        Assert.Equal(before + 2, Told()); // refused: something stands there
    }

    // ---------------- The two late ones ----------------

    [Fact]
    public void Bionics_InstallsTheNightEyes()
    {
        var (server, _) = World("bionics");
        var p = Join(server);
        Start(server, p, "bionics");
        Assert.Null(Step(server, p)); // it waits for the jump generator
        p.State.UnlockedBlueprints.Add("jump_generator");
        OnFoot(server, p);
        Start(server, p, "bionics");

        Deliver(server, p, new SetLampIntent { On = true });
        Assert.Equal("bionics.1", Step(server, p));
        Deliver(server, p, new SetLampIntent { On = false });
        Event(server, p, GameEventKeys.SampleTaken, "plant");
        Event(server, p, GameEventKeys.SampleTaken, "mineral");
        Assert.True(Knows(p, "bionics"));
        Assert.Equal((4, 2), (Holds(p, "crystal"), Holds(p, "circuit_board")));

        Give(p, "circuit_board", 2);
        Give(p, "gold_ingot", 2);
        server.Craft("Pilot", "neurochip");
        server.Craft("Pilot", "neurochip");
        Assert.True(Knows(p, "cyber_eyes"));
        server.Craft("Pilot", "night_eyes_1");
        Assert.Equal("bionics.5", Step(server, p));

        Put(server, p, "heal_tank", 0, 1);
        int slot = Enumerable.Range(0, p.State.Inventory.SlotCount).First(i => p.State.Inventory.Slots[i] is { IsEmpty: false, Item: "night_eyes_1" });
        server.EquipItemForTest("Pilot", slot);
        Assert.Equal("bionics.6", Step(server, p));
        Deliver(server, p, new SetLampIntent { On = false });
        Assert.True(Through(p, "bionics"));
    }

    [Fact]
    public void Matter_PlaysThrough()
    {
        var (server, _) = World("matter");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("jump_generator");
        OnFoot(server, p);
        Start(server, p, "matter");
        Event(server, p, GameEventKeys.MineAny, "stone", 64);
        Assert.True(Knows(p, "matter_forge"));

        Give(p, "metal_panel", 6);
        Give(p, "glass", 3);
        server.Craft("Pilot", "matter_forge");
        Put(server, p, "matter_forge", 0, 1);
        Give(p, "stone", 48);
        server.Craft("Pilot", "compact_stone");
        Assert.Equal(4, Holds(p, "matter_dust")); // one made, three from VEGA
        server.Craft("Pilot", "synth_iron_ore");
        Assert.True(Knows(p, "beam_block"));
        Assert.Equal((4, 4), (Holds(p, "crystal"), Holds(p, "polymer")));
        Event(server, p, GameEventKeys.BuildAny, "beam_block", 2);
        Assert.True(Through(p, "matter"));
    }

    // ---------------- The gifts ----------------

    [Fact]
    public void AGift_IsNoResearch_AndClosesTheLessonThatAsksForIt()
    {
        const string T = SvGameServer.OfficialTutorialPackId;
        var (server, transport) = World("noresearch", c => c.Rules.TutorialPolicy = TutorialPolicy.Courses);
        var p = Join(server);
        foreach (string step in new[] { "c10.1", "c10.2", "c10.3" })
        {
            p.State.Milestones.Add(StoryPackKeys.StepDone(T, step));
        }

        Deliver(server, p, new StoryPackIntent { PackId = T, Action = StoryPackActions.StartChapter, ChapterId = "c10" });
        Assert.Equal("c10.4", server.ChipStepForTest(p, T)); // "research the bio lab"
        var counters = new Dictionary<string, int>(p.State.AchievementCounters);
        MarkDone(p, "bio.1");
        Start(server, p, "bio");
        transport.Sent.Clear();
        Event(server, p, GameEventKeys.ScanAny, "block", 3);

        Assert.True(Knows(p, "bio_lab"));
        Assert.True(Has(p, StoryPackKeys.StepDone(T, "c10.4")));
        Assert.Equal(counters, p.State.AchievementCounters); // no step on the "Researcher" ladder
        Assert.DoesNotContain(transport.TextsTo(p), t => t.StartsWith("Blueprint unlocked", StringComparison.Ordinal));
    }

    [Fact]
    public void SkippingAProject_GivesNothing_AndItGoesOnWhereItStopped()
    {
        var (server, transport) = World("left");
        var p = Join(server);
        Start(server, p, "bio");
        Event(server, p, GameEventKeys.SampleTaken, "plant", 2);
        Act(server, p, StoryPackActions.SkipChapter, "bio");
        Assert.True(Has(p, StoryPackKeys.ChapterSkipped(Q, "bio")));
        Assert.False(Knows(p, "bio_lab"));
        Assert.Equal(0, Holds(p, "steel"));

        transport.Sent.Clear();
        Start(server, p, "bio");
        Assert.Equal("bio.2", Step(server, p)); // the samples are there already
        Assert.DoesNotContain("story.quests.bio.1.start", transport.LineKeys(p));
        Event(server, p, GameEventKeys.ScanAny, "block", 3);
        Assert.True(Knows(p, "bio_lab"));
        Assert.Equal(4, Holds(p, "steel"));

        // Left a second time, it still knows the second round.
        Act(server, p, StoryPackActions.SkipChapter, "bio");
        Start(server, p, "bio");
        Assert.Equal("bio.3", Step(server, p));
        Assert.Equal(4, Holds(p, "steel"));
    }

    [Fact]
    public void AReplay_GivesNothingAgain()
    {
        var (server, _) = World("again");
        var p = Join(server);
        Start(server, p, "matter");
        p.State.UnlockedBlueprints.Add("jump_generator");
        Start(server, p, "matter");
        void PlayThrough()
        {
            Event(server, p, GameEventKeys.MineAny, "stone", 64);
            Event(server, p, GameEventKeys.CraftAny, "matter_forge");
            Event(server, p, GameEventKeys.CraftAny, "compact_stone");
            Event(server, p, GameEventKeys.CraftAny, "synth_iron_ore");
            Event(server, p, GameEventKeys.BuildAny, "beam_block", 2);
        }

        PlayThrough();
        Assert.True(Through(p, "matter"));
        int dust = Holds(p, "matter_dust");
        Assert.Equal(3, dust);

        Act(server, p, StoryPackActions.ReplayChapter, "matter");
        Assert.Equal("matter.1", Step(server, p)); // finished: a replay starts at the beginning
        PlayThrough();
        Assert.Null(Step(server, p));
        Assert.Equal(dust, Holds(p, "matter_dust"));
    }

    [Fact]
    public void AReplayOfTheShip_DoesNotAskForWhatStandsAlready()
    {
        var (server, _) = World("replayship");
        var p = Join(server);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        StarDart.Build(server, p);
        p.Ships[p.ActiveShipId].Modules.Add("docking_module");
        MarkDone(p, "ship.1", "ship.2", "ship.3", "ship.4", "ship.5", "ship.6", "ship.7");
        p.State.Milestones.Add(StoryPackKeys.ChapterDone(Q, "ship"));
        NothingToSalvage(server, p);

        Act(server, p, StoryPackActions.ReplayChapter, "ship");
        Event(server, p, GameEventKeys.SpaceEnter, "launch");
        Event(server, p, GameEventKeys.ScanAny, "block", 3);
        Assert.Equal("ship.4a", Step(server, p)); // the module is fitted: it can never be built a second time
        Event(server, p, GameEventKeys.ScanAny, "block");
        Assert.Equal("ship.7", Step(server, p));
    }

    private void FillUp(PlayerSession p)
    {
        foreach (var hold in new[] { p.State.Inventory, p.Ships[p.ActiveShipId].Cargo })
        {
            for (int i = 0; i < hold.SlotCount; i++)
            {
                if (hold.Slots[i] is not { IsEmpty: false })
                {
                    hold.SetSlot(i, new BlocksBeyondTheStars.Shared.State.ItemStack("workbench", _content.GetItem("workbench")!.MaxStack));
                }
            }
        }
    }

    [Fact]
    public void AFullBackpack_KeepsTheGift_AlsoOverARestart()
    {
        var (server, transport) = World("full");
        var p = Join(server);
        MarkDone(p, "bio.1");
        Start(server, p, "bio");
        FillUp(p);
        Event(server, p, GameEventKeys.ScanAny, "block", 3);

        Assert.True(Done(p, "bio.2"));
        Assert.True(Knows(p, "bio_lab")); // a plan needs no room
        Assert.Equal(0, Holds(p, "steel"));
        Assert.True(Has(p, StoryPackKeys.StepOwes(Q, "bio.2")));
        server.TickStoryPacksForTest(p, 5);
        Assert.Single(transport.TextsTo(p), t => t.StartsWith("Your backpack is full!", StringComparison.Ordinal)); // asked once, not every second

        server.Stop();
        CloseRepos();
        (server, transport) = World("full");
        p = Join(server);
        server.TickStoryPacksForTest(p);
        Assert.Equal(0, Holds(p, "steel"));
        for (int i = 0; i < 6; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        server.TickStoryPacksForTest(p, 3);
        Assert.Equal((2, 4, 2, 2), (Holds(p, "circuit_board"), Holds(p, "steel"), Holds(p, "crystal"), Holds(p, "polymer")));
        Assert.False(Has(p, StoryPackKeys.StepOwes(Q, "bio.2")));
        Assert.True(Has(p, StoryPackKeys.StepGave(Q, "bio.2")));
    }

    // ---------------- The Journal ----------------

    private static NetStoryPack? Quests(SvGameServer server, PlayerSession p)
        => server.StoryPackStatesForTest(p).Packs.SingleOrDefault(x => x.Id == Q);

    [Fact]
    public void TheProjects_AreNotDone_BeforeEveryOneIs()
    {
        var (server, _) = World("done", c => c.Rules.FreeSpaceFlight = false); // no ship here
        var p = Join(server);
        server.TickStoryPacksForTest(p, 2);
        var pack = Quests(server, p)!;
        Assert.True(pack.Started);
        Assert.False(pack.Done || pack.Badge);
        Assert.False(Has(p, StoryPackKeys.Done(Q)));

        foreach (string chapter in new[] { "bio", "station", "matter" })
        {
            p.State.Milestones.Add(StoryPackKeys.ChapterDone(Q, chapter));
        }

        server.TickStoryPacksForTest(p);
        Assert.False(Quests(server, p)!.Done); // one is left, although it cannot start yet
        p.State.Milestones.Add(StoryPackKeys.ChapterDone(Q, "bionics"));
        server.TickStoryPacksForTest(p);
        pack = Quests(server, p)!;
        Assert.True(pack.Done && pack.Badge);
    }

    [Fact]
    public void AClientWithoutPath1_NeverHearsOfTheProjects()
    {
        var without = TestContent.Fresh();
        without.SetStories(without.Stories.Values.Where(d => d.Id != Q).ToList());
        var (server, transport) = World("old");
        var (before, _) = World("before", content: without);
        var p = Join(server, features: Shipped);
        var q = Join(before, features: Shipped);
        p.State.UnlockedBlueprints.Add("titanium_drill");
        p.State.TrackedStoryId = string.Empty;

        Start(server, p, "bio");
        Deliver(server, p, new StoryPackIntent { PackId = Q, Action = StoryPackActions.StartPack });
        Deliver(server, p, new StoryPackIntent { PackId = Q, Action = StoryPackActions.OptIn });
        Deliver(server, p, new StoryPackIntent { PackId = Q, Action = StoryPackActions.Track });
        server.TickStoryPacksForTest(p, 30);

        // The Journal message is byte for byte the one of a server that has no such pack.
        Assert.Equal(NetCodec.Encode(before.StoryPackStatesForTest(q)), NetCodec.Encode(server.StoryPackStatesForTest(p)));
        Assert.DoesNotContain(p.State.Milestones, m => m.StartsWith(StoryPackKeys.Prefix(Q), StringComparison.Ordinal));
        Assert.Empty(transport.PackLines(p, Q));
        Assert.DoesNotContain(transport.To<ShipAiLine>(p), l => l.ObjectiveKey.Contains("story.quests", StringComparison.Ordinal));

        // A save that ran a project on a newer client keeps it, silently.
        p.State.Milestones.Add(StoryPackKeys.Started(Q));
        p.State.Milestones.Add(StoryPackKeys.ChapterActive(Q, "bio"));
        p.State.StepProgress[StoryPackKeys.ProgressKey(Q, "bio.1")] = 1;
        p.State.TrackedStoryId = Q;
        Event(server, p, GameEventKeys.SampleTaken, "plant", 5);
        Assert.False(Done(p, "bio.1"));
        Assert.Null(Step(server, p));
        Assert.Null(Quests(server, p));
        Assert.Equal(string.Empty, server.StoryPackStatesForTest(p).TrackedPackId);
        Assert.Empty(transport.PackLines(p, Q));
    }

    // ---------------- The data ----------------

    private StoryDefinition Pack => _content.Stories[Q];

    [Fact]
    public void TheProjects_AreFiveOptionalChapters_ThatNothingOffers()
    {
        Assert.Equal(new[] { "bio", "ship", "station", "matter", "bionics" }, Pack.Chapters.Select(c => c.Id));
        Assert.All(Pack.Chapters, c => Assert.True(c.Optional && c.OfferWhen.Count == 0, c.Id));
        Assert.All(Pack.Chapters.SelectMany(c => c.Steps), s => Assert.False(s.Skippable, s.Id));

        // The path file names the same blueprints as the steps give (the menu says "Comes with: …" from it).
        foreach (var quest in _content.GuidedPath.Quests.Where(x => x.Pack == Q))
        {
            var given = Pack.Chapters.Single(c => c.Id == quest.Chapter).Steps.SelectMany(s => s.OnComplete.Blueprints).ToHashSet();
            Assert.Equal(quest.Blueprints.OrderBy(b => b, StringComparer.Ordinal), given.OrderBy(b => b, StringComparer.Ordinal));
        }
    }

    /// <summary>A step waits for a craft, a module, a ship or a lab the player can only have with its blueprint — on every way
    /// through a chapter, the stand-ins included, VEGA must have given it before.</summary>
    [Fact]
    public void NoStepWaitsForABlueprint_ThatWasNotGivenBefore()
    {
        foreach (var chapter in Pack.Chapters)
        {
            foreach (bool standIns in new[] { false, true })
            {
                var given = new HashSet<string>(StringComparer.Ordinal);
                foreach (var step in chapter.Steps)
                {
                    bool isStandIn = chapter.Steps.Any(s => s.Alternative == step.Id);
                    bool replaced = step.FeasibleIf.Count > 0;
                    if (standIns ? replaced : isStandIn)
                    {
                        continue;
                    }

                    var needs = NeededBy(step).ToList();
                    Assert.True(needs.All(n => n.Any(b => b is null || given.Contains(b))), $"{step.Id} needs {string.Join(", ", needs.SelectMany(n => n))}");
                    given.UnionWith(step.OnComplete.Blueprints);
                }
            }
        }
    }

    /// <summary>What a step needs: for each need the blueprints of which one is enough (null = none needed).</summary>
    private IEnumerable<List<string?>> NeededBy(StoryStep step)
    {
        string[] args = (step.Objective.Arg ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        switch (step.Objective.Event)
        {
            case GameEventKeys.CraftAny:
            case GameEventKeys.BuildAny when args.Length > 0:
                yield return args.Select(a => Assert.IsType<RecipeDefinition>(_content.GetRecipe(a)).RequiredBlueprint).Select(b => string.IsNullOrEmpty(b) ? null : b).ToList();
                break;
            case GameEventKeys.ModuleBuilt:
                yield return new List<string?> { _content.GetShipModule(args[0])!.RequiredBlueprint };
                break;
            case GameEventKeys.ShipCrafted:
                yield return new List<string?> { _content.GetShip(args[0])!.RequiredBlueprint };
                break;
            case GameEventKeys.BioLabUsed:
                yield return new List<string?> { args.Contains("synthesis") && args.Length == 1 ? BioItems.SynthesisBlueprint : BioItems.LabBlueprint };
                break;
            case GameEventKeys.BodyInstalled:
                yield return new List<string?> { _content.GetRecipe(args[0])!.RequiredBlueprint };
                break;
        }
    }

    [Theory]
    [InlineData("en", new[] { "clone", "tank-grown", "grown body", "new body", "copy" })]
    [InlineData("de", new[] { "klon", "tank gewachsen", "neuer körper", "neuen körper", "kopie" })]
    public void TheBionicsTexts_DoNotTellWhatThePlayersAre(string code, string[] spoilers)
    {
        var table = ContentLoader.ParseLocaleTable(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "stories", Q, "locales", code + ".json")));
        var texts = table.Where(t => t.Key.Contains(".bionics", StringComparison.Ordinal)).Select(t => t.Value).ToList();
        Assert.NotEmpty(texts);
        Assert.All(texts, t => Assert.All(spoilers, s => Assert.DoesNotContain(s, t, StringComparison.OrdinalIgnoreCase)));
    }
}

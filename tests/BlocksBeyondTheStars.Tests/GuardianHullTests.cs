// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4435: the Guardian's drones and UFOs in space fly the block hulls of the two Guardian ships a player can claim — every
/// spawn (the ambient patrol, the finale's gauntlet, the escort cruiser's called drones) gets its own hull, built from the
/// ship's layout and sent to the pilots as a "ship_remote" design; the hull goes with the machine; content without the
/// ship's layout builds none (the client keeps the hand-built model).
/// </summary>
public sealed class GuardianHullTests : IDisposable
{
    private const string Pilot = "Pilot";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardianhull_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly List<SvGameServer> _servers = new();

    public void Dispose()
    {
        foreach (var server in _servers)
        {
            server.Stop();
        }

        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a temp folder the OS still holds — the next run uses a new one
        }
    }

    /// <summary>A server with an armed pilot in space over the start body (seed 1: a home system, two ambient drones at
    /// Normal), the space hostiles and — unless switched off — the UFOs on.</summary>
    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) InSpace(string name,
        GameContent? content = null, bool ufos = true, bool story = false)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Normal;
        config.Rules.AlienUfos = ufos ? AlienActivity.Normal : AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        if (!story)
        {
            config.Rules.StoryId = StoryRegistry.NoneStoryId;
        }

        var transport = new RecordingTransport();
        var server = new SvGameServer(config, content ?? TestContent.Shared, transport, repo);
        server.Start();
        _servers.Add(server);
        var pilot = server.AddLocalPlayer(Pilot);
        server.Ship.Modules.Add("jump_generator");
        server.Ship.Modules.Add("ship_cannon_1");
        server.Ship.Modules.Remove("tractor_beam");
        server.EnterSpace(Pilot);
        Assert.True(server.InSpace(Pilot));
        server.ShipMove(Pilot, 0f, 0f, 0f);
        return (server, transport, pilot);
    }

    private static void Run(SvGameServer server, double seconds, double step = 0.1)
    {
        for (double t = 0; t < seconds - 1e-9; t += step)
        {
            server.Tick(step);
        }
    }

    private static List<CombatEntity> Machines(SvGameServer server)
        => server.SpaceEntitiesFor(Pilot).Where(e => e.Kind is CombatEntityKind.Drone or CombatEntityKind.Ufo).ToList();

    /// <summary>The machine flies its Guardian ship's hull, cell for cell, and the pilot was sent it as a design.</summary>
    private static void AssertFliesItsHull(SvGameServer server, RecordingTransport transport, PlayerSession pilot, CombatEntity machine)
    {
        string shipKey = machine.Kind == CombatEntityKind.Drone ? GuardianShips.Drone : GuardianShips.Ufo;
        var reference = server.BuildNpcShipStructureForTest(shipKey);
        var hull = server.NpcHullForTest(Pilot, machine.Id);
        Assert.NotNull(hull);
        Assert.Equal("ship", hull!.Kind);
        Assert.Equal(string.Empty, hull.OwnerId);
        Assert.Equal(reference.Cells.Count, hull.Cells.Count);
        Assert.All(reference.Cells, c => Assert.Equal(c.Value, hull.Get(c.Key)));
        Assert.Contains(transport.To<SpaceShipDesign>(pilot),
            d => d.Id == "ship:bandit:" + machine.Id && d.Kind == "ship_remote" && d.Block.Length == hull.Cells.Count);
    }

    [Fact]
    public void AmbientDronesAndTheUfo_FlyTheGuardianShipsHulls()
    {
        var (server, transport, pilot) = InSpace("ambient");
        var machines = Machines(server);
        Assert.Contains(machines, m => m.Kind == CombatEntityKind.Drone);
        Assert.Contains(machines, m => m.Kind == CombatEntityKind.Ufo);
        foreach (var m in machines)
        {
            AssertFliesItsHull(server, transport, pilot, m);
        }

        // The drone's layout stacks three stations at x 1, z 3 — the hull carries their blocks, not plating.
        var drone = machines.First(m => m.Kind == CombatEntityKind.Drone);
        var hull = server.NpcHullForTest(Pilot, drone.Id)!;
        var reference = server.BuildNpcShipStructureForTest(GuardianShips.Drone);
        for (int y = 1; y <= 3; y++)
        {
            var block = hull.Get(new Vector3i(1, y, 3));
            Assert.False(block.IsAir, $"a station block at (1, {y}, 3)");
            Assert.Equal(reference.Get(new Vector3i(1, y, 3)), block);
        }

        Assert.NotEqual(hull.Get(new Vector3i(1, 1, 3)), hull.Get(new Vector3i(1, 2, 3))); // three different stations
        Assert.NotEqual(hull.Get(new Vector3i(1, 2, 3)), hull.Get(new Vector3i(1, 3, 3)));

        var ufo = machines.First(m => m.Kind == CombatEntityKind.Ufo);
        Assert.True(server.NpcHullForTest(Pilot, ufo.Id)!.Cells.Count > hull.Cells.Count, "the saucer is the bigger hull");
    }

    [Fact]
    public void WithoutTheShipsLayout_TheMachinesFlyNoHull()
    {
        var content = TestContent.Fresh();
        content.GetShip(GuardianShips.Drone)!.Layout = "no_such_layout";
        content.GetShip(GuardianShips.Ufo)!.Layout = "no_such_layout";
        var (server, transport, pilot) = InSpace("fallback", content);

        var machines = Machines(server);
        Assert.NotEmpty(machines);
        Assert.All(machines, m => Assert.Null(server.NpcHullForTest(Pilot, m.Id)));
        Assert.DoesNotContain(transport.To<SpaceShipDesign>(pilot), d => d.Id.StartsWith("ship:bandit:", StringComparison.Ordinal));
    }

    [Fact]
    public void ShotDown_TheHullGoes_AndTheWreckageIsCutFromIt()
    {
        var (server, _, _) = InSpace("shot", ufos: false);
        var drone = Machines(server).First(m => m.Kind == CombatEntityKind.Drone);
        string hullId = "ship:bandit:" + drone.Id;
        Assert.True(server.StructureBlockCountForTest(hullId) > 0);

        server.ShipMove(Pilot, drone.Position.X + 10f, drone.Position.Y, drone.Position.Z);
        for (int i = 0; i < 40 && server.SpaceEntitiesFor(Pilot).Any(e => e.Id == drone.Id); i++)
        {
            server.FireWeapon(Pilot, "ship_cannon_1", drone.Id);
            server.TickForTest(1.1);
        }

        Assert.DoesNotContain(server.SpaceEntitiesFor(Pilot), e => e.Id == drone.Id);
        Assert.Null(server.NpcHullForTest(Pilot, drone.Id));
        Assert.Equal(0, server.StructureBlockCountForTest(hullId));
        Assert.True(server.DebrisFragmentCountForTest(Pilot, string.Empty) > 0, "the wreckage stays behind");
        Assert.All(Machines(server), m => Assert.NotNull(server.NpcHullForTest(Pilot, m.Id))); // the other drone keeps its own
    }

    [Fact]
    public void TheFinalesGauntlet_FliesHulls_SentToThePilotsAlreadyThere()
    {
        var (server, transport, pilot) = InSpace("gauntlet", ufos: false);
        var before = Machines(server).Select(m => m.Id).ToHashSet();
        server.SpawnGuardianGauntletForTest(Pilot);

        var gauntlet = Machines(server).Where(m => !before.Contains(m.Id)).ToList();
        Assert.Equal(8, gauntlet.Count(m => m.Kind == CombatEntityKind.Drone));
        Assert.Equal(3, gauntlet.Count(m => m.Kind == CombatEntityKind.Ufo));
        foreach (var m in gauntlet)
        {
            AssertFliesItsHull(server, transport, pilot, m);
        }
    }

    [Fact]
    public void TheEscortCruisersDrones_FlyHulls_AndTakeThemAlongWhenItJumpsAway()
    {
        var (server, transport, pilot) = InSpace("escort", ufos: false, story: true);
        pilot.State.GodMode = true;
        var boss = server.SpawnEscortCruiserForTest(Pilot, at: new Vector3f(200f, 0f, 0f))!;
        Run(server, 0.5);
        boss.Hull = boss.HullMax * 0.49f;
        Run(server, 0.3);

        var called = server.SpaceEntitiesFor(Pilot).Where(e => e.CalledByBoss).ToList();
        Assert.NotEmpty(called);
        foreach (var d in called)
        {
            AssertFliesItsHull(server, transport, pilot, d);
        }

        // Left alone, it jumps away with its drones — and their hulls.
        server.ShipMove(Pilot, -3000f, 0f, 0f);
        Run(server, EscortCruiserRules.LeaveSeconds + 5.0, 0.5);
        Assert.Null(server.SpaceBossForTest(Pilot));
        Assert.All(called, d => Assert.Null(server.NpcHullForTest(Pilot, d.Id)));
    }

    [Fact]
    public void TheWin_CalmsTheSky_AndTheHullsGoWithTheMachines()
    {
        var (server, _, _) = InSpace("win", story: true);
        var machines = Machines(server);
        Assert.NotEmpty(machines);
        Assert.All(machines, m => Assert.NotNull(server.NpcHullForTest(Pilot, m.Id)));

        server.MarkGuardianDefeatedForTest();

        Assert.Empty(Machines(server));
        Assert.All(machines, m => Assert.Null(server.NpcHullForTest(Pilot, m.Id)));
    }
}

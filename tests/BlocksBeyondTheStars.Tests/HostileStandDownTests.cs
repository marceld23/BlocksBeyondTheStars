// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A running world is switched to Sandbox, or its machines or robbers are turned off (#4668): whoever roamed here goes, in
/// every world of the server and on every client; a robber a mission still needs stays, calm; switched back, the enemies
/// come again.
/// </summary>
public sealed class HostileStandDownTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_standdown_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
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

    private (SvGameServer Server, RecordingTransport Transport, ServerConfig Config) Started(string name, Action<ServerConfig>? configure = null, long seed = 77)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "jungle",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
        };
        config.Rules.PlanetEnemies = AlienActivity.Normal;
        config.Rules.Bandits = AlienActivity.Normal;
        config.Rules.CreatureAbundance = AlienActivity.Off;
        config.Rules.FreeSpaceFlight = true;
        configure?.Invoke(config);
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, TestContent.Shared, transport, repo);
        server.Start();
        return (server, transport, config);
    }

    /// <summary>A player on foot in the open; nothing hurts them, so a long test ends no life.</summary>
    private static PlayerSession OnFoot(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Health = 100f;
        return p;
    }

    private static Vector3f Beside(PlayerSession p, float dx)
        => new(p.State.Position.X + dx, p.State.Position.Y, p.State.Position.Z);

    private static NetCombatEntity[] Shown(RecordingTransport transport, PlayerSession who)
        => transport.To<PlanetEnemyList>(who).Last().Enemies;

    [Fact]
    public void SwitchedToSandbox_TheMachinesGo_AndEveryPlayerHereSeesIt()
    {
        var (server, transport, _) = Started("machines");
        var one = OnFoot(server, "One");
        var two = OnFoot(server, "Two");
        server.SpawnPlanetEnemyAtForTest(Beside(one, 5f));
        server.SpawnPlanetEnemyAtForTest(Beside(one, 9f), CombatEntityKind.ScanDrone);
        server.SpawnTankSpiderAtForTest(Beside(one, 14f));
        for (int i = 0; i < 10; i++)
        {
            server.Tick(0.1);
        }

        Assert.True(server.PlanetEnemies.Count >= 3);
        Assert.NotEmpty(Shown(transport, one));

        server.ApplyWorldModeForTest("sandbox");
        server.Tick(0.1);

        Assert.Empty(server.PlanetEnemies);
        Assert.Empty(Shown(transport, one));
        Assert.Empty(Shown(transport, two));
        float health = one.State.Health;
        for (int i = 0; i < 60; i++)
        {
            server.Tick(1.0);
        }

        Assert.Empty(server.PlanetEnemies);
        Assert.True(one.State.Health >= health);
    }

    [Fact]
    public void SwitchedBack_TheMachinesComeAgain()
    {
        var (server, _, _) = Started("back");
        var p = OnFoot(server, "Kid");
        server.SpawnPlanetEnemyAtForTest(Beside(p, 5f));
        server.Tick(0.1);
        server.ApplyWorldModeForTest("sandbox");
        server.Tick(0.1);
        Assert.Empty(server.PlanetEnemies);

        server.ApplyWorldModeForTest("explorer");
        p.State.GodMode = true;
        for (int i = 0; i < 600 && server.PlanetEnemies.Count == 0; i++)
        {
            server.TickEnemiesForTest(1.0);
        }

        Assert.NotEmpty(server.PlanetEnemies);
        Assert.All(server.PlanetEnemies, e => Assert.True(e.Hostile));
    }

    [Fact]
    public void OnlyTheMachinesTurnedOff_TheRobbersStay()
    {
        var (server, _, config) = Started("machines_off");
        var p = OnFoot(server, "Kid");
        server.SpawnPlanetEnemyAtForTest(Beside(p, 5f));
        server.SpawnBanditAtForTest(Beside(p, 30f), "Kid");
        server.Tick(0.1);

        config.Rules.PlanetEnemies = AlienActivity.Off;
        server.Tick(0.1);

        Assert.Empty(server.PlanetEnemies);
        Assert.Single(server.Bandits);
    }

    [Fact]
    public void ARobberInAHoldUp_LetsGo_AndNothingIsLost()
    {
        var (server, transport, _) = Started("holdup");
        var p = OnFoot(server, "Kid");
        p.State.Inventory.Add("iron_plate", 40, 99);
        server.SpawnBanditAtForTest(Beside(p, 4f), "Kid");
        for (int i = 0; i < 100 && server.PendingBanditDemandIdForTest("Kid") == 0; i++)
        {
            server.TickBanditsForTest(0.1);
        }

        Assert.NotEqual(0, server.PendingBanditDemandIdForTest("Kid"));
        int plates = p.State.Inventory.CountOf("iron_plate");

        server.ApplyWorldModeForTest("sandbox");
        server.Tick(0.1);

        Assert.Equal(0, server.PendingBanditDemandIdForTest("Kid"));
        Assert.Empty(server.Bandits);
        Assert.Empty(Shown(transport, p));
        Assert.Equal(plates, p.State.Inventory.CountOf("iron_plate"));
        Assert.Equal("fled", transport.To<BanditEncounterResult>(p).Last().Outcome);
    }

    [Fact]
    public void ACampsGuards_Go_AndComeBack_UnlessItWasCleared()
    {
        var (server, _, _) = Started("camp");
        var p = OnFoot(server, "Kid");
        string key = server.SpawnBanditCampForTest(Beside(p, 200f), guards: 3);
        server.Tick(0.1);
        Assert.Equal(3, server.Bandits.Count(b => b.CampKey == key));

        server.ApplyWorldModeForTest("sandbox");
        server.Tick(0.1);
        Assert.Empty(server.Bandits);
        Assert.False(server.BanditCampClearedForTest(key)); // nobody beat them

        server.ApplyWorldModeForTest("explorer");
        server.Tick(0.1);
        Assert.Equal(3, server.Bandits.Count(b => b.CampKey == key && b.Hostile));
    }

    [Fact]
    public void EveryWorldOfTheServer_Follows()
    {
        var (server, transport, _) = Started("two_worlds");
        var home = OnFoot(server, "Home");
        server.SpawnPlanetEnemyAtForTest(Beside(home, 6f));
        server.Tick(0.1);
        var away = OnFoot(server, "Away");
        string other = server.Galaxy.AllBodies().First(b => b.SystemId == server.Galaxy.FindBody(home.CurrentLocationId)!.SystemId
            && b.Id != home.CurrentLocationId && b.Kind is CelestialKind.Planet or CelestialKind.Moon).Id;
        server.Travel("Away", other);
        Assert.NotEqual(home.CurrentLocationId, away.CurrentLocationId);
        away.State.AboardShip = false;
        server.SpawnPlanetEnemyAtForTest(Beside(away, 6f));
        server.Tick(0.1);
        server.Tick(0.1);
        Assert.NotEmpty(Shown(transport, home));
        Assert.NotEmpty(Shown(transport, away));

        server.ApplyWorldModeForTest("sandbox");
        server.Tick(0.1);

        Assert.Empty(Shown(transport, home));
        Assert.Empty(Shown(transport, away));
    }

    // ---------------- robbers a mission needs ----------------

    private (SvGameServer Server, PlayerSession Player, ServerConfig Config) WithBoard(string name)
    {
        for (long seed = 1; seed <= 60; seed++)
        {
            var (server, _, config) = Started(name + seed, c =>
            {
                c.PlaceSettlements = true;
                c.Rules.PlanetEnemies = AlienActivity.Off;
            }, seed);
            if (server.SettlementMissionIds.Count > 0)
            {
                var p = OnFoot(server, "Kid");
                p.State.Position = server.SettlementMarkers.First(m => m.Type == "mission_board").Pos;
                return (server, p, config);
            }
        }

        throw new Xunit.Sdk.XunitException("No settlement with a mission board found across 60 seeds.");
    }

    [Fact]
    public void AHeldCampBounty_KeepsItsGuards_Calm_AndCanBeFinished()
    {
        var (server, p, _) = WithBoard("bounty");
        string key = server.SpawnBanditCampForTest(Beside(p, 60f), guards: 2);
        string bounty = server.AvailableBoardMissions("Kid").First(id => id.Contains("_bounty_"));
        server.AcceptMission("Kid", bounty);
        server.TickBanditsForTest(0.1);

        server.ApplyWorldModeForTest("sandbox");
        server.TickBanditsForTest(0.1);

        var guards = server.Bandits.Where(b => b.CampKey == key).ToList();
        Assert.Equal(2, guards.Count);
        Assert.All(guards, g => Assert.False(g.Hostile));
        p.State.Position = guards[0].Position;
        for (int i = 0; i < 20; i++)
        {
            server.TickBanditsForTest(0.5);
        }

        Assert.All(guards, g => Assert.False(g.Hostile)); // standing beside them wakes nobody

        foreach (var guard in guards)
        {
            p.State.Position = guard.Position;
            guard.Hull = 500f;
            server.AdvanceUptimeForTest(MeleeRules.FistCooldownSeconds);
            server.AttackEntity("Kid", guard.Id);
            Assert.True(guard.Hull < 500f, "the blow landed");
            Assert.False(guard.Hostile, "a blow he survives does not wake him");

            guard.Hull = 1f;
            server.AdvanceUptimeForTest(MeleeRules.FistCooldownSeconds);
            server.AttackEntity("Kid", guard.Id);
        }

        Assert.True(server.BanditCampClearedForTest(key));
        Assert.Equal(1, p.State.Missions.First(m => m.MissionId == bounty).ObjectiveProgress[0]);

        server.ApplyWorldModeForTest("explorer");
        server.TickBanditsForTest(0.1);
        Assert.DoesNotContain(server.Bandits, b => b.CampKey == key); // a cleared camp stays empty
    }

    [Fact]
    public void OnlyTheRobbersTurnedOff_ARobotCompanionLeavesTheCalmGuardAlone()
    {
        var (server, p, config) = WithBoard("robot");
        string key = server.SpawnBanditCampForTest(Beside(p, 60f), guards: 1);
        server.AcceptMission("Kid", server.AvailableBoardMissions("Kid").First(id => id.Contains("_bounty_")));
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.Inventory.Add(SvGameServer.HunterRobotItem, 1, 1);
        Assert.True(server.DeployRobotForTest("Kid"));
        var robot = server.RobotEntityForTest("Kid")!;
        server.TickBanditsForTest(0.1);
        config.Rules.PlanetEnemies = AlienActivity.Normal; // the robot fights where machines are
        config.Rules.Bandits = AlienActivity.Off;
        server.TickBanditsForTest(0.1);
        var guard = Assert.Single(server.Bandits, b => b.CampKey == key);
        Assert.False(guard.Hostile);
        float full = guard.Hull;

        RobotBesideGuard();
        Assert.Equal(full, guard.Hull);
        Assert.Equal(robot.HullMax, robot.Hull);

        config.Rules.Bandits = AlienActivity.Normal;
        server.TickBanditsForTest(0.1);
        Assert.True(guard.Hostile);
        RobotBesideGuard();
        Assert.True(guard.Hull < full, "a guard who fights is shot at from the same place");

        // Both high in the open air, so no wall is between them.
        void RobotBesideGuard()
        {
            for (int i = 0; i < 4; i++)
            {
                robot.Position = new Vector3f(p.State.Position.X, p.State.Position.Y + 60f, p.State.Position.Z);
                guard.Position = new Vector3f(robot.Position.X + 3f, robot.Position.Y, robot.Position.Z);
                server.AdvanceUptimeForTest(1.0);
                server.TickRobotCompanionsForTest();
            }
        }
    }

    [Fact]
    public void ThePolicesWantedRobber_StaysCalm_AndFightsAgainAfterTheSwitchBack()
    {
        var (server, p, _) = WithBoard("police");
        server.SetPoliceStationsForTest(true);
        string id = server.AvailableBoardMissions("Kid").Single(PoliceMissionIds.IsPoliceMission);
        server.AcceptMission("Kid", id);
        server.TickBanditsForTest(0.1);
        var robber = server.WantedRobberForTest("Kid");
        Assert.NotNull(robber);
        Assert.True(robber!.Hostile);

        server.ApplyWorldModeForTest("sandbox");
        for (int i = 0; i < 20; i++)
        {
            server.TickBanditsForTest(0.5);
        }

        Assert.Same(robber, server.WantedRobberForTest("Kid"));
        Assert.False(robber.Hostile);

        server.ApplyWorldModeForTest("explorer");
        server.TickBanditsForTest(0.1);
        Assert.Same(robber, server.WantedRobberForTest("Kid"));
        Assert.True(robber.Hostile);

        // Given up in Sandbox, nobody looks for him any more: he goes.
        server.ApplyWorldModeForTest("sandbox");
        server.TickBanditsForTest(0.1);
        p.State.Missions.RemoveAll(m => m.MissionId == id);
        for (int i = 0; i < 6; i++)
        {
            server.TickBanditsForTest(0.5);
        }

        Assert.Empty(server.Bandits);
    }
}

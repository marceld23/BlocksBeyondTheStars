// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4449, after ideas of Justus: the commander space drone leads about every fourth ambient flight with its own block hull (a
/// layout no player can ever own) and the space-enemy level plus two drones; the commander scan drone brings three scan
/// drones on a planet when the cap has room; about every fourth hunter the surface spawner makes is a legionary with the
/// Guardian spear, which walks in like a sword robot and now and then drops its spear.
/// </summary>
public sealed class GuardianCommanderTests : IDisposable
{
    private const string Pilot = "Pilot";
    private const double Step = 0.1;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_commander_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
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

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a temp folder the OS still holds — the next run uses a new one
        }
    }

    // ---------------- Space ----------------

    /// <summary>An armed pilot in space over the start body (seed 1, Normal space enemies, no story).</summary>
    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) InSpace(string name)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Normal;
        config.Rules.AlienUfos = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        _servers.Add(server);
        var pilot = server.AddLocalPlayer(Pilot);
        server.Ship.Modules.Add("jump_generator");
        server.Ship.Modules.Add("ship_cannon_1");
        server.EnterSpace(Pilot);
        Assert.True(server.InSpace(Pilot));
        return (server, transport, pilot);
    }

    private static List<CombatEntity> Drones(SvGameServer server)
        => server.SpaceEntitiesFor(Pilot).Where(e => e.Kind == CombatEntityKind.Drone).ToList();

    /// <summary>Leaves and enters space until a commander leads the flight. Fails when none came in forty flights.</summary>
    private static CombatEntity RelaunchUntilACommanderFlies(SvGameServer server)
    {
        for (int flight = 0; flight < 40; flight++)
        {
            var commander = Drones(server).FirstOrDefault(e => e.EnemyKey == EnemyCatalog.SpaceDroneCommander);
            if (commander is not null)
            {
                return commander;
            }

            server.LeaveSpace(Pilot);
            server.EnterSpace(Pilot);
        }

        Assert.Fail("no commander led a flight in forty");
        return null!;
    }

    [Fact]
    public void ACommander_LeadsAQuarterOfTheFlightsThatMayHaveOne_NeverTheFirstNorAQuietOne()
    {
        int led = 0, flights = 0;
        for (int place = 0; place < 300; place++)
        {
            string id = "body_" + place;
            Assert.False(SvGameServer.CommanderLeadsFlight(id, 0, 1));
            Assert.False(SvGameServer.CommanderLeadsFlight(id, 3, 1)); // a quiet flight stays quiet (#741)
            foreach (int flight in new[] { 1, 2, 4, 5, 6, 8 }) // the flights that may have one
            {
                flights++;
                led += SvGameServer.CommanderLeadsFlight(id, flight, 1) ? 1 : 0;
            }
        }

        Assert.InRange(led / (double)flights, 0.20, 0.30);
    }

    [Theory]
    [InlineData(AlienActivity.Rare, 4)]
    [InlineData(AlienActivity.Normal, 5)]
    [InlineData(AlienActivity.Frequent, 6)]
    [InlineData(AlienActivity.Extreme, 7)]
    public void ACommandersFlight_IsTheLevelPlusTwoDrones_AndTheCommander(AlienActivity level, int drones)
    {
        Assert.Equal(drones, SvGameServer.CommanderFlightSize(level));
        Assert.True(drones <= SvGameServer.CommanderFlightMostDrones);
    }

    [Fact]
    public void ACommandersFlight_FliesItsOwnHull_AmongDronesWithTheDronesHull()
    {
        var (server, transport, pilot) = InSpace("flight");
        var commander = RelaunchUntilACommanderFlies(server);
        var drones = Drones(server);
        Assert.Single(drones, e => e.EnemyKey == EnemyCatalog.SpaceDroneCommander);
        Assert.Equal(SvGameServer.CommanderFlightSize(AlienActivity.Normal), drones.Count);
        Assert.All(drones, d => Assert.True(d.GuardianPatrol, "a commander's flight is a patrol like any other (#4436)"));

        var tier = _content.Enemy(EnemyCatalog.SpaceDroneCommander).Tier(EnemyTiers.Normal);
        Assert.Equal(tier.Hull, commander.HullMax);
        Assert.Equal(3f * _content.Enemy(EnemyCatalog.SpaceDrone).Tier(EnemyTiers.Normal).Hull, commander.HullMax);
        Assert.Equal(EnemyCatalog.SpaceDroneCommander, server.ToNetForTest(commander).Variant);

        // Its hull is the commander's layout — bigger and wider than the drone's — and it was sent to the pilot.
        var droneHull = server.BuildNpcShipStructureForTest(GuardianShips.Drone);
        var hull = server.NpcHullForTest(Pilot, commander.Id);
        Assert.NotNull(hull);
        Assert.True(hull!.Cells.Count > droneHull.Cells.Count, $"{hull.Cells.Count} cells against the drone's {droneHull.Cells.Count}");
        Assert.True(Span(hull.Cells.Keys) > Span(droneHull.Cells.Keys), "the commander's wings reach further");
        Assert.Contains(transport.To<SpaceShipDesign>(pilot), d => d.Id == "ship:bandit:" + commander.Id && d.Kind == "ship_remote");

        foreach (var escort in drones.Where(d => d != commander))
        {
            Assert.Equal(EnemyCatalog.SpaceDrone, escort.EnemyKey);
            Assert.Equal(string.Empty, server.ToNetForTest(escort).Variant);
            Assert.Equal(droneHull.Cells.Count, server.NpcHullForTest(Pilot, escort.Id)!.Cells.Count);
        }
    }

    private static int Span(IEnumerable<Vector3i> cells)
    {
        var xs = cells.Select(c => c.X).ToList();
        return xs.Max() - xs.Min() + 1;
    }

    [Fact]
    public void TheTruceOfAGuardianShip_HoldsForACommandersFlight()
    {
        var (server, _, _) = InSpace("truce");
        server.FlyShipForTest(Pilot, GuardianShips.Drone);
        RelaunchUntilACommanderFlies(server);
        Assert.True(server.GuardianTruceHoldsForTest(Pilot));
    }

    [Fact]
    public void TheFinalesGauntlet_HasNoCommander()
    {
        var (server, _, _) = InSpace("gauntlet");
        Assert.DoesNotContain(Drones(server), e => e.EnemyKey == EnemyCatalog.SpaceDroneCommander); // the first flight
        server.SpawnGuardianGauntletForTest(Pilot);
        Assert.DoesNotContain(server.SpaceEntitiesFor(Pilot), e => e.EnemyKey == EnemyCatalog.SpaceDroneCommander);
    }

    [Fact]
    public void TheCommandersHull_IsNoShip_NoPlayerCanOwn_FindOrBeGrantedIt()
    {
        var layout = _content.GetShipLayout(GuardianShips.DroneCommanderHull);
        Assert.NotNull(layout);
        Assert.NotEmpty(layout!.Cells);
        Assert.Null(_content.GetShip(GuardianShips.DroneCommanderHull));
        Assert.DoesNotContain(_content.Ships.Values,
            s => s.Key == GuardianShips.DroneCommanderHull || s.Layout == GuardianShips.DroneCommanderHull);
        Assert.Equal(GuardianShips.DroneCommanderHull, GuardianShips.EnemyOnlyHull(EnemyCatalog.SpaceDroneCommander));
        Assert.Null(GuardianShips.EnemyOnlyHull(EnemyCatalog.SpaceDrone));
        Assert.Null(GuardianShips.ForEnemy(EnemyCatalog.SpaceDroneCommander)); // it flies no ship's hull
    }

    // ---------------- Planets ----------------

    private SvGameServer NewServer(string world, Action<GameRules>? rules = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 9,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            ViewDistanceChunks = 1,
        };
        config.Rules.CreatureAbundance = AlienActivity.Off;
        rules?.Invoke(config.Rules);
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        _servers.Add(server);
        return server;
    }

    [Fact]
    public void AScanDrone_IsACommander_AboutOneInEight()
    {
        int led = 0;
        const int count = 2000;
        for (int ordinal = 0; ordinal < count; ordinal++)
        {
            led += SvGameServer.ScanCommanderRoll("rocky", ordinal, 9) < SvGameServer.ScanCommanderShare ? 1 : 0;
        }

        Assert.InRange(led / (double)count, 0.09, 0.16);
    }

    [Fact]
    public void ACommanderScanDrone_BringsItsGroup_AsOne_AndOnlyOneNearAPlayer()
    {
        var server = NewServer("scan_group");
        var p = server.AddLocalPlayer("Justus");
        foreach (var e in server.PlanetEnemies.ToArray())
        {
            server.RemoveMachineForTest(e);
        }

        // The group comes as one, whatever the cap: a world with one player on Normal has a cap of two, and a group that
        // had to fit under it would never come.
        Assert.True(server.ScanCommanderMayLeadForTest(p.State.Position));

        bool placed = false;
        for (int attempt = 0; attempt < 30 && !placed; attempt++)
        {
            placed = server.SpawnScanCommanderGroupNearForTest(p.State);
        }

        Assert.True(placed, "the spawner found no spot for a scan drone");
        var commander = Assert.Single(server.PlanetEnemies, e => e.EnemyKey == EnemyCatalog.ScanDroneCommander);
        Assert.Equal(CombatEntityKind.ScanDrone, commander.Kind);
        Assert.Equal(EnemyCatalog.ScanDroneCommander, server.ToNetForTest(commander).Variant);
        Assert.Equal(_content.Enemy(EnemyCatalog.ScanDroneCommander).Tier(EnemyTiers.Normal).Hull, commander.HullMax);
        int group = server.PlanetEnemies.Count(e => e.Kind == CombatEntityKind.ScanDrone);
        Assert.InRange(group, 2, 1 + SvGameServer.ScanCommanderEscorts);
        Assert.All(server.PlanetEnemies.Where(e => e != commander), e => Assert.Equal(EnemyCatalog.ScanDrone, e.EnemyKey));

        // One commander about a player is enough.
        Assert.False(server.ScanCommanderMayLeadForTest(p.State.Position));
    }

    [Fact]
    public void AboutEveryFourthHunter_IsALegionary_WithTheHuntersToughnessAndAQuarterMore()
    {
        var server = NewServer("legionary");
        var hunter = _content.Enemy(EnemyCatalog.Hunter).Tier(EnemyTiers.Normal);
        var tier = _content.Enemy(EnemyCatalog.Legionary).Tier(EnemyTiers.Normal);
        Assert.Equal(hunter.Hull * 1.25f, tier.Hull, 3);
        Assert.Equal(hunter.DamagePerSecond * 1.25f, tier.DamagePerSecond, 0.5f); // about a quarter more, in whole points (#4674)
        Assert.InRange(tier.AttackRange, 4.5f, 6f); // the spear reaches a little further than claws, still in melee

        int legionaries = 0;
        const int count = 800;
        for (int i = 0; i < count; i++)
        {
            var machine = server.NewSurfaceMachineForTest(new Vector3f(0f, 60f, 0f), asDrone: false, tougher: true);
            bool legionary = SvGameServer.CarriesGuardianSpear(machine.Id);
            legionaries += legionary ? 1 : 0;
            Assert.Equal(legionary ? EnemyCatalog.Legionary : EnemyCatalog.Hunter, machine.EnemyKey);
            Assert.Equal(CombatEntityKind.AlienMonster, machine.Kind); // an older client draws the hunter
            Assert.Equal(legionary ? EnemyCatalog.Legionary : string.Empty, server.ToNetForTest(machine).Variant);
            if (legionary)
            {
                Assert.Equal(tier.Hull, machine.HullMax);
                Assert.Equal(tier.AttackRange, machine.AttackRange);
            }
        }

        Assert.InRange(legionaries / (double)count, 0.19, 0.31);

        // The robots and scan drones of the spawner stay what they were.
        Assert.NotEqual(EnemyCatalog.Legionary, server.NewSurfaceMachineForTest(new Vector3f(0f, 60f, 0f), asDrone: true, tougher: false).EnemyKey);
    }

    [Fact]
    public void ALegionary_WalksRightUp_LikeASwordRobot()
    {
        var server = NewServer("legionary_walk"); // the machines tick only where they are on
        var p = server.AddLocalPlayer("Justus");
        foreach (var e in server.PlanetEnemies.ToArray())
        {
            server.RemoveMachineForTest(e);
        }

        var iron = _content.GetBlock("iron_wall")!.NumericId;
        int px = (int)Math.Floor(p.State.Position.X), pz = (int)Math.Floor(p.State.Position.Z);
        int floor = (int)Math.Floor(p.State.Position.Y) + 20;
        for (int x = px - 16; x <= px + 8; x++)
            for (int z = pz - 8; z <= pz + 8; z++)
            {
                server.World.SetBlock(new Vector3i(x, floor, z), iron);
                for (int y = floor + 1; y <= floor + 9; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), BlockId.Air);
                }
            }

        p.State.AboardShip = false;
        p.State.Position = new Vector3f(px + 0.5f, floor + 1, pz + 0.5f);
        p.State.Health = 100f;

        var legionary = server.SpawnGuardianForTest(EnemyCatalog.Legionary, new Vector3f(p.State.Position.X - 9.5f, p.State.Position.Y, p.State.Position.Z));
        for (double t = 0; t < 0.5; t += Step)
        {
            server.TickEnemiesForTest(Step);
        }

        Assert.Equal(100f, p.State.Health); // out of its spear's reach it does nothing from there

        for (double t = 0; t < 10; t += Step)
        {
            server.TickEnemiesForTest(Step);
            p.State.Health = 100f;
        }

        float dx = legionary.Position.X - p.State.Position.X, dz = legionary.Position.Z - p.State.Position.Z;
        Assert.True(Math.Sqrt((dx * dx) + (dz * dz)) < 3.0, "a legionary walks right up — it does not keep a shooter's distance");
    }

    [Fact]
    public void ALegionarysSpear_FallsNowAndThen()
    {
        var server = NewServer("spear_drop", r => r.PlanetEnemies = AlienActivity.Off);
        var spear = _content.Enemy(EnemyCatalog.Legionary).Tier(EnemyTiers.Normal).RareLoot
            .Single(r => r.Item == EnemyCatalog.GuardianSpear);
        int falls = 0;
        const int count = 2000;
        for (int i = 0; i < count; i++)
        {
            falls += spear.Falls(server.RareLootRollForTest("e" + i, EnemyCatalog.GuardianSpear)) ? 1 : 0;
        }

        Assert.InRange(falls / (double)count, 0.04, 0.12);
        Assert.NotNull(_content.GetItem(EnemyCatalog.GuardianSpear));
    }
}

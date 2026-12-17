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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian patrols' truce (#4436): a pilot in a Guardian ship is spared by a flight's ambient patrols — not chased, not
/// hit, shown neutral — until the pilot's own first hit on a Guardian, for the rest of that flight. Story fights, raiders, the
/// point-defence turret and a second pilot in an ordinary ship keep their rules.
/// </summary>
public sealed class GuardianTruceTests : IDisposable
{
    private const string Pilot = "Pilot";
    private const string Other = "Other";
    private const string SparedLine = "vega.sys.guardian_truce";
    private const string BrokenLine = "vega.sys.guardian_truce_broken";

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly List<SvGameServer> _servers = new();

    public GuardianTruceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_truce_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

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

    /// <summary>A server with PvE space combat and ship weapons on, no ambient hostiles (a test places its own), no
    /// raiders, no story — and the named pilots flying in one instance, far apart. A pilot named in
    /// <paramref name="guardianShips"/> flies that Guardian ship (claimed like a wreck, made active before the launch).</summary>
    private (SvGameServer Server, RecordingTransport Transport, Dictionary<string, PlayerSession> Pilots) Flying(string name,
        (string Pilot, string? GuardianShip)[] pilots)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        _servers.Add(server);
        var sessions = new Dictionary<string, PlayerSession>();
        for (int i = 0; i < pilots.Length; i++)
        {
            var (pilot, guardianShip) = pilots[i];
            var s = server.AddLocalPlayer(pilot);
            if (guardianShip is not null)
            {
                server.FlyShipForTest(pilot, guardianShip);
                Assert.Equal(guardianShip, s.Ships[s.ActiveShipId].ShipType);
            }
            else
            {
                s.Ships[s.ActiveShipId].Modules.Add("laser_cannon_2");
            }

            server.EnterSpace(pilot);
            Assert.True(server.InSpace(pilot));
            server.ShipMove(pilot, 0f, 0f, i * 600f);
            sessions[pilot] = s;
        }

        return (server, transport, sessions);
    }

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) Alone(string name, string? guardianShip)
    {
        var (server, transport, pilots) = Flying(name, new[] { (Pilot, guardianShip) });
        return (server, transport, pilots[Pilot]);
    }

    private static void Run(SvGameServer server, double seconds, double step = 0.1)
    {
        for (double t = 0; t < seconds - 1e-9; t += step)
        {
            server.Tick(step);
        }
    }

    private static ShipState ShipOf(PlayerSession s) => s.Ships[s.ActiveShipId];

    private static float Health(PlayerSession s) => ShipOf(s).Hull + ShipOf(s).Shield;

    /// <summary>An ambient patrol (it carries the mark the flight's own spawn gives it).</summary>
    private static CombatEntity Patrol(SvGameServer server, string pilot, CombatEntityKind kind, Vector3f at)
    {
        var e = server.SpawnSpaceHostileForTest(pilot, kind == CombatEntityKind.Ufo ? EnemyCatalog.Ufo : EnemyCatalog.SpaceDrone, kind, at)!;
        e.GuardianPatrol = true;
        return e;
    }

    private static void Fire(SvGameServer server, string pilot, string weapon, CombatEntity target)
    {
        var to = target.Position;
        float len = MathF.Max(0.001f, MathF.Sqrt((to.X * to.X) + (to.Y * to.Y) + (to.Z * to.Z)));
        server.FireWeapon(pilot, weapon, target.Id, to.X / len, to.Y / len, to.Z / len); // the pilot sits at the origin
    }

    private static NetCombatEntity LastSeen(RecordingTransport transport, PlayerSession who, string entityId)
        => transport.To<SpaceState>(who).Last().Entities.Single(e => e.Id == entityId);

    // ---------------- the truce ----------------

    [Fact]
    public void InAGuardianShip_APatrol_NeitherChasesNorHits_AndVegaSaysWhyOnce()
    {
        var (server, transport, pilot) = Alone("spared", "guardian_drone");
        Assert.True(server.GuardianTruceHoldsForTest(Pilot));
        var near = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 20f)); // well inside the engage range
        var ufo = Patrol(server, Pilot, CombatEntityKind.Ufo, new Vector3f(0f, 0f, -60f));
        float before = Health(pilot);

        Run(server, 4.0);

        Assert.True(Health(pilot) >= before, "a patrol holds its fire on a Guardian ship");
        Assert.Equal(string.Empty, near.ChaseTargetId);
        Assert.Equal(string.Empty, ufo.ChaseTargetId);
        Assert.Single(transport.Lines(pilot, SparedLine));
        Assert.DoesNotContain("vega.sys.spotted", transport.LineKeys(pilot));
        Assert.False(LastSeen(transport, pilot, near.Id).Hostile); // drawn neutral for this pilot
        Assert.True(near.Hostile);                                 // still a hostile on the server: it can be shot
    }

    [Fact]
    public void InAnOrdinaryShip_APatrol_HuntsAndHits_AsAlways()
    {
        var (server, transport, pilot) = Alone("hunted", guardianShip: null);
        Assert.False(server.GuardianTruceHoldsForTest(Pilot));
        var near = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 20f));
        float before = Health(pilot);

        Run(server, 1.0);

        Assert.True(Health(pilot) < before, "a patrol fires on an ordinary ship");
        Assert.Equal(Pilot, near.ChaseTargetId);
        Assert.Empty(transport.Lines(pilot, SparedLine));
        Assert.True(LastSeen(transport, pilot, near.Id).Hostile);
    }

    [Fact]
    public void ThePilotsFirstHit_EndsTheTruce_ForTheRestOfTheFlight()
    {
        var (server, transport, pilot) = Alone("broken", "guardian_drone");
        var shot = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 30f));
        var other = Patrol(server, Pilot, CombatEntityKind.Ufo, new Vector3f(12f, 0f, 24f));
        Run(server, 0.5);

        Fire(server, Pilot, "laser_cannon_2", shot);

        Assert.False(server.GuardianTruceHoldsForTest(Pilot));
        Assert.Single(transport.Lines(pilot, BrokenLine));
        float before = Health(pilot);
        Run(server, 1.5);
        Assert.Equal(Pilot, other.ChaseTargetId); // the other patrol hunts the pilot now
        Assert.True(Health(pilot) < before, "… and fires");
        Assert.True(LastSeen(transport, pilot, other.Id).Hostile);

        if (server.SpaceEntitiesFor(Pilot).Contains(other))
        {
            Fire(server, Pilot, "laser_cannon_2", other); // a second hit tells nothing new
        }

        Run(server, 0.5);
        Assert.Single(transport.Lines(pilot, BrokenLine));
        Assert.False(server.GuardianTruceHoldsForTest(Pilot));
    }

    [Fact]
    public void AfterLandingAndTakingOffAgain_TheTruceIsBack()
    {
        var (server, transport, pilot) = Alone("restored", "guardian_drone");
        var shot = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 30f));
        Fire(server, Pilot, "laser_cannon_2", shot);
        Assert.False(server.GuardianTruceHoldsForTest(Pilot));

        server.LeaveSpace(Pilot);
        Assert.False(server.InSpace(Pilot));
        server.EnterSpace(Pilot);
        Assert.True(server.InSpace(Pilot));
        server.ShipMove(Pilot, 0f, 0f, 0f);

        Assert.True(server.GuardianTruceHoldsForTest(Pilot));
        var near = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 20f));
        float before = Health(pilot);
        Run(server, 2.0);
        Assert.True(Health(pilot) >= before);
        Assert.Equal(string.Empty, near.ChaseTargetId);
        Assert.Single(transport.Lines(pilot, BrokenLine));
    }

    // ---------------- what keeps its rules ----------------

    [Fact]
    public void StoryFights_TreatAGuardianShip_LikeAnyOther()
    {
        // The finale's gauntlet carries no patrol mark.
        var (server, transport, pilot) = Alone("story", "guardian_drone");
        var (hostiles, patrols) = server.GauntletPatrolsForTest();
        Assert.True(hostiles > 0);
        Assert.Equal(0, patrols);

        // The escort cruiser and the hunter shuttle hunt the Guardian ship.
        var cruiser = server.SpawnEscortCruiserForTest(Pilot, at: new Vector3f(0f, 0f, 60f));
        Assert.NotNull(cruiser);
        Assert.False(cruiser!.GuardianPatrol);
        server.SpawnHunterShuttleForTest(Pilot);
        var shuttle = server.HunterShuttleForTest(Pilot);
        Assert.NotNull(shuttle);
        Assert.False(shuttle!.GuardianPatrol);

        // An unmarked drone — the gauntlet's, or one the cruiser called — fires on it.
        var drone = server.SpawnSpaceHostileForTest(Pilot, EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, new Vector3f(0f, 0f, 20f))!;
        float before = Health(pilot);
        Run(server, 1.0);

        Assert.True(Health(pilot) < before, "a story fight fires on a Guardian ship");
        Assert.Equal(Pilot, drone.ChaseTargetId);
        Assert.Equal(Pilot, cruiser.ChaseTargetId);
        Assert.True(LastSeen(transport, pilot, cruiser.Id).Hostile);
        Assert.True(LastSeen(transport, pilot, drone.Id).Hostile);
        Assert.True(server.GuardianTruceHoldsForTest(Pilot)); // being shot at by the story is no hit of the pilot's
    }

    [Fact]
    public void ARaider_IsNoGuardian_AndFightsAGuardianShip()
    {
        var (server, _, pilot) = Alone("raider", "guardian_drone");
        var raider = server.SpawnSpaceHostileForTest(Pilot, EnemyCatalog.BanditShip, CombatEntityKind.BanditShip, new Vector3f(0f, 0f, 20f))!;
        raider.Hostile = true; // refused: a plain fight now
        raider.BanditPhase = BanditPhase.Fighting;
        float before = Health(pilot);

        Run(server, 1.0);

        Assert.True(Health(pilot) < before, "a raider fires on a Guardian ship");
        Assert.True(server.GuardianTruceHoldsForTest(Pilot));
    }

    [Fact]
    public void ThePointDefence_HoldsItsFire_OnAPatrolThatSparesTheShip()
    {
        var (server, _, pilot) = Alone("turret", "guardian_ufo");
        Assert.Contains("point_defense", ShipOf(pilot).Modules);
        var patrol = Patrol(server, Pilot, CombatEntityKind.Ufo, new Vector3f(0f, 0f, 25f));

        Run(server, 3.0);

        Assert.Equal(patrol.HullMax, patrol.Hull);
        Assert.True(server.GuardianTruceHoldsForTest(Pilot));

        // At a story drone that does attack it fires — and that ends nothing: the pilot pulled no trigger.
        var drone = server.SpawnSpaceHostileForTest(Pilot, EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, new Vector3f(5f, 0f, 20f))!;
        float full = drone.Hull;
        Run(server, 3.0);
        Assert.True(drone.Hull < full || !server.SpaceEntitiesFor(Pilot).Contains(drone), "the turret fired on the story drone");
        Assert.True(server.GuardianTruceHoldsForTest(Pilot));
        Assert.Equal(patrol.HullMax, patrol.Hull);
    }

    // ---------------- per pilot ----------------

    [Fact]
    public void TwoPilots_OneInAGuardianShip_SeeTheSamePatrolDifferently()
    {
        var (server, transport, pilots) = Flying("two", new[] { (Pilot, (string?)"guardian_drone"), (Other, (string?)null) });
        server.ShipMove(Other, 0f, 0f, 40f); // both near the patrol
        var patrol = Patrol(server, Pilot, CombatEntityKind.Drone, new Vector3f(0f, 0f, 20f));
        float pilotBefore = Health(pilots[Pilot]);
        float otherBefore = Health(pilots[Other]);

        Run(server, 1.5);

        Assert.False(LastSeen(transport, pilots[Pilot], patrol.Id).Hostile);
        Assert.True(LastSeen(transport, pilots[Other], patrol.Id).Hostile);
        Assert.Equal(Other, patrol.ChaseTargetId);
        Assert.True(Health(pilots[Pilot]) >= pilotBefore, "the Guardian ship is spared");
        Assert.True(Health(pilots[Other]) < otherBefore, "the ordinary ship is hunted");
    }
}

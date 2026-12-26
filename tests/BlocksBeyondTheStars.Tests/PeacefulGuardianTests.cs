// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.GameServer;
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
/// Guardian ships that leave a pilot alone keep their distance from that pilot (#4675) — in Sandbox and with a pilot in a
/// Guardian ship — and VEGA says once per player why they do not attack. The first half tests the course alone.
/// </summary>
public sealed class PeacefulGuardianTests : IDisposable
{
    private const string Pilot = "Pilot";
    private const string SandboxLine = "vega.hint.guardians_sandbox";
    private const string TruceLine = "vega.sys.guardian_truce";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_peaceful_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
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

    // ---------------- the course ----------------

    private const float Tick = 1f / 15f;
    private static readonly KeepAwaySolid[] Empty = Array.Empty<KeepAwaySolid>();

    /// <summary>Flies one ship along a goal while a pilot moves in a straight line; returns the least distance, the sharpest
    /// change of the course within a tick while moving (degrees) and the place at the end.</summary>
    private static (float Closest, float SharpestTurn, Vector3 End) Fly(Vector3 ship, Vector3 goal, Vector3 pilot, Vector3 pilotVelocity,
        float distance, float seconds, KeepAwaySolid[]? solids = null, float tick = Tick)
    {
        var velocity = Vector3.Zero;
        var smoothed = Vector3.Zero;
        float closest = float.MaxValue, sharpest = 0f;
        for (float t = 0f; t < seconds; t += tick)
        {
            var from = pilot;
            pilot += pilotVelocity * tick;
            smoothed += (pilotVelocity - smoothed) * (1f - MathF.Exp(-tick / 0.25f));
            var before = velocity;
            KeepAwayCourse.Step(ref ship, ref velocity, goal, 4f, 1, new[] { new KeepAwayPilot(from, pilot, smoothed, distance) }, solids ?? Empty, tick);
            closest = Math.Min(closest, Vector3.Distance(ship, pilot));
            if (before.Length() > 3f && velocity.Length() > 3f)
            {
                float cos = Math.Clamp(Vector3.Dot(Vector3.Normalize(before), Vector3.Normalize(velocity)), -1f, 1f);
                sharpest = Math.Max(sharpest, MathF.Acos(cos) * 180f / MathF.PI);
            }
        }

        return (closest, sharpest, ship);
    }

    [Theory]
    [InlineData(14f, 0f)]
    [InlineData(30f, 0f)]
    [InlineData(53f, 0f)] // the fastest player ship with its boost on
    [InlineData(53f, 6f)]
    [InlineData(30f, 25f)]
    public void ACourseStraightAtTheShip_NeverComesCloser_AndTheShipPassesAside(float speed, float offset)
    {
        const float keep = 45f;
        var (closest, sharpest, end) = Fly(Vector3.Zero, Vector3.Zero, new Vector3(offset, 0f, -250f), new Vector3(0f, 0f, speed), keep, 20f);

        Assert.True(closest >= keep - 0.05f, $"the ship let the pilot come to {closest}");
        Assert.True(sharpest < 60f, $"the course broke by {sharpest} degrees in one tick");
        Assert.True(end.Length() < 60f, $"with the pilot gone it goes back to its post, it is {end.Length()} away");
    }

    [Fact]
    public void APilotWhoFollowsTheShip_NeverReachesIt()
    {
        Vector3 ship = Vector3.Zero, velocity = Vector3.Zero, pilot = new(0f, 0f, -120f), smoothed = Vector3.Zero;
        for (int i = 0; i < 15 * 30; i++)
        {
            var from = pilot;
            var v = Vector3.Normalize(ship - pilot) * 50f;
            pilot += v * Tick;
            smoothed += (v - smoothed) * (1f - MathF.Exp(-Tick / 0.25f));
            KeepAwayCourse.Step(ref ship, ref velocity, Vector3.Zero, 4f, 1, new[] { new KeepAwayPilot(from, pilot, smoothed, 45f) }, Empty, Tick);
            Assert.True(Vector3.Distance(ship, pilot) >= 44.95f);
        }
    }

    [Fact]
    public void APilotWaitingAtItsPost_IsCircledAtADistance_WithoutJitter()
    {
        Vector3 ship = new(120f, 0f, 0f), velocity = Vector3.Zero;
        var pilots = new[] { new KeepAwayPilot(Vector3.Zero, Vector3.Zero, Vector3.Zero, 45f) };
        float strongest = 0f;
        for (int i = 0; i < 15 * 60; i++)
        {
            var before = velocity;
            KeepAwayCourse.Step(ref ship, ref velocity, new Vector3(3f, 0f, 1f), 9f, 1, pilots, Empty, Tick); // its post lies behind the pilot
            Assert.True(ship.Length() >= 44.95f);
            if (i > 15 * 30)
            {
                strongest = Math.Max(strongest, (velocity - before).Length());
            }
        }

        Assert.True(ship.Length() < 60f, "it waits at the edge");
        Assert.True(strongest < 0.5f, $"it trembled there: {strongest}");
    }

    [Fact]
    public void AShipThatIsTooClose_LeavesAtAnEasyPace()
    {
        Vector3 ship = new(16f, 0f, 0f), velocity = Vector3.Zero;
        var pilots = new[] { new KeepAwayPilot(Vector3.Zero, Vector3.Zero, Vector3.Zero, 45f) };
        for (int i = 0; i < 15 * 8; i++)
        {
            var before = ship;
            KeepAwayCourse.Step(ref ship, ref velocity, Vector3.Zero, 4f, 1, pilots, Empty, Tick);
            Assert.True(Vector3.Distance(before, ship) <= (KeepAwayCourse.LeaveSpeed + 1f) * Tick, "it jumped");
        }

        Assert.True(ship.Length() >= 44.9f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PushedAgainstAPlanetOrAStation_ItNeverEntersIt(bool planet)
    {
        var solid = planet ? new KeepAwaySolid(new Vector3(0f, 0f, 80f), 50f, Vector3.Zero)
            : new KeepAwaySolid(new Vector3(0f, 0f, 80f), 0f, new Vector3(30f, 20f, 50f));
        Vector3 ship = Vector3.Zero, velocity = Vector3.Zero, pilot = new(0f, 0f, -120f), smoothed = Vector3.Zero;
        for (int i = 0; i < 15 * 20; i++)
        {
            var from = pilot;
            var v = i < 45 ? new Vector3(0f, 0f, 30f) : Vector3.Zero;
            pilot += v * Tick;
            smoothed += (v - smoothed) * (1f - MathF.Exp(-Tick / 0.25f));
            var before = ship;
            KeepAwayCourse.Step(ref ship, ref velocity, Vector3.Zero, 4f, 1, new[] { new KeepAwayPilot(from, pilot, smoothed, 45f) }, new[] { solid }, Tick);
            Assert.True(solid.WayOut(ship).Length() < 0.01f, "it flew into the body");
            Assert.True(Vector3.Distance(before, ship) <= (KeepAwayCourse.EvadeSpeed + 0.5f) * Tick, "it jumped");
        }

        Assert.True(Vector3.Distance(ship, pilot) >= 44.9f, "it slid out sideways");
    }

    [Theory]
    [InlineData(5f, 5f, 18f)]
    [InlineData(15f, 5f, 45f)]
    [InlineData(5f, 7f, 21f)]
    [InlineData(60f, 5f, PeacefulGuardianSystem.MostDistance)]
    public void TheDistance_IsThreeLengthsOfTheLargerShip(float ship, float machine, float expected)
        => Assert.Equal(expected, PeacefulGuardianSystem.DistanceFor(ship, machine));

    [Fact]
    public void ItsCeiling_StaysInsideTheStarterLasersReach()
    {
        double reach = _content.GetShipModule("ship_laser_basic")!.Stats[ShipWeaponRules.StatRange];
        Assert.True(PeacefulGuardianSystem.MostDistance * KeepAwayCourse.Margin <= reach);
    }

    // ---------------- on the server ----------------

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot, ServerConfig Config) Flying(string name, GameMode mode, string? guardianShip = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.GameMode = mode;
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off; // a test places its own
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        var pilot = server.AddLocalPlayer(Pilot);
        if (guardianShip is not null)
        {
            server.FlyShipForTest(Pilot, guardianShip);
        }

        server.EnterSpace(Pilot);
        server.ShipMove(Pilot, 0f, 0f, 0f);
        return (server, transport, pilot, config);
    }

    private static CombatEntity Drone(SvGameServer server, Vector3f at, bool patrol = true)
    {
        var e = server.SpawnSpaceHostileForTest(Pilot, EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, at)!;
        e.GuardianPatrol = patrol;
        return e;
    }

    /// <summary>Flies the pilot at the machine for the given time; returns the least distance the pair had after a tick.</summary>
    private static float FlyAt(SvGameServer server, CombatEntity machine, float speed, double seconds)
    {
        const double step = 0.1;
        var at = server.ShipPoseForTest(Pilot)!.Value;
        float closest = float.MaxValue;
        for (double t = 0; t < seconds; t += step)
        {
            float dx = machine.Position.X - at.X, dy = machine.Position.Y - at.Y, dz = machine.Position.Z - at.Z;
            float d = MathF.Max(0.01f, MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)));
            float s = (float)(speed * step) / d;
            server.ShipMove(Pilot, at.X + (dx * s), at.Y + (dy * s), at.Z + (dz * s));
            server.Tick(step);
            at = server.ShipPoseForTest(Pilot)!.Value;
            closest = MathF.Min(closest, MathF.Sqrt(machine.Position.DistanceSquared(at)));
        }

        return closest;
    }

    [Theory]
    [InlineData(GameMode.Creative, null, false)]
    [InlineData(GameMode.Survival, "guardian_ufo", true)]
    public void FlyingAtAPeacefulGuardianShip_NeverComesCloserThanItsDistance(GameMode mode, string? guardianShip, bool patrol)
    {
        var (server, _, pilot, _) = Flying("at_" + mode, mode, guardianShip);
        var drone = Drone(server, new Vector3f(150f, 60f, 60f), patrol); // open space: beside a station the station would win over the distance
        float health = pilot.Ships[pilot.ActiveShipId].Hull;
        var hull = server.FlightInstanceForTest(pilot)!.Structures["ship:" + pilot.State.PlayerId];
        float keep = PeacefulGuardianSystem.DistanceFor(Math.Max(hull.Width, hull.Length), 0f);
        Assert.True(keep > PeacefulGuardianSystem.LeastDistance, "the ship is long enough to tell its distance from the floor");

        float closest = FlyAt(server, drone, 14f, 25.0);

        Assert.True(closest >= keep - 0.1f, $"the drone let the pilot come to {closest}, it keeps {keep}");
        Assert.True(closest < 80f, "the pilot did reach its neighbourhood");
        Assert.Equal(string.Empty, drone.ChaseTargetId);
        Assert.Equal(health, pilot.Ships[pilot.ActiveShipId].Hull);
        Assert.Equal(drone.HullMax, drone.Hull);
    }

    [Fact]
    public void AnExplorerInAnOrdinaryShip_IsStillHunted()
    {
        var (server, transport, _, _) = Flying("explorer", GameMode.Survival);
        var drone = Drone(server, new Vector3f(0f, 0f, 90f));

        for (int i = 0; i < 120; i++)
        {
            server.Tick(0.1);
        }

        Assert.Equal(Pilot, drone.ChaseTargetId);
        Assert.True(drone.Position.DistanceSquared(new Vector3f(0f, 0f, 0f)) < 30f * 30f, "it closes in as always");
        Assert.Empty(transport.Lines(server.Sessions.Values.First(), TruceLine));
    }

    [Fact]
    public void InSandbox_VegaExplainsOnce_AlsoAfterTheNextTakeOff()
    {
        var (server, transport, pilot, _) = Flying("line_sandbox", GameMode.Creative);
        var drone = Drone(server, new Vector3f(0f, 0f, 200f));
        server.Tick(0.1);
        Assert.Empty(transport.Lines(pilot, SandboxLine)); // far away: nothing to explain yet

        FlyAt(server, drone, 14f, 15.0);
        Assert.Single(transport.Lines(pilot, SandboxLine));
        Assert.Contains("vega:hint:guardians_sandbox", pilot.State.Milestones);

        server.LeaveSpace(Pilot);
        server.EnterSpace(Pilot);
        server.ShipMove(Pilot, 0f, 0f, 0f);
        Drone(server, new Vector3f(0f, 0f, 30f));
        server.Tick(0.5);
        Assert.Single(transport.Lines(pilot, SandboxLine));
        Assert.Empty(transport.Lines(pilot, TruceLine));
    }

    [Fact]
    public void InAGuardianShip_VegaExplainsOncePerPlayer_NotOncePerFlight()
    {
        var (server, transport, pilot, _) = Flying("line_truce", GameMode.Survival, "guardian_drone");
        Drone(server, new Vector3f(0f, 0f, 30f));
        server.Tick(0.5);
        Assert.Single(transport.Lines(pilot, TruceLine));

        server.LeaveSpace(Pilot);
        server.EnterSpace(Pilot);
        server.ShipMove(Pilot, 0f, 0f, 0f);
        Drone(server, new Vector3f(0f, 0f, 30f));
        server.Tick(0.5);

        Assert.Single(transport.Lines(pilot, TruceLine));
        Assert.Empty(transport.Lines(pilot, SandboxLine));
    }

    [Fact]
    public void AGuardianShipInSandbox_HearsOnlyTheSandboxLine()
    {
        var (server, transport, pilot, _) = Flying("line_both", GameMode.Creative, "guardian_drone");
        Drone(server, new Vector3f(0f, 0f, 30f));
        server.Tick(0.5);

        Assert.Single(transport.Lines(pilot, SandboxLine));
        Assert.Empty(transport.Lines(pilot, TruceLine)); // "as long as we hold ours" would be wrong here
    }
}

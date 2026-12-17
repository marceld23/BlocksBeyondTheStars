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
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The two rules the Guardian ships bring to every ship (#4433, #4434): a ship without a boost
/// (<see cref="ShipDefinition.NoBoost"/>, the Guardian UFO) reports none and ignores a boost wish, whatever its modules
/// add; a built-in module (<see cref="ShipModuleDefinition.BuiltIn"/>, the Guardian scanner and the small hold) only comes
/// with its ship — the workshop, the tuning garage, creative and instant build all refuse to build one, and it never
/// comes out again.
/// </summary>
public sealed class GuardianShipRulesTests : IDisposable
{
    private const string Pilot = "Pilot";
    private const string Ufo = "guardian_ufo";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardianrules_" + Guid.NewGuid().ToString("N"));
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

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) NewServer(string name, bool parkShip = false,
        GameContent? content = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 21,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = parkShip,
            PlaceSettlements = false,
            PlaceLodges = false,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, content ?? TestContent.Shared, transport, repo);
        server.Start();
        var pilot = server.AddLocalPlayer(Pilot);
        return (server, transport, pilot);
    }

    /// <summary>A pilot in space in a ship of <paramref name="shipType"/>, with <paramref name="modules"/> fitted on top.</summary>
    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) InSpace(string name, string shipType,
        params string[] modules)
    {
        var (server, transport, pilot) = NewServer(name);
        server.Ship.ShipType = shipType;
        server.Ship.Modules.AddRange(modules);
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

    private static List<string> Refusals(RecordingTransport transport, PlayerSession pilot, string action)
        => transport.To<ActionRejected>(pilot).Where(r => r.Action == action).Select(r => r.Reason).ToList();

    private static void Ask(SvGameServer server, RecordingTransport transport, PlayerSession pilot, object intent)
    {
        transport.Sent.Clear();
        server.HandlePayloadForTest(pilot.ConnectionId, NetCodec.Encode(intent));
    }

    // ---------------- #4434: a ship without a boost ----------------

    [Fact]
    public void TheGuardianUfo_HasNoBoost_InItsDataAndInItsManeuverValues()
    {
        var content = TestContent.Shared;
        var ufo = content.GetShip(Ufo)!;
        Assert.True(ufo.NoBoost);

        var stats = ShipManeuverRules.Stats(ufo, ufo.Handling, new[] { content.GetShipModule("afterburner")! });
        Assert.False(stats.HasBoost, "an afterburner does not bring the boost back");
        Assert.Equal(0f, stats.BoostSeconds);
        Assert.Equal(1f, stats.BoostPower);
        Assert.True(stats.RollCooldown > 0f, "the barrel roll stays");

        var starter = ShipManeuverRules.Stats(content.GetShip("starter"), 1f, null);
        Assert.True(starter.HasBoost);
        Assert.Equal(ShipManeuverRules.DefaultBoostSeconds, starter.BoostSeconds, 3);
    }

    [Fact]
    public void ABoostMeter_WithoutABoost_NeverSwitchesOn()
    {
        var stats = ShipManeuverRules.Stats(1.7f, 3f, 0f, 1f, 0f, 0f, 0f, noBoost: true);
        var meter = default(ShipBoostMeter);
        meter.Fill(stats);
        meter.Charge = 5f; // even a charge left over from another ship

        meter.Tick(0.1f, want: true, stats);

        Assert.False(meter.Active);
        Assert.Equal(0f, meter.Charge);
    }

    [Fact]
    public void InFlight_AShipWithoutABoost_ReportsNone_AndIgnoresTheBoostKey()
    {
        var (server, transport, pilot) = InSpace("noboost_flight", Ufo, "afterburner");

        Assert.False(server.ShipManeuverStatsForTest.HasBoost);
        var status = transport.To<ShipCombatStatus>(pilot).Last();
        Assert.True(status.NoBoost);
        Assert.Equal(0f, status.BoostSeconds);
        Assert.Equal(1f, status.BoostPower);

        server.ShipManeuver(Pilot, ShipManeuverKinds.Boost, on: true);
        Run(server, 1.0);
        Assert.False(server.BoostActiveForTest(Pilot));
        Assert.Equal(0f, server.BoostChargeForTest(Pilot));

        Assert.True(server.ShipManeuver(Pilot, ShipManeuverKinds.Roll), "it still rolls");
    }

    [Fact]
    public void InFlight_AnOrdinaryShip_KeepsItsBoost()
    {
        var (server, transport, pilot) = InSpace("boost_flight", "starter");

        var status = transport.To<ShipCombatStatus>(pilot).Last();
        Assert.False(status.NoBoost);
        Assert.Equal(ShipManeuverRules.DefaultBoostSeconds, status.BoostSeconds, 3);

        Run(server, 0.1);
        server.ShipManeuver(Pilot, ShipManeuverKinds.Boost, on: true);
        Run(server, 0.5);
        Assert.True(server.BoostActiveForTest(Pilot));
    }

    [Fact]
    public void TheSpeedCheck_GivesAShipWithoutABoost_NoBoostedAllowance()
    {
        var (server, _, _) = InSpace("noboost_speed", Ufo);
        server.ShipSpeedCheck = true;
        server.ShipMove(Pilot, 0f, 0f, 0f);
        Run(server, 0.1);
        server.ShipManeuver(Pilot, ShipManeuverKinds.Boost, on: true);
        server.Tick(1.0);

        // 1.1 s since the baseline pose: an unboosted ship's allowance for that time, and no more.
        float speed = TestContent.Shared.GetShip(Ufo)!.FlightSpeed;
        float allowed = ShipManeuverRules.AllowedTravel(speed, 1f, 1.1);
        server.ShipMove(Pilot, 1000f, 0f, 0f);

        Assert.InRange(server.ShipPoseForTest(Pilot)!.Value.X, 1f, allowed + 0.01f);
    }

    [Fact]
    public void AnAfterburner_IsRefusedInAShipWithoutABoost_AndBuiltInAnOrdinaryOne()
    {
        var (server, transport, pilot) = Aboard("noboost_afterburner", Ufo);
        Ask(server, transport, pilot, new BuildShipModuleIntent { ModuleKey = "afterburner" });
        Assert.Equal(new[] { "@srv.module.no_boost" }, Refusals(transport, pilot, "build_module"));
        Assert.DoesNotContain("afterburner", server.Ship.Modules);

        var (plain, plainTransport, plainPilot) = Aboard("plain_afterburner", "starter");
        Ask(plain, plainTransport, plainPilot, new BuildShipModuleIntent { ModuleKey = "afterburner" });
        Assert.Empty(Refusals(plainTransport, plainPilot, "build_module"));
        Assert.Contains("afterburner", plain.Ship.Modules);
    }

    [Fact]
    public void BoostOnly_IsTheAfterburner_AndNotTheThrusters()
    {
        var content = TestContent.Shared;
        Assert.True(ShipManeuverRules.BoostOnly(content.GetShipModule("afterburner")));
        Assert.False(ShipManeuverRules.BoostOnly(content.GetShipModule("maneuvering_thrusters")));
        Assert.False(ShipManeuverRules.BoostOnly(content.GetShipModule("cockpit")));
        Assert.False(ShipManeuverRules.BoostOnly(null));
    }

    // ---------------- #4433: built-in modules ----------------

    /// <summary>A pilot aboard a ship of <paramref name="shipType"/> with a workshop, every blueprint and instant build — the
    /// workshop path with every gate open, so only the module's own rules can refuse.</summary>
    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Pilot) Aboard(string name, string shipType)
    {
        var (server, transport, pilot) = NewServer(name);
        server.Ship.ShipType = shipType;
        if (!server.Ship.HasModule("workshop"))
        {
            server.Ship.Modules.Add("workshop");
        }

        pilot.State.AboardShip = true;
        pilot.State.InstantBuild = true;
        foreach (var bp in TestContent.Shared.Blueprints.Keys)
        {
            pilot.State.UnlockedBlueprints.Add(bp);
        }

        return (server, transport, pilot);
    }

    [Theory]
    [InlineData("guardian_scanner", false)]
    [InlineData("cargo_hold_small", false)]
    [InlineData("guardian_scanner", true)]
    [InlineData("cargo_hold_small", true)]
    public void ABuiltInModule_IsNeverBuilt_NotWithInstantBuildNorInCreative(string module, bool creative)
    {
        Assert.True(TestContent.Shared.GetShipModule(module)!.BuiltIn);
        var (server, transport, pilot) = Aboard("builtin_" + module + (creative ? "_creative" : string.Empty), "starter");
        if (creative)
        {
            pilot.State.InstantBuild = false;
            pilot.State.ModeOverride = PlayerModeOverride.Creative;
        }

        Ask(server, transport, pilot, new BuildShipModuleIntent { ModuleKey = module });

        Assert.Equal(new[] { "@srv.module.built_in" }, Refusals(transport, pilot, "build_module"));
        Assert.DoesNotContain(module, server.Ship.Modules);
    }

    [Fact]
    public void ABuiltInModule_IsNeverFittedAtTheTuningGarage_EvenWhenTheDataFlagsItForTuning()
    {
        var content = TestContent.Fresh();
        content.GetShipModule("guardian_scanner")!.Tuning = true; // a data slip must not put it on sale
        Assert.DoesNotContain(TuningGarage.TuningModules(content.ShipModules.Values), m => m.BuiltIn);

        var (server, transport, pilot) = NewServer("builtin_garage", parkShip: true, content);
        var origin = server.ShipOriginOf(Pilot);
        var cell = new Vector3i(origin.X + 24, 200, origin.Z);
        server.World.SetBlock(cell, content.GetBlock(TuningGarage.ConsoleBlock)!.NumericId);
        pilot.State.AboardShip = false;
        pilot.State.Position = new Vector3f(cell.X - 1.5f, 200f, cell.Z + 0.5f);
        pilot.State.InstantBuild = true;
        Assert.NotNull(server.TuningConsoleForTest(Pilot));

        Ask(server, transport, pilot, new BuildShipModuleIntent { ModuleKey = "guardian_scanner" });

        Assert.Equal(new[] { "@srv.module.built_in" }, Refusals(transport, pilot, "build_module"));
        Assert.DoesNotContain("guardian_scanner", server.Ship.Modules);
    }

    [Theory]
    [InlineData("guardian_scanner")]
    [InlineData("cargo_hold_small")]
    public void ABuiltInModule_NeverComesOut(string module)
    {
        Assert.False(TestContent.Shared.GetShipModule(module)!.Removable);
        var (server, transport, pilot) = Aboard("builtin_stays_" + module, "starter");
        server.Ship.Modules.Add(module);

        Ask(server, transport, pilot, new UninstallShipModuleIntent { ModuleKey = module });

        Assert.Equal(new[] { "@srv.module.built_in_stays" }, Refusals(transport, pilot, "uninstall_module"));
        Assert.Contains(module, server.Ship.Modules);
    }
}

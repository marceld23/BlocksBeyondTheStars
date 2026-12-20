// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian speeder's blue laser (#4504, <c>VehicleFireIntent</c>): only the driver of an armed vehicle fires; the shot
/// takes the nearest valid target in a narrow cone in front within the weapon's range, hits it for the weapon's damage and is
/// paid from the vehicle's own cell; the cooldown swallows a too-fast second press; an empty cell refuses; a press with
/// nothing in front costs nothing; and companions and peaceful animals are never targets.
/// </summary>
public sealed class VehicleLaserTests : IDisposable
{
    private static readonly Vector3f Stand = new(10, 64, 10);

    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_vehicle_laser_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch (System.IO.IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    /// <summary>A pilot seated in a fresh <paramref name="item"/> on a stone stage, facing +Z.</summary>
    private (SvGameServer Server, BlocksBeyondTheStars.GameServer.PlayerSession Pilot, string Id) Seated(string world, string item = "guardian_speeder")
    {
        var server = GuardianSpeederTests.NewServer(_root, _repos, _content, world);
        var p = GuardianSpeederTests.Pilot(server, _content, "Pilot", Stand, item);
        string id = server.DeployVehicleForTest("Pilot", item);
        Assert.NotEqual(string.Empty, id);
        server.EnterSpeederForTest("Pilot", id);
        Assert.Equal(id, p.State.InSpeeder);
        p.State.Position = server.SpeederSnapshots.Single().Pos;
        p.State.Yaw = 0f;
        return (server, p, id);
    }

    /// <summary>A hostile planet machine <paramref name="ahead"/> blocks in front (+Z) and <paramref name="side"/> to the side,
    /// with a hull big enough to survive a shot so the damage can be read.</summary>
    private static BlocksBeyondTheStars.GameServer.CombatEntity Machine(SvGameServer server, Vector3f from, float ahead, float side = 0f)
    {
        server.SpawnPlanetEnemyAtForTest(new Vector3f(from.X + side, from.Y, from.Z + ahead));
        var e = server.PlanetEnemies[^1];
        e.Hull = e.HullMax = 100f;
        return e;
    }

    private static float Fuel(SvGameServer server) => server.SpeederSnapshots.Single().Fuel;

    [Fact]
    public void AShot_HitsTheMachineInFront_ForThirty_AndCostsOneAndAHalf()
    {
        var (server, p, id) = Seated("hit");
        var target = Machine(server, p.State.Position, ahead: 10f);
        float fuel = Fuel(server);

        Assert.True(server.VehicleFireForTest(p, id));

        Assert.Equal(70f, target.Hull);
        Assert.Equal(fuel - 1.5f, Fuel(server), 3);
        server.Stop();
    }

    [Fact]
    public void TheNearestTargetInFront_IsTheOneHit()
    {
        var (server, p, id) = Seated("nearest");
        var far = Machine(server, p.State.Position, ahead: 20f);
        var near = Machine(server, p.State.Position, ahead: 8f);

        Assert.True(server.VehicleFireForTest(p, id));

        Assert.Equal(70f, near.Hull);
        Assert.Equal(100f, far.Hull);
        server.Stop();
    }

    [Fact]
    public void NothingBehind_ToTheSide_OrOutOfRange_IsHit_AndAMissCostsNothing()
    {
        var (server, p, id) = Seated("miss");
        var behind = Machine(server, p.State.Position, ahead: -8f);
        var aside = Machine(server, p.State.Position, ahead: 6f, side: 6f); // 45° off the nose
        var far = Machine(server, p.State.Position, ahead: 40f);           // past the 28-block reach
        float fuel = Fuel(server);

        Assert.False(server.VehicleFireForTest(p, id));

        Assert.Equal(100f, behind.Hull);
        Assert.Equal(100f, aside.Hull);
        Assert.Equal(100f, far.Hull);
        Assert.Equal(fuel, Fuel(server));
        server.Stop();
    }

    [Fact]
    public void TheCooldown_SwallowsAnImmediateSecondShot_ButNotOneHalfASecondLater()
    {
        var (server, p, id) = Seated("cooldown");
        var target = Machine(server, p.State.Position, ahead: 10f);

        Assert.True(server.VehicleFireForTest(p, id));
        Assert.False(server.VehicleFireForTest(p, id));
        Assert.Equal(70f, target.Hull);

        server.AdvanceUptimeForTest(0.6);
        Assert.True(server.VehicleFireForTest(p, id));
        Assert.Equal(40f, target.Hull);
        server.Stop();
    }

    [Fact]
    public void AnEmptyCell_RefusesToFire()
    {
        var (server, p, id) = Seated("empty");
        var target = Machine(server, p.State.Position, ahead: 10f);
        p.State.DeployedSpeeders.Single().Fuel = 1f; // below the 1.5 a shot costs

        Assert.False(server.VehicleFireForTest(p, id));

        Assert.Equal(100f, target.Hull);
        Assert.Equal(1f, Fuel(server));
        server.Stop();
    }

    [Fact]
    public void ThePlainSpeeder_HasNoGun()
    {
        var (server, p, id) = Seated("plain", item: "speeder");
        var target = Machine(server, p.State.Position, ahead: 10f);

        Assert.False(server.VehicleFireForTest(p, id));

        Assert.Equal(100f, target.Hull);
        server.Stop();
    }

    [Fact]
    public void OnlyTheDriver_Fires()
    {
        var (server, p, id) = Seated("driver");
        var target = Machine(server, p.State.Position, ahead: 10f);
        server.ExitSpeederForTest("Pilot");
        p.State.Position = server.SpeederSnapshots.Single().Pos;
        p.State.Yaw = 0f;

        Assert.False(server.VehicleFireForTest(p, id));

        Assert.Equal(100f, target.Hull);
        server.Stop();
    }

    [Fact]
    public void ACompanionOrAPeacefulAnimal_IsNeverATarget_AProvokedOneIs()
    {
        var (server, p, id) = Seated("animals");
        var at = new Vector3f(p.State.Position.X, p.State.Position.Y, p.State.Position.Z + 10f);
        string animalId = server.SpawnCreatureAtForTest(at);
        var animal = server.Creatures.Single(c => c.Id == animalId);
        animal.Position = at;
        animal.Hull = animal.HullMax = 100f;

        animal.Hostile = false;
        animal.ProvokeTimer = 0;
        Assert.False(server.VehicleFireForTest(p, id)); // a grazing animal

        animal.Hostile = true;
        animal.OwnerId = "Pilot";
        Assert.False(server.VehicleFireForTest(p, id)); // somebody's companion, however cross
        Assert.Equal(100f, animal.Hull);

        animal.OwnerId = string.Empty;
        animal.Hostile = false;
        animal.ProvokeTimer = 5;
        Assert.True(server.VehicleFireForTest(p, id)); // a provoked wild animal fights back — and is fair game
        Assert.True(animal.Hull < 100f || !server.Creatures.Contains(animal));
        server.Stop();
    }

    [Theory]
    [InlineData(0f, 0f, 10f, true)]     // dead ahead
    [InlineData(0f, 0f, -10f, false)]   // behind
    [InlineData(0f, 1.4f, 3f, true)]    // close and a little aside: inside the 1.5-block allowance
    [InlineData(0f, 2.5f, 10f, true)]   // ~14° off the nose
    [InlineData(0f, 3.5f, 10f, false)]  // ~19° off the nose
    [InlineData(90f, 10f, 0f, true)]    // facing +X
    [InlineData(90f, 0f, 10f, false)]   // facing +X, the target is off to the side
    [InlineData(180f, 0f, -10f, true)]  // facing -Z
    public void InFront_IsANarrowConeAhead(float yaw, float dx, float dz, bool expected)
        => Assert.Equal(expected, VehicleWeaponRules.InFront(yaw, dx, dz));

    [Fact]
    public void ShotCost_IsFree_InFreeCrafting_OrWithoutACell()
    {
        var weapon = new ToolProperties { EnergyPerUse = 1.5f };
        Assert.Equal(1.5f, VehicleWeaponRules.ShotCost(weapon, free: false, hasCell: true));
        Assert.Equal(0f, VehicleWeaponRules.ShotCost(weapon, free: true, hasCell: true));
        Assert.Equal(0f, VehicleWeaponRules.ShotCost(weapon, free: false, hasCell: false));
        Assert.Equal(VehicleWeaponRules.DefaultTracerRgb, VehicleWeaponRules.TracerRgb(new ToolProperties()));
    }
}

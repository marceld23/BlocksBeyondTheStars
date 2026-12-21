// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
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
/// paid from the vehicle's own cell; the cooldown swallows a too-fast second press; an empty cell refuses; and companions and
/// peaceful animals are never targets. A press with nothing valid in front (#4523) shows one beam straight ahead — to the end
/// of the weapon's reach or the first wall — that harms nothing and costs nothing; and a held trigger fires twice a second
/// although the server reads the presses only once per tick.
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

    /// <summary>A pilot seated in a fresh <paramref name="item"/> on a stone stage, facing +Z. The stage is clear for 40
    /// blocks ahead, so a free beam runs its whole reach. <paramref name="transport"/> records what the server sends.</summary>
    private (SvGameServer Server, PlayerSession Pilot, string Id) Seated(string world, string item = "guardian_speeder", RecordingTransport? transport = null)
    {
        var server = GuardianSpeederTests.NewServer(_root, _repos, _content, world, transport);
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
    private static CombatEntity Machine(SvGameServer server, Vector3f from, float ahead, float side = 0f)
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

        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));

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

        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));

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

        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id)); // #4523: the beam shows, and hits nobody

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

        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));
        Assert.Equal(VehicleShot.None, server.VehicleFireForTest(p, id));
        Assert.Equal(70f, target.Hull);

        server.AdvanceUptimeForTest(0.6);
        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));
        Assert.Equal(40f, target.Hull);
        server.Stop();
    }

    [Fact]
    public void AnEmptyCell_RefusesToFire()
    {
        var (server, p, id) = Seated("empty");
        var target = Machine(server, p.State.Position, ahead: 10f);
        p.State.DeployedSpeeders.Single().Fuel = 1f; // below the 1.5 a shot costs

        Assert.Equal(VehicleShot.None, server.VehicleFireForTest(p, id));

        Assert.Equal(100f, target.Hull);
        Assert.Equal(1f, Fuel(server));
        server.Stop();
    }

    [Fact]
    public void ThePlainSpeeder_HasNoGun()
    {
        var (server, p, id) = Seated("plain", item: "speeder");
        var target = Machine(server, p.State.Position, ahead: 10f);

        Assert.Equal(VehicleShot.None, server.VehicleFireForTest(p, id));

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

        Assert.Equal(VehicleShot.None, server.VehicleFireForTest(p, id));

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
        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id)); // a grazing animal: the beam goes through it (#4523)
        Assert.Equal(100f, animal.Hull);
        Assert.False(animal.Hostile);
        Assert.True(animal.ProvokeTimer <= 0, "a free beam must not provoke the animal it passes");

        animal.Hostile = true;
        animal.OwnerId = "Pilot";
        server.AdvanceUptimeForTest(0.6);
        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id)); // somebody's companion, however cross
        Assert.Equal(100f, animal.Hull);

        animal.OwnerId = string.Empty;
        animal.Hostile = false;
        animal.ProvokeTimer = 5;
        server.AdvanceUptimeForTest(0.6);
        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id)); // a provoked wild animal fights back — and is fair game
        Assert.True(animal.Hull < 100f || !server.Creatures.Contains(animal));
        server.Stop();
    }

    [Fact]
    public void AShotWithNothingInFront_ShowsOneBeamStraightAhead_CostsNothing_AndStartsTheCooldown()
    {
        var transport = new RecordingTransport();
        var (server, p, id) = Seated("free", transport: transport);
        var seat = p.State.Position;
        float fuel = Fuel(server);
        transport.Sent.Clear();

        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id));

        var shot = Assert.Single(transport.Messages().OfType<SentryShot>());
        Assert.True(shot.Free);
        Assert.Equal(string.Empty, shot.TargetId);
        Assert.False(shot.EndsOnBlock);
        Assert.Equal(0x3D8CFF, shot.ColorRgb);
        Assert.Equal(seat.X, shot.X, 3);
        Assert.Equal(seat.Y + VehicleWeaponRules.MuzzleUp, shot.Y, 3);
        Assert.Equal(seat.Z + VehicleWeaponRules.MuzzleAhead, shot.Z, 3);
        Assert.Equal(seat.X, shot.EndX, 3);
        Assert.Equal(shot.Y, shot.EndY, 3); // level
        Assert.Equal(seat.Z + 28f, shot.EndZ, 3); // as far ahead of the seat as a hit reaches
        Assert.Equal(fuel, Fuel(server));

        Assert.Equal(VehicleShot.None, server.VehicleFireForTest(p, id)); // the free beam started the cooldown
        server.AdvanceUptimeForTest(0.6);
        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id));
        Assert.Equal(2, transport.Messages().OfType<SentryShot>().Count());
        server.Stop();
    }

    [Fact]
    public void TheFreeBeam_PassesATreeCrown_AndEndsAtTheWallBehindIt()
    {
        var transport = new RecordingTransport();
        var (server, p, id) = Seated("wall", transport: transport);
        var seat = p.State.Position;
        int x = (int)Math.Floor(seat.X), y = (int)Math.Floor(seat.Y + VehicleWeaponRules.MuzzleUp), wallZ = (int)Math.Floor(seat.Z) + 14;
        server.World.SetBlock(new Vector3i(x, y, wallZ - 5), _content.GetBlock(TreeFoliage.LeavesKey)!.NumericId); // walked through
        server.World.SetBlock(new Vector3i(x, y, wallZ), _content.GetBlock("stone")!.NumericId);
        transport.Sent.Clear();

        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id));

        var shot = Assert.Single(transport.Messages().OfType<SentryShot>());
        Assert.True(shot.Free);
        Assert.True(shot.EndsOnBlock);
        Assert.InRange(shot.EndZ, wallZ, wallZ + 0.25f); // the first sample inside the wall's cell
        Assert.Equal(seat.X, shot.EndX, 3);
        server.Stop();
    }

    [Fact]
    public void AHeldTrigger_FiresTwiceASecond_AlthoughTheServerReadsItOncePerTick()
    {
        // The client repeats the press every half second; the server reads the presses at its ticks. At 15 ticks a second
        // half a second is 7.5 ticks, so the presses are read 7 and 8 ticks apart in turn (0.47 s and 0.53 s). Without the
        // slack every 7-tick press was swallowed: one shot a second instead of two.
        var (server, p, id) = Seated("ticks");
        Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id));
        foreach (int ticks in new[] { 7, 8, 7, 8, 7, 8, 7, 8 })
        {
            server.AdvanceUptimeForTest(ticks / 15.0);
            Assert.Equal(VehicleShot.Beam, server.VehicleFireForTest(p, id));
        }

        server.Stop();
    }

    [Fact]
    public void ATriggerFasterThanTheWeapon_GetsNoMoreThanTwoShotsASecond()
    {
        var (server, p, id) = Seated("rate");
        int shots = 0;
        for (int press = 0; press <= 20; press++) // a press every 0.4 s, for eight seconds
        {
            shots += server.VehicleFireForTest(p, id) == VehicleShot.Beam ? 1 : 0;
            server.AdvanceUptimeForTest(0.4);
        }

        Assert.InRange(shots, 12, 17); // 21 presses in eight seconds; two shots a second are 16, plus the first
        server.Stop();
    }

    [Theory]
    [InlineData(10.0, 10.0, 10.5)]  // on time: one cooldown after the press
    [InlineData(10.4, 10.0, 10.9)]  // late: one cooldown after the press
    [InlineData(9.9, 10.0, 10.5)]   // let through early: one cooldown after the time it was due
    public void TheNextShot_IsDueOneCooldownAfterThePress_OrAfterTheTimeItWasDue(double now, double readyAt, double expected)
        => Assert.Equal(expected, VehicleWeaponRules.NextReadyAt(now, readyAt, 0.5f), 6);

    [Fact]
    public void TheMuzzle_SitsAheadOfTheSeat_AlongTheHeading()
    {
        var east = VehicleWeaponRules.Muzzle(new Vector3f(10f, 64f, 10f), 90f); // facing +X
        Assert.Equal(10f + VehicleWeaponRules.MuzzleAhead, east.X, 3);
        Assert.Equal(64f + VehicleWeaponRules.MuzzleUp, east.Y, 3);
        Assert.Equal(10f, east.Z, 3);
    }

    [Fact]
    public void TheFreeBeamsEnd_SurvivesTheCodec()
    {
        var sent = new SentryShot { X = 10.5f, Y = 64.8f, Z = 13.3f, ColorRgb = 0x3D8CFF, Free = true, EndX = 10.5f, EndY = 64.8f, EndZ = 38f, EndsOnBlock = true };
        var shot = Assert.IsType<SentryShot>(NetCodec.Decode(NetCodec.Encode(sent)));
        Assert.True(shot.Free);
        Assert.True(shot.EndsOnBlock);
        Assert.Equal(10.5f, shot.EndX);
        Assert.Equal(64.8f, shot.EndY);
        Assert.Equal(38f, shot.EndZ);
        Assert.Equal(string.Empty, shot.TargetId);

        var classic = Assert.IsType<SentryShot>(NetCodec.Decode(NetCodec.Encode(new SentryShot { TargetId = "e1" })));
        Assert.False(classic.Free); // a sentry's or a robot's shot stays what it was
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

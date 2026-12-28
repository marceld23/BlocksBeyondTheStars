// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4738: what hurts a guardian giant and when — 800 hull; nothing while it rises or flies into its rage (a sign, no energy
/// spent); the hit that takes it to half starts the rage at once, whatever it does and whoever hit it; a gun without a
/// cooldown counts once per <see cref="GuardianGiantRules.GunInterval"/> and player; the held beam alone still beats it.
/// </summary>
public sealed partial class GuardianGiantServerTests
{
    private const string Laser = "guardian_laser";

    private static void Hold(PlayerSession p, string item)
    {
        p.State.Inventory.SetSlot(0, new ItemStack(item, 1));
        p.State.SelectedHotbarSlot = 0;
        p.State.SuitEnergy = 100f;
    }

    private static int Bounces(RecordingTransport t, PlayerSession p) => t.To<WorldFx>(p).Count(fx => fx.Kind == GuardianGiantRules.BounceFx);

    private static int BounceHints(RecordingTransport t, PlayerSession p) => t.TextsTo(p).Count(x => x == SvGameServer.GuardianGiantBounceHint);

    /// <summary>An awake giant that has finished rising and stands still, the player eight blocks before it.</summary>
    private static CombatEntity Standing(SvGameServer server, PlayerSession p, out GuardianGiantRecord rec)
    {
        rec = Lay(server, p);
        var giant = Awake(server, p, rec);
        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position);
        Stand(server, p, giant.Position.X, giant.Position.Z, 0f, 8f);
        return giant;
    }

    private static void Tick(SvGameServer server, GuardianGiantMove whole)
        => server.TickGuardianGiantsForTest(GuardianGiantRules.Spec(whole).Duration + 0.2);

    [Fact]
    public void TheGiantsHull_AndTheGunsItsArmourSlowsDown_ArePinned()
    {
        Assert.Equal(800f, _content.Enemy(GuardianGiantRules.EnemyKey).Tier(EnemyTiers.Normal).Hull);
        Assert.Equal(800f, GuardianGiantRules.DefaultHull);
        Assert.Equal(0.8f, GuardianGiantRules.GunInterval);
        foreach (string gun in new[] { "laser_pistol", "atom_blaster", "plasma_blaster", Laser })
        {
            Assert.True(GuardianGiantRules.IsRapidGun(_content.GetItem(gun)!.Tool), gun);
        }

        foreach (string own in new[] { "guardian_sword", "machete", "gauss_pistol", "energy_bow" }) // a pace of their own
        {
            Assert.False(GuardianGiantRules.IsRapidGun(_content.GetItem(own)!.Tool), own);
        }
    }

    [Theory]
    [InlineData(GuardianGiantMove.Rise)]
    [InlineData(GuardianGiantMove.Enrage)]
    public void WhileItRisesOrRages_AHitBouncesOff_WithASign_AndCostsNoEnergy(GuardianGiantMove move)
    {
        var transport = new RecordingTransport();
        var server = Started("bounce_" + move, transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        server.StartGuardianGiantMoveForTest(move, giant.Position);
        Hold(p, Laser);
        transport.Sent.Clear();

        var far = Player(server, "Marcel");
        far.State.Position = new Vector3f(giant.Position.X + GuardianGiantRules.StatusRange + 40f, 80f, giant.Position.Z);

        for (int i = 0; i < 20; i++)
        {
            server.AttackEntity(p.State.PlayerId, giant.Id);
        }

        Assert.Equal(giant.HullMax, giant.Hull);
        Assert.Equal(100f, p.State.SuitEnergy);
        Assert.Equal(1, Bounces(transport, p)); // free shots, but one sign at a time …
        Assert.Equal(0, Bounces(transport, far)); // … and only for the players near
        Assert.Equal(1, BounceHints(transport, p)); // told once, not at every shot
        Assert.Empty(transport.To<ActionRejected>(p));

        server.AdvanceUptimeForTest(11.0);
        server.AttackEntity(p.State.PlayerId, giant.Id);
        Assert.Equal(2, BounceHints(transport, p));

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position); // over: the same shot hurts and costs
        server.AttackEntity(p.State.PlayerId, giant.Id);
        Assert.Equal(giant.HullMax - 60f, giant.Hull);
        Assert.Equal(98f, p.State.SuitEnergy);
        Assert.Equal(2, Bounces(transport, p));
    }

    [Fact]
    public void WhenItFalls_TheNextQuickShots_ShowNoBounceAndNoHint()
    {
        var transport = new RecordingTransport();
        var server = Started("fallen", transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        Hold(p, Laser);
        giant.Hull = giant.HullMax * GuardianGiantRules.RageAt;
        server.DamageGuardianGiantForTest(1f, p.State.PlayerId); // the rage is over and done with
        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position);
        giant.Hull = 1f;

        for (int i = 0; i < 3; i++)
        {
            server.AttackEntity(p.State.PlayerId, giant.Id);
        }

        Assert.Equal(GuardianGiantMove.Collapse, server.GuardianGiantMoveForTest());
        Assert.Equal(0, Bounces(transport, p));
        Assert.Equal(0, BounceHints(transport, p));
    }

    [Fact]
    public void TheGuardianSpeedersLaser_BouncesOffToo_WithTheHint_AndKeepsItsCharge()
    {
        var transport = new RecordingTransport();
        var server = Started("speeder_bounce", transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        p.State.Inventory.Add("guardian_speeder", 1, 1);
        string id = server.DeployVehicleForTest(p.State.PlayerId, "guardian_speeder");
        server.EnterSpeederForTest(p.State.PlayerId, id);
        Assert.Equal(id, p.State.InSpeeder);
        p.State.Position = new Vector3f(giant.Position.X, giant.Position.Y, giant.Position.Z + 8f);
        p.State.Yaw = 180f; // facing the giant
        float fuel = server.SpeederSnapshots.Single().Fuel;

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Rise, giant.Position);
        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));
        Assert.Equal(giant.HullMax, giant.Hull);
        Assert.Equal(fuel, server.SpeederSnapshots.Single().Fuel);
        Assert.Equal(1, Bounces(transport, p));
        Assert.Equal(1, BounceHints(transport, p));

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position);
        server.AdvanceUptimeForTest(1.0);
        Assert.Equal(VehicleShot.Hit, server.VehicleFireForTest(p, id));
        Assert.Equal(giant.HullMax - 30f, giant.Hull);
        Assert.Equal(fuel - 1.5f, server.SpeederSnapshots.Single().Fuel, 3);
    }

    [Theory]
    [InlineData(GuardianGiantMove.Idle)]
    [InlineData(GuardianGiantMove.Stomp)]
    [InlineData(GuardianGiantMove.JumpAttack)]
    [InlineData(GuardianGiantMove.LieDown)]
    public void TheHitThatTakesItToHalf_StartsTheRageAtOnce_WhateverItDoes(GuardianGiantMove move)
    {
        var transport = new RecordingTransport();
        var server = Started("rage_" + move, transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        var aim = new Vector3f(giant.Position.X, giant.Position.Y, giant.Position.Z + 14f);
        server.StartGuardianGiantMoveForTest(move, aim);
        if (move != GuardianGiantMove.Idle) // (idle, its next tick would already pick another move)
        {
            server.TickGuardianGiantsForTest(move == GuardianGiantMove.JumpAttack ? GuardianGiantRules.Spec(move).Impact - 0.2 : 0.4);
        }

        Assert.Equal(move, server.GuardianGiantMoveForTest());
        p.State.Health = 100f;

        server.DamageGuardianGiantForTest(10_000f, p.State.PlayerId); // however hard the blow, the rage is not skipped

        Assert.Equal(GuardianGiantMove.Enrage, server.GuardianGiantMoveForTest());
        Assert.Equal(giant.HullMax * GuardianGiantRules.RageAt, giant.Hull);
        Assert.Contains(transport.LineKeys(p), k => GiantLine(k, "rage"));
        int feet = server.GroundFeetForTest((int)Math.Floor(giant.Position.X), (int)Math.Floor(giant.Position.Z));
        Assert.InRange(giant.Position.Y, feet - 1.5f, feet + 1.5f); // out of a leap it stands on the ground again

        server.DamageGuardianGiantForTest(50f, p.State.PlayerId);
        Assert.Equal(giant.HullMax * GuardianGiantRules.RageAt, giant.Hull); // armoured while it rages …
        Tick(server, GuardianGiantMove.Enrage);
        Assert.NotEqual(GuardianGiantMove.Enrage, server.GuardianGiantMoveForTest());
        server.DamageGuardianGiantForTest(50f, p.State.PlayerId);
        Assert.Equal((giant.HullMax * GuardianGiantRules.RageAt) - 50f, giant.Hull); // … then the fight goes on
        Assert.Single(transport.LineKeys(p), k => GiantLine(k, "rage"));
    }

    [Fact]
    public void AnAttackerItCannotAimAt_StillSetsOffTheRage_AndItNeverStaysAtHalfHull()
    {
        var server = Started("rage_unseen", new RecordingTransport());
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out var rec);
        p.State.GodMode = true; // hostiles ignore them
        Hold(p, Laser);
        giant.Hull = (giant.HullMax * GuardianGiantRules.RageAt) + 20f;

        server.AttackEntity(p.State.PlayerId, giant.Id);
        Assert.Equal(GuardianGiantMove.Enrage, server.GuardianGiantMoveForTest());
        Tick(server, GuardianGiantMove.Enrage);
        server.AttackEntity(p.State.PlayerId, giant.Id);
        Assert.Equal((giant.HullMax * GuardianGiantRules.RageAt) - 60f, giant.Hull);

        StandBeside(server, p, rec, 60f);
        server.TickGuardianGiantsForTest(20.0); // nobody to fight: home, down, lit
        Assert.Null(server.GuardianGiantEntityForTest());
        Assert.Equal(GuardianGiantRecord.Lit, rec.State);
    }

    [Fact]
    public void AGunWithoutACooldown_CountsOncePerInterval_AndPlayer_ButABowKeepsItsPace()
    {
        var transport = new RecordingTransport();
        var server = Started("interval", transport);
        var a = Player(server, "Justus");
        var b = Player(server, "Marcel");
        var giant = Standing(server, a, out _);
        b.State.Position = a.State.Position;
        Hold(a, Laser);
        Hold(b, Laser);

        server.AttackEntity(a.State.PlayerId, giant.Id);
        server.AdvanceUptimeForTest(0.3);
        server.AttackEntity(a.State.PlayerId, giant.Id); // too soon: it bounces off
        Assert.Equal(giant.HullMax - 60f, giant.Hull);
        Assert.Equal(98f, a.State.SuitEnergy);
        Assert.Equal(1, Bounces(transport, a));
        server.AttackEntity(b.State.PlayerId, giant.Id); // the friend's own clock
        Assert.Equal(giant.HullMax - 120f, giant.Hull);
        server.AdvanceUptimeForTest(0.5);
        server.AttackEntity(a.State.PlayerId, giant.Id);
        Assert.Equal(giant.HullMax - 180f, giant.Hull);

        Hold(a, "energy_bow");
        for (int i = 0; i < 2; i++)
        {
            float before = giant.Hull;
            server.AdvanceUptimeForTest(0.45);
            server.AttackEntity(a.State.PlayerId, giant.Id);
            Assert.True(giant.Hull < before, "a bow's shot " + i);
        }

        Assert.Equal(1, Bounces(transport, a));
    }

    [Fact]
    public void FiringAsFastAsItCan_TheBestGunStillNeedsMoreThanTenSeconds()
    {
        var server = Started("fight_time", new RecordingTransport());
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        double seconds = Fight(server, p, giant, 0.1, _ => server.AttackEntity(p.State.PlayerId, giant.Id));
        Assert.InRange(seconds, 10.0, 20.0); // after the three seconds in which it rises
        Assert.True(p.State.SuitEnergy > 50f, "the shots that bounced off were free");
    }

    /// <summary>Fights on with the Guardian laser, one <paramref name="act"/> every <paramref name="step"/> seconds, from eight
    /// blocks before the giant and always healthy, until it collapses; returns the seconds it took.</summary>
    private static double Fight(SvGameServer server, PlayerSession p, CombatEntity giant, double step, Action<double> act)
    {
        Hold(p, Laser);
        double t = 0;
        for (; t < 60 && server.GuardianGiantMoveForTest() != GuardianGiantMove.Collapse; t += step)
        {
            p.State.Health = 100f;
            p.State.AboardShip = false;
            Stand(server, p, giant.Position.X, giant.Position.Z, 0f, 8f);
            act(t);
            server.TickGuardianGiantsForTest(step, step);
        }

        Assert.Equal(GuardianGiantMove.Collapse, server.GuardianGiantMoveForTest());
        return t;
    }

    private static BeamWeaponIntent BeamAt(PlayerSession p, CombatEntity giant)
        => new()
        {
            Active = true,
            EntityId = giant.Id,
            DirX = giant.Position.X - p.State.Position.X,
            DirY = giant.Position.Y + 6f - (p.State.Position.Y + 1.6f),
            DirZ = giant.Position.Z - p.State.Position.Z,
        };

    [Fact]
    public void TheHeldBeam_KeepsItsPace_AndCostsNothingWhileItBouncesOff()
    {
        var transport = new RecordingTransport();
        var server = Started("beam", transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        Hold(p, Laser);
        var tool = _content.GetItem(Laser)!.Tool!;
        for (int i = 0; i < 4; i++) // one second of beam: every tick lands
        {
            server.BeamWeaponForTest(p.State.PlayerId, BeamAt(p, giant));
            server.AdvanceUptimeForTest(BeamWeaponRules.Tick(tool));
        }

        Assert.Equal(giant.HullMax - (4 * BeamWeaponRules.DamagePerTick(tool)), giant.Hull, 2);
        Assert.Equal(100f - (4 * BeamWeaponRules.EnergyPerTick(tool)), p.State.SuitEnergy, 2);
        Assert.Equal(0, Bounces(transport, p));

        float hull = giant.Hull, energy = p.State.SuitEnergy;
        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Enrage, giant.Position);
        server.BeamWeaponForTest(p.State.PlayerId, BeamAt(p, giant));
        Assert.Equal(hull, giant.Hull);
        Assert.Equal(energy, p.State.SuitEnergy);
        Assert.Equal(1, Bounces(transport, p));
        Assert.True(server.HeldBeamActiveForTest(p.State.PlayerId)); // it stays on
    }

    [Fact]
    public void WithNothingButTheGuardianLaser_OneSuitChargeStillBeatsIt()
    {
        var server = Started("beam_only", new RecordingTransport());
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        var tool = _content.GetItem(Laser)!.Tool!;
        bool first = true;
        double step = BeamWeaponRules.Tick(tool);
        Fight(server, p, giant, step, _ =>
        {
            if (!first && BeamWeaponRules.CanPayTick(tool, p.State.SuitEnergy, 100f))
            {
                server.BeamWeaponForTest(p.State.PlayerId, BeamAt(p, giant)); // hold, down to the suit's reserve …
                return;
            }

            first = false; // (a hold begins with a shot)
            server.AttackEntity(p.State.PlayerId, giant.Id); // … then single shots with the rest
        });
        Assert.True(p.State.SuitEnergy >= 0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASentryPostAndAHunterRobot_BounceOffToo_AndTheirHitStartsTheRage(bool sentry)
    {
        var transport = new RecordingTransport();
        var server = Started("machine_" + sentry, transport);
        var p = Player(server, "Justus");
        var giant = Standing(server, p, out _);
        Action shoot;
        if (sentry)
        {
            var core = new Vector3i((int)giant.Position.X, (int)giant.Position.Y + 5, (int)giant.Position.Z + 9);
            server.PlaceBaseForTest(p, core);
            server.World.SetBlock(new Vector3i(core.X + 1, core.Y, core.Z), _content.GetBlock("sentry_post")!.NumericId, 0, 0, 0, p.State.Name);
            shoot = server.TickSentriesForTest;
        }
        else
        {
            p.State.Inventory.SetSlot(0, new ItemStack(SvGameServer.HunterRobotItem, 1));
            Assert.True(server.DeployRobotForTest(p.State.PlayerId));
            server.RobotEntityForTest(p.State.PlayerId)!.Position = new Vector3f(p.State.Position.X + 1f, p.State.Position.Y + 1f, p.State.Position.Z);
            shoot = server.TickRobotCompanionsForTest;
        }

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Rise, giant.Position);
        transport.Sent.Clear();
        shoot();
        Assert.Contains(transport.Messages().OfType<SentryShot>(), s => s.TargetId == giant.Id);
        Assert.Equal(giant.HullMax, giant.Hull);
        Assert.Equal(1, Bounces(transport, p));
        Assert.Equal(0, BounceHints(transport, p)); // the hint is for the player's own shots

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position);
        shoot();
        Assert.True(giant.Hull < giant.HullMax);
        giant.Hull = (giant.HullMax * GuardianGiantRules.RageAt) + 1f;
        shoot();
        Assert.Equal(GuardianGiantMove.Enrage, server.GuardianGiantMoveForTest());
        Assert.Equal(giant.HullMax * GuardianGiantRules.RageAt, giant.Hull);
        Assert.Empty(server.GuardianGiantFightersForTest()); // a machine's owner counts at the finishing shot

        server.StartGuardianGiantMoveForTest(GuardianGiantMove.Idle, giant.Position);
        giant.Hull = 1f;
        shoot();
        Assert.Equal(GuardianGiantMove.Collapse, server.GuardianGiantMoveForTest());
        Assert.Equal(new[] { p.State.PlayerId }, server.GuardianGiantFightersForTest());
        shoot(); // nothing falls twice
        Assert.Same(giant, server.GuardianGiantEntityForTest());
    }
}

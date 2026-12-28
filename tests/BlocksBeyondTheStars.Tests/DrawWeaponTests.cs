// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Draw weapons (#4182, the energy bow): the data, the rule (damage and reach by the draw), and the server's side — a
/// shot carries the damage and reach of its draw, the server's clock bounds what a client may claim, and cooldown, reach,
/// energy and the PvP rules hold as for every weapon. Everything stands in the open sky (nothing blocks a line) and no
/// test runs a full server tick; the clock moves by <c>AdvanceUptimeForTest</c>.
/// </summary>
public sealed class DrawWeaponTests : IDisposable
{
    private const float Sky = 300f;
    private const string Bow = "energy_bow";

    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_draw_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    private static ToolProperties BowTool => Content.Value.GetItem(Bow)!.Tool!;

    private SvGameServer NewServer(string name, RecordingTransport transport)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var server = new SvGameServer(
            new ServerConfig
            {
                WorldName = name,
                Seed = 11,
                StartPlanet = "rocky",
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = false,
            },
            Content.Value,
            transport,
            repo);
        server.Start();
        _repos.Add(repo);
        return server;
    }

    private static PlayerSession OnFoot(SvGameServer server, string name, float x, float z, string held = Bow)
    {
        var s = server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        s.State.Position = new Vector3f(x, Sky, z);
        s.State.SuitEnergy = 100f;
        s.State.Inventory.SetSlot(0, new ItemStack(held, 1));
        s.State.SelectedHotbarSlot = 0;
        return s;
    }

    /// <summary>A machine east of the shooter, tough enough to take many arrows.</summary>
    private static CombatEntity Machine(SvGameServer server, float x, float z, float hull = 1000f)
    {
        server.SpawnPlanetEnemyAtForTest(new Vector3f(x, Sky, z), damagePerSecond: 0f);
        var e = server.PlanetEnemies[^1];
        e.Hull = hull;
        e.HullMax = hull;
        return e;
    }

    // ---------------- Data and rule ----------------

    [Fact]
    public void TheEnergyBow_IsTheOnlyDrawWeapon_AndItsValuesArePinned()
    {
        var item = Content.Value.GetItem(Bow)!;
        var tool = item.Tool!;
        Assert.True(DrawWeaponRules.IsDrawWeapon(tool));
        Assert.Equal((60f, 36f, 0.9f, 0.3f), (tool.Damage, tool.Range, tool.DrawSeconds, tool.DrawMinFactor));
        Assert.Equal((1f, 0.4f, 3), (tool.EnergyPerUse, tool.CooldownSeconds, tool.Tier));
        Assert.False(tool.Ignites);
        Assert.Equal(HeldStanceKeys.Bow, item.HeldStance);
        Assert.Equal(FxStyles.EnergyArrow, tool.Fx!.Style);

        // "Stronger than the laser pistol": a full draw hits harder and reaches farther.
        var pistol = Content.Value.GetItem("laser_pistol")!.Tool!;
        Assert.True(tool.Damage > pistol.Damage && tool.Range > pistol.Range);

        var others = Content.Value.Items.Values.Where(i => i.Key != Bow && DrawWeaponRules.IsDrawWeapon(i.Tool)).Select(i => i.Key);
        Assert.Empty(others);

        // It is made at the workshop from its own blueprint, which follows the laser pistol's.
        var recipe = Content.Value.Recipes.Values.Single(r => r.Outputs.Any(o => o.Item == Bow));
        Assert.Equal((CraftingStation.Workshop, Bow), (recipe.Station, recipe.RequiredBlueprint));
        Assert.Contains("laser_pistol", Content.Value.GetBlueprint(Bow)!.Prerequisites);
    }

    [Fact]
    public void TheDraw_RunsInAStraightLine_FromTheTapShareToTheFullShot()
    {
        var tool = BowTool;
        Assert.Equal(0.3f, DrawWeaponRules.Factor(tool, 0f), 4);
        Assert.Equal(0.65f, DrawWeaponRules.Factor(tool, 0.5f), 4);
        Assert.Equal(1f, DrawWeaponRules.Factor(tool, 1f), 4);
        Assert.Equal(0.3f, DrawWeaponRules.Factor(tool, -2f), 4);       // clamped
        Assert.Equal(1f, DrawWeaponRules.Factor(tool, 7f), 4);
        Assert.Equal(0.3f, DrawWeaponRules.Factor(tool, float.NaN), 4); // garbage is a tap

        Assert.Equal(18f, DrawWeaponRules.Damage(tool, 0f), 3);
        Assert.Equal(39f, DrawWeaponRules.Damage(tool, 0.5f), 3);
        Assert.Equal(60f, DrawWeaponRules.Damage(tool, 1f), 3);
        Assert.Equal(10.8f, DrawWeaponRules.Range(tool, 0f), 3);
        Assert.Equal(36f, DrawWeaponRules.Range(tool, 1f), 3);

        Assert.Equal(0f, DrawWeaponRules.Charge(tool, 0.0));
        Assert.Equal(0.5f, DrawWeaponRules.Charge(tool, 0.45), 4);
        Assert.Equal(1f, DrawWeaponRules.Charge(tool, 0.9));
        Assert.Equal(1f, DrawWeaponRules.Charge(tool, 30.0));
        Assert.Equal(0f, DrawWeaponRules.Charge(tool, -1.0));
        Assert.Equal(0f, DrawWeaponRules.Charge(tool, double.NaN));

        // A weapon without a tap share of its own uses the default.
        Assert.Equal(DrawWeaponRules.DefaultMinFactor, DrawWeaponRules.Factor(new ToolProperties { Kind = ToolKind.Weapon, DrawSeconds = 1f }, 0f), 4);
    }

    [Fact]
    public void TheServersClock_BoundsTheDrawAClientMayClaim()
    {
        var tool = BowTool;
        Assert.Equal(1f, DrawWeaponRules.GrantedCharge(tool, 1f, double.PositiveInfinity)); // the first arrow: nothing to measure against
        Assert.Equal(1f, DrawWeaponRules.GrantedCharge(tool, 1f, 0.9));
        Assert.Equal(0.5f, DrawWeaponRules.GrantedCharge(tool, 1f, 0.35), 4);               // 0.35 s + 0.1 s slack of a 0.9 s draw
        Assert.Equal(0.2f, DrawWeaponRules.GrantedCharge(tool, 0.2f, 5.0), 4);              // never more than claimed
        Assert.Equal(0f, DrawWeaponRules.GrantedCharge(tool, float.NaN, 5.0));
        Assert.Equal(0f, DrawWeaponRules.GrantedCharge(tool, -1f, 5.0));
    }

    [Fact]
    public void TheShotProfile_IsTheBowWithTheDrawsDamageAndReach()
    {
        var tool = BowTool;
        var tap = DrawWeaponRules.ShotProfile(tool, 0f);
        Assert.Equal((18f, 10.8f), ((float)Math.Round(tap.Damage, 3), (float)Math.Round(tap.Range, 3)));
        Assert.Equal((tool.Kind, tool.Tier, tool.EnergyPerUse, tool.CooldownSeconds), (tap.Kind, tap.Tier, tap.EnergyPerUse, tap.CooldownSeconds));
        Assert.Same(tool.Fx, tap.Fx);
        Assert.True(MeleeRules.IsRanged(tap), "even a tap is a ranged shot");

        var full = DrawWeaponRules.ShotProfile(tool, 1f);
        Assert.Equal((tool.Damage, tool.Range), (full.Damage, full.Range));
    }

    [Fact]
    public void TheValidation_RefusesADrawThatMakesNoSense()
    {
        static List<string> Problems(ToolProperties tool)
        {
            var problems = new List<string>();
            DrawWeaponRules.Validate(new ItemDefinition { Key = "x", Tool = tool }, problems);
            return problems;
        }

        Assert.Empty(Problems(BowTool));
        Assert.Empty(Problems(Content.Value.GetItem("laser_pistol")!.Tool!)); // no draw values at all
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 4f, DrawSeconds = 1f }));                         // a blade
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Drill, Damage = 40f, Range = 30f, DrawSeconds = 1f }));                          // not a weapon
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Range = 30f, DrawSeconds = 1f }));                                       // no damage of its own
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 30f, DrawMinFactor = 0.5f }));                     // a tap share without a draw
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 30f, DrawSeconds = 0.05f }));                      // faster than the game can keep
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 30f, DrawSeconds = 1f, DrawMinFactor = 1.5f }));  // more than everything
        Assert.NotEmpty(Problems(new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 30f, DrawSeconds = 1f, DrawMinFactor = 0.1f }));  // a tap would be a melee hit
        var beamToo = new ToolProperties { Kind = ToolKind.Weapon, Damage = 40f, Range = 30f, DrawSeconds = 1f, BeamDamagePerSecond = 10f };
        beamToo.BeamEnergyPerSecond = 5f;
        beamToo.BeamRange = 20f;
        Assert.NotEmpty(Problems(beamToo)); // holding the control can only mean one thing
    }

    [Fact]
    public void AChangedBow_KeepsItsDraw_AndTheLabsLeversMoveTheFullShot()
    {
        var tool = BowTool;
        var changed = ToolMods.Apply(tool, new ItemMods(ModStat.Power, 2, ModStat.None, 0, ModStat.None, 0));
        Assert.True(DrawWeaponRules.IsDrawWeapon(changed));
        Assert.Equal((tool.DrawSeconds, tool.DrawMinFactor), (changed.DrawSeconds, changed.DrawMinFactor));
        Assert.Equal(tool.Damage * (1f + (2 * ToolMods.PowerPerLevel)), changed.Damage, 3);
    }

    // ---------------- The server ----------------

    [Fact]
    public void ATap_DoesTheTapsDamage_AndAFullDrawTheBowsOwn()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_tap_full", t);
        var p = OnFoot(server, "Alice", 100.5f, 100.5f);
        var machine = Machine(server, 108.5f, 100.5f); // 8 blocks: inside a tap's 10.8

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 0f);
        Assert.Equal(1000f - 18f, machine.Hull, 2);
        Assert.Equal(99f, p.State.SuitEnergy, 3);

        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 0.5f);
        Assert.Equal(1000f - 18f - 39f, machine.Hull, 2);

        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        Assert.Equal(1000f - 18f - 39f - 60f, machine.Hull, 2);
        Assert.Equal(97f, p.State.SuitEnergy, 3); // an arrow costs the same whatever its draw
        Assert.Empty(t.To<ActionRejected>(p));
    }

    [Fact]
    public void AClaimedFullDraw_RightAfterAnArrow_IsCutDownToWhatTheClockAllows()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_clamp", t);
        OnFoot(server, "Alice", 100.5f, 100.5f);
        var machine = Machine(server, 108.5f, 100.5f);

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f); // the first arrow: full, as claimed
        Assert.Equal(940f, machine.Hull, 2);

        // 0.45 s later (the cooldown is over) the client claims a full draw again: the clock allows (0.45 + 0.1) / 0.9.
        server.AdvanceUptimeForTest(0.45);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        float granted = DrawWeaponRules.GrantedCharge(BowTool, 1f, 0.45);
        Assert.Equal(0.6111f, granted, 3);
        Assert.Equal(940f - DrawWeaponRules.Damage(BowTool, granted), machine.Hull, 1);

        // After a real full draw's time the claim stands again.
        float before = machine.Hull;
        server.AdvanceUptimeForTest(0.9);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        Assert.Equal(before - 60f, machine.Hull, 2);
    }

    [Fact]
    public void SpammedFullClaims_GainNothing()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_spam", t);
        OnFoot(server, "Alice", 100.5f, 100.5f);
        var machine = Machine(server, 108.5f, 100.5f);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        float start = machine.Hull;

        // Four seconds of "fully drawn!" every 10 ms: the cooldown lets about ten arrows through, and every arrow that
        // arrives restarts the draw clock — so each of them is close to a tap. Four honest full draws do 240.
        for (int i = 0; i < 400; i++)
        {
            server.AdvanceUptimeForTest(0.01);
            server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        }

        float perArrow = DrawWeaponRules.Damage(BowTool, DrawWeaponRules.GrantedCharge(BowTool, 1f, 0.01));
        Assert.True(perArrow < 24f);
        Assert.InRange(start - machine.Hull, perArrow * 8f, perArrow * 11f);
    }

    [Fact]
    public void ATargetBeyondTheDrawsReach_IsRefused_AndAFullDrawReachesIt()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_reach", t);
        var p = OnFoot(server, "Alice", 100.5f, 100.5f);
        var machine = Machine(server, 130.5f, 100.5f); // 30 blocks: outside a tap's 10.8, inside the full 36

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 0f);
        Assert.Equal(1000f, machine.Hull);
        Assert.Equal(100f, p.State.SuitEnergy);
        Assert.Contains(t.To<ActionRejected>(p), r => r.Reason == "@srv.attack.out_of_reach");

        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        Assert.Equal(940f, machine.Hull, 2);
    }

    [Fact]
    public void CooldownAndEnergy_HoldAsForEveryWeapon()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_cooldown", t);
        var p = OnFoot(server, "Alice", 100.5f, 100.5f);
        var machine = Machine(server, 108.5f, 100.5f);

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        server.AdvanceUptimeForTest(0.1);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f); // inside the 0.4 s between arrows: ignored
        Assert.Equal(940f, machine.Hull, 2);
        Assert.Equal(99f, p.State.SuitEnergy, 3);

        p.State.SuitEnergy = 0.5f; // less than an arrow costs
        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);
        Assert.Equal(940f, machine.Hull, 2);
        Assert.Contains(t.To<ActionRejected>(p), r => r.Reason == "@srv.attack.no_energy");
    }

    /// <summary>A blade without energy used to say "not enough suit energy to fire" — it does not shoot. Its own sentence
    /// names the remedy.</summary>
    [Fact]
    public void AMeleeWeaponWithoutEnergy_HasItsOwnSentence()
    {
        var t = new RecordingTransport();
        var server = NewServer("melee_empty", t);
        var p = OnFoot(server, "Alice", 100.5f, 100.5f, "guardian_sword");
        var machine = Machine(server, 102.5f, 100.5f);
        p.State.SuitEnergy = 0.1f;

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f);

        Assert.Equal(1000f, machine.Hull, 2);
        Assert.Equal("@srv.attack.no_energy:melee", Assert.Single(t.To<ActionRejected>(p)).Reason);
    }

    /// <summary>The blade's sentence hangs on the argument, so an older client still reads the plain key it knows.</summary>
    [Theory]
    [InlineData("srv.attack.no_energy", "melee", "srv.attack.no_energy_melee")]
    [InlineData("srv.attack.no_energy", null, "srv.attack.no_energy")]
    [InlineData("srv.attack.no_line", "melee", "srv.attack.no_line")]
    public void ReasonKey_ReadsTheMeleeSentenceFromItsOwnKey(string key, string? arg, string expected)
        => Assert.Equal(expected, MeleeRules.ReasonKey(key, arg));

    [Fact]
    public void AWeaponWithoutADraw_IgnoresTheClaim()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_other", t);
        OnFoot(server, "Alice", 100.5f, 100.5f, held: "laser_pistol");
        var machine = Machine(server, 108.5f, 100.5f);

        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 0f);
        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", machine.Id, 1f, 0f, 0f, charge: 1f);

        Assert.Equal(1000f - 35f - 35f, machine.Hull, 2);
    }

    [Fact]
    public void AShotAtAPlayer_CarriesItsDraw_WhereTheWorldsPvpRulesAllowIt()
    {
        var t = new RecordingTransport();
        var server = NewServer("draw_pvp", t);
        OnFoot(server, "Alice", 100.5f, 100.5f);
        var bob = OnFoot(server, "Bob", 108.5f, 100.5f, held: "laser_pistol");
        string bobTarget = PvpRules.TargetId("Bob");

        server.AttackEntity("Alice", bobTarget, 1f, 0f, 0f, charge: 1f);
        Assert.Equal(100f, bob.State.Health); // PvP is off by default

        server.RulesForTest.Pvp = PvpMode.On;
        server.ClearPvpProtectionForTest("Alice");
        server.ClearPvpProtectionForTest("Bob");
        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", bobTarget, 1f, 0f, 0f, charge: 0f);
        float tap = 100f - bob.State.Health;
        Assert.True(tap > 0f, "with PvP on an arrow hurts");

        bob.State.Health = 100f;
        server.AdvanceUptimeForTest(2.0);
        server.AttackEntity("Alice", bobTarget, 1f, 0f, 0f, charge: 1f);
        float full = 100f - bob.State.Health;
        Assert.True(full > tap * 2f, $"a full draw ({full}) hurts far more than a tap ({tap})");
    }

    // ---------------- The hunter robot ----------------

    [Fact]
    public void TheHunterRobot_CanCarryTheBow_WithItsFullDamageAndItsViolet()
    {
        var bow = Content.Value.GetItem(Bow)!;

        // A weapon like every other: the robot does not draw, so its shot takes the bow's full damage (its usual share).
        Assert.Equal(RobotGear.WeaponPiece, RobotGear.PieceOf(bow));
        Assert.Equal(RobotGear.WeaponDamageShare * 60f, RobotGear.ShotDamage(bow, baseDamage: 5f), 3);
        Assert.Equal(RobotGear.MaxReach, RobotGear.Reach(bow, baseReach: 8f));
        Assert.Equal(0xA45CFF, RobotGear.TracerRgb(bow));
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // A locked save file must never fail the test run.
        }
    }
}

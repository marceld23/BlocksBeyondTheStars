// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Shooting a rifle (#4920): whom the aim help picks (<see cref="RifleAim"/>), the press that is kept until the rifle is ready
/// (<see cref="SwingClock"/>), the same against the real server, and where the scripts use both.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RifleShotTests
{
    private const float Cone = 0.819f; // PlayerController.AutoAimCone: 35 degrees

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>The index the aim help picks; −1 for none.</summary>
    private static int Pick(float reach, bool rifle, params Vector3[] targets)
    {
        var aim = new RifleAim(Vector3.UnitZ, reach, Cone, rifle);
        int best = -1;
        for (int i = 0; i < targets.Length; i++)
        {
            if (aim.Better(targets[i]))
            {
                aim.Take(targets[i]);
                best = i;
            }
        }

        return best;
    }

    // ── the aim help ─────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(3f)]
    [InlineData(10f)]
    public void UpClose_ARifleTakesWhateverAPistolTakes(float far)
    {
        for (int degrees = 0; degrees <= 60; degrees += 2)
        {
            float a = degrees * MathF.PI / 180f;
            var target = new Vector3(MathF.Sin(a) * far, 0f, MathF.Cos(a) * far);
            Assert.Equal(Pick(26f, rifle: false, target), Pick(42f, rifle: true, target));
        }

        Assert.Equal(0, Pick(42f, rifle: true, new Vector3(0f, 0f, -1.2f))); // at the player's back, but it bites
    }

    [Fact]
    public void FarAway_ARifleLeavesAloneWhatStandsBesideTheAimLine()
    {
        var beside = new Vector3(8f, 0f, 41f);
        Assert.Equal(0, Pick(42f, rifle: false, beside)); // the cone alone is 29 blocks wide there
        Assert.Equal(-1, Pick(42f, rifle: true, beside));
        Assert.Equal(0, Pick(42f, rifle: true, new Vector3(6f, 0f, 41f)));
        Assert.Equal(-1, Pick(42f, rifle: true, new Vector3(0f, 0f, 42.1f))); // out of reach
    }

    [Fact]
    public void ARifleTakesTheOneClosestToTheAimLine_APistolTheNearest()
    {
        var near = new Vector3(4f, 0f, 9f);
        var aimedAt = new Vector3(0.5f, 0f, 30f);
        Assert.Equal(0, Pick(42f, rifle: false, near, aimedAt));
        Assert.Equal(1, Pick(42f, rifle: true, near, aimedAt));
        Assert.Equal(0, Pick(42f, rifle: true, aimedAt, near)); // whatever the order

        // Something at the player's boots comes before everything, also for a rifle.
        Assert.Equal(1, Pick(42f, rifle: true, aimedAt, new Vector3(1f, -0.5f, 0f)));
    }

    // ── the remembered press ─────────────────────────────────────────────────────────────────

    [Fact]
    public void APressJustBeforeTheRifleIsReady_FiresOnce()
    {
        var clock = new SwingClock();
        Assert.True(clock.Use(0f, 1.3f, remembers: true));
        Assert.False(clock.Use(1.0f, 1.3f, remembers: true)); // 0.3 s early
        Assert.False(clock.Due(1.29f));
        Assert.True(clock.Due(1.31f));
        Assert.True(clock.Use(1.31f, 1.3f, remembers: true));
        Assert.False(clock.Due(3f)); // once
    }

    [Fact]
    public void AnEarlierPress_IsNotKept_AndAPistolKeepsNone()
    {
        var clock = new SwingClock();
        clock.Use(0f, 1.3f, remembers: true);
        clock.Use(0.7f, 1.3f, remembers: true); // 0.6 s early
        Assert.False(clock.Due(2f));

        var pistol = new SwingClock();
        pistol.Use(0f, 1f, remembers: false);
        Assert.False(pistol.Use(0.9f, 1f, remembers: false));
        Assert.False(pistol.Due(2f));
    }

    [Fact]
    public void AForgottenPress_DoesNotFire_AndTheFistHasItsOwnTime()
    {
        var clock = new SwingClock();
        clock.Use(0f, 1.3f, remembers: true);
        clock.Use(1.2f, 1.3f, remembers: true);
        clock.Forget();
        Assert.False(clock.Due(2f));

        Assert.True(clock.Punch(0.1f, 0.5f)); // in the middle of the weapon's pause
        Assert.False(clock.Punch(0.5f, 0.5f));
        Assert.True(clock.Punch(0.61f, 0.5f));
        Assert.True(clock.Use(1.31f, 1f, remembers: true)); // the punches did not touch the weapon's time
    }

    /// <summary>A player who presses twice more while the rifle rests gets one shot more, and the server lets it land.</summary>
    [Fact]
    public void TwoPressesInsideOnePause_AreOneShotMore_OnTheRealServer()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        h.Join("Ranger");
        var session = h.Server.Sessions.Values.Single(s => s.State.PlayerId == h.JoinAccepted!.PlayerId);
        var p = session.State;
        p.AboardShip = false;
        p.Position = new Vector3f(100.5f, 300f, 100.5f); // open sky: nothing blocks the line
        p.Inventory.SetSlot(0, new ItemStack("gauss_rifle", 1));
        p.SelectedHotbarSlot = 0;
        h.Server.SpawnPlanetEnemyAtForTest(new Vector3f(132.5f, 300f, 100.5f), damagePerSecond: 0f); // 32 blocks: past any pistol's reach but one
        var machine = h.Server.PlanetEnemies[^1];
        var rifle = TestContent.Shared.GetItem("gauss_rifle")!.Tool!;
        Assert.True(rifle.Range > 32f && rifle.Range > TestContent.Shared.GetItem("gauss_pistol")!.Tool!.Range);

        const float tick = 1f / 15f;
        var clock = new SwingClock();
        var presses = new Queue<float>(new[] { 0.01f, 0.95f, 1.15f });
        var hits = new List<float>();
        for (float now = 0f; now < 3.5f; now += tick)
        {
            bool fire = false;
            while (presses.Count > 0 && presses.Peek() <= now)
            {
                presses.Dequeue();
                fire |= clock.Use(now, rifle.CooldownSeconds, remembers: true);
            }

            if (!fire && clock.Due(now))
            {
                fire = clock.Use(now, rifle.CooldownSeconds, remembers: true);
            }

            machine.Hull = machine.HullMax = 500f;
            machine.Position = new Vector3f(132.5f, 300f, 100.5f);
            p.Position = new Vector3f(100.5f, 300f, 100.5f);
            p.Health = 100f;
            if (fire)
            {
                h.Client.SendAttackEntity(machine.Id, new Vector3f(1f, 0f, 0f));
            }

            h.Server.Tick(tick);
            if (machine.Hull < 500f)
            {
                hits.Add(500f - machine.Hull);
            }
        }

        Assert.Equal(new[] { rifle.Damage, rifle.Damage }, hits);
    }

    // ── the Unity wiring ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheController_AimsAndRemembers_ThroughTheOneFireAction()
    {
        string combat = Script("PlayerController.Combat.cs");
        Assert.Contains("private const float AutoAimCone = 0.819f;", combat);
        Assert.Contains("reach, cone, HoldingRifle);", combat);
        Assert.Contains("if (!aim.Better(at))", combat);
        Assert.Contains("aim.Take(at);", combat);
        Assert.Contains("_swings.Use(Time.time, cd * Game.SwingCooldownFactor, remembers: HoldingRifle)", combat);
        Assert.Contains("_swings.Punch(Time.time, MeleeRules.FistCooldownSeconds * Game.SwingCooldownFactor)", combat);
        Assert.Contains("audio.CuePitched(shot, 1f, RifleRules.SoundPitch);", combat);

        string rifle = Script("PlayerController.Rifle.cs");
        Assert.Contains("if (_swings.Due(Time.time) && WeaponSwingReady())", rifle);
        Assert.Contains("AttackNearestEnemy();", rifle);
        Assert.Contains("|| BinocularsRaised || _trainExitHoldsFire || _beamTrigger.Beaming || OverThere", rifle);
        Assert.Contains("if (_beam.Frame != Time.frameCount)", rifle); // a menu or a seat took the input
        Assert.Contains("_swings.Forget(); // #4920", Script("PlayerController.View.cs"));

        // The remembered shot comes after the controls were read, so a press of this very frame counts first.
        string controller = Script("PlayerController.cs");
        Assert.True(controller.IndexOf("FireRememberedShot();", StringComparison.Ordinal) > controller.IndexOf("HandleBowWeapon();", StringComparison.Ordinal));
        Assert.Contains("LateRifle();", controller);
    }

    [Fact]
    public void OthersSeeAndHearARifle_AndItsTargetShowsItsHealth()
    {
        string remote = Script("FxRemote.cs");
        Assert.Contains("RifleShot()", remote);
        Assert.Contains("RifleRules.SoundPitch", remote);
        Assert.Contains("RifleShot()", Script("BeamWeaponView.cs"));
        Assert.Contains("RifleRules.BarReach(", Script("EnemyHealthBars.cs"));
        Assert.Contains("if (RifleShot())", Script("PlayerAvatar.cs")); // a rifle kicks, it is never swung

        // Every rifle has a sound of its own pistol to play deeper.
        foreach (var item in TestContent.Shared.Items.Values.Where(RifleRules.IsRifle))
        {
            Assert.NotNull(FxStyleResolver.ShotCue(FxStyleResolver.ForTool(item.Key, item.Tool).Style));
        }
    }
}

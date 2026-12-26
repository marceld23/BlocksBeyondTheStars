// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian robots hit harder (#4674, Justus: "the Guardians do too little damage"): half again as much as they first
/// did, and half again on top in Hard Survival. The factor is data (<c>hardSurvivalDamage</c>), the server uses it at every
/// hit, and the scan drones stay weak in every mode. The other places a Guardian hits from have their test beside their
/// own: the tank spider's burst, the giant's blows, the train's guards and roof cannons.
/// </summary>
public sealed class GuardianDamageModeTests : IDisposable
{
    private const int Cx = 300, Cz = 300;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardiandmg_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose() => SoundersStage.Delete(_root);

    private float Dps(string key, string tier = EnemyTiers.Normal) => _content.Enemy(key).Tier(tier).DamagePerSecond;

    [Fact]
    public void TheRobotsHitHarder_TheScanDronesDoNot()
    {
        Assert.Equal((6f, 3f, 4.5f, 9f, 11f), (Dps(EnemyCatalog.GuardianRobot), Dps(EnemyCatalog.GuardianLaser), Dps(EnemyCatalog.GuardianJetpack),
            Dps(EnemyCatalog.Hunter), Dps(EnemyCatalog.Legionary)));
        Assert.Equal((4.5f, 4.5f, 6f), (Dps(EnemyCatalog.CoreGuard), Dps(EnemyCatalog.ArchiveGuard), Dps(EnemyCatalog.ArchiveGuard, EnemyTiers.Elite)));
        Assert.Equal((2f, 3f), (Dps(EnemyCatalog.ScanDrone), Dps(EnemyCatalog.ScanDroneCommander)));

        // A full burst never takes a healthy player down at once, not even in Hard Survival.
        var spider = _content.Enemy(EnemyCatalog.TankSpider);
        Assert.Equal(45f, spider.Tier(EnemyTiers.Normal).BurstDamage);
        Assert.InRange(spider.Tier(EnemyTiers.Normal).BurstDamage * spider.HardSurvivalDamage, 1f, 80f);

        // Nor does the giant's hardest blow, the leap.
        Assert.InRange(GuardianGiantRules.JumpDamage * _content.Enemy(EnemyCatalog.GuardianGiant).HardSurvivalDamage, 1f, 50f);
    }

    [Fact]
    public void TheModesFactor_IsForTheGuardiansOnTheGround_NotTheScanDrones()
    {
        string[] robots =
        {
            EnemyCatalog.GuardianRobot, EnemyCatalog.GuardianLaser, EnemyCatalog.GuardianJetpack, EnemyCatalog.Hunter, EnemyCatalog.Legionary,
            EnemyCatalog.TankSpider, EnemyCatalog.CoreGuard, EnemyCatalog.ArchiveGuard, EnemyCatalog.GuardianGiant,
        };
        Assert.All(robots, k => Assert.Equal(1.5f, _content.Enemy(k).HardSurvivalDamage));
        Assert.All(_content.Enemies.Where(e => !robots.Contains(e.Key)), e => Assert.True(e.HardSurvivalDamage == 1f, e.Key));
    }

    /// <summary>What half a second beside the machine costs a player without armour in a world of the given mode.</summary>
    private float LossIn(string mode, string enemyKey)
    {
        var server = SoundersStage.Started(_root, mode + "_" + enemyKey, _content, out var repo, null);
        using (repo)
        {
            SoundersStage.Pacify(server);
            server.ApplyWorldModeForTest(mode);
            Assert.Equal(mode == "creative" ? "explorer" : mode, server.WorldModeForTest() == "creative" ? "explorer" : server.WorldModeForTest());
            int padY = SoundersStage.Pad(server, _content, Cx, Cz, 8);
            var player = SoundersStage.OnFoot(server, "Justus", new Vector3f(Cx + 0.5f, padY + 1, Cz + 0.5f));
            player.State.Health = 100f;
            server.SpawnGuardianForTest(enemyKey, new Vector3f(Cx + 2.5f, padY + 1, Cz + 0.5f));
            server.TickEnemiesForTest(0.5);
            return 100f - player.State.Health;
        }
    }

    [Theory]
    [InlineData("explorer", 1f)]
    [InlineData("creative", 1f)] // Creative keeps the damage rules of Explorer; only Sandbox is free of harm
    [InlineData("hard", 1.5f)]
    [InlineData("sandbox", 0f)]
    public void ARobotsHit_CountsAsTheModeSays(string mode, float factor)
    {
        Assert.Equal(Dps(EnemyCatalog.GuardianRobot) * 0.5f * factor, LossIn(mode, EnemyCatalog.GuardianRobot), 3);
    }

    [Theory]
    [InlineData("explorer")]
    [InlineData("hard")]
    public void AScanDrone_StaysWeak_InEveryMode(string mode)
        => Assert.Equal(1f, LossIn(mode, EnemyCatalog.ScanDrone), 3);

    [Fact]
    public void SwitchingTheMode_CountsAtOnce_ForTheRobotThatIsAlreadyThere()
    {
        var server = SoundersStage.Started(_root, "switch", _content, out var repo, null);
        using (repo)
        {
            SoundersStage.Pacify(server);
            int padY = SoundersStage.Pad(server, _content, Cx, Cz, 8);
            var player = SoundersStage.OnFoot(server, "Justus", new Vector3f(Cx + 0.5f, padY + 1, Cz + 0.5f));
            player.State.Health = 100f;
            var robot = server.SpawnGuardianForTest(EnemyCatalog.GuardianRobot, new Vector3f(Cx + 2.5f, padY + 1, Cz + 0.5f));
            server.TickEnemiesForTest(0.5);
            float before = 100f - player.State.Health;

            server.ApplyWorldModeForTest("hard");
            player.State.Health = 100f;
            server.TickEnemiesForTest(0.5);
            Assert.Equal(before * 1.5f, 100f - player.State.Health, 3);
            Assert.Equal(Dps(EnemyCatalog.GuardianRobot), robot.DamagePerSecond); // the factor is no property of the machine
        }
    }
}

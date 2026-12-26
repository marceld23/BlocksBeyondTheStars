// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#2971/#3031: the Codex's "Enemies" chapter — every enemy shows its numbers from the start, a met one carries
/// "✓ met", and the head counts the met ones.</summary>
public sealed class EnemyCodexTextTests
{
    private static string L(string key) => key switch
    {
        "ui.wiki.enemies.count" => "{0} of {1} met.",
        "ui.wiki.enemies.met" => "met",
        "enemy.ufo.name" => "UFO",
        "enemy.ufo.desc" => "A strange craft.",
        "enemy.ufo.tip" => "Shields up.",
        "enemy.bandit_ship.name" => "Raider ship",
        "enemy.space_drone.name" => "Drone",
        _ => key,
    };

    [Fact]
    public void EveryEnemy_ShowsItsNumbers_AndOnlyTheMetOnesAreMarked()
    {
        var enemies = EnemyCatalog.Defaults();
        string text = EnemyCodexText.Build(enemies, new HashSet<string> { EnemyCatalog.Ufo, EnemyCatalog.BanditShip }, L, item => "<" + item + ">");

        Assert.Contains("2 of " + enemies.Count + " met.", text, StringComparison.Ordinal); // #3096: the roster grows
        Assert.Contains("<b>UFO</b>  <color=#7fe0a8>✓ met</color>", text, StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.health: 40 (ui.wiki.enemies.elite: 95)", text, StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.damage: 4/s (ui.wiki.enemies.elite: 8/s)", text, StringComparison.Ordinal);
        Assert.Contains("3× <data_fragment>", text, StringComparison.Ordinal);
        Assert.Contains("<i>A strange craft.</i>", text, StringComparison.Ordinal);
        Assert.Contains("Shields up.", text, StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.health: 55–120", text, StringComparison.Ordinal); // a raider's hull scales
        Assert.DoesNotContain("enemy.bandit_ship.desc", text, StringComparison.Ordinal); // an untranslated line is left out
        Assert.DoesNotContain("???", text, StringComparison.Ordinal); // #3031: nothing hides behind a first meeting
        Assert.Contains("<b>Drone</b>\n", text, StringComparison.Ordinal); // an enemy not met yet: its name, no mark
        Assert.Equal(2, text.Split("✓").Length - 1);
        Assert.Equal(enemies.Count, text.Split("ui.wiki.enemies.health:").Length - 1); // every one with its numbers
        Assert.True(text.IndexOf("ui.wiki.enemies.where_space", StringComparison.Ordinal) < text.IndexOf("ui.wiki.enemies.where_planet", StringComparison.Ordinal));
    }

    [Fact]
    public void ThePieces_MakeTheWholeChapter()
    {
        var enemies = EnemyCatalog.Defaults();
        var met = new HashSet<string> { EnemyCatalog.Ufo };
        var sb = new System.Text.StringBuilder(EnemyCodexText.Head(enemies, met, L));
        int count = 0;
        foreach (var (where, list) in EnemyCodexText.Groups(enemies))
        {
            sb.Append(EnemyCodexText.GroupHeading(where, L));
            foreach (var e in list)
            {
                sb.Append(EnemyCodexText.Entry(e, met.Contains(e.Key), L, item => item));
                count++;
            }
        }

        Assert.Equal(enemies.Count, count); // every enemy sits in one group
        Assert.Equal(EnemyCodexText.Build(enemies, met, L, item => item), sb.ToString());
    }

    [Fact]
    public void AGuardianThatShoots_ShowsItsReach_AndTheTrainingGuardianHasItsOwnGroup()
    {
        // #4373/#4376: the sword robot has to come close and names no reach; the harmless one is no planet enemy.
        static string Text(string key) => key == "ui.wiki.enemies.range" ? "hits from {0} blocks" : L(key);
        var enemies = EnemyCatalog.Defaults();
        string Entry(string enemyKey) => EnemyCodexText.Entry(enemies.First(e => e.Key == enemyKey), met: false, Text, item => item);

        Assert.Contains("hits from 10 blocks", Entry(EnemyCatalog.GuardianLaser), StringComparison.Ordinal);
        Assert.Contains("hits from 12 blocks", Entry(EnemyCatalog.GuardianJetpack), StringComparison.Ordinal);
        Assert.DoesNotContain("hits from", Entry(EnemyCatalog.GuardianRobot), StringComparison.Ordinal);

        var (where, list) = EnemyCodexText.Groups(enemies).Last();
        Assert.Equal(EnemyWhere.Station, where);
        Assert.Equal(EnemyCatalog.TrainingGuardian, Assert.Single(list).Key);
    }

    [Fact]
    public void TheTankSpider_ShowsItsBurst_NotADamagePerSecond()
    {
        // #3096: it never bites — its damage is one burst, so the Codex names the burst instead of "0/s".
        var spider = EnemyCatalog.Defaults().First(e => e.Key == EnemyCatalog.TankSpider);
        string entry = EnemyCodexText.Entry(spider, met: false, L, item => item);

        Assert.Contains("ui.wiki.enemies.damage: 45 (ui.wiki.enemies.burst)", entry, StringComparison.Ordinal);
        Assert.DoesNotContain("/s", entry, StringComparison.Ordinal);
        Assert.Equal(EnemyWhere.Planet, spider.Where);
    }

    [Fact]
    public void InHardSurvival_ThePageShowsWhatTheRobotsReallyDo()
    {
        // #4674: the factor of the mode is in the data; the scan drone has none.
        var enemies = EnemyCatalog.Defaults();
        string Entry(string key, bool hard) => EnemyCodexText.Entry(enemies.First(e => e.Key == key), met: false, L, item => item, hard);

        Assert.Contains("ui.wiki.enemies.damage: 6/s", Entry(EnemyCatalog.GuardianRobot, false), StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.damage: 9/s", Entry(EnemyCatalog.GuardianRobot, true), StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.damage: 67.5 (ui.wiki.enemies.burst)", Entry(EnemyCatalog.TankSpider, true), StringComparison.Ordinal);
        Assert.Contains("ui.wiki.enemies.damage: 22.5–33 (ui.wiki.enemies.per_blow)", Entry(EnemyCatalog.GuardianGiant, true), StringComparison.Ordinal);
        Assert.Equal(Entry(EnemyCatalog.ScanDrone, false), Entry(EnemyCatalog.ScanDrone, true));
    }

    [Fact]
    public void TheGuardianGiant_ShowsItsBlows_NotZeroDamagePerSecond()
    {
        // #3676: the boss has no damage per second by design — it hurts with its stomp, leap, laser and rock.
        var giant = EnemyCatalog.Defaults().First(e => e.Key == GuardianGiantRules.EnemyKey);
        Assert.Equal(0f, giant.Tier(EnemyTiers.Normal).DamagePerSecond);
        string entry = EnemyCodexText.Entry(giant, met: false, L, item => item);

        float min = Math.Min(Math.Min(GuardianGiantRules.StompDamage, GuardianGiantRules.JumpDamage), Math.Min(GuardianGiantRules.LaserDamage, GuardianGiantRules.ThrowDamage));
        float max = Math.Max(Math.Max(GuardianGiantRules.StompDamage, GuardianGiantRules.JumpDamage), Math.Max(GuardianGiantRules.LaserDamage, GuardianGiantRules.ThrowDamage));
        string expected = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"ui.wiki.enemies.damage: {min:0.#}–{max:0.#} (ui.wiki.enemies.per_blow)");
        Assert.Contains(expected, entry, StringComparison.Ordinal);
        Assert.DoesNotContain("/s", entry, StringComparison.Ordinal);
        Assert.Equal(EnemyWhere.Planet, giant.Where);
    }
}

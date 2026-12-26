// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Who may attack this player under the rules (#4668): the one answer the views on foot and in flight share.</summary>
public sealed class HostileActivityTests
{
    private static ServerRules Rules(GameMode mode, AlienActivity machines, AlienActivity bandits)
        => new() { GameMode = mode.ToString(), PlanetEnemies = machines.ToString(), Bandits = bandits.ToString() };

    [Theory]
    [InlineData(GameMode.Survival, AlienActivity.Normal, AlienActivity.Normal, true, true, true)]
    [InlineData(GameMode.Survival, AlienActivity.Off, AlienActivity.Rare, false, true, true)]
    [InlineData(GameMode.Survival, AlienActivity.Rare, AlienActivity.Off, true, false, true)]
    [InlineData(GameMode.Creative, AlienActivity.Extreme, AlienActivity.Extreme, false, false, false)]
    public void TheRules_DecideWhoAttacks(GameMode mode, AlienActivity machines, AlienActivity bandits, bool machinesAttack, bool banditsAttack, bool shipsAttack)
    {
        var rules = Rules(mode, machines, bandits);
        Assert.Equal(machinesAttack, HostileActivity.MachinesAttack(rules));
        Assert.Equal(machinesAttack, HostileActivity.CreaturesAttack(rules));
        Assert.Equal(banditsAttack, HostileActivity.BanditsAttack(rules));
        Assert.Equal(shipsAttack, HostileActivity.ShipsAttack(rules));
        Assert.Equal(machinesAttack, HostileActivity.Threatens(rules, hostile: true, bandit: false));
        Assert.Equal(banditsAttack, HostileActivity.Threatens(rules, hostile: true, bandit: true));
        Assert.False(HostileActivity.Threatens(rules, hostile: false, bandit: false));
        Assert.Equal(mode == GameMode.Creative, HostileActivity.InSandbox(rules));
    }

    [Fact]
    public void ASurvivalPlayerInASandboxWorld_IsAttackedInSpaceOnly()
    {
        // The rules name the player's own mode and the admin's settings; that the world is Sandbox is in FootHostiles alone.
        var rules = Rules(GameMode.Survival, AlienActivity.Normal, AlienActivity.Normal);
        rules.FootHostiles = "Off";

        Assert.False(HostileActivity.MachinesAttack(rules));
        Assert.False(HostileActivity.CreaturesAttack(rules));
        Assert.False(HostileActivity.BanditsAttack(rules));
        Assert.True(HostileActivity.ShipsAttack(rules));

        rules.FootHostiles = "On";
        Assert.True(HostileActivity.CreaturesAttack(rules));
        Assert.True(HostileActivity.BanditsAttack(rules));
    }

    [Fact]
    public void WithoutRules_OrFromAnOlderServer_AnAttackIsShown()
    {
        foreach (var rules in new[] { null, new ServerRules { GameMode = "Survival" } })
        {
            Assert.True(HostileActivity.MachinesAttack(rules));
            Assert.True(HostileActivity.CreaturesAttack(rules));
            Assert.True(HostileActivity.BanditsAttack(rules));
            Assert.True(HostileActivity.ShipsAttack(rules));
        }
    }

    [Fact]
    public void TheGuardianLines_AreInVegasTips()
    {
        var keys = VegaText.JournalKeys(new[] { "vega:hint:guardian_truce", "vega:hint:guardians_sandbox" });
        Assert.Equal(new[] { "vega.sys.guardian_truce", "vega.hint.guardians_sandbox" }, keys);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The one table of the world modes (<see cref="WorldModes"/>): every mode is recognised by the rules it sets, and
/// switching between them leaves no level of Hard Survival behind.</summary>
public sealed class WorldModesTests
{
    private static GameRules InMode(string mode)
    {
        var rules = new GameRules();
        WorldModes.Apply(rules, mode, WorldModes.Explorer);
        return rules;
    }

    [Fact]
    public void EveryMode_IsNamedByTheRulesItSets()
    {
        foreach (string mode in WorldModes.All)
        {
            Assert.Equal(mode, WorldModes.Of(InMode(mode), headStart: false));
            Assert.Equal(mode, WorldModes.FromWord(mode));
        }
    }

    [Fact]
    public void SwitchingFromAnyModeToAnyOther_NamesTheNewOne()
    {
        foreach (string from in WorldModes.All)
        {
            foreach (string to in WorldModes.All)
            {
                var rules = InMode(from);
                WorldModes.Apply(rules, to, from);
                Assert.Equal(to, WorldModes.Of(rules, headStart: false));
            }
        }
    }

    [Fact]
    public void AWorldWithoutRules_AndPlainRules_AreExplorer_AHeadStartIsCreative()
    {
        Assert.Equal(WorldModes.Explorer, WorldModes.Of(null, headStart: false));
        Assert.Equal(WorldModes.Explorer, WorldModes.Of(new GameRules(), headStart: false));
        Assert.Equal(WorldModes.Creative, WorldModes.Of(null, headStart: true));
        Assert.Equal(WorldModes.Creative, WorldModes.Of(new GameRules { CreativeFlight = true }, headStart: false));
        // Hunger switched off by hand is no other mode: such a world has always been called Explorer.
        Assert.Equal(WorldModes.Explorer, WorldModes.Of(new GameRules { HungerConsumption = HungerConsumption.Off }, headStart: false));
    }

    [Fact]
    public void Adventure_KeepsTheFoodBar_AndTakesTheHarm()
    {
        var rules = InMode(WorldModes.Adventure);
        Assert.True(rules.HungerEnabled);
        Assert.False(rules.StarvesFor(PlayerModeOverride.None));
        Assert.True(rules.OxygenEnabled);
        Assert.Equal(AlienActivity.Normal, rules.PlanetEnemies);
        Assert.True(new GameRules().StarvesFor(PlayerModeOverride.None));
    }

    [Fact]
    public void HardSurvival_IsHarderThanExplorer_AndTheShipsCanFightBack()
    {
        var rules = InMode(WorldModes.Hard);
        Assert.Equal(AlienActivity.Extreme, rules.PlanetEnemies);
        Assert.Equal(AlienActivity.Extreme, rules.Bandits);
        Assert.Equal(AlienActivity.Frequent, rules.SpaceNpcEnemies);
        Assert.Equal(HazardLevel.Hard, rules.EnvironmentalHazards);
        Assert.Equal(new GameRules().OxygenDrainPerSecond, rules.OxygenDrainPerSecond);
        Assert.Equal(new GameRules().HungerDrainPerSecond, rules.HungerDrainPerSecond);
        Assert.Equal(SpaceCombatMode.PvE, rules.SpaceCombat); // GameRules' own default is Off, as on a hosted world
        Assert.Equal(ShipWeaponMode.NpcsOnly, rules.ShipWeapons);
    }

    [Fact]
    public void HardSurvival_KeepsAWiderSpaceCombatRule()
    {
        var rules = new GameRules { SpaceCombat = SpaceCombatMode.Both, ShipWeapons = ShipWeaponMode.PvpAllowed };
        WorldModes.Apply(rules, WorldModes.Hard, WorldModes.Explorer);
        Assert.Equal(SpaceCombatMode.Both, rules.SpaceCombat);
        Assert.Equal(ShipWeaponMode.PvpAllowed, rules.ShipWeapons);
    }

    [Theory]
    [InlineData(AlienActivity.Off, AlienActivity.Frequent, AlienActivity.Normal)]
    [InlineData(AlienActivity.Normal, AlienActivity.Frequent, AlienActivity.Normal)]
    [InlineData(AlienActivity.Extreme, AlienActivity.Extreme, AlienActivity.Extreme)] // set by hand: never lowered, never lost
    public void HardSurvival_OnlyRaisesTheEnemiesInSpace(AlienActivity before, AlienActivity hard, AlienActivity after)
    {
        var rules = new GameRules { SpaceNpcEnemies = before };
        WorldModes.Apply(rules, WorldModes.Hard, WorldModes.Explorer);
        Assert.Equal(hard, rules.SpaceNpcEnemies);
        WorldModes.Apply(rules, WorldModes.Explorer, WorldModes.Hard);
        Assert.Equal(after, rules.SpaceNpcEnemies);
    }

    [Fact]
    public void LeavingHardSurvival_PutsItsLevelsBack_AndKeepsWhatWasChangedByHand()
    {
        foreach (string to in WorldModes.All.Where(m => m != WorldModes.Hard))
        {
            var rules = InMode(WorldModes.Hard);
            rules.Bandits = AlienActivity.Off; // by hand
            WorldModes.Apply(rules, to, WorldModes.Hard);
            Assert.Equal(AlienActivity.Normal, rules.PlanetEnemies);
            Assert.Equal(AlienActivity.Normal, rules.SpaceNpcEnemies);
            Assert.Equal(HazardLevel.Normal, rules.EnvironmentalHazards);
            Assert.Equal(DeathPenalty.Light, rules.DeathPenalty);
            Assert.Equal(AlienActivity.Off, rules.Bandits);
        }
    }

    [Fact]
    public void LeavingAnOldHardSurvivalWorld_BringsNormalOxygenAndHungerBack()
    {
        // What the mode set until 2026-12.
        var rules = new GameRules
        {
            DeathPenalty = DeathPenalty.Revive,
            OxygenConsumption = OxygenConsumption.Slow,
            HungerConsumption = HungerConsumption.Slow,
        };
        WorldModes.Apply(rules, WorldModes.Explorer, WorldModes.Hard);
        Assert.Equal(OxygenConsumption.Normal, rules.OxygenConsumption);
        Assert.Equal(HungerConsumption.Normal, rules.HungerConsumption);
    }

    [Fact]
    public void SwitchingBetweenTheOtherModes_TouchesNoLevel()
    {
        foreach (string from in WorldModes.All.Where(m => m != WorldModes.Hard))
        {
            foreach (string to in WorldModes.All.Where(m => m != WorldModes.Hard))
            {
                var rules = InMode(from);
                rules.PlanetEnemies = AlienActivity.Off; // a family's peaceful world
                rules.EnvironmentalHazards = HazardLevel.Light;
                rules.OxygenConsumption = OxygenConsumption.Slow;
                WorldModes.Apply(rules, to, from);
                Assert.Equal(AlienActivity.Off, rules.PlanetEnemies);
                Assert.Equal(HazardLevel.Light, rules.EnvironmentalHazards);
                Assert.Equal(OxygenConsumption.Slow, rules.OxygenConsumption);
            }
        }
    }
}

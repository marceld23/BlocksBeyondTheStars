// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The rifles in the item data (#4920): every handgun that fights has its long form. A rifle hits harder and farther than its
/// pistol and rests after every shot, so over time it is worth about the same; the numbers stay inside <see cref="RifleRules"/>,
/// and no rifle is built out of a pistol.
/// </summary>
public sealed class RifleDataTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly (string Rifle, string Pistol)[] Pairs =
    {
        ("scrap_rifle", "scrap_pistol"),
        ("gauss_rifle", "gauss_pistol"),
        ("laser_rifle", "laser_pistol"),
        ("atom_rifle", "atom_blaster"),
        ("plasma_rifle", "plasma_blaster"),
        ("guardian_rifle", "guardian_laser"),
    };

    private static ToolProperties Tool(string item) => Content.GetItem(item)!.Tool!;

    private static float Dps(string item) => GearRules.DamagePerSecond(Tool(item));

    [Fact]
    public void TheWordInTheData_MakesARifle_AndNothingElseIsOne()
    {
        var rifles = Content.Items.Values.Where(RifleRules.IsRifle).Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal);
        Assert.Equal(Pairs.Select(p => p.Rifle).OrderBy(k => k, StringComparer.Ordinal), rifles);
        Assert.False(RifleRules.IsRifle(null));
        Assert.False(RifleRules.IsRifle(Content.GetItem("rifle_frame"))); // a part, no weapon
        Assert.False(RifleRules.IsRifle(new ItemDefinition { Key = "x", HeldStance = HeldStanceKeys.Rifle, Tool = new ToolProperties { Kind = ToolKind.Gadget } }));
    }

    [Fact]
    public void EveryRifle_StaysInsideTheLimits_AndBeatsItsPistolInDamageAndReach()
    {
        foreach (var (rifle, pistol) in Pairs)
        {
            var r = Tool(rifle);
            var p = Tool(pistol);
            Assert.InRange(r.CooldownSeconds, RifleRules.MinPause, RifleRules.MaxPause);
            Assert.InRange(r.Damage, p.Damage * 1.1f, RifleRules.MaxDamage);
            Assert.InRange(r.Range, p.Range * 1.15f, RifleRules.MaxRange);
            Assert.True(r.BeamRange <= r.Range, rifle);
            Assert.Equal(p.Tier, r.Tier);
            Assert.Equal(p.EnergyPerUse, r.EnergyPerUse);
            Assert.Equal(p.Ignites, r.Ignites);
            Assert.Equal(p.Fx!.Style, r.Fx!.Style);
            Assert.Equal(p.Fx.Color, r.Fx.Color);
        }
    }

    /// <summary>Over time a rifle is worth its pistol: never more than 2 % below, and never half as much again.</summary>
    [Fact]
    public void OverTime_ARifleIsWorthAboutItsPistol()
    {
        foreach (var (rifle, pistol) in Pairs)
        {
            Assert.True(Dps(rifle) >= Dps(pistol) * 0.98f, $"{rifle} {Dps(rifle):0.0} a second, {pistol} {Dps(pistol):0.0}");
            Assert.True(Dps(rifle) <= Dps(pistol) * 1.25f, $"{rifle} {Dps(rifle):0.0} a second, {pistol} {Dps(pistol):0.0}");
        }

        // The scrap rifle needs no blueprint: it must not lift a beginner past the starter weapons.
        Assert.True(Dps("scrap_rifle") <= GearRules.StarterDamagePerSecond(Content));
    }

    /// <summary>A player who holds the control through the pause gets the beam on top of the shot: four ticks before the next shot.
    /// It stays well below what the Guardian laser makes of the same rhythm, and its beam reaches farther for less energy.</summary>
    [Fact]
    public void TheGuardianRiflesShotAndBeam_StayBelowTheGuardianLasers()
    {
        var rifle = Tool("guardian_rifle");
        var laser = Tool("guardian_laser");
        Assert.Equal(93.3f, ShotAndBeam(rifle, rifle.CooldownSeconds), 1);
        Assert.Equal(115f, ShotAndBeam(laser, 1f), 1); // it has no pause of its own: one shot a second, as GearRules counts it
        Assert.True(rifle.BeamRange > laser.BeamRange && rifle.BeamDamagePerSecond < laser.BeamDamagePerSecond
            && rifle.BeamEnergyPerSecond < laser.BeamEnergyPerSecond);
    }

    // The first tick comes on the frame the beam starts (BeamTrigger).
    private static float ShotAndBeam(ToolProperties tool, float pause)
        => (tool.Damage + ((1 + (int)((pause - BeamWeaponRules.HoldSeconds) / tool.BeamTick)) * BeamWeaponRules.DamagePerTick(tool))) / pause;

    [Fact]
    public void ARifleIsBuiltBesideItsPistol_NeverOutOfOne()
    {
        var weapons = Content.Items.Values.Where(i => i.Tool?.Kind == ToolKind.Weapon).Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var (rifle, pistol) in Pairs)
        {
            var recipe = Content.GetRecipe(rifle)!;
            Assert.DoesNotContain(recipe.Inputs, i => weapons.Contains(i.Item));
            Assert.Equal(rifle != "scrap_rifle", recipe.Inputs.Any(i => i.Item == "rifle_frame"));

            // Whoever can build the pistol sees its rifle come with the same blueprint — but for the two with their own.
            string? wants = rifle switch
            {
                "scrap_rifle" => null,
                "gauss_rifle" => "rifle_frame",
                "guardian_rifle" => "guardian_rifle",
                _ => Content.GetRecipe(pistol)!.RequiredBlueprint,
            };
            Assert.Equal(wants, recipe.RequiredBlueprint);
        }

        Assert.Equal("rifle_frame", Content.GetRecipe("rifle_frame")!.RequiredBlueprint);
        Assert.Contains("gauss_pistol", Content.GetBlueprint("rifle_frame")!.Prerequisites);
        Assert.Contains("rifle_frame", Content.GetBlueprint("guardian_rifle")!.Prerequisites);
    }

    [Fact]
    public void TheRifles_HaveAModel_AndTextsInBothLanguages()
    {
        var keys = new[] { "item.rifle_frame.name", "item.rifle_frame.desc", "blueprint.rifle_frame.name", "blueprint.rifle_frame.desc", "blueprint.guardian_rifle.name", "blueprint.guardian_rifle.desc" }
            .Concat(Pairs.SelectMany(p => new[] { $"item.{p.Rifle}.name", $"item.{p.Rifle}.desc" }));
        foreach (var language in new[] { GameLocale.English, GameLocale.German })
        {
            var texts = Content.CreateLocalizer(language);
            Assert.All(keys, k => Assert.NotEqual(k, texts.Get(k)));
        }

        Assert.All(Pairs, p => Assert.All(Content.GetItem(p.Rifle)!.HeldModel!, part => Assert.True(part.IsValid(), p.Rifle)));
    }

    [Fact]
    public void TheHealthBar_ShowsAsFarAsTheRifleReaches()
    {
        var rifle = Content.GetItem("laser_rifle");
        Assert.Equal(44f, RifleRules.BarReach(rifle, "laser_rifle"), 3);
        Assert.Equal(0f, RifleRules.BarReach(Content.GetItem("laser_pistol"), "laser_pistol"));
        Assert.Equal(0f, RifleRules.BarReach(null, null));

        string longer = new ItemMods(ModStat.Range, 2, ModStat.None, 0, ModStat.None, 0).ApplyTo("laser_rifle");
        Assert.True(RifleRules.BarReach(rifle, longer) > 44f);
    }

    /// <summary>The robot companion shoots once a second whatever it carries. Without the rule it would get a rifle's hard shot
    /// without the pause that goes with it.</summary>
    [Theory]
    [InlineData("scrap_pistol", 6f)]
    [InlineData("gauss_pistol", 15f)]
    [InlineData("laser_pistol", 21f)]
    [InlineData("atom_blaster", 28.8f)]
    [InlineData("plasma_blaster", 33f)]
    [InlineData("guardian_laser", 36f)]
    [InlineData("vibro_knife", 27f)]
    [InlineData("plasma_sword", 42f)] // a shorter pause never helps
    [InlineData("machete", 6f)]
    [InlineData("scrap_rifle", 7.385f)]
    [InlineData("gauss_rifle", 15.231f)]
    [InlineData("laser_rifle", 25f)]
    [InlineData("atom_rifle", 33f)]
    [InlineData("plasma_rifle", 35f)]
    [InlineData("guardian_rifle", 36f)]
    public void TheRobot_CountsARiflesPause(string weapon, float damage)
        => Assert.Equal(damage, RobotGear.ShotDamage(Content.GetItem(weapon), 6f), 3);
}

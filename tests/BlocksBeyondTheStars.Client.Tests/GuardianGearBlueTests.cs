// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4502 (Justus): the player's Guardian gear glows blue — the blades, the drill, the laser and their beams, in the data —
/// while the core's machines that carry the very same models (the plain and the laser robot, the legionary, the codex
/// portraits) stay red (<see cref="EscortGuardLook.RedParts"/>). The sleeper's and the police officers' weapons stay blue
/// (<see cref="EscortGuardLook.BlueParts(ItemDefinition)"/> no longer swaps a part that is blue already).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class GuardianGearBlueTests
{
    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private static readonly string[] GuardianTools = { "guardian_sword", "guardian_spear", "guardian_drill", "guardian_laser" };

    private static readonly string LightHex = "#" + EscortGuardLook.LightRgb.ToString("x6", CultureInfo.InvariantCulture);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static ItemDefinition Item(string key)
    {
        var item = Content.Value.GetItem(key);
        Assert.NotNull(item);
        Assert.NotNull(item!.HeldModel);
        return item;
    }

    [Fact]
    public void ThePlayersGuardianTools_GlowBlue_AndSoDoTheirBeams()
    {
        foreach (string key in GuardianTools)
        {
            var item = Item(key);
            var energy = item.HeldModel!.Where(p => p.M == "energy").ToList();
            Assert.NotEmpty(energy);
            Assert.All(energy, p => Assert.True(EscortGuardLook.BlueDominant(p.C), key + " " + p.C));

            var fx = item.Tool!.Fx!;
            Assert.Equal(LightHex, fx.Color, ignoreCase: true); // the blue lamp's colour
            Assert.Equal("#e0ecff", fx.Color2, ignoreCase: true); // a white core with a breath of blue
        }

    }

    [Fact]
    public void NoGuardianItem_HasAYellowPart()
    {
        // #4678 (Justus): the laser and the spear had yellow collars. Guardian gear is cold steel and blue light: no part of
        // any guardian_* item is warmer than grey, so a new one cannot bring the yellow back.
        var items = Content.Value.Items.Values.Where(i => i.Key.StartsWith("guardian_", StringComparison.Ordinal) && i.HeldModel is { Count: > 0 }).ToList();
        Assert.All(GuardianTools, key => Assert.Contains(items, i => i.Key == key));
        foreach (var item in items)
        {
            Assert.All(item.HeldModel!, p => Assert.False(EscortGuardLook.RedDominant(p.C), item.Key + " has a warm part: " + p.C));
        }

        // The former collars take the steel their own neighbours use: the sword's and the laser's.
        Assert.Contains(Item("guardian_sword").HeldModel!, p => p.C == "#aab3c2");
        Assert.Equal(4, Item("guardian_spear").HeldModel!.Count(p => p.M == "metal" && p.C == "#aab3c2"));
        Assert.All(Item("guardian_laser").HeldModel!.Where(p => p.M == "metal"), p => Assert.Equal("#949eae", p.C));
        Assert.True(EscortGuardLook.RedDominant("#f2b833")); // the rule catches the old yellow
    }

    [Fact]
    public void TheRobotCompanionsTracer_FollowsTheData_AndIsBlueWithTheGuardianLaser()
        => Assert.Equal(EscortGuardLook.LightRgb, RobotGear.TracerRgb(Item("guardian_laser")));

    [Fact]
    public void TheCoresMachines_CarryTheSameModels_WithRedLights()
    {
        foreach (string key in GuardianTools)
        {
            var model = Item(key).HeldModel!;
            var red = EscortGuardLook.RedParts(model);
            Assert.Equal(model.Count, red.Count);
            for (int i = 0; i < model.Count; i++)
            {
                Assert.Equal(model[i].P, red[i].P);
                Assert.Equal(model[i].S, red[i].S);
                Assert.Equal(model[i].M, red[i].M);
                if (model[i].M == "energy")
                {
                    Assert.True(EscortGuardLook.RedDominant(red[i].C), key + " " + red[i].C);
                }
                else
                {
                    Assert.Equal(model[i].C, red[i].C); // the metal stays
                }
            }
        }

        Assert.Equal("#ff3d3d", EscortGuardLook.ToRed("#3d8cff"));
        Assert.Equal("#ffe0e0", EscortGuardLook.ToRed("#e0ecff"));
        Assert.Equal("tint", EscortGuardLook.ToRed("tint"));
        Assert.Empty(EscortGuardLook.RedParts(null));

        // A part that is red already stays exactly as it is.
        var already = new List<HeldModelPart> { new() { M = "energy", C = "#ff2a2a" } };
        Assert.Equal("#ff2a2a", EscortGuardLook.RedParts(already)[0].C);
    }

    [Fact]
    public void TheSleeperAndThePolice_KeepTheirWeaponsBlue()
    {
        foreach (string key in CityPosts.PoliceWeapons.Append(EscortGuardLook.SwordItemKey))
        {
            var parts = EscortGuardLook.BlueParts(Item(key));
            Assert.All(parts.Where(p => p.M == "energy"), p => Assert.True(EscortGuardLook.BlueDominant(p.C), key + " " + p.C));
        }
    }

    [Fact]
    public void TheUnitySide_DrawsTheMachinesWeaponsRed_AndTheirShotsInTheirOwnRed()
    {
        string guardians = Script("WorldEntities.Guardians.cs");
        Assert.Contains("look: EscortGuardLook.RedParts(HeldItem.ModelResolver?.Invoke(itemKey))", guardians);
        Assert.Contains("private static readonly Color GuardianShotColor = new Color(1f, 0.2f, 0.12f);", guardians);

        // The legionary's spear goes through the same red GiveItem.
        Assert.Contains("GiveItem(en, rig, HeldItem.Kind.Blade, EnemyCatalog.GuardianSpear, 1.3f);", Script("WorldEntities.Commanders.cs"));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The Inventory's Body page (#4535) and the senses the client applies itself (#4536): when the page shows, what a
/// place offers, the readout, the binocular steps, and that every text the page builds by name exists.</summary>
[Trait("Suite", "ClientCore")]
public sealed class BodyPageModelTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static BodyStats Body(params string[] parts) => BodyUpgrades.Of(parts, Content.GetItem);

    private static string Value(IReadOnlyList<BodyReadoutRow> rows, string row)
    {
        var r = rows.Single(x => x.LabelKey == "ui.body.row." + row);
        return BodyPageModel.Text(r.After, r.Format, k => k == "ui.body.none" ? "none" : k.EndsWith("minutes", StringComparison.Ordinal) ? "{value} min" : "{value} s");
    }

    [Fact]
    public void ThePage_StaysHidden_UntilTheCloneTankIsResearched()
    {
        var nothing = new HashSet<string>();
        Assert.False(BodyPageModel.Shown(nothing, false, new[] { "stone", "helmet" }, Content));
        Assert.True(BodyPageModel.Shown(new HashSet<string> { "clone_tank" }, false, Array.Empty<string>(), Content));
        Assert.True(BodyPageModel.Shown(nothing, true, Array.Empty<string>(), Content));
        Assert.True(BodyPageModel.Shown(nothing, false, new[] { "hyper_lung_1" }, Content)); // a gift from a friend
        Assert.NotNull(Content.GetBlueprint(BodyUpgrades.PageBlueprint));
        Assert.NotNull(Content.GetBlueprint(BodyUpgrades.BaseBlueprint));
    }

    /// <summary>#4619: a part bought in an implant shop needs no research — its owner reads where to change it, not which
    /// blueprint is missing.</summary>
    [Fact]
    public void ThePage_IsOfUse_WithTheBlueprint_OrWithABoughtPart()
    {
        Assert.False(BodyPageModel.Usable(false, new[] { "stone", "helmet" }, Content));
        Assert.True(BodyPageModel.Usable(false, new[] { "stone", "cyber_legs_1" }, Content));
        Assert.True(BodyPageModel.Usable(true, Array.Empty<string>(), Content));
        Assert.Contains("BodyPageModel.Usable(", Script("CraftingTechShipUI.Body.cs"));
    }

    [Fact]
    public void APlace_OffersItsParts_TierOneFirst_AndPicksWhatIsNearest()
    {
        foreach (var place in BodyUpgrades.Places)
        {
            var options = BodyPageModel.OptionsFor(Content, place);
            Assert.InRange(options.Count, 2, 4); // four cards and the comparison fit the detail pane
            Assert.Equal(1, options[0].Body!.Tier);
        }

        var skin = BodyPageModel.OptionsFor(Content, EquipSlot.Skin);
        string Pick(string installed, string carried) => BodyPageModel.DefaultOption(skin,
            k => BodyPageModel.StateOf(k == installed, k == carried, false, true));
        Assert.Equal("cold_skin_1", Pick("", ""));
        Assert.Equal("heat_skin_1", Pick("", "heat_skin_1"));
        Assert.Equal("climate_skin_2", Pick("climate_skin_2", "heat_skin_1"));

        Assert.Equal(BodyPartState.InCargo, BodyPageModel.StateOf(false, false, true, false));
        Assert.Equal(BodyPartState.NotBuilt, BodyPageModel.StateOf(false, false, false, true));
        Assert.Equal(BodyPartState.BlueprintMissing, BodyPageModel.StateOf(false, false, false, false));
    }

    [Fact]
    public void TheReadout_SaysWhatTheBodyGives_InMinutesSecondsAndMetres()
    {
        var full = Body("night_eyes_1", "hyper_lung_1", "heat_skin_1", "reflex_booster_1", "synth_muscles_1", "cyber_legs_1");
        var rows = BodyPageModel.Readout(default, full, 300f, 0.35f, 1.5f);
        Assert.Equal("19:03 min", Value(rows, "air")); // 300 / (0.35 × 0.75) = 1143 s
        Assert.Equal("143 %", Value(rows, "heat"));
        Assert.Equal("100 %", Value(rows, "cold"));
        Assert.Equal("35 %", Value(rows, "night"));
        Assert.Equal("6×", Value(rows, "zoom"));
        Assert.Equal("64 m", Value(rows, "radar"));
        Assert.Equal("80 m", Value(rows, "sight"));
        Assert.Equal("1.35 s", Value(rows, "reflex"));
        Assert.Equal("115 %", Value(rows, "melee"));
        Assert.Equal("110 %", Value(rows, "mining"));
        Assert.Equal("11.2 s", Value(rows, "sprint"));
        Assert.False(rows.Single(r => r.LabelKey == "ui.body.row.cold").Changes);
        Assert.True(rows.Single(r => r.LabelKey == "ui.body.row.heat").Changes);

        var none = BodyPageModel.Readout(default, default, 100f, 0f, 1.5f);
        Assert.DoesNotContain(none, r => r.LabelKey == "ui.body.row.air"); // nobody breathes from the tank here
        Assert.DoesNotContain(none, r => r.Changes);
        Assert.Equal("none", Value(none, "night"));
        var eagle = BodyPageModel.Readout(default, Body("eagle_eyes_2"), 100f, 0f, 1.5f);
        Assert.Equal("10×", Value(eagle, "zoom"));
        Assert.Equal("140 m", Value(eagle, "sight"));
    }

    [Fact]
    public void TheBinoculars_GoFurtherWithEagleEyes_InTheSameThreeClicks()
    {
        List<float> Wheel(float zoom)
        {
            var seen = new List<float>();
            int step = 0;
            do
            {
                step = OpticSteps.Next(step);
                seen.Add(OpticSteps.Magnification(step, zoom));
            }
            while (step != 0);
            return seen;
        }

        Assert.Equal(new[] { 2f, 3.3f, 6f, 1f }, Wheel(0f));
        Assert.Equal(new[] { 2f, 4f, 8f, 1f }, Wheel(Body("eagle_eyes_1").Zoom));
        Assert.Equal(new[] { 2f, 5f, 10f, 1f }, Wheel(Body("eagle_eyes_2").Zoom));
    }

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void EveryPlace_ShowsItsOwnSymbol_AndTheTabsDoNotShareOne()
    {
        // #4546: a stopwatch for the tab and the nerves, a moon for the eyes and a flame for the skin said the wrong thing.
        string page = Script("CraftingTechShipUI.Body.cs");
        string dir = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons");
        foreach (string icon in new[] { "bio_perception", "bio_lungs", "bio_brain", "bio_climate", "bio_strength", "bio_speed", "cat_medicine", "cat_samples" })
        {
            Assert.Contains("\"" + icon + "\"", page);
            Assert.True(File.Exists(Path.Combine(dir, icon + ".png")) && File.Exists(Path.Combine(dir, icon + ".png.meta")), icon);
        }

        Assert.DoesNotContain("\"bio_reflex\"", page);
        Assert.Contains("L(\"ui.inventory.body\"), \"cat_medicine\"", page);
        Assert.Contains("L(\"ui.inventory.samples\"), \"cat_samples\"", page);
    }

    [Fact]
    public void ThePage_NamesTheDeviceAPartIsWaitingFor()
    {
        var eyes = Content.GetItem("eagle_eyes_1");
        Assert.Equal(new[] { "ui.body.need_binoculars", "ui.body.need_radar" }, BodyPageModel.MissingDevices(eyes, false, false));
        Assert.Equal(new[] { "ui.body.need_radar" }, BodyPageModel.MissingDevices(eyes, true, false));
        Assert.Empty(BodyPageModel.MissingDevices(eyes, true, true));
        Assert.Empty(BodyPageModel.MissingDevices(Content.GetItem("hyper_lung_1"), false, false));
        Assert.Empty(BodyPageModel.MissingDevices(null, false, false));
    }

    [Fact]
    public void CyberLegs_SaveTheStaminaOnAWallToo()
    {
        float Left(float factor)
        {
            var stamina = new BodyStamina();
            ClimbGrip.Drain(stamina, 1f, ClimbMotion.Up, 1f, ClimbSurface.Normal, 0f, false, factor);
            return 1f - stamina.Value;
        }

        Assert.Equal(1.8f, Left(1f) / Left(BodyUpgrades.StaminaDrainFactor(Body("cyber_legs_2"))), 2);
    }

    [Fact]
    public void TheInstalledParts_ReachThePlayersState_AndAreNoCraftingMaterial()
    {
        var player = new PlayerClientState();
        player.OnInventory(new InventoryUpdate
        {
            Personal = new[] { new NetItemStack { Slot = 3, Item = "hyper_lung_1", Count = 1 } },
            Equipment = new[]
            {
                new NetItemStack { Slot = (int)EquipSlot.Tank, Item = "oxygen_tank_1", Count = 1 },
                new NetItemStack { Slot = (int)EquipSlot.Breathing, Item = "hyper_lung_2", Count = 1 },
            },
            BlueprintsUnchanged = true,
        }, menuOpen: false, Content, (_, _) => true);
        Assert.Equal(0.4f, player.Body.Air); // the installed one, not the one in the backpack

        var gate = new CraftGateInput(Content, false, new HashSet<string>(), player.Personal, null, player.Equipment, false, 36, 0,
            _ => false, _ => true);
        Assert.Equal(1, CraftGate.Owned("oxygen_tank_1", gate));
        Assert.Equal(1, CraftGate.Owned("hyper_lung_1", gate));
        Assert.Equal(0, CraftGate.Owned("hyper_lung_2", gate));
    }

    [Fact]
    public void TheHealTank_LightsNoCraftingTab()
    {
        Assert.False(BodyPageModel.CraftingStationInReach(new[] { BodyUpgrades.ChangePlace }));
        Assert.True(BodyPageModel.CraftingStationInReach(new[] { BodyUpgrades.ChangePlace, "workshop" }));
        Assert.False(BodyPageModel.CraftingStationInReach(Array.Empty<string>()));
    }

    [Fact]
    public void EveryTextBuiltByName_Exists()
    {
        foreach (var locale in new[] { "en", "de" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", locale + ".json")))!;
            foreach (var part in Content.Items.Values.Where(i => i.Body != null))
            {
                Assert.Contains("ui.body.kind_" + part.Body!.Kind, texts.Keys);
                var lines = GearCompare.BodyLines(part);
                Assert.NotEmpty(lines);
                Assert.All(lines, l => Assert.Contains("{value}", texts[l.EffectKey]));
            }

            Assert.All(BodyPageModel.Readout(default, default, 100f, 1f, 1f), r => Assert.Contains(r.LabelKey, texts.Keys));
            Assert.All(BodyUpgrades.Places, p => Assert.Contains(EquipSlots.LabelKey(p), texts.Keys));
            Assert.All(BodyPageModel.MissingDevices(Content.GetItem("eagle_eyes_1"), false, false), k => Assert.Contains(k, texts.Keys));
        }
    }

    [Fact]
    public void TheClientsOwnRhythms_UseTheBody()
    {
        string combat = Script("PlayerController.Combat.cs");
        Assert.Contains("MeleeRules.FistCooldownSeconds * Game.SwingCooldownFactor", combat);
        Assert.Contains("cd * Game.SwingCooldownFactor", combat);
        Assert.Contains("BodyUpgrades.StaminaDrainFactor(Game.BodyStats)", Script("PlayerController.Sprint.cs"));
        Assert.Contains("BodyUpgrades.StaminaDrainFactor(Game.BodyStats)", Script("PlayerController.Climb.cs"));
        Assert.Contains("BareFistRules.HitSeconds(hardByHand)) * Game.DigPaceFactor", Script("PlayerController.Interact.cs"));
        Assert.Contains("EvaMinePace * Game.DigPaceFactor", Script("SpaceView.Eva.cs"));
        Assert.Contains("Mathf.Clamp01(Game.NightSightStrength)", Script("BioSenses.cs"));
        Assert.Contains("OpticSteps.Magnification(_step, Game != null ? Game.BodyStats.Zoom : 0f)", Script("BinocularOptic.cs"));
        Assert.Contains("BodyPageModel.RadarRange(Game.BodyStats)", Script("HudUi.Compass.cs"));
    }
}

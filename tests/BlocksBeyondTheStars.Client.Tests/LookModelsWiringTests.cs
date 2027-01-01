// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for how held models, animals, block materials, the console's frame and the HUD's quiet lines are put together:
/// their classes need Unity and cannot load here.
/// </summary>
public sealed class LookModelsWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Fact]
    public void AHeldModel_IsOneMeshPerMaterial_AndADrillIsWholeOnEveryDevice()
    {
        string item = Read("Scripts", "HeldItem.cs");
        Assert.Contains("HeldItemMerge.Build(holder.transform, kind, shaped, own ? HeldOwnLook.Mark(holder, kind, rgb, official) : null);", item);
        Assert.Contains("HeldItemMerge.Release();", item);

        string merge = Read("Scripts", "HeldItemMerge.cs");
        Assert.DoesNotContain("DesktopClass", merge); // #4914: no preset and no platform shortens a model
        Assert.DoesNotContain("QualityPreset", merge);
        Assert.Contains("kind == HeldItem.Kind.Drill ? HeldDrillBit.SpinParts(shapes, standard) : null", merge); // the bit stays apart
    }

    /// <summary>A change of the preset still builds the item in hand again where the suit hand round it looks different.</summary>
    [Fact]
    public void AChangeOfThePreset_BuildsTheHeldItemAgain_WhenTheHandChanges()
    {
        string graphics = Read("Scripts", "UiSettings.Graphics.cs");
        int before = graphics.IndexOf("bool dressed = HeldHandLook.On;", StringComparison.Ordinal);
        int apply = graphics.IndexOf("S.Apply();", before, StringComparison.Ordinal);
        int after = graphics.IndexOf("HeldHandLook.On != dressed", StringComparison.Ordinal);
        Assert.True(before >= 0 && apply > before && after > apply);
        Assert.Contains("game.HeldItemDirty = true;", graphics[after..]);
    }

    [Fact]
    public void OnlyADrill_RestsHigherInTheHand()
        => Assert.Contains("_hands.Take(kind, itemStance, lift: kind == HeldItem.Kind.Drill ? DrillLift : 0f);", Read("Scripts", "Viewmodel.Stance.cs"));

    /// <summary>An animal's base light, and the coat's share of the shade: measured against the plain light of the same sky in
    /// the body's and in the fur's shader alike, never less than it.</summary>
    [Fact]
    public void AnAnimal_KeepsItsLightInTheShade()
    {
        string builder = ClientTestPaths.ScriptPartsText("CreatureBuilder");
        Assert.Contains("private const float CreatureFloor = 0.62f;", builder);
        Assert.Contains("private const float CreatureFill = 0.3f;", builder);

        string shade = Read("Scripts", "CreatureShade.cs");
        Assert.Contains("Sky.PlainShadeHue", shade);
        Assert.Contains("Sky.PlainSunHue * GameLook.GroundLevel", shade);

        foreach (string file in new[] { "LitColor.shader", "CreatureCoat.shader" })
        {
            string shader = Read("Shaders", file);
            Assert.Contains("lerp(1.0, clamp(plain / max(dot(coat * ambHue, eye), 1e-4), 1.0, 3.0), saturate(_Sc_CoatSky.a))", shader);
            Assert.Contains("* shadow * (1.0 + min(back, 0.0))", shader); // the flanks darken in the sun only
            Assert.Contains("labLit *= 1.0 + max(back, 0.0);", shader);
        }
    }

    /// <summary>A gloss or a metal in the data wins over the mesher's own table: a line for such a block there is a value nobody
    /// ever sees.</summary>
    [Fact]
    public void TheMeshersMaterialTable_NamesNoBlock_ThatHasItsMaterialInTheData()
    {
        string mesher = ClientTestPaths.ScriptPartsText("ChunkMesher");
        int start = mesher.IndexOf("Vector2 BlockMaterialSlow(", StringComparison.Ordinal);
        Assert.True(start >= 0, "ChunkMesher.BlockMaterialSlow not found");
        int end = mesher.IndexOf("float BlockEmission(", start, StringComparison.Ordinal);
        Assert.True(end > start, "the end of the material table not found");

        var keys = Regex.Matches(mesher[start..end], "case \"(?<key>[a-z0-9_]+)\"", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1))
            .Select(m => m.Groups["key"].Value)
            .ToList();
        Assert.Contains("iron_wall", keys);
        Assert.All(keys, key =>
        {
            var block = TestContent.Shared.GetBlock(key);
            Assert.True(block != null, $"'{key}' is no block");
            Assert.True(block!.Gloss == null && block.Metal == null, $"'{key}' has its gloss or metal in data/blocks.json");
        });
    }

    [Fact]
    public void TheConsole_FillsTheWholeScreen()
    {
        string console = Read("Scripts", "CraftingTechShipUI.cs");
        Assert.Contains("var root = _canvas.transform;", console); // no window around it
        Assert.Contains("AddBackdrop(root);", console);
        Assert.Contains("rect.anchorMax = Vector2.one;", Read("Scripts", "CraftingTechShipUI.Header.cs")); // 16:10 and wide screens too
    }

    [Fact]
    public void TheHeldItemsName_Stays_AndTheControlsLineLeavesOnlyWhenShortAndPlain()
    {
        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("_quiet.MoveHeldName(HeldNameY());", hud);
        Assert.Contains("_quiet.HintStays = !shortHint || Game.OtherSide.Over;", hud);
        Assert.Contains("_quiet.HintStays |= swim != null || fly != null || rotate != null;", hud);

        string lines = Read("Scripts", "HudQuietLines.cs");
        Assert.DoesNotContain("_heldName.alpha", lines);
        Assert.Contains("_hintAge = HintStays ? 0f : _hintAge + dt;", lines);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What of the growth forms' look (<see cref="GrowthForms"/>) can be held without Unity: their tiles, which are the plants
/// themselves on Potato and in the browser, their icons, and their colours on every world. The bodies are held by
/// GrowthFormsEditModeTests.</summary>
public sealed class GrowthFormsLookTests
{
    private const int Tile = 64;

    public static TheoryData<string> Forms
    {
        get
        {
            var forms = new TheoryData<string>();
            foreach (string key in GrowthForms.Keys)
            {
                forms.Add(key);
            }

            return forms;
        }
    }

    private static byte[] TileOf(string key)
    {
        byte[] raw = File.ReadAllBytes(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", key + ".bytes"));
        Assert.Equal(Tile * Tile * 4, raw.Length);
        return raw;
    }

    /// <summary>The crossed picture is as high as the cell's bundle: the art fills the tile from its root row to one clear row before
    /// the other end, and nothing touches the sides, where the next tile of the atlas would bleed in. The root row is the bottom one
    /// (stored first), for a plant that hangs the top one; the ledge vine goes on in the cell below, so it fills both.</summary>
    [Theory]
    [MemberData(nameof(Forms))]
    public void TheTile_FillsItsHeight_StandsOnTheGround_AndKeepsItsEdgesClear(string key)
    {
        byte[] raw = TileOf(key);
        bool Body(int x, int y) => raw[(((y * Tile) + x) * 4) + 3] >= 128;
        bool RowHasBody(int y) => Enumerable.Range(0, Tile).Any(x => Body(x, y));

        int root = GrowthForms.Hangs(key) ? Tile - 1 : 0, end = Tile - 1 - root, beforeEnd = Math.Abs(end - 1);
        Assert.True(RowHasBody(root), "the plant touches what it grows on");
        Assert.True(RowHasBody(beforeEnd), "its tip is one row before the end");
        Assert.Equal(key == GrowthForms.LedgeVineKey, RowHasBody(end));
        Assert.DoesNotContain(Enumerable.Range(0, Tile), y => Body(0, y) || Body(Tile - 1, y));
        int covered = Enumerable.Range(0, Tile * Tile).Count(i => raw[(i * 4) + 3] >= 128);
        Assert.InRange(covered, Tile * Tile / 4, Tile * Tile * 2 / 3);
        Assert.All(Enumerable.Range(0, Tile * Tile), i => Assert.True(raw[(i * 4) + 3] is 0 or 255, "the cut is hard"));
    }

    /// <summary>The block shader takes a texel that is saturated, bright and not green for a blossom (FloraAccent.hlsl,
    /// BbtsBlossomMask) and leaves it out of the world's colour. Only the blossom vine has some: most of its strand, and every
    /// texel is clearly one or clearly none.</summary>
    [Theory]
    [MemberData(nameof(Forms))]
    public void OnlyTheBlossomVinesTile_HasTexelsTheShaderTakesForABlossom(string key)
    {
        byte[] raw = TileOf(key);
        int blossoms = 0, others = 0, between = 0;
        for (int i = 0; i < raw.Length; i += 4)
        {
            if (raw[i + 3] < 128)
            {
                continue;
            }

            float r = raw[i] / 255f, g = raw[i + 1] / 255f, b = raw[i + 2] / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float saturation = (max - min) / max, green = g - Math.Max(r, b);
            if (saturation < 0.28f || green > 0.06f)
            {
                others++;
            }
            else if (saturation > 0.45f && max > 0.5f && green < -0.04f)
            {
                blossoms++;
            }
            else
            {
                between++;
            }
        }

        if (key == GrowthForms.BlossomVineKey)
        {
            Assert.InRange((float)blossoms / (blossoms + others), 0.5f, 0.9f);
            Assert.True(between < (blossoms + others) / 10, $"{between} texels are half a blossom");
        }
        else
        {
            Assert.Equal(0, blossoms + between);
        }
    }

    /// <summary>The tile is pale, so the inventory shows a picture of its own (BlockCubeIcon.OwnIcon).</summary>
    [Theory]
    [MemberData(nameof(Forms))]
    public void TheBlock_HasAnIconOfItsOwn(string key)
        => Assert.True(File.Exists(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", $"block_{key}.png")));

    /// <summary>What a growth form is planted from shows itself and not the plant: a player tells a seed from what grows of it.</summary>
    [Theory]
    [InlineData("orb_seed")]
    [InlineData("tuft_seed")]
    [InlineData("ledgevine_cutting")]
    [InlineData("coral_fragment")]
    [InlineData("blossomvine_cutting")]
    public void WhatAFormIsPlantedFrom_HasAnIconOfItsOwn(string item)
        => Assert.True(File.Exists(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", $"item_{item}.png")));

    [Fact]
    public void TheSmallGrowth_GathersAtACrystalGroup_AsAtEveryCrystal()
        => Assert.Equal(GrowthBeside.Crystal, GroundGrowthRules.BesideOf(GrowthForms.PrismClusterKey, solid: false));

    /// <summary>A stone's crossed picture carries a cutout code of its own, just under the plants', and the shader's sway starts
    /// above it - also with the 0.04 the mesher adds to a plant that has a body.</summary>
    [Fact]
    public void TheShadersWind_LeavesTheStoneStanding_AndMovesThePlants()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars");
        float stone = Number(Path.Combine(scripts, "Scripts", "ChunkMesher.Growth.cs"), @"LeafCodeStone = ([\d.]+)f");
        float plant = Number(Path.Combine(scripts, "Scripts", "ChunkMesher.cs"), @"LeafCodePlant = ([\d.]+)f");
        float from = Number(Path.Combine(scripts, "Shaders", "AtmosphereCommon.hlsl"), @"bool plant = leafCode > ([\d.]+)");
        Assert.InRange(from, stone + 0.045f, plant - 0.01f);
        Assert.True(stone > 2.5f, "for everything else in the shader it stays a plant's picture");
    }

    private static float Number(string file, string pattern)
    {
        var match = Regex.Match(File.ReadAllText(file), pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
        Assert.True(match.Success, $"{pattern} not found in {Path.GetFileName(file)}");
        return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static float Hue((float R, float G, float B) c)
    {
        WorldHarmony.ToHsv(c.R, c.G, c.B, out float hue, out _, out _);
        return hue;
    }

    private static float Apart(float a, float b)
    {
        float d = Math.Abs(a - b);
        return Math.Min(d, 1f - d);
    }

    private static IEnumerable<WorldHarmony> Worlds()
        => from sky in new[] { 0x3F78C8, 0xC87A3F, 0x7FC83F, 0xB04FC8 }
           from world in Enumerable.Range(0, 60)
           select WorldHarmony.Around(4711L + world, $"world-{world}", sky, null);

    /// <summary>The balls stand out from the meadow. On most worlds chance alone would do it; on a world of
    /// one colour family, and by its key on every world of six, the ball plant would be grass-coloured.</summary>
    [Fact]
    public void TheBallPlant_NeverWearsTheColourOfTheGrassAroundIt()
    {
        var schemes = new HashSet<HarmonyScheme>();
        foreach (var world in Worlds())
        {
            schemes.Add(world.Scheme);
            float balls = Hue(world.Species(GrowthForms.OrbClusterKey, false, 0.5f, 0.5f));
            Assert.True(Apart(balls, world.TreeHue) > 0.3f, $"{world.Scheme}: {Apart(balls, world.TreeHue):F2} from the grass");
            Assert.True(Apart(balls, Hue(world.Species("flora_grasstuft", false, 0.5f, 0.5f))) > 0.1f, $"{world.Scheme}: from the grass clumps");
        }

        Assert.Equal(3, schemes.Count); // all three kinds of world were asked
    }

    [Fact]
    public void TheThickTuft_IsGrass_TheBlossomVineIsOfItsCrown_AndTheCrystalGroupHasTheWorldsCrystalColour()
    {
        foreach (var world in Worlds())
        {
            Assert.True(Apart(Hue(world.Species(GrowthForms.BigTuftKey, false, 0.5f, 0.5f)), world.TreeHue) < 0.03f);
            Assert.True(Apart(Hue(world.Species(GrowthForms.BlossomVineKey, false, 0.5f, 0.5f)), world.TreeHue) < 0.03f); // its leaves; the blossoms are the accent
            Assert.True(Apart(Hue(world.Species(GrowthForms.PrismClusterKey, false, 0.5f, 0.5f)), Hue(world.Species("flora_crystal", false, 0.5f, 0.5f))) < 0.06f);
        }
    }

    /// <summary>A curtain hangs over an edge the meadow grows on, so it is a shade of its own beside the grass wherever the world has
    /// more than one; a coral stands out from the shore on every world.</summary>
    [Fact]
    public void TheLedgeVine_IsNextToTheGrassInColour_AndTheCoralFarFromIt()
    {
        foreach (var world in Worlds())
        {
            float vine = Apart(Hue(world.Species(GrowthForms.LedgeVineKey, false, 0.5f, 0.5f)), world.TreeHue);
            Assert.True(world.Scheme == HarmonyScheme.Monochrome ? vine < 0.03f : vine is > 0.07f and < 0.21f, $"{world.Scheme}: the vine is {vine:F2} from the grass");
            Assert.True(Apart(Hue(world.Species(GrowthForms.FingerCoralKey, false, 0.5f, 0.5f)), world.TreeHue) > 0.3f, $"{world.Scheme}: the coral");
        }
    }
}

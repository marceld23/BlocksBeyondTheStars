// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Shared.Textures;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4518 – #4521: what the flame looks like, as far as numbers can say it. The shader draws the flame per pixel;
/// <see cref="FlameShape"/> holds the same formulas in plain code, and these tests check the shape they give — a
/// teardrop that stands on a soft foot, is hottest low on its axis, frays toward the tip and never touches the sides
/// of its card. The tiles the mesher draws under the flames are checked from their bytes. No test here has seen a
/// frame: how the fire looks in the game is judged in the game.
/// </summary>
public sealed class FlameShapeTests
{
    private const int Tile = 64;
    private const float Calm = 0.5f; // the noise's mean: the flame's resting outline

    private static float Solid(float x, float y, float noise = Calm, float sway = 0f)
        => FlameShape.Alpha(FlameShape.Heat(x, y, noise, sway));

    // ---------------- the flame on its card ----------------

    [Fact]
    public void TheFlame_IsATeardrop_WideLowDownAndAPointAtTheTop()
    {
        float widest = 0f, widestAt = 0f;
        for (int k = 0; k <= 100; k++)
        {
            float y = k / 100f, w = FlameShape.HalfWidth(y);
            if (w > widest)
            {
                widest = w;
                widestAt = y;
            }
        }

        Assert.InRange(widestAt, 0.05f, 0.3f);
        Assert.InRange(widest, 0.6f, 0.9f);
        Assert.True(FlameShape.HalfWidth(0f) < widest, "the foot is drawn in a little: rounded, not a flat base");
        Assert.Equal(0f, FlameShape.HalfWidth(1f), 4);
        for (int k = 30; k < 100; k++)
        {
            Assert.True(FlameShape.HalfWidth((k + 1) / 100f) < FlameShape.HalfWidth(k / 100f), $"it narrows all the way up (y = {k / 100f})");
        }
    }

    [Fact]
    public void TheFlame_StandsOnASoftFoot()
    {
        Assert.Equal(0f, Solid(0f, 0f));
        Assert.Equal(1f, Solid(0f, 0.1f));
        Assert.InRange(Solid(0f, 0.01f), 0f, 0.99f); // it fades in over the first rows instead of starting with a cut line
    }

    [Fact]
    public void TheFlame_IsHottestLowOnItsAxis()
    {
        float low = FlameShape.Heat(0f, 0.15f, Calm, 0f), mid = FlameShape.Heat(0f, 0.6f, Calm, 0f), tip = FlameShape.Heat(0f, 0.95f, Calm, 0f);
        Assert.True(low > mid && mid > tip, "the core sits low: pale yellow at the bottom, orange and red toward the tip");
        Assert.True(low > 0.9f, "the core reaches the top of the colour ramp");
        for (int k = 1; k <= 9; k++)
        {
            float y = k / 10f;
            Assert.True(FlameShape.Heat(0f, y, Calm, 0f) > FlameShape.Heat(0.3f, y, Calm, 0f), $"cooler away from the axis (y = {y})");
        }
    }

    [Fact]
    public void TheCalmFlame_CoversAboutAThirdOfItsCard()
    {
        int solid = 0;
        for (int i = 0; i < Tile; i++)
        {
            for (int j = 0; j < Tile; j++)
            {
                solid += Solid(-1f + ((i + 0.5f) * 2f / Tile), (j + 0.5f) / Tile) > 0.5f ? 1 : 0;
            }
        }

        // A flame, not a filled rectangle and not a thin line: the card it stands on is mostly empty.
        Assert.InRange(solid / (float)(Tile * Tile), 0.25f, 0.45f);
    }

    [Fact]
    public void TheFlame_NeverTouchesTheSidesOfItsCard_WhateverTheNoiseAndTheSway()
    {
        // Otherwise the card's edge would show as a straight cut — the wallpaper look this replaces.
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float noise in new[] { 0f, 0.5f, 1f })
            {
                foreach (float sway in new[] { -1f, 0f, 1f })
                {
                    for (int k = 0; k <= 200; k++)
                    {
                        Assert.Equal(0f, Solid(side, k / 200f, noise, sway));
                    }
                }
            }
        }
    }

    [Fact]
    public void TheNoise_TearsTheTipIntoTongues_AndLeavesTheFootAlone()
    {
        // Near the tip the passing noise decides whether there is flame at all …
        Assert.Equal(0f, Solid(0f, 0.85f, noise: 0.1f));
        Assert.Equal(1f, Solid(0f, 0.85f, noise: 0.8f));
        // … while low down the same swing changes nothing: the flame stays rooted.
        Assert.Equal(1f, Solid(0f, 0.15f, noise: 0.1f));
        Assert.Equal(1f, Solid(0f, 0.15f, noise: 0.8f));
    }

    [Fact]
    public void TheSway_MovesTheTip_NotTheFoot()
    {
        float tipLeft = FlameShape.Heat(0.2f, 0.8f, Calm, -1f), tipRight = FlameShape.Heat(0.2f, 0.8f, Calm, 1f);
        Assert.True(tipLeft - tipRight > 0.3f, "the tip leans where the sway sends it");
        float footLeft = FlameShape.Heat(0.2f, 0.1f, Calm, -1f), footRight = FlameShape.Heat(0.2f, 0.1f, Calm, 1f);
        Assert.Equal(footLeft, footRight, 1);
    }

    [Fact]
    public void TheShader_DrawsTheSameShape()
    {
        // FlameShape is the shader's BbtsFlameHeat in plain code. A test cannot run the shader, so the numbers that
        // define the shape are looked up in its source: whoever changes one side is sent to the other.
        string shader = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", "BlockFlame.shader"));
        static string N(float v) => v.ToString("0.0##", CultureInfo.InvariantCulture);

        Assert.Contains("0.86 * pow(saturate(1.0 - y), 0.62) * (0.72 + 0.28 * smoothstep(0.0, 0.18, y))", shader, StringComparison.Ordinal);
        Assert.Contains("float xs = x + sway * 0.22 * y * y;", shader, StringComparison.Ordinal);
        Assert.Contains("body * (1.15 - 0.55 * y) + (n - 0.5) * (0.45 + 1.5 * y) - 0.1 * y", shader, StringComparison.Ordinal);
        Assert.Contains("heat * smoothstep(0.0, 0.07, y)", shader, StringComparison.Ordinal);
        Assert.Contains($"smoothstep({N(FlameShape.AlphaFrom)}, {N(FlameShape.AlphaFull)}, heat)", shader, StringComparison.Ordinal);
        Assert.Contains($"#define BBTS_FLAME_DIE {N(FlameRules.DieSeconds)}", shader, StringComparison.Ordinal);
    }

    // ---------------- the tiles under the flames ----------------

    private static byte[] TileBytes(string key)
    {
        byte[] raw = File.ReadAllBytes(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", key + ".bytes"));
        Assert.Equal(Tile * Tile * 4, raw.Length);
        return raw;
    }

    /// <summary>A pixel of a raw tile; row 0 is the BOTTOM row (the files are stored bottom-up).</summary>
    private static (byte R, byte G, byte B, byte A) Pixel(byte[] raw, int x, int row)
    {
        int i = ((row * Tile) + x) * 4;
        return (raw[i], raw[i + 1], raw[i + 2], raw[i + 3]);
    }

    private static bool Opaque(byte[] raw, int x, int row) => Pixel(raw, x, row).A >= TextureTiles.OpaqueFloor;

    private static int OpaqueCount(byte[] raw)
    {
        int n = 0;
        for (int i = 3; i < raw.Length; i += 4)
        {
            n += raw[i] >= TextureTiles.OpaqueFloor ? 1 : 0;
        }

        return n;
    }

    /// <summary>Glowing: clearly more red than blue and bright — an ember, not charcoal.</summary>
    private static int GlowCount(byte[] raw)
    {
        int n = 0;
        for (int i = 0; i < raw.Length; i += 4)
        {
            n += raw[i + 3] >= TextureTiles.OpaqueFloor && raw[i] > 150 && raw[i] > raw[i + 2] + 60 ? 1 : 0;
        }

        return n;
    }

    [Fact]
    public void TheTorchStick_IsTheTorchWithoutItsPaintedFlame()
    {
        byte[] stick = TileBytes("torch_stick"), torch = TileBytes("torch");
        int top = Enumerable.Range(0, Tile).Last(row => Enumerable.Range(0, Tile).Any(x => Opaque(stick, x, row)));

        // The stick ends where the geometry says the torch's head is — the flame view stands the flame there.
        Assert.Equal(LightMountGeometry.TorchHeadV, (top + 1) / (float)Tile, 4);
        // Below the head it is the torch tile's own stick, pixel for pixel in shape.
        for (int row = 0; row < top - 5; row++)
        {
            for (int x = 0; x < Tile; x++)
            {
                Assert.Equal(Opaque(torch, x, row), Opaque(stick, x, row));
            }
        }

        Assert.True(OpaqueCount(stick) < OpaqueCount(torch), "the painted flame is gone");
        Assert.True(GlowCount(stick) > 0, "the head still glows under the flame");
    }

    [Fact]
    public void TheLanternFlame_StandsInTheBrightGlassOfTheLanternTile()
    {
        byte[] lantern = TileBytes("lantern");
        var cards = new List<FlameCard>();
        FlameRules.AppendCards(cards, FlameKind.Lantern, FlameRules.DetailPlain, hash: 0, mount: 0);
        float foot = LightMountGeometry.LanternFlameV;
        float tip = foot + (cards[0].Height / LightMountGeometry.LanternHeight);
        int footRow = (int)(foot * Tile), midRow = (int)((foot + tip) * 0.5f * Tile), tipRow = (int)(tip * Tile);

        Assert.True(Pixel(lantern, Tile / 2, footRow + 1).R > 180, "the glass begins right above the flame's foot");
        Assert.True(Pixel(lantern, Tile / 2, midRow).R > 180, "the flame's middle is in the glass");
        Assert.True(Opaque(lantern, Tile / 2, tipRow), "the tip is still inside the lantern");
        Assert.True(tip < LightMountGeometry.LanternHandleV, "and well below its handle");
    }

    [Fact]
    public void TheEmberBed_IsARaggedPatch_NotATileFromEdgeToEdge()
    {
        byte[] embers = TileBytes("fire_embers");
        Assert.Equal(TextureAlphaMode.Cutout, TextureTiles.AlphaModeOf("fire_embers"));
        foreach (var (x, row) in new[] { (0, 0), (Tile - 1, 0), (0, Tile - 1), (Tile - 1, Tile - 1) })
        {
            Assert.False(Opaque(embers, x, row), "a corner of the ember bed is filled: beds on neighbouring cells would join into a carpet");
        }

        Assert.True(Opaque(embers, Tile / 2, Tile / 2), "the middle of the bed is there");
        Assert.InRange(OpaqueCount(embers) / (float)(Tile * Tile), 0.25f, 0.6f);
        Assert.True(GlowCount(embers) > 200, "the bed glows: coals, not only ash");
    }

    [Fact]
    public void TheCharredCrown_KeepsGapsBetweenItsLeaves_AndGlowsAtTheEdges()
    {
        byte[] leaves = TileBytes("fire_charred_leaves");
        Assert.Equal(TextureAlphaMode.Cutout, TextureTiles.AlphaModeOf("fire_charred_leaves"));
        // Burnt thinner than the living crown, but still a crown: neither a solid cube nor a few specks.
        Assert.InRange(OpaqueCount(leaves) / (float)(Tile * Tile), 0.25f, 0.6f);
        Assert.True(GlowCount(leaves) > 150);
    }

    [Fact]
    public void TheCharredBlock_IsSolidCharcoal_WithGlowingCracks()
    {
        byte[] charred = TileBytes("fire_charred");
        Assert.Equal(TextureAlphaMode.Opaque, TextureTiles.AlphaModeOf("fire_charred"));
        Assert.Equal(Tile * Tile, OpaqueCount(charred));
        // Cracks, not a glowing slab: a few percent of the face.
        Assert.InRange(GlowCount(charred) / (float)(Tile * Tile), 0.02f, 0.2f);
    }
}

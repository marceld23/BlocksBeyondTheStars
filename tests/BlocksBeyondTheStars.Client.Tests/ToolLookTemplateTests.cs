// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4900: the standard tool as a start for an own look — every tool the editor lists gives a look the server accepts,
/// it stays in the hand, keeps its colours and its glow, and a tool too long for the grid is made shorter as a whole.</summary>
public sealed class ToolLookTemplateTests
{
    private static readonly HeldItemShapes.Rgb Steel = new(0.55f, 0.58f, 0.64f);
    private static readonly HeldItemShapes.Rgb Red = new(0.85f, 0.23f, 0.20f);

    private static HeldItemShapes.Part Box(float x, float y, float z, float w, float h, float d, HeldItemShapes.Rgb color, bool glow = false)
        => new(new Vector3(x, y, z), new Vector3(w, h, d), color, glow);

    /// <summary>The tools with a model of their own, as the editor's list holds them.</summary>
    private static IEnumerable<(ItemDefinition Item, List<HeldItemShapes.Part> Parts)> Tools()
    {
        var content = TestContent.Shared;
        foreach (var item in content.Items.Values.Where(i => i.Tool != null && i.HeldModel is { Count: > 0 }).OrderBy(i => i.Key, StringComparer.Ordinal))
        {
            yield return (item, HeldItemShapes.Parts("Gun", Red, item.HeldModel)!);
        }
    }

    [Fact]
    public void EveryTool_GivesALookTheServerAccepts()
    {
        int seen = 0;
        foreach (var (item, parts) in Tools())
        {
            seen++;
            var made = ToolLookTemplate.From(parts);
            Assert.True(ToolLook.IsValid(made.Look), item.Key);
            Assert.InRange(ToolLook.Merge(made.Look).Count, 1, ToolLook.MaxParts);
            Assert.True(new ToolLookCanvasModel().ReplaceRaw(made.Look), item.Key);
        }

        Assert.True(seen >= 30, $"only {seen} tools with a model — did the content move?");
    }

    [Theory]
    [InlineData("Drill")]
    [InlineData("Gun")]
    [InlineData("Blade")]
    [InlineData("Scanner")]
    [InlineData(HeldItemShapes.GadgetKind)]
    public void AToolWithoutAModel_TakesItsKindsModel(string kind)
    {
        var made = ToolLookTemplate.From(HeldItemShapes.Parts(kind, Red));
        Assert.True(ToolLook.IsValid(made.Look));
        Assert.Equal(kind == "Scanner", made.Shortened); // its antenna and its handle are higher than the grid
        Assert.Contains(ToolLook.Merge(made.Look), b => b.Color == ToolLookTemplate.NearestColor(Red.R, Red.G, Red.B));
    }

    [Fact]
    public void WhatFits_StaysWhereTheHandHoldsIt_WithinOneCell()
    {
        // 4 × 2 × 8 cells, on the grid's lines.
        var made = ToolLookTemplate.From(new[] { Box(0f, 0.04f, 0.10f, 0.16f, 0.08f, 0.32f, Steel) });
        Assert.False(made.Shortened);
        var part = Assert.Single(ToolLook.ToParts(made.Look));
        Assert.Equal(new[] { 0.16f, 0.08f, 0.32f }, part.S.Select(v => MathF.Round(v, 3)));
        Assert.Equal(0f, part.P[0], 3);
        Assert.Equal(0.04f, part.P[1], 3);
        Assert.Equal(0.10f, part.P[2], 3);
        Assert.Equal("#8c94a3", part.C);
        Assert.False(part.G);
    }

    [Fact]
    public void WhatSticksOut_MovesIn_AndWhatIsTooLong_IsMadeShorter()
    {
        var high = ToolLookTemplate.From(new[] { Box(0f, 0.20f, 0.10f, 0.08f, 0.16f, 0.08f, Steel) }); // the grid ends at 0.12
        Assert.False(high.Shortened);
        var box = Assert.Single(ToolLook.Merge(high.Look));
        Assert.Equal(ToolLook.SizeY, box.Y1);
        Assert.Equal(4, box.Y1 - box.Y0); // moved, not cut

        // A sword of 1.2 m: its red tip and its steel grip are both there.
        var sword = ToolLookTemplate.From(new[]
        {
            Box(0f, 0f, -0.05f, 0.08f, 0.08f, 0.20f, Steel),
            Box(0f, 0f, 0.55f, 0.04f, 0.12f, 1.00f, Red),
        });
        Assert.True(sword.Shortened);
        var boxes = ToolLook.Merge(sword.Look);
        Assert.Equal(0, boxes.Min(b => b.Z0));
        Assert.Equal(ToolLook.SizeZ, boxes.Max(b => b.Z1));
        Assert.Equal(2, boxes.Select(b => b.Color).Distinct().Count());
    }

    [Fact]
    public void ThinParts_KeepOneCell_AndAScrewDoesNotBecomeABlock()
    {
        var body = Box(0f, 0f, 0.10f, 0.16f, 0.16f, 0.32f, Steel);
        var blade = Box(0f, -0.10f, 0.10f, 0.01f, 0.08f, 0.32f, Red);
        var screw = Box(0.12f, 0.02f, 0.10f, 0.01f, 0.01f, 0.01f, new HeldItemShapes.Rgb(0.95f, 0.82f, 0.23f));
        var boxes = ToolLook.Merge(ToolLookTemplate.From(new[] { body, blade, screw }).Look);
        var thin = Assert.Single(boxes, b => b.Color == ToolLookTemplate.NearestColor(Red.R, Red.G, Red.B));
        Assert.Equal(1, thin.X1 - thin.X0);
        Assert.DoesNotContain(boxes, b => b.Color == ToolLookTemplate.NearestColor(0.95f, 0.82f, 0.23f));
    }

    [Fact]
    public void AGlowingPart_GlowsInTheLook_AndOnlyItsColour()
    {
        var made = ToolLookTemplate.From(new[]
        {
            Box(0f, 0f, 0.06f, 0.16f, 0.16f, 0.24f, Steel),
            Box(0f, 0f, 0.26f, 0.08f, 0.08f, 0.16f, Red, glow: true),
        });
        var parts = ToolLook.ToParts(made.Look);
        Assert.All(parts, p => Assert.Equal(p.C == "#d83a34", p.G));
        Assert.Contains(parts, p => p.G);
    }

    [Fact]
    public void ItLandsAsOneUndoStep_AndTheEditorShowsItsFullestLayer()
    {
        var m = new ToolLookCanvasModel();
        m.Paint(1, 1, 9);
        string before = m.Raw();
        var made = ToolLookTemplate.From(HeldItemShapes.Parts("Drill", Red));
        Assert.True(m.ReplaceRaw(made.Look));
        Assert.Equal(made.Look, m.Encode());
        Assert.True(m.Undo());
        Assert.Equal(before, m.Raw());

        int layer = ToolLookTemplate.FullestLayer(made.Look);
        Assert.InRange(layer, 3, 6); // the drill's body, not its grip
    }

    [Fact]
    public void Nothing_GivesNothing()
    {
        Assert.Equal(string.Empty, ToolLookTemplate.From(null).Look);
        Assert.Equal(string.Empty, ToolLookTemplate.From(Array.Empty<HeldItemShapes.Part>()).Look);
    }
}

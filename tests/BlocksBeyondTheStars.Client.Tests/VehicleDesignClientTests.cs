// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The client side of a vehicle built at a vehicle workshop (#4260): the design code becomes the cells the view meshes
/// (with their dyes), a code the client cannot read falls back to the standard design, the built hull is one layer higher
/// for the "player enclosed" test, and the workshop block is an interact target of its own.
/// </summary>
public sealed class VehicleDesignClientTests
{
    private static readonly BlockId Iron = new(11), Planks = new(22);

    private static BlockId? Known(string key) => key switch
    {
        "iron_block" => Iron,
        "planks" => Planks,
        _ => null,
    };

    private static string Code(params (int X, int Y, int Z, VehicleDesignCell Cell)[] filled)
    {
        var cells = new VehicleDesignCell[VehicleDesign.CellCount];
        foreach (var (x, y, z, cell) in filled)
        {
            cells[VehicleDesign.Index(x, y, z)] = cell;
        }

        return VehicleDesign.Encode(cells);
    }

    [Fact]
    public void ADesignCode_BecomesTheCellsAndDyesTheViewMeshes()
    {
        string code = Code(
            (0, 0, 0, new VehicleDesignCell("iron_block")),
            (1, 0, 2, new VehicleDesignCell("iron_block")),
            (2, 2, 4, new VehicleDesignCell("planks", tint: 5, glow: 2)));

        Assert.True(VehicleVoxels.TryDesignCells(code, Known, out var cells, out var dyes));
        Assert.Equal(3, cells.Count);
        Assert.Equal(Iron, cells[new Vector3i(0, 0, 0)]);
        Assert.Equal(Iron, cells[new Vector3i(1, 0, 2)]);
        Assert.Equal(Planks, cells[new Vector3i(2, 2, 4)]);
        Assert.Equal((5, 2), dyes.Single().Value);
        Assert.Equal(new Vector3i(2, 2, 4), dyes.Single().Key);
    }

    /// <summary>A block this content no longer has is left out; the rest of the design is still drawn.</summary>
    [Fact]
    public void ABlockTheContentDoesNotHave_IsLeftOut()
    {
        string code = Code(
            (0, 0, 0, new VehicleDesignCell("iron_block")),
            (1, 0, 0, new VehicleDesignCell("retired_block")));

        Assert.True(VehicleVoxels.TryDesignCells(code, Known, out var cells, out _));
        Assert.Equal(new[] { new Vector3i(0, 0, 0) }, cells.Keys.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a code")]
    public void NoCode_MeansTheStandardDesign(string? code)
    {
        Assert.False(VehicleVoxels.TryDesignCells(code, Known, out var cells, out var dyes));
        Assert.Empty(cells);
        Assert.Empty(dyes);
    }

    [Fact]
    public void ADesignOfOnlyUnknownBlocks_MeansTheStandardDesign()
    {
        string code = Code((0, 0, 0, new VehicleDesignCell("retired_block")));
        Assert.False(VehicleVoxels.TryDesignCells(code, Known, out var cells, out _));
        Assert.Empty(cells);
    }

    /// <summary>The standard designs fill the same footprint, one layer lower — a built design never reaches outside the
    /// box the hull tests assume.</summary>
    [Fact]
    public void TheBuiltHull_SharesTheFootprint_AndIsOneLayerHigher()
    {
        Assert.Equal(VehicleHull.Width, VehicleDesign.Width);
        Assert.Equal(VehicleHull.Length, VehicleDesign.Length);
        Assert.Equal(VehicleHull.DesignHeight, VehicleDesign.Height);
        Assert.Equal(VehicleHull.Height + 1f, VehicleHull.DesignHeight);
    }

    /// <summary>Feet on the top of a STANDARD hull are on it, not in it — on a built hull that height is still inside (its
    /// third layer), and its own top is where one stands.</summary>
    [Fact]
    public void TheEnclosedTest_UsesTheBuiltHullsHeight()
    {
        const float Ox = VehicleHull.OffsetX, Oy = VehicleHull.SpeederOffsetY, Oz = VehicleHull.OffsetZ; // the speeder's mesh offset
        float standardTop = Oy + VehicleHull.Height;
        Assert.False(VehicleHull.Encloses(Ox + 1.5f, standardTop, Oz + 2.5f, Ox, Oy, Oz));
        Assert.True(VehicleHull.Encloses(Ox + 1.5f, standardTop, Oz + 2.5f, Ox, Oy, Oz, height: VehicleHull.DesignHeight));

        float builtTop = Oy + VehicleHull.DesignHeight;
        Assert.False(VehicleHull.Encloses(Ox + 1.5f, builtTop, Oz + 2.5f, Ox, Oy, Oz, height: VehicleHull.DesignHeight));
    }

    /// <summary>The workshop block under the crosshair is an aimed thing: it beats whatever merely stands near, the HUD
    /// names it, and a person under the crosshair still wins.</summary>
    [Fact]
    public void TheVehicleWorkshop_IsOfTheAimedTier()
    {
        var f = new InteractFacts { VehicleWorkshop = true, TalkNear = true, NearStation = "workshop" };
        Assert.Equal(InteractKind.VehicleWorkshop, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.VehicleWorkshop));
        Assert.False(InteractResolver.HasWorldLabel(InteractKind.VehicleWorkshop));
        Assert.False(InteractResolver.IsPerson(InteractKind.VehicleWorkshop));

        f.AimedNpc = true;
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));

        f.Clear();
        Assert.False(f.VehicleWorkshop);
        Assert.NotEqual(InteractKind.VehicleWorkshop, InteractResolver.Resolve(f));
    }

    /// <summary>Appended after the sign, so no older kind changes its number (the screens and item frames, #4337/#4338,
    /// came after it).</summary>
    [Fact]
    public void TheVehicleWorkshopKind_IsAppended()
    {
        Assert.Equal((int)InteractKind.AimedSign + 1, (int)InteractKind.VehicleWorkshop);
        Assert.True(InteractKind.VehicleWorkshop < Enum.GetValues(typeof(InteractKind)).Cast<InteractKind>().Max());
    }
}

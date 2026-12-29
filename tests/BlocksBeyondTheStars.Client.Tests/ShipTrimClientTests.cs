// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4762: the client's side of the ship trims: the menu's ship and the Codex hulls show them, and the ship editor
/// loads a shipped ship with its slopes and still knows it when it comes back unchanged.</summary>
public sealed class ShipTrimClientTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static IEnumerable<ShipDefinition> Trimmed
        => Content.Ships.Values.Where(s => Content.GetShipLayout(s.Layout) is not null && Content.GetShipTrim(s.Key) is not null);

    private static int At(int[]? values, int i) => values is { Length: > 0 } ? values[i] : 0;

    private static SortedDictionary<(int X, int Y, int Z), (ushort Block, int Tint, int Glow, int Shape)> Cells(SpaceShipDesign d)
    {
        var cells = new SortedDictionary<(int X, int Y, int Z), (ushort Block, int Tint, int Glow, int Shape)>();
        for (int i = 0; i < d.Block.Length; i++)
        {
            cells.Add((d.X[i], d.Y[i], d.Z[i]), (d.Block[i], At(d.Tint, i), At(d.Glow, i), At(d.Shape, i)));
        }

        return cells;
    }

    [Fact]
    public void TheMenusShip_ShowsItsSlopes_ItsStripe_AndItsGuns()
    {
        var cells = Cells(ShowcaseMotif.ShipDesign(Content)!);
        var forms = cells.Values.Select(c => ShapeCode.ShapeOf(c.Shape)).ToHashSet();
        Assert.Contains((int)BlockShape.Ramp, forms);
        Assert.Contains((int)BlockShape.InnerCornerRamp, forms);
        Assert.Contains((int)BlockShape.GunBarrel, forms);
        foreach (var t in Content.GetShipTrim(ShowcaseMotif.ShipType)!.Cells)
        {
            var c = cells[(t.X, t.Y, t.Z)];
            Assert.Equal(t.PackedShape() ?? c.Shape, c.Shape);
            Assert.Equal(t.Tint ?? c.Tint, c.Tint);
        }
    }

    [Fact]
    public void AShippedShip_LoadedIntoTheEditor_IsTheShipThatFlies_AndIsKnownAgain()
    {
        int checkedShips = 0;
        foreach (var ship in Trimmed)
        {
            var layout = Content.GetShipLayout(ship.Layout)!;
            var loaded = new ShipLayout
            {
                Key = "mine",
                Width = layout.Width,
                Height = layout.Height,
                Length = layout.Length,
                Cells = ShipTrims.TrimmedCells(layout, Content.GetShipTrim(ship.Key)),
            };
            var flown = ShowcaseMotif.DesignFromLayout(Content, layout, "a", ship.Key)!;
            Assert.Equal(Cells(flown), Cells(ShowcaseMotif.DesignFromLayout(Content, loaded, "b")!));
            Assert.Equal(ship.Key, ShippedShipMatch.Find(ShippedShipMatch.Of(loaded), Content)); // no build of their own yet
            Assert.Equal(loaded.Cells.Count, loaded.Cells.Select(c => (c.X, c.Y, c.Z)).Distinct().Count());
            checkedShips++;
        }

        Assert.True(checkedShips >= 7, $"only {checkedShips} trimmed ships with a layout");
    }

    [Fact]
    public void AnEngine_CarriesALook_OnlyAsAGun()
    {
        var palette = ShipCellPalette.From(Content);
        int gun = ShapeCode.Pack(BlockShape.GunBarrel, 0), slab = ShapeCode.Pack(BlockShape.Slab, 1);
        ShipCellBlock Map(int shape, bool plain = false)
            => ShipCellBlocks.Map(new ShipLayoutCell { Id = "engine", Kind = "block", Shape = shape, Tint = 0x112233 }, palette, Content, plain);

        Assert.Equal((palette.Nozzle, gun, 0x112233), (Map(gun).Block, Map(gun).Shape, Map(gun).Tint));
        Assert.Equal((palette.Nozzle, 0, 0), (Map(slab).Block, Map(slab).Shape, Map(slab).Tint)); // a flame needs the plain block
        Assert.Equal((0, 0), (Map(gun, plain: true).Shape, Map(gun, plain: true).Tint));
    }

    [Fact]
    public void AHullWithoutATrim_IsDrawnPlain()
    {
        var layout = Content.GetShipLayout(Content.Ships[ShowcaseMotif.ShipType].Layout)!;
        var plain = ShowcaseMotif.DesignFromLayout(Content, layout, "a")!;
        Assert.Equal(Cells(plain), Cells(ShowcaseMotif.DesignFromLayout(Content, layout, "b", "no_such_trim")!));
        Assert.NotEqual(Cells(plain).Values, Cells(ShowcaseMotif.ShipDesign(Content)!).Values);
    }
}

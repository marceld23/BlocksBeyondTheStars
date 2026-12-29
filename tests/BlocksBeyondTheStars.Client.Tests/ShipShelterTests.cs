// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// What a ship with an open cockpit does differently round its pilot (#4784, #4785), on the real hulls of the game: no roof over the
/// seat, the marker of a spacewalk over the seat instead of on the stern, and the small laser's shots from the wing tips.
/// </summary>
public sealed class ShipShelterTests
{
    private static GameContent Content => TestContent.Shared;

    private sealed record Hull(Dictionary<Vector3i, BlockId> Cells, Dictionary<Vector3i, int> Shapes, int Width, int Height, int Length)
    {
        public OpenSeat? Seat => OpenSeat.TryFind(Cells, Shapes, Content, out var seat) ? seat : null;
    }

    private static Hull Read(string key)
    {
        var design = ShowcaseMotif.DesignFromLayout(Content, Content.GetShipLayout(Content.GetShip(key)!.Layout)!, "test", key)!;
        var cells = new Dictionary<Vector3i, BlockId>();
        var shapes = new Dictionary<Vector3i, int>();
        for (int i = 0; i < design.Block.Length; i++)
        {
            var at = new Vector3i(design.X[i], design.Y[i], design.Z[i]);
            cells[at] = new BlockId(design.Block[i]);
            if (design.Shape.Length > i && design.Shape[i] != 0)
            {
                shapes[at] = design.Shape[i];
            }
        }

        return new Hull(cells, shapes, design.Width, design.Height, design.Length);
    }

    [Theory]
    [InlineData("star_dart", false)]
    [InlineData("scout", true)]
    [InlineData("courier", true)]
    [InlineData("hauler", true)]
    public void Aboard_MeansARoof_OnlyInAShipWithACabin(string key, bool roofed)
    {
        bool open = Read(key).Seat != null;
        Assert.Equal(roofed, ShipShelter.InCabin(aboard: true, open));
        Assert.False(ShipShelter.InCabin(aboard: false, open));
    }

    [Fact]
    public void OverTheSeatAndTheFreeCell_ThereIsSky_UnderTheHullThereIsNone()
    {
        var jet = Read("star_dart");
        var seat = jet.Seat!.Value;
        int top = jet.Height + 1;

        // The scan starts two blocks over the player's feet, like the sky scan of the client.
        Assert.False(ShipShelter.RoofedAt(jet.Cells, seat.X, seat.Y + 2, seat.Z, top));
        Assert.False(ShipShelter.RoofedAt(jet.Cells, seat.X, seat.Y + 2, seat.Z + 1, top));
        Assert.False(ShipShelter.RoofedAt(jet.Cells, -1, 2, 9, top)); // on the steps
        Assert.True(ShipShelter.RoofedAt(jet.Cells, 1, 0, 7, top));   // under the belly
        Assert.True(ShipShelter.RoofedAt(jet.Cells, 0, 3, 2, top));   // under a fin
    }

    [Fact]
    public void TheMarkerOfASpacewalk_IsOverTheEmptySeat_AndNotOnTheStern()
    {
        var jet = Read("star_dart");
        var stern = ShipHatch.Find(jet.Cells.Keys.Select(c => (c.X, c.Y, c.Z)), jet.Width, jet.Height, jet.Length);
        Assert.Equal(0f, stern.MarkerZ); // what the guess for closed ships says: between the engines

        var plan = ShipHatch.ForOpenSeat(jet.Seat!.Value);
        Assert.True(plan.HasMarker);
        Assert.Empty(plan.Panels); // nothing to cap
        Assert.Equal((1.5f, 2f + ShipHatch.SeatMarkerHeight, 8.5f), (plan.MarkerX, plan.MarkerY, plan.MarkerZ));
        Assert.False(jet.Cells.ContainsKey(new Vector3i((int)plan.MarkerX, (int)plan.MarkerY, (int)plan.MarkerZ))); // in the open
    }

    [Fact]
    public void TheShots_LeaveTheShipAtTheLampsOfItsWingPods()
    {
        var jet = Read("star_dart");
        Assert.True(WingMuzzles.TryFind(jet.Cells, out var left, out var right));
        Assert.Equal(new Vector3(-4.5f, 1.5f, 8f), left);
        Assert.Equal(new Vector3(7.5f, 1.5f, 8f), right);
        Assert.False(jet.Cells.ContainsKey(new Vector3i(-5, 1, 8))); // free space ahead of the muzzle
        Assert.False(WingMuzzles.TryFind(new Dictionary<Vector3i, BlockId>(), out _, out _));
    }

    [Fact]
    public void AskingForARoof_AllocatesNothing()
    {
        var jet = Read("star_dart");
        ShipShelter.RoofedAt(jet.Cells, 1, 4, 8, 5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        bool any = false;
        for (int i = 0; i < 1000; i++)
        {
            any |= ShipShelter.RoofedAt(jet.Cells, 1, 4, 8, 5) || !ShipShelter.InCabin(true, false);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.False(any);
    }
}

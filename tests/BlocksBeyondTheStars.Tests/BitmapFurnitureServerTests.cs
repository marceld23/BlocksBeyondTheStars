// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4336 on the server: the built-in bitmap furniture forms are crafted, placed and mined by index like the chair, the
/// seats among them carry a player and a settler, the base index finds them as seats, and an index of the reserve this
/// build does not define degrades to a plain cube.
/// </summary>
public sealed class BitmapFurnitureServerTests
{
    private readonly GameContent _content = TestContent.Shared;

    [Fact]
    public void AStool_IsCrafted_Placed_AndMinedBackIntoTheSameItem()
    {
        using var w = new NpcLifeWorld(_content, "bitmap_craft");
        string id = w.Player.State.PlayerId;
        w.Player.State.Inventory.Add("mud", 1, 999);
        int mud = w.Player.State.Inventory.CountOf("mud");
        string stool = ItemKey.Compose("mud", 0, 0, (int)BlockShape.Stool);

        w.Server.ShapeCraft(id, "mud", (int)BlockShape.Stool);
        Assert.Equal(1, w.Player.State.Inventory.CountOf(stool));
        Assert.Equal(mud - 1, w.Player.State.Inventory.CountOf("mud"));

        var cell = new Vector3i(NpcLifeWorld.Cx - 3, w.Feet, NpcLifeWorld.Cz - 1);
        w.Server.PlaceBlock(id, cell.X, cell.Y, cell.Z, stool, yaw: 2);
        int descriptor = w.Server.World.GetShape(cell);
        Assert.Equal(((int)BlockShape.Stool, 2, ShapeCode.UpPlusY),
            (ShapeCode.ShapeOf(descriptor), ShapeCode.OrientationOf(descriptor), ShapeCode.UpFaceOf(descriptor)));
        Assert.True(descriptor < 0, "form 252 sets the descriptor's top bits");
        Assert.Equal(0, w.Player.State.Inventory.CountOf(stool));

        w.Server.MineBlock(id, cell.X, cell.Y, cell.Z);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);
        Assert.Equal(1, w.Player.State.Inventory.CountOf(stool));
    }

    [Fact]
    public void AnUndefinedReserveIndex_IsPlacedAsAPlainCube()
    {
        using var w = new NpcLifeWorld(_content, "bitmap_undefined");
        string id = w.Player.State.PlayerId;
        string odd = ItemKey.Compose("mud", 0, 0, ShapeCode.FirstReservedBuiltIn);
        w.Player.State.Inventory.Add(odd, 1, 999);

        var cell = new Vector3i(NpcLifeWorld.Cx - 3, w.Feet, NpcLifeWorld.Cz - 1);
        w.Server.PlaceBlock(id, cell.X, cell.Y, cell.Z, odd);
        Assert.False(w.Server.World.GetBlock(cell).IsAir);
        Assert.Equal(0, w.Server.World.GetShape(cell));
    }

    [Theory]
    [InlineData(BlockShape.Armchair)]
    [InlineData(BlockShape.SofaLeft)]
    [InlineData(BlockShape.SofaRight)]
    [InlineData(BlockShape.Stool)]
    public void APlayer_SitsOnTheSeatForm(BlockShape form)
    {
        using var w = new NpcLifeWorld(_content, "bitmap_sit_" + form);
        var seat = new Vector3i(NpcLifeWorld.Cx + 3, w.Feet, NpcLifeWorld.Cz + 3);
        w.Set(seat.X, seat.Y, seat.Z, "stone", ShapeCode.Pack(form, 0));

        w.Player.State.Position = new Vector3f(seat.X + 1.5f, w.Feet, seat.Z + 0.5f);
        w.Server.SetSeatedForTest(w.Player.State.PlayerId, true, seat);
        Assert.True(w.Player.State.Seated);
        Assert.Equal(seat, w.Player.State.SeatCell);
    }

    [Fact]
    public void APlayer_CannotSitOnAShelf()
    {
        using var w = new NpcLifeWorld(_content, "bitmap_shelf");
        var shelf = new Vector3i(NpcLifeWorld.Cx + 3, w.Feet, NpcLifeWorld.Cz + 3);
        w.Set(shelf.X, shelf.Y, shelf.Z, "stone", ShapeCode.Pack(BlockShape.Shelf, 0));

        w.Player.State.Position = new Vector3f(shelf.X + 1.5f, w.Feet, shelf.Z + 0.5f);
        w.Server.SetSeatedForTest(w.Player.State.PlayerId, true, shelf);
        Assert.False(w.Player.State.Seated);
    }

    [Theory]
    [InlineData(BlockShape.Armchair)]
    [InlineData(BlockShape.SofaLeft)]
    [InlineData(BlockShape.SofaRight)]
    [InlineData(BlockShape.Stool)]
    public void TheBaseIndex_GivesASettlerTheSeatForm_AndTheSettlerSitsOnIt(BlockShape form)
    {
        using var w = new NpcLifeWorld(_content, "bitmap_npc_" + form);
        int baseId = w.FoundBase();
        var seat = new Vector3i(NpcLifeWorld.Cx - 1, w.Feet, NpcLifeWorld.Cz + 5);
        w.Set(seat.X, seat.Y, seat.Z, "stone", ShapeCode.Pack(form, 0));
        w.Server.ScanBaseLifeForTest();
        var settler = w.Server.BaseResidentsForTest(baseId).Single(r => r.Slot == 0);
        Assert.Equal(seat, settler.Seat);

        w.TickAt(0.72, 60, until: () => w.Server.NpcRoutineForTest(settler.NpcId).Pose == 1);
        var sitting = w.Server.NpcRoutineForTest(settler.NpcId);
        Assert.Equal(1, sitting.Pose);
        Assert.True(Math.Abs(sitting.Pos.X - (seat.X + 0.5f)) < 0.01f && Math.Abs(sitting.Pos.Z - (seat.Z + 0.5f)) < 0.01f,
            $"sits at {sitting.Pos}, not on the {form} at {seat}");
    }
}

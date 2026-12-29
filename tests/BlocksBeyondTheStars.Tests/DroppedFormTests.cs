// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What a shaped block gives when it is mined (#4819): the slope of a generated roof is plain material, what a player shaped
/// comes back as they made it — in old and in new worlds.</summary>
public sealed class DroppedFormTests
{
    [Theory]
    [InlineData(WorldDescription.RefinedStructuresGeneration - 1)]
    [InlineData(WorldDescription.RefinedStructuresGeneration)]
    public void AShapeOfTheWorld_GivesThePlainBlock_APlayersShapeKeepsItsForm(int generation)
    {
        using var w = Arena(generation);
        var bag = w.Player.State.Inventory;
        bag.SetSlot(0, new ItemStack("titanium_drill", 1));
        int at = NpcLifeWorld.Cx - 4;
        foreach (var (key, form) in new[] { ("stone", BlockShape.Ramp), ("ancient_brick", BlockShape.Cylinder), ("glass", BlockShape.Panel) })
        {
            string plain = TestContent.Shared.GetBlock(key)!.Drops[0].Item, shaped = ItemKey.Compose(plain, 0, 0, (int)form);
            var stamped = new Vector3i(at, w.Feet, NpcLifeWorld.Cz - 4);
            w.Server.World.SetBlock(stamped, w.Block(key), 0, 0, ShapeCode.Pack(form, 1)); // no owner, as every stamp writes
            Mine(w, stamped);
            Assert.Equal((1, 0), (bag.CountOf(plain), bag.CountOf(shaped)));

            bag.Remove(plain, 1);
            bag.Add(shaped, 1, 99);
            var placed = new Vector3i(at, w.Feet, NpcLifeWorld.Cz + 2);
            w.Player.State.Position = new Vector3f(placed.X + 0.5f, w.Feet, placed.Z - 1.5f);
            w.Server.PlaceBlock(NpcLifeWorld.Owner, placed.X, placed.Y, placed.Z, shaped);
            Assert.Equal((int)form, ShapeCode.ShapeOf(w.Server.World.GetShape(placed)));
            Assert.Equal(0, bag.CountOf(shaped));
            Mine(w, placed);
            Assert.Equal((0, 1), (bag.CountOf(plain), bag.CountOf(shaped)));
            bag.Remove(shaped, 1);
            at += 2;
        }
    }

    /// <summary>Whoever works for somebody mines the same way: what they bring is material.</summary>
    [Fact]
    public void AMinerOfTheWorld_BringsPlainStone()
    {
        using var w = Arena(WorldDescription.RefinedStructuresGeneration);
        int miner = w.Server.AddNpcForTest(new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 2.5f));
        var cell = new Vector3i(NpcLifeWorld.Cx + 3, w.PadY, NpcLifeWorld.Cz + 3);
        w.Server.World.SetBlock(cell, w.Block("stone"), 0, 0, ShapeCode.Pack(BlockShape.Ramp, 2));
        var banked = new List<ItemAmount>();
        Assert.True(w.Server.NpcMineCellForTest(miner, cell, banked));
        Assert.Equal(("stone", 1), (Assert.Single(banked).Item, banked[0].Count));
    }

    private static NpcLifeWorld Arena(int generation)
        => new(TestContent.Shared, "dropped_form", padHalf: 8, c => c.Lean().World.TerrainGeneration = generation);

    private static void Mine(NpcLifeWorld w, Vector3i cell)
    {
        w.Player.State.Position = new Vector3f(cell.X + 0.5f, w.Feet, cell.Z - 1.5f);
        w.Server.MineBlock(NpcLifeWorld.Owner, cell.X, cell.Y, cell.Z);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);
    }
}

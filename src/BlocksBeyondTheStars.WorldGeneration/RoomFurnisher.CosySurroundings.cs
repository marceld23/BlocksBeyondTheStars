// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What the cosy pass (#4341, level 2) knows about the cells around a room.</summary>
public static partial class RoomFurnisher
{
    /// <summary>What stands in a cell beside a room's floor, as the cosy pass reads it.</summary>
    public enum Beside : byte
    {
        /// <summary>Air, or outside the grid: nothing to lean on.</summary>
        Open,

        /// <summary>A real wall: a solid plain cube of a building, terrain or ore block that nobody uses — a piece may turn
        /// its back to it.</summary>
        Wall,

        /// <summary>Something a body walks up to and uses: a container, a device or machine, a bed, a door, a ladder, a flight
        /// of stairs or a ramp, a crop or plant. The floor in front of it stays free of every piece that blocks the way.</summary>
        Fixture,

        /// <summary>Anything else (a slab or a counter, a shaped decoration, a lamp): no wall to lean on, nothing to keep free.</summary>
        Other,
    }

    /// <summary>Classifies the cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) of the grid a room
    /// is furnished on (<see cref="BesideFrom"/>).</summary>
    public delegate Beside BesideAt(int x, int y, int z);

    /// <summary>
    /// The cosy pass's reading of a grid (#4341): <paramref name="get"/> gives the block id, <paramref name="shapeAt"/> the
    /// packed shape descriptor of a cell (0 = plain cube), <paramref name="inGrid"/> whether a cell lies on the grid at all
    /// (outside it is <see cref="Beside.Open"/>). Only a room furnished at level 2 reads it; level 1 never does.
    /// </summary>
    public static BesideAt BesideFrom(GameContent content, System.Func<int, int, int, ushort> get, System.Func<int, int, int, int> shapeAt,
        System.Func<int, int, int, bool> inGrid)
        => (x, y, z) => inGrid(x, y, z) ? Classify(content, get(x, y, z), shapeAt(x, y, z)) : Beside.Open;

    /// <summary>The class of one block in one form (see <see cref="Beside"/>).</summary>
    public static Beside Classify(GameContent content, ushort block, int descriptor)
    {
        if (block == 0)
        {
            return Beside.Open;
        }

        var def = content.BlockById(new BlockId(block));
        if (def is null)
        {
            return Beside.Other;
        }

        int shape = ShapeCode.ShapeOf(descriptor);
        bool used = NpcFootings.NoFloorBlocks.Contains(def.Key) || def.Usable || !string.IsNullOrEmpty(def.TradeTheme)
            || def.Category is "machine" or "door" or "flora" || def.Key is "ladder" or "stairs";
        bool step = shape is (int)BlockShape.Stairs or (int)BlockShape.Ramp or (int)BlockShape.LowRamp
            or (int)BlockShape.CornerRamp or (int)BlockShape.InnerCornerRamp or (int)BlockShape.BedHead or (int)BlockShape.BedFoot;
        if (used || step)
        {
            return Beside.Fixture;
        }

        return shape == (int)BlockShape.Cube && def.Solid && def.Category is "building" or "terrain" or "ore" ? Beside.Wall : Beside.Other;
    }
}

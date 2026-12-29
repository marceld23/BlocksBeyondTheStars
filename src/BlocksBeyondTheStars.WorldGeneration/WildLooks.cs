// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4812: the hand lists of the small sites built from code — a lodge's gable, a camp's palisade points and porches, an outpost's roof
/// rim. Each generator knows its own plan, so it names the cells itself, on top of the rules of <see cref="LookProfiles.Wild"/>.
/// Everything lies outside the rooms; every choice is a hash of the seed.
/// </summary>
internal static class WildLooks
{
    private const int Up = 0;
    private const int Down = 1;
    private const int East = 2;  // +X
    private const int West = 3;
    private const int North = 4; // +Z
    private const int South = 5;

    /// <summary>The share of palisade posts that stand one higher than the others.</summary>
    private const double TallPosts = 0.16;

    /// <summary>Whether a site of this terrain generation gets its list: with an emptied profile (tests) it stays plain.</summary>
    public static bool On(int terrainGeneration)
        => StructureLook.For(terrainGeneration) && !(LookProfiles.Swap?.Invoke(LookProfiles.Wild) ?? LookProfiles.Wild).IsEmpty;

    private static int Slope(int flat, int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[low]);

    private static int Corner(int a, int b) => HullEdgeForms.OuterCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);

    /// <summary>Gives a standing block another form, and another block where the slope would show the wrong side of it.</summary>
    private static void Cut(LookMask list, int x, int y, int z, ushort expect, int shape, ushort? block = null)
        => list.Cells.Add(new LookMask.HandCell(x, y, z, expect, shape, block, null));

    /// <summary>Puts a block into a free cell; what stands there already stays.</summary>
    private static void Put(LookMask list, int x, int y, int z, ushort block, int shape = 0)
        => list.Cells.Add(new LookMask.HandCell(x, y, z, 0, shape, block, null));

    // ---------------------------------------------------------------- lodge

    /// <summary>
    /// The lodge's flat roof plate with its low ridge becomes a gable along X: slopes from both eaves up to the top row of the box, the
    /// triangle between them closed over the end walls and left open under the overhang, brackets under the eaves and corbels under the
    /// gables. A quarry rock falls away on the sides nobody works at, and the woodpile is of round logs.
    /// </summary>
    /// <param name="yard">The kind of the yard (<see cref="Shared.Definitions.LodgeRules"/>).</param>
    /// <param name="roof">The block of the plate and the ridge; it fills the gable.</param>
    /// <param name="slope">The block of the slopes.</param>
    public static LookMask Lodge(string yard, ushort roof, ushort slope, ushort log, ushort stone)
    {
        const int width = 8, eaves = 4;
        var list = new LookMask();
        for (int x = 0; x < width; x++)
        {
            Cut(list, x, eaves, 0, roof, Slope(Up, South), slope);
            Cut(list, x, eaves, width - 1, roof, Slope(Up, North), slope);
            for (int row = 1; row < width / 2; row++)
            {
                Put(list, x, eaves + row, row, slope, Slope(Up, South));
                Put(list, x, eaves + row, width - 1 - row, slope, Slope(Up, North));
                for (int z = row + 1; z < width - 1 - row && x > 0 && x < width - 1; z++)
                {
                    Put(list, x, eaves + row, z, roof);
                }
            }
        }

        foreach (int x in new[] { 1, width - 2 })
        {
            Put(list, x, eaves - 1, 0, slope, Slope(Down, South));
            Put(list, x, eaves - 1, width - 1, slope, Slope(Down, North));
        }

        for (int z = 1; z < width - 1; z++) // the plate's ends under the gables: corbels, not a square ledge
        {
            Cut(list, 0, eaves, z, roof, Slope(Down, West));
            Cut(list, width - 1, eaves, z, roof, Slope(Down, East));
        }

        switch (yard)
        {
            case Shared.Definitions.LodgeRules.YardQuarry:
                Rock(list, stone);
                break;
            case Shared.Definitions.LodgeRules.YardWoodpile:
                Woodpile(list, log);
                break;
        }

        return list;
    }

    /// <summary>The quarry rock's top falls off to the back and to both ends; the face the miner works stays upright.</summary>
    private static void Rock(LookMask list, ushort stone)
    {
        const int top = 4, front = 11, back = 12, z0 = 3, z1 = 8;
        Cut(list, front, top, z0, stone, Slope(Up, South));
        Cut(list, front, top, z1, stone, Slope(Up, North));
        Cut(list, back, top, z0, stone, Corner(East, South));
        Cut(list, back, top, z1, stone, Corner(East, North));
        for (int z = z0 + 1; z < z1; z++)
        {
            Cut(list, back, top, z, stone, Slope(Up, East));
        }
    }

    private static void Woodpile(LookMask list, ushort log)
    {
        for (int z = 1; z <= 2; z++)
        {
            for (int y = 1; y <= 2; y++)
            {
                Cut(list, 8, y, z, log, ShapeCode.Pack(BlockShape.Cylinder, 0, North));
            }
        }
    }

    // ---------------------------------------------------------------- bandit camp

    /// <summary>
    /// A camp put up in a hurry: the palisade ends in points, some posts longer than others and the ones beside the four gaps longest; a
    /// hut's roof falls off to the back and the sides, and over its door leans a porch on two braces.
    /// </summary>
    /// <param name="huts">The corner of every hut and whether its door looks to +X.</param>
    public static LookMask Camp(long seed, int size, int hut, IReadOnlyList<(int X, int Z, bool DoorEast)> huts, ushort log, ushort slope)
    {
        int middle = size / 2, end = size - 1;
        var list = new LookMask().Cover(0, 0, 0, end, 3, 0).Cover(0, 0, end, end, 3, end).Cover(0, 0, 0, 0, 3, end).Cover(end, 0, 0, end, 3, end);
        for (int t = 0; t < size; t++)
        {
            int off = Math.Abs(t - middle);
            if (off <= 1)
            {
                continue; // the gap stays open
            }

            Post(t, 0, off == 2);
            Post(t, end, off == 2);
            if (t > 0 && t < end)
            {
                Post(0, t, off == 2);
                Post(end, t, off == 2);
            }
        }

        foreach (var (x, z, doorEast) in huts)
        {
            Hut(list, x, z, hut, doorEast, log, slope);
        }

        return list;

        void Post(int x, int z, bool tall)
        {
            int point = ShapeCode.Pack(BlockShape.Pyramid, 0);
            if (tall || StableHashing.Unit($"look:post:{x}:{z}", seed) < TallPosts)
            {
                Put(list, x, 3, z, log, point);
            }
            else
            {
                Cut(list, x, 2, z, log, point);
            }
        }
    }

    private static void Hut(LookMask list, int x0, int z0, int size, bool doorEast, ushort log, ushort slope)
    {
        const int roof = 4;
        int last = size - 1, back = doorEast ? x0 : x0 + last, outside = doorEast ? x0 + size : x0 - 1;
        int behind = doorEast ? West : East, before = doorEast ? East : West;
        for (int n = 1; n < last; n++)
        {
            Cut(list, back, roof, z0 + n, log, Slope(Up, behind), slope);
            Put(list, outside, roof, z0 + n, slope, Slope(Up, before));
        }

        for (int n = 0; n < size; n++)
        {
            int x = x0 + n;
            Cut(list, x, roof, z0, log, x == back ? Corner(behind, South) : Slope(Up, South), slope);
            Cut(list, x, roof, z0 + last, log, x == back ? Corner(behind, North) : Slope(Up, North), slope);
        }

        // Braces and no posts: with a crate lying before the door, a post beside it would close the way round.
        Put(list, outside, roof - 1, z0 + 1, slope, Slope(Down, before));
        Put(list, outside, roof - 1, z0 + last - 1, slope, Slope(Down, before));
    }

    // ---------------------------------------------------------------- pioneer outpost

    /// <summary>
    /// One more course on the outpost's closed roof: a sloped rim all round, and behind it one group of small parts — two boxes joined by a
    /// pipe, an antenna on one and a vent on the other. The roof under it stays whole. Walls of loose earth carry a rim of stone, and the
    /// canopy over their door, which the rules give a harder wall, is of stone too.
    /// </summary>
    public static LookMask Outpost(long seed, ushort wall, GameContent content)
    {
        const int first = 1, last = 9, course = 5, door = 4;
        ushort Block(string key) => content.GetBlock(key)?.NumericId.Value ?? wall;
        var list = new LookMask();
        bool loose = !LookBlocks.For(content).Is(wall, LookBlocks.Material);
        ushort rim = loose ? Block("stone") : wall;
        for (int n = first; n <= last; n++)
        {
            foreach (var (side, line) in new[] { (South, first), (North, last) })
            {
                Put(list, n, course, line, rim, n == first ? Corner(West, side) : n == last ? Corner(East, side) : Slope(Up, side));
            }

            if (n > first && n < last)
            {
                Put(list, first, course, n, rim, Slope(Up, West));
                Put(list, last, course, n, rim, Slope(Up, East));
            }
        }

        for (int x = door - 1; loose && x <= door + 2; x++)
        {
            Put(list, x, course - 1, last + 1, rim, ShapeCode.WithShape(Slope(Up, North), (int)BlockShape.LowRamp));
        }

        const int row = last - 1; // right behind the rim over the door: farther back nobody on the ground would see it
        bool west = StableHashing.Index("look:parts", seed, 2) == 0;
        int from = west ? first + 2 : last - 2, step = west ? 1 : -1;
        ushort plating = Block("iron_wall");
        Put(list, from, course, row, plating);
        Put(list, from, course + 1, row, plating, ShapeCode.Pack(BlockShape.Antenna, 0));
        Put(list, from + step, course, row, plating, ShapeCode.Pack(BlockShape.PipeRun, 0));
        Put(list, from + (2 * step), course, row, plating, ShapeCode.Pack(BlockShape.PipeRun, 0));
        Put(list, from + (3 * step), course, row, plating);
        Put(list, from + (3 * step), course + 1, row, plating, ShapeCode.Pack(BlockShape.HullVent, 0));
        return list;
    }

    /// <summary>The form of a cell of the boat's upper course: the bow falls forward and the hull runs together toward it, the stern's
    /// corners are cut. What touches the water keeps its cube.</summary>
    public static int BoatForm(bool alongX, int across, int along, int length)
    {
        int ahead = alongX ? West : South, astern = ahead ^ 1, side = across == 0 ? (alongX ? South : West) : alongX ? North : East;
        return along == 0 ? Slope(Up, ahead)
            : across == 1 ? 0
            : along == 1 ? Slope(side, ahead)
            : along == length - 1 ? Slope(side, astern)
            : 0;
    }
}

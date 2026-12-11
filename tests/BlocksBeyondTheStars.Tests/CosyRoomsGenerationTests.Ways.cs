// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Room = (string Name, System.Collections.Generic.List<(int X, int Z)> Region, System.Collections.Generic.HashSet<(int X, int Z)> Reserved, int Clearance);

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The ways through a cosy room (#4341 review): a piece that blocks the way never cuts a room in two, and every level-1 bed,
/// crate, chair, terminal or station that could be walked up to still can — checked on the furnisher's own rooms, on narrow
/// corridors where one piece would cut the floor, and (<c>.WaysWorld</c>) on whole structures against their generation-53 twins.
/// </summary>
public sealed partial class CosyRoomsGenerationTests
{
    private static readonly (int X, int Z)[] Steps4 = { (0, 1), (1, 0), (0, -1), (-1, 0) };

    private static bool IsSolid(ushort b) => b != 0 && (Content.BlockById(new BlockId(b))?.Solid ?? true);

    /// <summary>Rooms where a single piece in the wrong cell cuts the floor in two: corridors one and two cells wide with a
    /// door lane at one end, and a room with a narrow neck.</summary>
    private static IEnumerable<Room> NarrowRooms()
    {
        static List<(int X, int Z)> Rect(int x0, int z0, int w, int l)
            => Enumerable.Range(x0, w).SelectMany(x => Enumerable.Range(z0, l).Select(z => (x, z))).ToList();

        yield return ("corridor6x2", Rect(0, 0, 6, 2), new HashSet<(int X, int Z)> { (0, 0), (0, 1) }, 3);
        yield return ("corridor9x2", Rect(0, 0, 9, 2), new HashSet<(int X, int Z)> { (0, 0), (0, 1) }, 3);
        yield return ("corridor8x3", Rect(0, 0, 8, 3), new HashSet<(int X, int Z)> { (0, 1) }, 3);
        yield return ("hall1x7", Rect(0, 0, 1, 7), new HashSet<(int X, int Z)> { (0, 0) }, 3);
        var neck = Rect(0, 0, 4, 4);
        neck.AddRange(Rect(4, 1, 2, 2));
        neck.AddRange(Rect(6, 0, 4, 4));
        yield return ("neck", neck, new HashSet<(int X, int Z)> { (0, 0), (1, 0) }, 3);
    }

    /// <summary>The floor cells a body cannot walk through after the writes: a piece at foot height that is solid and no
    /// floor plate or step (a carpet, a torch, a floor lamp are walked through).</summary>
    private static HashSet<(int X, int Z)> BlockedBy(IEnumerable<W> writes)
        => writes.Where(w => w.Y == FloorY && IsSolid(w.B) && !RoomFurnisher.WalkableAtFoot(w.Shape)).Select(w => (w.X, w.Z)).ToHashSet();

    /// <summary>The 4-connected parts of <paramref name="cells"/> without <paramref name="blocked"/>.</summary>
    private static Dictionary<(int X, int Z), int> Parts(IEnumerable<(int X, int Z)> cells, HashSet<(int X, int Z)> blocked)
    {
        var free = cells.Where(c => !blocked.Contains(c)).ToHashSet();
        var label = new Dictionary<(int X, int Z), int>();
        int next = 0;
        foreach (var start in free.OrderBy(c => c))
        {
            if (label.ContainsKey(start))
            {
                continue;
            }

            var queue = new Queue<(int X, int Z)>(new[] { start });
            label[start] = next;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var n in Steps4.Select(d => (c.X + d.X, c.Z + d.Z)).Where(n => free.Contains(n) && !label.ContainsKey(n)))
                {
                    label[n] = next;
                    queue.Enqueue(n);
                }
            }

            next++;
        }

        return label;
    }

    /// <summary>The first two cells that are connected in <paramref name="before"/> but apart in <paramref name="after"/>,
    /// or null when every way of before is still open.</summary>
    private static string? FirstCut<TCell>(Dictionary<TCell, int> before, Dictionary<TCell, int> after)
        where TCell : notnull
    {
        var seen = new Dictionary<int, (TCell Cell, int After)>();
        foreach (var (cell, b) in before)
        {
            if (!after.TryGetValue(cell, out int a))
            {
                continue;
            }

            if (!seen.TryGetValue(b, out var first))
            {
                seen[b] = (cell, a);
            }
            else if (first.After != a)
            {
                return $"{first.Cell} and {cell} were connected and are apart";
            }
        }

        return null;
    }

    /// <summary>The level-1 pieces somebody walks up to that had a free cell beside them and have none at level 2.</summary>
    private static IEnumerable<W> UnreachableUsedPieces(RoomFurnisher.Palette p, Room room, List<W> one, List<W> two)
    {
        var region = room.Region.ToHashSet();
        var blockedOne = BlockedBy(one);
        var blockedTwo = BlockedBy(two);
        bool Free((int X, int Z) c, HashSet<(int X, int Z)> blocked) => region.Contains(c) && !blocked.Contains(c);
        foreach (var w in one.Where(w => w.Y == FloorY && IsUsed(p, w)))
        {
            var beside = Steps4.Select(d => (w.X + d.X, w.Z + d.Z)).ToList();
            if (beside.Any(c => Free(c, blockedOne)) && !beside.Any(c => Free(c, blockedTwo)))
            {
                yield return w;
            }
        }
    }

    private static bool IsUsed(RoomFurnisher.Palette p, W w)
        => (w.B == p.ChairMaterial && Form(w) == (int)BlockShape.Chair)
            || (w.B != 0 && (w.B == p.Bed || w.B == p.Storage || w.B == p.Terminal || w.B == p.TerminalAlt || w.B == p.Workbench || w.B == p.Forge));

    private static void AssertNoWayCut(string name, RoomFurnisher.Palette cosy, Room room, List<W> one, List<W> two)
    {
        string? cut = FirstCut(Parts(room.Region, BlockedBy(one)), Parts(room.Region, BlockedBy(two)));
        Assert.True(cut is null, $"{name}: {cut}");
        var stuck = UnreachableUsedPieces(cosy, room, one, two).ToList();
        Assert.True(stuck.Count == 0, $"{name}: the {KeyOf(stuck.FirstOrDefault().B)} at ({stuck.FirstOrDefault().X},{stuck.FirstOrDefault().Z}) cannot be reached any more");
    }

    [Fact]
    public void TheCosyPieces_NeverCutAWayThroughTheRoom()
    {
        foreach (var (name, cosy, _, room, one, two) in Cases())
        {
            AssertNoWayCut(name, cosy, room, one, two);
        }
    }

    /// <summary>The review's case: a room two cells wide, where a shelf on one side and a shelf on the other, one cell
    /// further, would leave only a diagonal between the halves. Over many seeds, every role and palette, no corridor or neck
    /// is ever cut — and the extras still come (the rule moves them, it does not switch them off).</summary>
    [Fact]
    public void ANarrowRoom_IsNeverCut_AndStillGetsItsExtras()
    {
        int extras = 0;
        foreach (var (name, style, cosy) in CosyPalettes())
        {
            var classic = ClassicOf(style, cosy);
            foreach (var role in Roles())
            {
                foreach (var room in NarrowRooms())
                {
                    for (long seed = 0; seed < 24; seed++)
                    {
                        var one = Furnish(classic, role, room, seed);
                        var two = Furnish(cosy, role, room, seed);
                        AssertNoWayCut($"{name}/{role}/{room.Name}/{seed}", cosy, room, one, two);
                        extras += two.Count(w => ShapeCode.IsBitmapForm(Form(w)) || (w.B == cosy.Cushion && Form(w) == (int)BlockShape.Bench));
                    }
                }
            }
        }

        Assert.True(extras > 200, $"only {extras} extras in the narrow rooms");
    }

    /// <summary>A piece never stands in front of a fixture the caller names, never backs onto anything but a real wall, and
    /// a cell kept as level 1 left it stays exactly so.</summary>
    [Fact]
    public void TheSurroundings_DecideTheWalls_TheFixturesKeepTheirFront_AndAKeptCellStaysAsItWas()
    {
        var region = Enumerable.Range(0, 7).SelectMany(x => Enumerable.Range(0, 6).Select(z => (x, z))).ToList();
        var reserved = new HashSet<(int X, int Z)> { (3, 0), (3, 1) };
        // The −Z side is a counter (no wall), x = −1 a row of crates (fixtures), +X and +Z real walls.
        RoomFurnisher.Beside BesideAt(int x, int y, int z)
            => y != FloorY ? RoomFurnisher.Beside.Open
                : z < 0 ? RoomFurnisher.Beside.Other
                : x < 0 ? RoomFurnisher.Beside.Fixture
                : RoomFurnisher.Beside.Wall;
        int pieces = 0;
        foreach (var (name, style, cosy) in CosyPalettes())
        {
            var classic = ClassicOf(style, cosy);
            foreach (var role in Roles())
            {
                for (long seed = 0; seed < 12; seed++)
                {
                    var keep = new[] { (3, 3) };
                    var classicWrites = new List<W>();
                    var writes = new List<W>();
                    RoomFurnisher.Furnish((x, y, z, b, s, t, g) => classicWrites.Add(new W(x, y, z, b, s, t, g)), region, FloorY, 3,
                        classic, role, new HashSet<(int X, int Z)>(reserved), new Random((int)seed));
                    RoomFurnisher.Furnish((x, y, z, b, s, t, g) => writes.Add(new W(x, y, z, b, s, t, g)), region, FloorY, 3,
                        cosy, role, new HashSet<(int X, int Z)>(reserved), new Random((int)seed), BesideAt, keep);
                    string at = $"{name}/{role}/{seed}";
                    Assert.Equal(classicWrites.Where(w => (w.X, w.Z) == (3, 3)).Select(w => (w.Y, w.B != 0)), writes.Where(w => (w.X, w.Z) == (3, 3)).Select(w => (w.Y, w.B != 0)));
                    Assert.DoesNotContain(writes, w => w.X == 0 && IsCosyBlocker(cosy, w) && !classicWrites.Contains(w));
                    foreach (var w in writes.Where(w => IsBacked(cosy, w)))
                    {
                        var d = Back(w);
                        Assert.True(w.X + d.X >= 7 || w.Z + d.Z >= 6, $"{at}: the {(BlockShape)Form(w)} at ({w.X},{w.Z}) leans on ({w.X + d.X},{w.Z + d.Z}), no wall");
                        pieces++;
                    }
                }
            }
        }

        Assert.True(pieces > 50, $"only {pieces} pieces against the real walls");
    }

    /// <summary>A cosy piece a body cannot walk through: a seat, a stool, a bookcase, a planter, a shelf.</summary>
    private static bool IsCosyBlocker(RoomFurnisher.Palette cosy, W w)
        => w.Y == FloorY && (IsBacked(cosy, w) || Form(w) == (int)BlockShape.Stool);

    /// <summary>A cosy piece that turns its back to a wall.</summary>
    private static bool IsBacked(RoomFurnisher.Palette cosy, W w)
        => Form(w) is (int)BlockShape.Armchair or (int)BlockShape.SofaLeft or (int)BlockShape.SofaRight or (int)BlockShape.Bookcase
            or (int)BlockShape.Trough or (int)BlockShape.Shelf
            || (w.B == cosy.Cushion && Form(w) == (int)BlockShape.Bench);
}

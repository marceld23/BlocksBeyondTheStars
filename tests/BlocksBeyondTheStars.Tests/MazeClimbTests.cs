// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4813: the look opens no way over the wall of a labyrinth. The test walks and jumps on its own model, not on the one of
/// <see cref="RuinClimb"/>: a form is as high as its small cells say, a player enters a block at the lowest place of any of its four
/// sides and leaves it from its highest, jumps across a gap one wide, and needs two free cells over every top on the way. Who can jump
/// from where he stands to the height of the walls is over them, there the walk ends. Whatever is reached with the look was reached
/// without it, for every jump height from normal weight to the lightest world.
/// </summary>
public sealed class MazeClimbTests
{
    private static readonly double[] Jumps = { 1.25, 1.7, 2, 2.5, 3, 4, 5, 6.15 };

    private readonly ITestOutputHelper _output;

    public MazeClimbTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData("lb_maze_s", 1)]
    [InlineData("lb_maze_s", 2)]
    [InlineData("lb_maze_s", 3)]
    [InlineData("lb_maze_m", 1)]
    public void FallenLabyrinth_HasNoNewWayUp(string key, long seed)
        => NoNewWay(StructureLookRuinTests.Maze(key, seed, false), StructureLookRuinTests.Maze(key, seed, true));

    [Theory]
    [InlineData("lb_maze_s", 1)]
    [InlineData("lb_maze_s", 2)]
    [InlineData("lb_maze_s", 3)]
    [InlineData("lb_maze_m", 1)]
    public void FallenLabyrinth_IsHarderToClimbThanBefore(string key, long seed)
    {
        LookView Fallen(int revision)
        {
            StructureRuiner.Swap = _ => revision;
            try
            {
                return StructureLookRuinTests.Maze(key, seed, false);
            }
            finally
            {
                StructureRuiner.Swap = null;
            }
        }

        var (whole, before, now) = (Fallen(0), Fallen(2), Fallen(StructureRuiner.BiteRevision));
        int wall = WallTop(whole);
        foreach (double jump in Jumps)
        {
            HashSet<int> High(LookView v) => Reached(v, jump, wall).Where(i => StructureLookProof.CellOf(v.Grid, i).Y > MazeRuinGenerator.KeepRows).ToHashSet();
            var (first, was, after) = (High(whole), High(before), High(now));
            after.ExceptWith(first);
            _output.WriteLine($"{key} {seed} jump {jump}: {was.Except(first).Count()} high places more before, {after.Count} now");
            Assert.True(after.Count <= was.Except(first).Count() && (jump > 1.7 || after.Count == 0), $"jump {jump}: {after.Count} new high places");
        }
    }

    [Fact]
    public void StandingLabyrinth_HasNoWayUpAtAll()
    {
        LookView Build(bool look) => LookView.Of(StructureSources.Get("maze_ruin")!.Build(new StructureBuildRequest(TestContent.Shared, 4)
        {
            Params = new Dictionary<string, string> { ["size"] = "S" },
            Generation = WorldDescription.RefinedStructuresGeneration,
            Look = look,
        }), LookGround.Row(0));
        var after = Build(true);
        NoNewWay(Build(false), after);
        Assert.Equal(1, Reached(after, Jumps[^1], 99).Max(i => StructureLookProof.CellOf(after.Grid, i).Y) + 1);
    }

    /// <summary>The model finds a way when there is one: the same step, two high, is no way before and one after a cut that the guard
    /// would have forbidden.</summary>
    [Fact]
    public void Model_SeesASlopeAsAWayUp()
    {
        var grid = new VoxelGrid(5, 6, 3);
        for (int x = 0; x < 5; x++)
            for (int z = 0; z < 3; z++)
                for (int y = 0; y <= (x < 2 ? 0 : 2); y++)
                {
                    grid.Set(x, y, z, 1);
                }

        LookView View() => new(grid, Array.Empty<SettlementMarker>(), LookGround.Row(0));
        Assert.DoesNotContain(grid.Index(2, 2, 1), Reached(View(), 1.25, 99));
        Assert.False(new RuinClimb(grid, LookGround.Row(0), 9).MayLower(grid.Index(2, 2, 1)));
        grid.Shapes[grid.Index(2, 2, 1)] = HullEdgeForms.Slope(HullEdgeForms.Sides[0], HullEdgeForms.Sides[3]);
        Assert.Contains(grid.Index(2, 2, 1), Reached(View(), 1.25, 99));
        Assert.Contains(grid.Index(4, 2, 1), Reached(View(), 1.25, 99));
    }

    private void NoNewWay(LookView before, LookView after)
    {
        int wall = WallTop(before);
        foreach (double jump in Jumps)
        {
            var (was, now) = (Reached(before, jump, wall + 1), Reached(after, jump, wall)); // a perch the look lowers may have been over the walls
            int top = was.Max(i => StructureLookProof.CellOf(before.Grid, i).Y);
            _output.WriteLine($"jump {jump}: {was.Count} tops before, {now.Count} after, the highest in row {top}");
            now.ExceptWith(was);
            Assert.True(now.Count == 0, $"jump {jump}: a new way up to " + string.Join(", ", now.Take(5).Select(i => StructureLookProof.CellOf(after.Grid, i))));
        }
    }

    /// <summary>How high one stands on the highest wall: the band of carved stone runs under every top, a head of it is a pillar.</summary>
    private static int WallTop(LookView maze)
    {
        var g = maze.Grid;
        var content = TestContent.Shared;
        int band = Enumerable.Range(0, g.Blocks.Length).Where(i => content.BlockById(new(g.Blocks[i]))?.Key is "maze_stone_carved" or "carved_obsidian")
            .GroupBy(i => StructureLookProof.CellOf(g, i).Y).OrderByDescending(r => r.Count()).First().Key;
        return band + 3 + 1 + 1; // the band lies three rows under the height the walls keep to, give or take one
    }

    /// <summary>The blocks a player gets to stand on from the floor before he is over the walls.</summary>
    private static HashSet<int> Reached(LookView v, double jump, int wall)
    {
        var g = v.Grid;
        var tops = TopsOf(g);
        var reached = new bool[g.Blocks.Length];
        var open = new Queue<(int X, int Z, Top Top)>();
        for (int column = 0; column < tops.Length; column++)
        {
            foreach (var top in tops[column].Where(top => top.Y <= v.Ground.FloorAt(column / g.L, column % g.L)))
            {
                reached[top.Cell] = true;
                open.Enqueue((column / g.L, column % g.L, top));
            }
        }

        while (open.Count > 0)
        {
            var (x, z, from) = open.Dequeue();
            foreach (var (dx, dz) in from.High + jump >= wall ? Array.Empty<(int, int)>() : Ways)
            {
                if (x + dx < 0 || x + dx >= g.W || z + dz < 0 || z + dz >= g.L)
                {
                    continue;
                }

                foreach (var to in tops[((x + dx) * g.L) + z + dz])
                {
                    if (!reached[to.Cell] && to.Low <= from.High + jump && Clear(g, (x, from.Y, z), dx, dz, to.Y))
                    {
                        reached[to.Cell] = true;
                        open.Enqueue((x + dx, z + dz, to));
                    }
                }
            }
        }

        return Enumerable.Range(0, reached.Length).Where(i => reached[i]).ToHashSet();
    }

    /// <summary>A block with room for a player on it: how high one gets onto it at the lowest side, and how high one stands.</summary>
    private readonly record struct Top(int Cell, int Y, double Low, double High);

    private static List<Top>[] TopsOf(VoxelGrid g)
    {
        var heights = new Dictionary<int, (double Low, double High)>();
        var tops = new List<Top>[g.W * g.L];
        for (int column = 0; column < tops.Length; column++)
        {
            var (x, z) = (column / g.L, column % g.L);
            tops[column] = new List<Top>();
            for (int y = 0; y < g.H; y++)
            {
                if (g.Solid(x, y, z) && !g.Solid(x, y + 1, z) && !g.Solid(x, y + 2, z))
                {
                    int cell = g.Index(x, y, z), shape = StructureLookProof.ShapeOf(g, cell);
                    if (!heights.TryGetValue(shape, out var h))
                    {
                        heights[shape] = h = Heights(shape);
                    }

                    tops[column].Add(new Top(cell, y, y + h.Low, y + h.High));
                }
            }
        }

        return tops;
    }

    private static readonly (int X, int Z)[] Ways =
        (from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) where (x, z) != (0, 0) && (x * x) + (z * z) <= 4 select (x, z)).ToArray();

    /// <summary>Whether the air over both tops and over the gap between them is free up to the higher one.</summary>
    private static bool Clear(VoxelGrid g, (int X, int Y, int Z) from, int dx, int dz, int y)
    {
        int top = Math.Max(from.Y, y);
        return Free(g, from.X, from.Z, from.Y, top) && Free(g, from.X + dx, from.Z + dz, y, top)
            && (Math.Abs(dx) + Math.Abs(dz) == 1 || Free(g, from.X + (dx / 2), from.Z + (dz / 2), top, top));
    }

    private static bool Free(VoxelGrid g, int x, int z, int above, int top)
    {
        for (int row = above + 1; row <= top + 2; row++)
        {
            if (g.Solid(x, row, z))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The lowest place at the four sides of a form's top and its highest place.</summary>
    private static (double Low, double High) Heights(int shape)
    {
        const int N = StructureLookForms.N;
        bool[] cells = StructureLookForms.Of(shape);
        double low = 1, high = 0;
        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                double top = Enumerable.Range(0, N).Where(y => cells[(((x * N) + y) * N) + z]).Select(y => (y + 1.0) / N).DefaultIfEmpty(0).Max();
                high = Math.Max(high, top);
                low = x is 0 or N - 1 || z is 0 or N - 1 ? Math.Min(low, top) : low;
            }

        return (low, high);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity-free samplers of a chunk-mesher build (#4298) on hand-built scenes: the ambient-occlusion probe window
/// (<see cref="OccluderWindow"/>), the face-corner probe table (<see cref="FaceCorners"/>) and the water rules
/// (<see cref="WaterCells"/>). The meshed result of all three is pinned by the Unity EditMode goldens; these tests pin the
/// rules each one carries on its own.
/// </summary>
public sealed class MeshBuildSamplerTests
{
    private static readonly BlockId Stone = new BlockId(1);
    private static readonly BlockId Water = new BlockId(2);
    private static readonly BlockId Reed = new BlockId(3);
    private static readonly BlockId Glass = new BlockId(4);

    private sealed class Scene
    {
        public readonly Dictionary<(int, int, int), BlockId> Cells = new Dictionary<(int, int, int), BlockId>();
        public int Reads;

        public BlockId Block(int x, int y, int z)
        {
            Reads++;
            return Cells.TryGetValue((x, y, z), out var b) ? b : BlockId.Air;
        }

        public void Fill(int x0, int x1, int y, int z0, int z1, BlockId id)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    Cells[(x, y, z)] = id;
                }
            }
        }
    }

    private static bool Occludes(BlockId b) => b.Value == Stone.Value;

    private static bool Passable(BlockId b) => b.Value == Reed.Value;

    private static bool Prop(BlockId b) => b.Value == Reed.Value;

    [Fact]
    public void OccluderWindow_AnswersFromTheWorldAndAsksEachCellOnce()
    {
        var scene = new Scene();
        scene.Cells[(3, 4, 5)] = Stone;
        scene.Cells[(4, 4, 5)] = Glass;
        var window = new OccluderWindow(WorldConstants.ChunkSize);
        window.Begin(scene.Block, Occludes, 0, 0, 0);

        Assert.True(window.IsOccluder(3, 4, 5));
        Assert.False(window.IsOccluder(4, 4, 5));
        Assert.False(window.IsOccluder(-2, 17, 6)); // the window's far corners
        int reads = scene.Reads;
        Assert.True(window.IsOccluder(3, 4, 5));
        Assert.False(window.IsOccluder(-2, 17, 6));
        Assert.Equal(reads, scene.Reads);
    }

    [Fact]
    public void OccluderWindow_ForgetsTheLastBuildOnBegin_AndAnswersOutsideUncached()
    {
        var scene = new Scene();
        scene.Cells[(1, 1, 1)] = Stone;
        var window = new OccluderWindow(WorldConstants.ChunkSize);
        window.Begin(scene.Block, Occludes, 0, 0, 0);
        Assert.True(window.IsOccluder(1, 1, 1));

        scene.Cells.Remove((1, 1, 1));
        window.Begin(scene.Block, Occludes, 0, 0, 0);
        Assert.False(window.IsOccluder(1, 1, 1));

        scene.Cells[(40, 1, 1)] = Stone; // outside the window: computed every time
        Assert.True(window.IsOccluder(40, 1, 1));
        scene.Cells.Remove((40, 1, 1));
        Assert.False(window.IsOccluder(40, 1, 1));
    }

    [Fact]
    public void FaceCorners_ProbeOneStepAlongEachInPlaneAxis_TowardTheCornersOwnSide()
    {
        for (int f = 0; f < 6; f++)
        {
            var n = FaceCorners.NormalOf(f);
            var seen = new HashSet<(int, int, int, int, int, int)>();
            for (int i = 0; i < 4; i++)
            {
                var p = FaceCorners.Probe(f, i);
                var c = FaceCorners.CornerOf(f, i);
                // each probe is a unit step on one axis, never along the normal, and the two are on different axes
                Assert.Equal(1, System.Math.Abs(p.E1X) + System.Math.Abs(p.E1Y) + System.Math.Abs(p.E1Z));
                Assert.Equal(1, System.Math.Abs(p.E2X) + System.Math.Abs(p.E2Y) + System.Math.Abs(p.E2Z));
                Assert.Equal(0, (p.E1X * n.X) + (p.E1Y * n.Y) + (p.E1Z * n.Z));
                Assert.Equal(0, (p.E2X * n.X) + (p.E2Y * n.Y) + (p.E2Z * n.Z));
                Assert.Equal(0, (p.E1X * p.E2X) + (p.E1Y * p.E2Y) + (p.E1Z * p.E2Z));
                // the step points toward the corner: +1 where the corner's coordinate is 1, -1 where it is 0
                AssertTowardCorner(p.E1X + p.E2X, c.X, n.X);
                AssertTowardCorner(p.E1Y + p.E2Y, c.Y, n.Y);
                AssertTowardCorner(p.E1Z + p.E2Z, c.Z, n.Z);
                seen.Add((p.E1X, p.E1Y, p.E1Z, p.E2X, p.E2Y, p.E2Z));
            }

            Assert.Equal(4, seen.Count); // the four corners probe four different diagonals
        }
    }

    private static void AssertTowardCorner(int step, int corner, int normal)
    {
        if (normal == 0)
        {
            Assert.Equal(corner > 0 ? 1 : -1, step);
        }
        else
        {
            Assert.Equal(0, step);
        }
    }

    [Fact]
    public void FaceCorners_FaceQuadOrder_IsTheMeshersOwn()
    {
        // +Y: (0,1,0) (0,1,1) (1,1,1) (1,1,0) — the order the fluid tops' corner light follows too
        Assert.Equal((0, 1, 0), FaceCorners.CornerOf(0, 0));
        Assert.Equal((0, 1, 1), FaceCorners.CornerOf(0, 1));
        Assert.Equal((1, 1, 1), FaceCorners.CornerOf(0, 2));
        Assert.Equal((1, 1, 0), FaceCorners.CornerOf(0, 3));
        Assert.Equal((0, 0, 0), FaceCorners.CornerOf(5, 0)); // −Z starts at the origin
        for (int f = 0; f < 6; f++)
        {
            var n = FaceCorners.NormalOf(f);
            for (int i = 0; i < 4; i++)
            {
                var c = FaceCorners.CornerOf(f, i);
                // every corner lies on the face's own side of the cell
                if (n.X != 0) Assert.Equal(n.X > 0 ? 1 : 0, c.X);
                if (n.Y != 0) Assert.Equal(n.Y > 0 ? 1 : 0, c.Y);
                if (n.Z != 0) Assert.Equal(n.Z > 0 ? 1 : 0, c.Z);
            }
        }
    }

    [Theory]
    [InlineData(false, false, false, 3)]
    [InlineData(false, false, true, 2)]
    [InlineData(true, false, false, 2)]
    [InlineData(true, false, true, 1)]
    [InlineData(true, true, false, 0)] // two touching side blocks close the corner
    [InlineData(true, true, true, 0)]
    public void FaceCorners_OpenLevel_IsTheClassicVoxelRule(bool side1, bool side2, bool diagonal, int expected)
        => Assert.Equal(expected, FaceCorners.OpenLevel(side1, side2, diagonal));

    private static WaterCells Pond(Scene scene, System.Func<int, int, int, bool>? loaded = null)
    {
        var cells = new WaterCells();
        cells.Begin(scene.Block, loaded, Passable, Prop, Water);
        return cells;
    }

    [Fact]
    public void WaterCells_AReedTheWaterSurrounds_IsWet_AndCarriesTheWaterOn()
    {
        var scene = new Scene();
        scene.Fill(0, 4, 0, 0, 4, Stone);
        scene.Fill(0, 4, 1, 0, 4, Water);
        scene.Cells[(2, 1, 2)] = Reed;
        scene.Cells[(9, 1, 9)] = Reed; // a reed on dry land
        var cells = Pond(scene);

        Assert.True(cells.WetProp(2, 1, 2));
        Assert.True(cells.WaterContinues(2, 1, 2));
        Assert.False(cells.OpenForWater(2, 1, 2)); // the water hides its face toward a wet reed
        Assert.False(cells.WetProp(9, 1, 9));
        Assert.True(cells.OpenForWater(9, 1, 9)); // …and shows it toward a dry one (the bank)
        Assert.False(cells.WetProp(1, 1, 1)); // water is no prop
        Assert.True(cells.WaterContinues(1, 1, 1));
    }

    [Fact]
    public void WaterCells_AirOnlyOpensWaterWhereTheClientHoldsTheCell()
    {
        var scene = new Scene();
        var cells = Pond(scene, (x, y, z) => x < 8);
        Assert.True(cells.OpenForWater(3, 5, 3));
        Assert.False(cells.OpenForWater(9, 5, 3)); // #987: not streamed is not open air
        Assert.True(cells.Loaded(7, 0, 0));
        Assert.False(cells.Loaded(8, 0, 0));
        Assert.True(Pond(scene).Loaded(99, 0, 0)); // no loaded rule: everything is held
    }

    [Fact]
    public void WaterCells_CornerSums_ShoreFoamsAndAReedIsPartOfTheBody()
    {
        var scene = new Scene();
        scene.Fill(0, 9, 0, 0, 9, Stone);
        scene.Fill(2, 7, 1, 2, 7, Water);
        var cells = Pond(scene);

        // A corner in the middle of the pond: four surface cells, no shore share.
        cells.CornerSums(Water, 5, 1, 5, out float open, out float foam, out _, out _);
        var mid = WaterSurface.Classify(scene.Block, Water, 4, 1, 4, cells.LoadedFn, cells.PassableFn);
        Assert.True(open >= 0f && foam >= 0f);
        Assert.Equal(mid.Open, Pond(scene).Surface(Water, 4, 1, 4).Open);

        // The pond's corner at (2, 2): one surface cell, three bank cells = three full shares of foam on top of its own.
        cells.CornerSums(Water, 2, 1, 2, out _, out float cornerFoam, out _, out _);
        Assert.True(cornerFoam >= 3f);

        // A reed standing in the bank cell next to the corner is part of the body: it adds no shore foam.
        scene.Cells[(1, 1, 1)] = Reed;
        var withReed = Pond(scene);
        withReed.CornerSums(Water, 2, 1, 2, out _, out float reedFoam, out _, out _);
        Assert.Equal(cornerFoam - 1f, reedFoam, 4);
    }
}

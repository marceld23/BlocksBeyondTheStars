// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The far hills in block-like steps (desktop Medium and High): flat tops and upright sides instead of one smooth slope,
/// never higher or lower than the height field they stand for; floating islands get a belly inside their own height.
/// </summary>
public sealed class FarTerrainStepsTests
{
    private const long Seed = 424242;
    private const int Circumference = 6000;
    private const int Cells = 16;      // cells per side of a near patch
    private const float CellSize = 8f; // blocks per cell of a near patch
    private const int Columns = Cells * FarPatchBuilder.ColumnsPerCell;
    private const float ColumnSize = CellSize / FarPatchBuilder.ColumnsPerCell;
    private const uint Grey = 0xFF808080u;
    private static readonly GameContent Content = TestContent.Shared;

    private static FarTerrainSource Source(string planet) => FarTerrainSource.Create(Content, Seed, new FarTerrainWorldInfo
    {
        WorldId = 1,
        LocationId = "sys0-p1",
        PlanetType = planet,
        Circumference = Circumference,
        TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
    })!;

    private static FarPatchGeometry Build(FarTerrainSource source, FarPatchKey key, bool stepped, FarTreePlan? trees = null)
    {
        var overlay = new FarTerrainOverlay();
        overlay.Reset(Circumference);
        return new FarPatchBuilder(key, 512, source).BuildGeometry(overlay, (s, e, t) => Grey, trees, stepped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SteppedHills_HaveOnlyFlatTopsAndUprightSides(int level)
    {
        var geo = Build(Source("rocky"), new FarPatchKey(level, 2, 1), stepped: true);

        Assert.True(geo.Stepped);
        Assert.True(geo.GridVertexCount > 0);
        Assert.All(geo.Indices, i => Assert.InRange(i, 0, geo.VertexCount - 1));
        for (int v = 0; v < geo.GridVertexCount; v++)
        {
            float x = Math.Abs(geo.Normals[v * 3]), y = geo.Normals[(v * 3) + 1], z = Math.Abs(geo.Normals[(v * 3) + 2]);
            Assert.True(y == 1f || (y == 0f && x + z == 1f), $"vertex {v}: ({x}, {y}, {z})");
        }
    }

    [Fact]
    public void ASteppedTop_StaysBetweenItsCellsCorners_AndFlatGroundKeepsItsHeight()
    {
        var source = Source("rocky");
        for (int px = 0; px < 4; px++)
        {
            var key = new FarPatchKey(0, px, 0);
            var smooth = Build(source, key, stepped: false);
            var stepped = Build(source, key, stepped: true);
            var tops = 0;
            for (int v = 0; v < stepped.GridVertexCount; v += 4)
            {
                if (stepped.Normals[(v * 3) + 1] != 1f)
                {
                    continue;
                }

                tops++;
                var (low, high) = CornerHeights(smooth, stepped, v);
                Assert.InRange(stepped.Positions[(v * 3) + 1], low - 0.001f, high + 0.001f);
            }

            Assert.True(tops >= Cells * Cells, $"every cell has a top ({tops})");
        }
    }

    /// <summary>The lowest and the highest corner of the height field's cell in which the top that starts at vertex
    /// <paramref name="v"/> lies.</summary>
    private static (float Low, float High) CornerHeights(FarPatchGeometry smooth, FarPatchGeometry stepped, int v)
    {
        float minX = float.MaxValue, minZ = float.MaxValue;
        for (int k = 0; k < 4; k++)
        {
            minX = Math.Min(minX, stepped.Positions[(v + k) * 3]);
            minZ = Math.Min(minZ, stepped.Positions[((v + k) * 3) + 2]);
        }

        int i = (int)(minX / CellSize), j = (int)(minZ / CellSize);
        float low = float.MaxValue, high = float.MinValue;
        for (int k = 0; k < 4; k++)
        {
            float y = smooth.Positions[((((j + (k >> 1)) * (Cells + 1)) + i + (k & 1)) * 3) + 1];
            low = Math.Min(low, y);
            high = Math.Max(high, y);
        }

        return (low, high);
    }

    /// <summary>Wherever two columns of a patch differ in height, an upright side reaches from the lower top to the higher one:
    /// there is no gap to look through.</summary>
    [Fact]
    public void BetweenTwoSteps_ASideClosesTheWholeGap()
    {
        var source = Source("rocky");
        int steps = 0;
        for (int px = -2; px < 2; px++)
        {
            var geo = Build(source, new FarPatchKey(0, px, -1), stepped: true);
            var tops = ColumnTops(geo);
            var sides = Sides(geo);
            for (int z = 0; z < Columns; z++)
                for (int x = 0; x < Columns; x++)
                {
                    if (x + 1 < Columns && tops[At(x, z)] != tops[At(x + 1, z)])
                    {
                        AssertClosed(sides, (true, x + 1, z), tops[At(x, z)], tops[At(x + 1, z)]);
                        steps++;
                    }

                    if (z + 1 < Columns && tops[At(x, z)] != tops[At(x, z + 1)])
                    {
                        AssertClosed(sides, (false, z + 1, x), tops[At(x, z)], tops[At(x, z + 1)]);
                        steps++;
                    }
                }
        }

        Assert.True(steps > 0, "the rocky hills must have steps");
    }

    /// <summary>Snow is one block deep: a far step is white, but the higher a side, the more of it shows the rock. White from
    /// top to foot, the snowy mountains stood as pale slabs on the horizon.</summary>
    [Fact]
    public void AHighSideUnderSnow_ShowsTheRock_AndAStepStaysWhite()
    {
        const uint White = 0x00FFFFFFu;
        var source = Source("boreal"); // cold enough for snow on nearly all of its land
        ushort snow = Content.GetBlock("snow")!.NumericId.Value;
        var overlay = new FarTerrainOverlay();
        overlay.Reset(Circumference);
        int steps = 0, cliffs = 0;
        for (int p = 0; p < 256 && (steps == 0 || cliffs == 0); p++)
        {
            var key = new FarPatchKey(0, p % 16, (p / 16) - 8);
            var geo = new FarPatchBuilder(key, 512, source).BuildGeometry(overlay, (s, e, t) => s.Block == snow ? White : 0u, null, stepped: true);
            for (int v = 0; v < geo.GridVertexCount; v += 4)
            {
                var (min, max) = Quad(geo, v);
                bool atTheBorder = min.X == max.X ? min.X % (Cells * CellSize) == 0f : min.Z % (Cells * CellSize) == 0f; // with a skirt under it
                if (geo.Normals[(v * 3) + 1] != 0f || atTheBorder || geo.Colors[v] == 0u)
                {
                    continue;
                }

                float drop = max.Y - min.Y, step = FarPatchBuilder.StepHeight(0);
                float white = 255f * 0.74f * Math.Min(1f, step / drop);
                Assert.InRange(geo.Colors[v] & 0xFF, white - 1.6f, white + 1.6f);
                steps += drop <= step ? 1 : 0;
                cliffs += drop > step ? 1 : 0;
            }
        }

        Assert.True(steps > 0 && cliffs > 0, $"a cold world with hills has both: {steps} steps, {cliffs} cliffs");
    }

    /// <summary>Two patches that meet, one of them on the negative side of the origin, know the same columns along their seam: the
    /// walls of both end equally deep under the lower of the two tops.</summary>
    [Fact]
    public void TwoPatchesThatMeet_CloseTheirSeam()
    {
        var source = Source("rocky");
        int steps = 0;
        for (int pz = -4; pz < 4; pz++)
        {
            var west = Build(source, new FarPatchKey(0, -1, pz), stepped: true);
            var east = Build(source, new FarPatchKey(0, 0, pz), stepped: true);
            var westTops = ColumnTops(west);
            var eastTops = ColumnTops(east);
            var westSides = Sides(west);
            var eastSides = Sides(east);
            for (int z = 0; z < Columns; z++)
            {
                float a = westTops[At(Columns - 1, z)], b = eastTops[At(0, z)];
                var wall = westSides[(true, Columns, z)];
                var opposite = eastSides[(true, 0, z)];
                Assert.Equal(wall.Low, opposite.Low, 3);
                Assert.True(wall.Low < Math.Min(a, b), $"the seam is open at patch row {pz}, column {z}");
                Assert.Equal(a, wall.High, 3);
                Assert.Equal(b, opposite.High, 3);
                steps += a != b ? 1 : 0;
            }
        }

        Assert.True(steps > 0, "the rocky hills must have steps along the seam");
    }

    private static int At(int x, int z) => (z * Columns) + x;

    private static void AssertClosed(Dictionary<(bool AcrossX, int Line, int Along), (float Low, float High)> sides,
        (bool AcrossX, int Line, int Along) at, float top, float next)
    {
        Assert.True(sides.TryGetValue(at, out var side), $"no side at {at} between {top} and {next}");
        Assert.Equal(Math.Min(top, next), side.Low, 3);
        Assert.Equal(Math.Max(top, next), side.High, 3);
    }

    /// <summary>The height of every column of a near patch, read from the flat tops (one per cell where it is level).</summary>
    private static float[] ColumnTops(FarPatchGeometry geo)
    {
        var tops = new float[Columns * Columns];
        Array.Fill(tops, float.NaN);
        for (int v = 0; v < geo.GridVertexCount; v += 4)
        {
            if (geo.Normals[(v * 3) + 1] != 1f)
            {
                continue;
            }

            var (min, max) = Quad(geo, v);
            for (int z = Column(min.Z); z < Column(max.Z); z++)
                for (int x = Column(min.X); x < Column(max.X); x++)
                {
                    tops[At(x, z)] = min.Y;
                }
        }

        Assert.DoesNotContain(tops, float.IsNaN);
        return tops;
    }

    /// <summary>The upright sides of a near patch by their place: across x or z, the grid line they stand on, the column along it.</summary>
    private static Dictionary<(bool AcrossX, int Line, int Along), (float Low, float High)> Sides(FarPatchGeometry geo)
    {
        var sides = new Dictionary<(bool AcrossX, int Line, int Along), (float Low, float High)>();
        for (int v = 0; v < geo.GridVertexCount; v += 4)
        {
            if (geo.Normals[(v * 3) + 1] != 0f)
            {
                continue;
            }

            var (min, max) = Quad(geo, v);
            bool acrossX = geo.Normals[v * 3] != 0f;
            sides.Add((acrossX, Column(acrossX ? min.X : min.Z), Column(acrossX ? min.Z : min.X)), (min.Y, max.Y));
        }

        return sides;
    }

    private static int Column(float position) => (int)Math.Round(position / ColumnSize);

    private static ((float X, float Y, float Z) Min, (float X, float Y, float Z) Max) Quad(FarPatchGeometry geo, int first)
    {
        float Low(int axis) => Enumerable.Range(first, 4).Min(v => geo.Positions[(v * 3) + axis]);
        float High(int axis) => Enumerable.Range(first, 4).Max(v => geo.Positions[(v * 3) + axis]);
        return ((Low(0), Low(1), Low(2)), (High(0), High(1), High(2)));
    }

    /// <summary>A frame budget is checked between two points, so one call samples one of them.</summary>
    [Fact]
    public void APatch_IsSampledPointByPoint()
    {
        var builder = new FarPatchBuilder(new FarPatchKey(0, 1, 1), 512, Source("rocky"));
        int points = 0;
        while (!builder.Sampled)
        {
            builder.SamplePoint();
            points++;
        }

        Assert.Equal((Cells + 3) * (Cells + 3), points); // the corners of the cells and a border of one point
    }

    [Fact]
    public void ASteppedIsland_HangsInsideItsOwnHeight()
    {
        var source = Source("skylands");
        var key = PatchWithAThickIsland(source);
        var slab = Build(source, key, stepped: false);
        var hanging = Build(source, key, stepped: true);

        var (slabLow, slabHigh) = HeightRange(slab);
        var (low, high) = HeightRange(hanging);
        Assert.Equal(slabLow, low, 3);
        Assert.Equal(slabHigh, high, 3);
        Assert.True(
            hanging.TreeVertexStart - hanging.GridVertexCount > slab.TreeVertexStart - slab.GridVertexCount,
            "the belly adds faces to the slab");
    }

    private static FarPatchKey PatchWithAThickIsland(FarTerrainSource source)
    {
        var floats = new FarFloat[FarTerrainSource.MaxFloats];
        for (int x = 0; x < 3000; x += 8)
            for (int z = -1024; z < 1024; z += 8)
            {
                source.Sample(x, z, detail: true, floats, out int count);
                for (int k = 0; k < count; k++)
                {
                    if (floats[k].Kind == FarFloatKind.Solid && floats[k].Top - floats[k].Bottom >= 6)
                    {
                        return new FarPatchKey(0, x / 128, (int)Math.Floor(z / 128.0));
                    }
                }
            }

        throw new InvalidOperationException("a sky world without a thick floating island in the scanned area");
    }

    /// <summary>The lowest and the highest vertex of what floats over the patch.</summary>
    private static (float Low, float High) HeightRange(FarPatchGeometry geo)
    {
        float low = float.MaxValue, high = float.MinValue;
        for (int v = geo.GridVertexCount; v < geo.TreeVertexStart; v++)
        {
            low = Math.Min(low, geo.Positions[(v * 3) + 1]);
            high = Math.Max(high, geo.Positions[(v * 3) + 1]);
        }

        return (low, high);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Trees_StandBehindTheirMark_SoTheShaderTintsThemAlone(bool umbrellas)
    {
        var source = Source("rocky");
        int grown = 0;
        float standOut = 0f, size = Cells * CellSize;
        for (int px = 0; px < 6; px++)
        {
            var key = new FarPatchKey(0, px, 0);
            var ground = new HashSet<ushort>();
            for (int x = 0; x < 128; x += 8)
                for (int z = 0; z < 128; z += 8)
                {
                    ground.Add(source.Sample(key.OriginX + x, key.OriginZ + z, detail: true).Block);
                }

            var bare = Build(source, key, stepped: true);
            var wooded = Build(source, key, stepped: true, new FarTreePlan(1.0, ground, 0x0030A040u, 0x00203040u, 7, umbrellas));
            Assert.Equal(bare.VertexCount, bare.TreeVertexStart);
            Assert.Equal(bare.VertexCount, wooded.TreeVertexStart);
            Assert.All(wooded.Indices, i => Assert.InRange(i, 0, wooded.VertexCount - 1));
            grown += wooded.VertexCount - wooded.TreeVertexStart;
            for (int v = wooded.TreeVertexStart; v < wooded.VertexCount; v++)
            {
                Assert.InRange(wooded.Positions[v * 3], -wooded.Overhang, size + wooded.Overhang);
                Assert.InRange(wooded.Positions[(v * 3) + 2], -wooded.Overhang, size + wooded.Overhang);
            }

            standOut = Math.Max(standOut, wooded.Overhang);
        }

        Assert.True(grown > 0, "trees grow where the plan names the ground");
        Assert.True(standOut > 1f, $"a crown at the edge stands out over the patch, and the bounds must know it ({standOut})");
    }

    /// <summary>On a mushroom world the giant mushrooms stand on the mycelium that covers it, in both levels.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AMushroomWorld_GrowsItsTreesOnMycelium(int level)
    {
        var fungal = Content.GetPlanet("fungal")!;
        Assert.True(FarTreePlan.IsMushroomWorld(fungal));
        Assert.Contains("mycelium", FarTreePlan.GroundKeys(fungal));
        Assert.DoesNotContain("mycelium", FarTreePlan.GroundKeys(Content.GetPlanet("rocky")!));

        var source = Source("fungal");
        var plan = new FarTreePlan(1.0, new[] { Content.GetBlock("mycelium")!.NumericId.Value }, 0x0030A040u, 0x00203040u, 7, umbrellas: true);
        int grown = 0;
        for (int px = 0; px < 6; px++)
        {
            var geo = Build(source, new FarPatchKey(level, px, 0), stepped: true, plan);
            grown += geo.VertexCount - geo.TreeVertexStart;
        }

        Assert.True(grown > 0, "mushrooms stand on the mycelium");
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4891: a ship that stands in the world as blocks gets the bells of the same ship in flight, however it lies and wherever
/// the chunk borders run.</summary>
public sealed class StandingEnginesTests
{
    private static readonly ushort Nozzle = HullDetailPlanTests.Id("engine_nozzle"), Wall = HullDetailPlanTests.Id("iron_wall");

    public static TheoryData<string> Layouts() => HullDetailPlanTests.Layouts();

    /// <summary>The blocks of a small world: what stands in a cell, and its form.</summary>
    private sealed class Blocks : Dictionary<Vector3i, (ushort Block, int Shape)>
    {
        public int SideAt(int x, int y, int z)
            => TryGetValue(new Vector3i(x, y, z), out var c) && c.Block == Nozzle ? CubeFacing.FrontOf(c.Shape) : -1;

        public bool Blocked(int x, int y, int z) => ContainsKey(new Vector3i(x, y, z));

        /// <summary>The bells as the mesher draws them: each chunk looks at its own engine blocks and draws the engines whose lowest
        /// block lies in it. Per bell the cells it stands on, sorted.</summary>
        public List<(int Face, string Cells)> BellsByChunk()
        {
            var bells = new List<(int Face, string Cells)>();
            foreach (var chunk in Keys.GroupBy(ChunkOf))
            {
                var seen = new HashSet<Vector3i>();
                foreach (var cell in chunk.Where(c => SideAt(c.X, c.Y, c.Z) >= 0))
                {
                    if (seen.Contains(cell) || !StandingEngines.TryFind(cell, SideAt, Blocked, seen, out var bell, out var frame)
                        || ChunkOf(frame.Cell(bell.Anchor)) != chunk.Key)
                    {
                        continue;
                    }

                    var f = frame;
                    var b = bell;
                    bells.Add((frame.Face, Join(from i in Enumerable.Range(0, b.W)
                                                from j in Enumerable.Range(0, b.H)
                                                select f.Cell(new Vector3i(b.X + i, b.Y + j, b.Z)))));
                }
            }

            return bells.OrderBy(b => b.Cells, StringComparer.Ordinal).ToList();
        }

        private static Vector3i ChunkOf(Vector3i c)
            => new(WorldConstants.WorldToChunk(c.X), WorldConstants.WorldToChunk(c.Y), WorldConstants.WorldToChunk(c.Z));
    }

    private static string Join(IEnumerable<Vector3i> cells)
        => string.Join(" ", cells.OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Z).Select(c => $"{c.X},{c.Y},{c.Z}"));

    [Theory]
    [MemberData(nameof(Layouts))]
    public void EveryShip_HasTheBellsItFliesWith_HoweverItLies_AndWhereverTheChunksMeet(string layout)
    {
        var ship = HullDetailPlanTests.Ship(layout, trimmed: true);
        var flying = HullDetailPlan.Build(ship, TestContent.Shared, new HullDetailOptions { Level = HullDetailLevel.High }).Bells.ToList();
        Assert.NotEmpty(flying);
        int minX = ship.Min(c => c.X), minY = ship.Min(c => c.Y), minZ = ship.Min(c => c.Z);
        for (int turns = 0; turns < 4; turns++)
        {
            // Turned the way the generator turns a giant wreck with the ships in it.
            var t = new StructureTemplate { Width = ship.Max(c => c.X) - minX + 1, Height = 64, Length = ship.Max(c => c.Z) - minZ + 1 };
            t.Cells.AddRange(ship.Select(c => new TemplateCell { Id = "b", X = c.X - minX, Y = c.Y - minY, Z = c.Z - minZ }));
            var turned = TemplateTransform.RotateY(t, turns).Cells.Select(c => new Vector3i(c.X, c.Y, c.Z)).ToList();
            var at = ship.Select((c, i) => (Cell: new Vector3i(c.X, c.Y, c.Z), i)).ToDictionary(p => p.Cell, p => turned[p.i]);
            foreach (var shift in new[] { new Vector3i(0, 0, 0), new Vector3i(-7, 3, 11), new Vector3i(-14, 13, -30), new Vector3i(9, -6, 5) })
            {
                var world = new Blocks();
                foreach (var c in ship)
                {
                    bool engine = c.Block == Nozzle && ShapeCode.IsCube(c.Shape);
                    world[at[new Vector3i(c.X, c.Y, c.Z)] + shift] = (c.Block, engine ? StandingShipEngines.MarkFor(turns) : 1);
                }

                var expected = flying.Select(b => Join(from i in Enumerable.Range(0, b.W)
                                                       from j in Enumerable.Range(0, b.H)
                                                       select at[new Vector3i(b.X + i, b.Y + j, b.Z)] + shift)).Order(StringComparer.Ordinal);
                var bells = world.BellsByChunk();
                Assert.Equal(expected, bells.Select(b => b.Cells));
                Assert.All(bells, b => Assert.Equal(CubeFacing.FrontOf(StandingShipEngines.MarkFor(turns)), b.Face));
            }
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AFrame_TurnsCellsAndPointsTheSameWay_AndPutsTheSternOnItsSide(int face)
    {
        var frame = new EngineFrame(face);
        var (dx, dy, dz) = ShapeCode.FaceDirection(face);
        Assert.Equal(new Vector3(dx, dy, dz), frame.Direction(new Vector3(0f, 0f, -1f)));
        Assert.Equal(Vector3.Cross(frame.Direction(Vector3.UnitX), frame.Direction(Vector3.UnitY)), frame.Direction(Vector3.UnitZ)); // no mirror
        foreach (var c in new[] { new Vector3i(0, 0, 0), new Vector3i(3, 2, -5), new Vector3i(-4, 7, 9) })
        {
            Assert.Equal(c, frame.ToShip(frame.Cell(c)));
            var middle = frame.Point(new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f));
            var cell = frame.Cell(c);
            Assert.Equal(new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f), middle);
        }
    }

    private static Blocks Engine(int side)
    {
        var world = new Blocks();
        for (int x = 15; x <= 16; x++)
        {
            for (int y = 15; y <= 16; y++)
            {
                world[new Vector3i(x, y, 0)] = (Nozzle, CubeFacing.Pack(side));
                world[new Vector3i(x, y, 1)] = (Wall, 0);
            }
        }

        return world;
    }

    [Fact]
    public void AnEngineOverFourChunks_HasOneBell()
        => Assert.Equal("15,15,0 15,16,0 16,15,0 16,16,0", Assert.Single(Engine(5).BellsByChunk()).Cells);

    [Fact]
    public void AnEngineBlockWithoutASide_IsABuildingBlock_AndHasNone()
        => Assert.Empty(Engine(0).BellsByChunk());

    [Fact]
    public void AnEngineThatLooksAtAWall_HasNone_AndOneHalfWalledInTheSmallerBell()
    {
        Assert.Empty(Engine(4).BellsByChunk()); // the hull stands right behind it

        var half = Engine(5);
        half[new Vector3i(15, 15, -1)] = (Wall, 0);
        half[new Vector3i(15, 16, -1)] = (Wall, 0);
        Assert.Equal("16,15,0 16,16,0", Assert.Single(half.BellsByChunk()).Cells);
    }

    [Fact]
    public void AMinedEngineBlock_LeavesTheRestItsBell()
    {
        var world = Engine(5);
        Assert.True(world.Remove(new Vector3i(15, 15, 0)));
        world.Remove(new Vector3i(15, 16, 0));
        Assert.Equal("16,15,0 16,16,0", Assert.Single(world.BellsByChunk()).Cells);
    }

    [Fact]
    public void AWholeWallOfEngineBlocks_IsNoEngineOfASmallShip()
    {
        var world = new Blocks();
        for (int i = 0; i <= StandingEngines.MaxCells; i++)
        {
            world[new Vector3i(i, 0, 0)] = (Nozzle, CubeFacing.Pack(5));
        }

        Assert.Empty(world.BellsByChunk());
        Assert.True(world.Remove(new Vector3i(StandingEngines.MaxCells, 0, 0)));
        Assert.Single(world.BellsByChunk());
    }
}

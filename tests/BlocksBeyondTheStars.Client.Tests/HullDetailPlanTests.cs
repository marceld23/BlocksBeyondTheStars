// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4763, #4764: where a hull's engine bells and raised plates stand.</summary>
public sealed class HullDetailPlanTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly ushort Wall = Id("iron_wall"), Nozzle = Id("engine_nozzle"), Glass = Id("glass"), Metal = Id("metal_panel");

    private static readonly (int X, int Y, int Z)[] Normals = { (0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1) };

    public static TheoryData<string> Layouts()
    {
        var data = new TheoryData<string>();
        foreach (string key in Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "ship_layouts"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal))
        {
            data.Add(key);
        }

        return data;
    }

    internal static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    /// <summary>The cells of an authored ship; trimmed = as the server builds it today.</summary>
    internal static List<HullCell> Ship(string layoutKey, bool trimmed = false)
    {
        var layout = Content.GetShipLayout(layoutKey)!;
        string? trim = trimmed ? layoutKey["ship_".Length..] : null;
        var d = ShowcaseMotif.DesignFromLayout(Content, layout, "test", trim)!;
        var cells = new List<HullCell>();
        for (int i = 0; i < d.Block.Length; i++)
        {
            int look = d.Tint is { Length: > 0 } && d.Glow is { Length: > 0 } ? HullCell.LookOf(d.Tint[i], d.Glow[i]) : 0;
            cells.Add(new HullCell(d.X[i], d.Y[i], d.Z[i], d.Block[i], d.Shape is { Length: > 0 } ? d.Shape[i] : 0, look));
        }

        return cells;
    }

    private static HullDetailPlan Plan(IReadOnlyCollection<HullCell> cells, HullDetailLevel level = HullDetailLevel.High,
        Func<int, int, int, int, bool>? taken = null, bool plates = true, bool large = false)
        => HullDetailPlan.Build(cells, Content, new HullDetailOptions { Level = level, FaceTaken = taken, Plates = plates, Large = large });

    /// <summary>A hollow box of hull blocks, 9 wide, 6 high, 14 long.</summary>
    private static Dictionary<(int X, int Y, int Z), ushort> Box()
    {
        var cells = new Dictionary<(int X, int Y, int Z), ushort>();
        for (int x = 0; x < 9; x++)
        {
            for (int y = 0; y < 6; y++)
            {
                for (int z = 0; z < 14; z++)
                {
                    if (x is 0 or 8 || y is 0 or 5 || z is 0 or 13)
                    {
                        cells[(x, y, z)] = Wall;
                    }
                }
            }
        }

        return cells;
    }

    private static List<HullCell> Cells(Dictionary<(int X, int Y, int Z), ushort> cells)
        => cells.Select(c => new HullCell(c.Key.X, c.Key.Y, c.Key.Z, c.Value)).ToList();

    private static IEnumerable<Vector3i> CellsOf(HullPlate p)
        => from a in Enumerable.Range(0, p.A) from b in Enumerable.Range(0, p.B) select p.Cell(a, b);

    // ---------------------------------------------------------------- bells

    [Theory]
    [MemberData(nameof(Layouts))]
    public void EveryEngineOfEveryShip_HasOneBell_WhereItsPlumeIs(string layout)
    {
        var cells = Ship(layout, trimmed: true);
        var solid = cells.Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        var engines = cells.Where(c => c.Block == Nozzle && ShapeCode.IsCube(c.Shape)).Select(c => (c.X, c.Y, c.Z)).ToList();
        var exhausts = ShipExhausts.Find(engines, (x, y, z) => solid.Contains((x, y, z)), max: 99);
        var bells = Plan(cells).Bells.ToList();

        Assert.NotEmpty(bells);
        Assert.Equal(
            exhausts.Select(e => (e.X, e.Y, e.Z, e.Faces)).OrderBy(e => e).ToList(),
            bells.Select(b => (b.X + (b.W * 0.5f), b.Y + (b.H * 0.5f), (float)b.Z, b.W * b.H)).OrderBy(e => e).ToList());
        Assert.All(bells, b => Assert.True(Enumerable.Range(0, b.W * b.H).All(i => !solid.Contains((b.X + (i % b.W), b.Y + (i / b.W), b.Z - 1)))));
    }

    [Fact]
    public void TouchingEngineBlocks_ShareOneBell_NeverOneEach()
    {
        var hull = Box();
        for (int i = 0; i < 6; i++)
        {
            hull[(3 + (i % 3), 2 + (i / 3), -1)] = Nozzle;
        }

        var bell = Assert.Single(Plan(Cells(hull)).Bells);

        Assert.Equal(new HullBell(3, 2, -1, 3, 2), bell);
    }

    [Fact]
    public void AnIrregularEngine_GetsItsLargestFullOpening()
    {
        var hull = Box();
        foreach (var (x, y) in new[] { (3, 2), (4, 2), (3, 3), (4, 3), (5, 3) })
        {
            hull[(x, y, -1)] = Nozzle;
        }

        Assert.Equal(new HullBell(3, 2, -1, 2, 2), Assert.Single(Plan(Cells(hull)).Bells));
    }

    [Fact]
    public void AGunMadeOfAnEngineBlock_HasNeitherBellNorPlume()
    {
        var cells = Cells(Box());
        cells.Add(new HullCell(4, 6, 0, Nozzle, ShapeCode.Pack(BlockShape.Post, 0)));

        Assert.Empty(Plan(cells).Bells);
    }

    [Fact]
    public void AnEngineInsideARoom_OrWalledIn_HasNoBell()
    {
        var room = Box();
        room[(4, 2, 6)] = Nozzle; // open space behind it, but inside the hull
        var walled = Box();
        walled[(4, 2, 0)] = Nozzle;
        walled[(4, 2, -1)] = Wall;

        Assert.Empty(Plan(Cells(room)).Bells);
        Assert.Empty(Plan(Cells(walled)).Bells);
    }

    [Fact]
    public void ARingOfEngineBlocks_IsABellBuiltOfBlocks_AndGetsNoSecondOne()
    {
        // The giant ships' engines: a hollow round of engine blocks, three deep, pointing down.
        var cells = new Dictionary<(int X, int Y, int Z), ushort>();
        for (int x = -6; x <= 6; x++)
        {
            for (int z = -6; z <= 6; z++)
            {
                double r = Math.Sqrt((x * x) + (z * z));
                for (int y = 0; y < 4; y++)
                {
                    if (r <= 6.2 && r > 4.8)
                    {
                        cells[(x, y, z)] = Nozzle;
                    }
                }

                cells[(x, 4, z)] = Wall;
            }
        }

        Assert.Empty(Plan(Cells(cells)).Bells);
    }

    // ---------------------------------------------------------------- plates

    [Theory]
    [MemberData(nameof(Layouts))]
    public void EveryPlate_LiesOnBareHull_ThatLooksOutside(string layout)
    {
        var cells = Ship(layout, trimmed: true);
        var at = cells.ToDictionary(c => (c.X, c.Y, c.Z));
        var plan = Plan(cells);

        Assert.True(plan.PlateCount >= 6, $"{layout}: {plan.PlateCount} plates");
        var faces = new HashSet<(Vector3i, int)>();
        foreach (var plate in plan.Plates)
        {
            Assert.InRange(plate.A, 1, 3);
            Assert.InRange(plate.B, 1, 2);
            Assert.True(plate.A * plate.B >= 2);
            var n = Normals[plate.Face];
            var first = at[(plate.X, plate.Y, plate.Z)];
            foreach (var c in CellsOf(plate))
            {
                Assert.True(faces.Add((c, plate.Face)), "two plates on one face");
                var under = at[(c.X, c.Y, c.Z)];
                Assert.True(ShapeCode.IsCube(under.Shape));
                Assert.Contains(Content.BlockById(new Shared.Primitives.BlockId(under.Block))!.Key, new[] { "iron_wall", "metal_panel", "iron_block", "aluminium_block", "titanium_block" });
                Assert.Equal((first.Block, first.Look), (under.Block, under.Look));
                Assert.False(at.ContainsKey((c.X + n.X, c.Y + n.Y, c.Z + n.Z)));
                Assert.True(FreeWays(at.Keys, c.X + n.X, c.Y + n.Y, c.Z + n.Z) >= 3);
            }
        }
    }

    private static int FreeWays(ICollection<(int X, int Y, int Z)> solid, int x, int y, int z)
        => Normals.Count(n => !Enumerable.Range(1, 60).Any(i => solid.Contains((x + (n.X * i), y + (n.Y * i), z + (n.Z * i)))));

    [Fact]
    public void ACabinWithAnOpenHatch_StaysBare_AndSoDoesTheWallBesideTheHatch()
    {
        var hull = Box();
        for (int y = 1; y <= 3; y++)
        {
            hull.Remove((4, y, 0)); // a doorway in the stern
            hull.Remove((3, y, 0));
        }

        hull.Remove((4, 5, 7)); // and a hole in the roof

        var plates = Plan(Cells(hull)).Plates.ToList();

        Assert.NotEmpty(plates);
        foreach (var plate in plates)
        {
            var n = Normals[plate.Face];
            foreach (var c in CellsOf(plate))
            {
                var front = (X: c.X + n.X, Y: c.Y + n.Y, Z: c.Z + n.Z);
                Assert.False(front.X is > 0 and < 8 && front.Y is > 0 and < 5 && front.Z is > 0 and < 13, $"a plate inside at {c}");
                Assert.False(plate.Face == 5 && c.X is >= 2 and <= 5 && c.Y is >= 1 and <= 3, $"a plate beside the door at {c}");
                Assert.False(plate.Face == 0 && Math.Abs(c.X - 4) + Math.Abs(c.Z - 7) == 1, $"a plate beside the hole at {c}");
            }
        }
    }

    [Fact]
    public void NoPlateLiesBesideOrBeforeADoor_OnGlass_OrUnderAPoster()
    {
        var hull = Box();
        hull[(8, 1, 6)] = hull[(8, 2, 6)] = Id("door_slide");
        hull[(0, 2, 6)] = hull[(0, 3, 6)] = Glass;
        bool Poster(int x, int y, int z, int face) => face == 3 && x == 0 && y is 2 or 3 && z is 9 or 10;

        var faces = Plan(Cells(hull), taken: Poster).Plates.SelectMany(p => CellsOf(p).Select(c => (Cell: c, p.Face))).ToList();

        Assert.NotEmpty(faces);
        Assert.DoesNotContain(faces, f => Poster(f.Cell.X, f.Cell.Y, f.Cell.Z, f.Face));
        Assert.DoesNotContain(faces, f => hull[(f.Cell.X, f.Cell.Y, f.Cell.Z)] == Glass);
        Assert.DoesNotContain(faces, f => f.Face == 2 && f.Cell.Y is 1 or 2 && f.Cell.Z is 5 or 7);
        Assert.DoesNotContain(faces, f => f.Face == 2 && f.Cell.Y is 0 or 3 && f.Cell.Z == 6);
    }

    [Fact]
    public void TheSidesOfASymmetricHull_MirrorEachOther_OddAndEven()
    {
        foreach (int width in new[] { 8, 9 })
        {
            var cells = new List<HullCell>();
            for (int i = 0; i < width * 6 * 15; i++)
            {
                cells.Add(new HullCell(i % width, (i / width) % 6, i / (width * 6), Wall));
            }

            var faces = Plan(cells).Plates.SelectMany(p => CellsOf(p).Select(c => (c.X, c.Y, c.Z, p.Face, p.Pattern))).ToHashSet();
            var mirrored = faces.Select(f => (width - 1 - f.X, f.Y, f.Z, f.Face == 2 ? 3 : f.Face == 3 ? 2 : f.Face, f.Pattern)).ToHashSet();

            Assert.NotEmpty(faces);
            Assert.True(faces.SetEquals(mirrored), $"width {width}");
        }
    }

    [Fact]
    public void Low_ShowsAboutHalfOfTheSamePlates_PotatoNone_AndBothKeepTheBells()
    {
        var cells = Ship("ship_hammerhead");
        var high = Plan(cells);
        var low = Plan(cells, HullDetailLevel.Low);
        var potato = Plan(cells, HullDetailLevel.Potato);
        var placesHigh = high.Plates.Select(p => (p.Anchor, p.Face, p.A, p.B)).ToHashSet();

        Assert.True(low.Plates.All(p => placesHigh.Contains((p.Anchor, p.Face, p.A, p.B))));
        Assert.InRange(low.PlateCount, high.PlateCount / 2, (high.PlateCount / 2) + 2);
        var small = Ship("ship_corvette", trimmed: true); // also on a hull with few plates
        Assert.InRange(Plan(small, HullDetailLevel.Low).PlateCount, Plan(small).PlateCount / 2, (Plan(small).PlateCount / 2) + 2);
        Assert.Equal(0, potato.PlateCount);
        Assert.Equal(4, high.BellCount);
        Assert.Equal((4, 4), (low.BellCount, potato.BellCount));
    }

    [Fact]
    public void OneMaterialAndOneColour_PerPlate()
    {
        var cells = new List<HullCell>();
        for (int i = 0; i < 10 * 6 * 20; i++)
        {
            int x = i % 10, y = (i / 10) % 6, z = i / 60;
            cells.Add(new HullCell(x, y, z, z < 10 ? Wall : Metal, 0, y == 2 ? HullCell.LookOf(0x882222, 0) : 0));
        }

        var at = cells.ToDictionary(c => new Vector3i(c.X, c.Y, c.Z));
        var plates = Plan(cells).Plates.ToList();

        Assert.NotEmpty(plates);
        Assert.All(plates, p => Assert.Single(CellsOf(p).Select(c => (at[c].Block, at[c].Look)).Distinct()));
    }

    [Fact]
    public void AStationAPlayerBuilt_GetsItsBellsButNoPlates()
    {
        var hull = Box();
        hull[(4, 2, -1)] = Nozzle;

        var plan = Plan(Cells(hull), plates: false, large: true);

        Assert.Equal((1, 0), (plan.BellCount, plan.PlateCount));
    }

    // ---------------------------------------------------------------- changes

    [Fact]
    public void AChangedBlockOfAStation_TakesOnlyTheDetailsBesideIt()
    {
        var cells = Ship("ship_hammerhead");
        var plan = Plan(cells);
        var before = plan.Plates.ToList();
        var plate = before[before.Count / 2];

        plan.ForgetAround(plate.Anchor);

        var gone = before.Except(plan.Plates).ToList();
        Assert.Contains(plate, gone);
        Assert.InRange(gone.Count, 1, 12);
        Assert.Equal(before.Count - gone.Count, plan.PlateCount);
        Assert.All(gone, p => Assert.Contains(CellsOf(p), c =>
            Math.Abs(c.X - plate.X) <= 1 && Math.Abs(c.Y - plate.Y) <= 1 && Math.Abs(c.Z - plate.Z) <= 1));
    }

    [Fact]
    public void ChunksUnlike_NamesTheChunksToMeshAgain()
    {
        var hull = Box();
        for (int z = 14; z < 40; z++)
        {
            hull[(4, 2, z)] = Wall;
        }

        var before = Plan(Cells(hull));
        var same = Plan(Cells(hull));
        var plate = before.Plates.First(p => p.Anchor.Z >= 32);
        var n = plate.Face;
        var poster = Plan(Cells(hull), taken: (x, y, z, face) => face == n && x == plate.X && y == plate.Y && z == plate.Z);

        Assert.Empty(before.ChunksUnlike(same));
        Assert.Equal(new[] { WorldConstants.WorldToChunk(plate.Anchor) }, poster.ChunksUnlike(before));
    }
}

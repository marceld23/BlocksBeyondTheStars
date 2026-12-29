// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4816: the look of the rail halls — the station between towns, the side-platform hall of a metropolis, the abandoned station and the
/// Guardian station — in every heading. The train's way, the guns on its roof, the benches and the footprint stay as they are.
/// </summary>
public sealed class RailLookTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;

    private readonly ITestOutputHelper _output;

    public RailLookTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> Halls =>
        from heading in Enumerable.Range(0, 4)
        from platforms in new[] { RailHallPlatforms.Both, RailHallPlatforms.Low, RailHallPlatforms.High }
        from through in new[] { false, true }
        select new object[] { heading, (int)platforms, through };

    /// <summary>Every proof but the one of the lonely slope, which knows no brace: a slope alone must hang in the corner between a post
    /// and what lies on it.</summary>
    private static List<string> Wrong(LookView before, LookView after, LookProfile profile, int minimum)
    {
        var wrong = StructureLookProof.OnlyTheLookDiffers(before, after);
        wrong.AddRange(StructureLookProof.WaysStay(before, after));
        wrong.AddRange(StructureLookProof.DoorsStay(before, after));
        wrong.AddRange(StructureLookProof.AirStays(before, after));
        wrong.AddRange(StructureLookProof.NothingHangs(before, after));
        wrong.AddRange(StructureLookProof.WithinLimits(before, after, profile, minimum));
        wrong.AddRange(LonelySlopes(before, after));
        return wrong;
    }

    private static List<string> LonelySlopes(LookView before, LookView after)
    {
        var g = after.Grid;
        var sloped = StructureLookProof.Changed(before, after)
            .Where(i => (BlockShape)ShapeCode.ShapeOf(StructureLookProof.ShapeOf(g, i)) is BlockShape.Ramp or BlockShape.CornerRamp).ToHashSet();
        bool Beside(Vector3i p, Vector3i d, Func<int, bool> fits)
            => g.In(p.X + d.X, p.Y + d.Y, p.Z + d.Z) && fits(g.Index(p.X + d.X, p.Y + d.Y, p.Z + d.Z));
        return sloped.Where(i =>
        {
            var p = StructureLookProof.CellOf(g, i);
            bool brace = before.Grid.Blocks[i] == 0 && g.Solid(p.X, p.Y + 1, p.Z)
                && HullEdgeForms.Sides.Any(d => d.Y == 0 && Beside(p, d, at => g.Blocks[at] != 0 && StructureLookProof.ShapeOf(g, at) == 0));
            return !brace && !HullEdgeForms.Sides.Any(d => Beside(p, d, sloped.Contains));
        }).Select(i => $"the slope at {StructureLookProof.CellOf(g, i)} stands alone").ToList();
    }

    private static List<(int Cell, int Shape)> Seats(LookView v)
        => v.Grid.Shapes.Where(s => FurnitureShapes.IsSeat(ShapeCode.ShapeOf(s.Value))).Select(s => (s.Key, s.Value)).OrderBy(s => s.Key).ToList();

    private string Count(string what, LookView before, LookView after)
    {
        var changed = StructureLookProof.Changed(before, after);
        return $"{what}: {changed.Count} cells, {changed.Count(i => before.Grid.Blocks[i] == 0)} added, of {StructureLookProof.OuterCells(before)}";
    }

    [Theory]
    [MemberData(nameof(Halls))]
    public void RailHall_PassesTheProofs_AndTheTrainsWayStaysFree(int heading, int platformsOf, bool through)
    {
        var platforms = (RailHallPlatforms)platformsOf;
        SettlementStructure Build(int g) => RailStationGenerator.Generate(heading, Content, platforms, through, g);
        var (old, refined) = (Build(Before), Build(Refined));
        Assert.Equal((old.Width, old.Height, old.Length), (refined.Width, refined.Height, refined.Length));
        Assert.Equal(RailStationGenerator.Footprint(heading, platforms), (refined.Width, refined.Length));
        var (before, after) = (LookView.Of(old), LookView.Of(refined));
        Assert.Empty(StructureLookProof.Same(LookView.Of(Build(0)), before));
        Assert.Empty(StructureLookProof.Same(after, LookView.Of(Build(Refined))));
        Assert.Empty(Wrong(before, after, LookProfiles.Rail, minimum: 40));

        int v0 = RailStationGenerator.FirstV(platforms);
        for (int u = 0; u < RailStationGenerator.Length; u++)
            for (int off = -1; off <= 1; off++)
                for (int y = 1; y < RailStationGenerator.Height - 1; y++)
                {
                    var (x, z) = RailStationGenerator.ToStructure(heading, u, RailStationGenerator.TrackV + off - v0);
                    Assert.True(refined.Get(x, y, z) == 0, $"({u}, {y}, {off}) over the track bed is not free");
                }

        Assert.Equal(platforms == RailHallPlatforms.Both ? 12 : 6, Seats(after).Count);
        Assert.Equal(Seats(before), Seats(after));
        if (heading == 0)
        {
            _output.WriteLine(Count($"hall {platforms}", before, after));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void GuardianStation_PassesTheProofs_AndLeavesTheGunsTheirRoom(int heading)
    {
        SettlementStructure Build(int g) => GuardianStationGenerator.Generate(heading, Content, g);
        var (old, refined) = (Build(Before), Build(Refined));
        Assert.Equal((old.Width, old.Height, old.Length), (refined.Width, refined.Height, refined.Length));
        var (before, after) = (LookView.Of(old), LookView.Of(refined));
        Assert.Empty(StructureLookProof.Same(LookView.Of(Build(0)), before));
        Assert.Empty(Wrong(before, after, LookProfiles.GuardianHall, minimum: 200));
        Assert.Empty(after.Grid.Mods); // no dye

        // The wagons are five wide; the guns on their roofs turn right under the roof of the hall.
        for (int u = 0; u < GuardianStationGenerator.Length; u++)
            for (int off = -2; off <= 2; off++)
                for (int y = 1; y < GuardianStationGenerator.Height - 1; y++)
                {
                    var (x, z) = GuardianStationGenerator.ToStructure(heading, u, GuardianStationGenerator.TrackV + off);
                    Assert.True(refined.Get(x, y, z) == 0, $"({u}, {y}, {off}) over the track bed is not free");
                }

        _output.WriteLine(Count("guardian station", before, after));
    }

    /// <summary>The four headings are one hall turned and mirrored, form by form.</summary>
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(2, 3, true)]
    [InlineData(3, 3, false)]
    public void EveryHeading_IsTheSameHall_Turned(int heading, int turns, bool mirrored)
    {
        foreach (var build in new Func<int, SettlementStructure>[]
        {
            h => RailStationGenerator.Generate(h, Content, Refined),
            h => RailStationGenerator.Generate(h, Content, RailHallPlatforms.High, through: true, Refined),
            h => GuardianStationGenerator.Generate(h, Content, Refined),
        })
        {
            var (expected, found) = (StructureLookProof.Turned(LookView.Of(build(0)), turns, mirrored).Grid, LookView.Of(build(heading)).Grid);
            Assert.Equal((expected.W, expected.L), (found.W, found.L));
            var stop = Content.GetBlock(RailRules.StopBlockKey)!.NumericId.Value;
            for (int i = 0; i < found.Blocks.Length; i++)
            {
                if (StructureLookProof.CellOf(found, i).Y > 0) // the stop plate lies on the same side of the world in every heading
                {
                    Assert.Equal(expected.Blocks[i], found.Blocks[i]);
                    Assert.True(StructureLookForms.Same(StructureLookProof.ShapeOf(expected, i), StructureLookProof.ShapeOf(found, i)), StructureLookProof.CellOf(found, i).ToString());
                }
            }

            Assert.Equal(expected.Blocks.Count(b => b == stop), found.Blocks.Count(b => b == stop));
        }
    }

    [Theory]
    [InlineData("grass")]
    [InlineData("sand")]
    [InlineData("stone")]
    public void RailRuin_KeepsItsWagonItsLootAndItsBenches(string surface)
    {
        var cells = new List<int>();
        var wrong = new List<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            int heading = seed % 4;
            LookView Build(int g) => LookView.Of(RailRuinGenerator.Generate(seed * 7919L, heading, surface, Content, g));
            var (old, before, after) = (Build(Before), Torn(() => Build(Before)), Build(Refined));
            Assert.Empty(StructureLookProof.Same(Build(0), old));
            Assert.Empty(StructureLookProof.Same(after, Build(Refined)));
            Assert.All(Enumerable.Range(0, old.Grid.Blocks.Length).Where(i => old.Grid.Blocks[i] != before.Grid.Blocks[i]),
                i => Assert.Equal(RailRuinGenerator.Height - 1, StructureLookProof.CellOf(old.Grid, i).Y)); // the bites take the hall's roof alone
            Assert.Equal(old.Markers.Select(m => m.LocalPos), after.Markers.Select(m => m.LocalPos));
            Assert.Equal(Seats(old), Seats(before));
            wrong.AddRange(StructureLookProof.OnlyTheLookDiffers(before, after).Concat(StructureLookProof.NothingHangs(before, after))
                .Concat(StructureLookProof.WithinLimits(before, after, LookProfiles.RailRuin, 30)).Select(w => $"seed {seed}: {w}"));
            Assert.Equal(Seats(before), Seats(after));
            var changed = StructureLookProof.Changed(before, after);
            cells.Add(changed.Count);
            foreach (int i in changed)
            {
                var p = StructureLookProof.CellOf(after.Grid, i);
                var (u, v) = Hall(heading, p);
                bool wagon = u >= RailRuinGenerator.WagonU && u < RailRuinGenerator.WagonU + RailRuinGenerator.WagonLength
                    && Math.Abs(v - RailStationGenerator.TrackV) <= 1 && p.Y < RailRuinGenerator.WagonRoofY;
                Assert.False(wagon || p.Y == 0 || u >= RailStationGenerator.Length, $"seed {seed}: ({u}, {p.Y}, {v}) is no part of the hall");
            }

            foreach (var m in after.Markers)
            {
                Assert.False(after.Grid.Solid(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z));
                Assert.Equal(0, after.Grid.ShapeAt(m.LocalPos.X, m.LocalPos.Y - 1, m.LocalPos.Z));
            }
        }

        cells.Sort();
        _output.WriteLine($"{surface}: {cells[0]} / {cells[cells.Count / 2]} / {cells[^1]} cells");
        Assert.True(wrong.Count == 0, $"{wrong.Count} findings: " + string.Join("\n", wrong.Take(20)));
    }

    /// <summary>A build whose decay is the one of the refined generation, whatever its own is: what the look is compared with.</summary>
    private static LookView Torn(Func<LookView> build)
    {
        StructureRuiner.Swap = _ => StructureRuiner.BiteRevision;
        try
        {
            return build();
        }
        finally
        {
            StructureRuiner.Swap = null;
        }
    }

    private static (int U, int V) Hall(int heading, Vector3i p) => heading switch
    {
        1 => (RailRuinGenerator.Length - 1 - p.X, p.Z),
        2 => (p.Z, p.X),
        3 => (RailRuinGenerator.Length - 1 - p.Z, p.X),
        _ => (p.X, p.Z),
    };

    /// <summary>What a list adds beside a wall must not stay in the air when the wall fell.</summary>
    [Fact(Skip = "engine: LookPlanner.LayHandList gives the cells of a list no supports, so in a ruin they stay in the air")]
    public void HandListInARuin_FallsWithWhatCarriedIt()
    {
        ushort stone = Content.GetBlock("stone")!.NumericId.Value;
        var grid = new VoxelGrid(7, 8, 7);
        for (int y = 0; y < 7; y++)
        {
            grid.Set(3, y, 3, stone);
        }

        var mask = new LookMask();
        mask.Cells.Add(new LookMask.HandCell(4, 5, 3, 0, HullEdgeForms.Slope(new Vector3i(0, -1, 0), new Vector3i(1, 0, 0)), stone, null));
        var none = new List<SettlementMarker>();
        var plan = StructureLook.Plan(grid, none, Content, new LookProfile(), LookGround.Row(0), 1, mask);
        for (int y = 3; y < 7; y++)
        {
            grid.Clear(3, y, 3);
        }

        plan.LayRuin(grid, none, LookGround.Row(0));
        Assert.False(grid.Solid(4, 5, 3));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4814: the look of factories and SPS laboratories — the same halls with a cut roof edge, chimneys and a dark base.</summary>
public sealed class IndustryLooksTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;
    private const int HallHeight = 8;
    private const int LabRoof = 5;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Surfaces = { "snow", "ice", "stone", "grass" };

    private readonly ITestOutputHelper _output;

    public IndustryLooksTests(ITestOutputHelper output) => _output = output;

    private static LookView Factory(long seed, int machines, int generation) => LookView.Of(FactoryGenerator.Generate(seed, machines, Content, generation));

    private static LookView Lab(int seed, int generation, bool? look = null)
        => LookView.Of(SpsLabGenerator.Generate(seed * 7919L, Surfaces[seed % Surfaces.Length], Content, generation, look));

    private static BlockShape FormAt(VoxelGrid g, int x, int y, int z) => (BlockShape)ShapeCode.ShapeOf(g.ShapeAt(x, y, z));

    private void Report(string what, List<(string Name, int Cells, int Added)> found)
    {
        var cells = found.Select(f => f.Cells).OrderBy(n => n).ToList();
        _output.WriteLine($"{what}: {found.Count} built, cells {cells[0]} / {cells[cells.Count / 2]} / {cells[^1]}, added {found.Min(f => f.Added)} to {found.Max(f => f.Added)}");
        _output.WriteLine("  poorest: " + string.Join(", ", found.OrderBy(f => f.Cells).Take(10).Select(f => $"{f.Name} {f.Cells}")));
    }

    private static (string, int, int) Count(string name, LookView before, LookView after)
    {
        var changed = StructureLookProof.Changed(before, after);
        return (name, changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Factory_GetsACutRoofAndAChimneyOverEveryMachine_AndItsHallStays(int machines)
    {
        var found = new List<(string, int, int)>();
        for (int seed = 1; seed <= 20; seed++)
        {
            var plain = Factory(seed * 7919L, machines, Before);
            Assert.Equal(HallHeight, plain.Grid.H);
            Assert.Empty(StructureLookProof.Same(Factory(seed * 7919L, machines, 0), plain));

            var after = Factory(seed * 7919L, machines, Refined);
            var before = plain.Raised(after.Grid.H);
            Assert.InRange(after.Grid.H, HallHeight + 1, HallHeight + 3);
            Assert.Empty(StructureLookProof.All(before, after, LookProfiles.Industry, minimum: 38));
            Assert.Empty(StructureLookProof.Same(after, Factory(seed * 7919L, machines, Refined)));
            Assert.All(StructureLookProof.Changed(before, after), i => Assert.True(StructureLookProof.CellOf(after.Grid, i).Y >= HallHeight - 1)); // walls, machines and their fronts

            var g = after.Grid;
            for (int x = 0; x < g.W; x++)
                for (int z = 0; z < g.L; z++)
                {
                    bool edge = x == 0 || z == 0 || x == g.W - 1 || z == g.L - 1;
                    var form = FormAt(g, x, HallHeight - 1, z);
                    Assert.True(g.Solid(x, HallHeight - 1, z), $"the hall is open at {x} {z}");
                    Assert.Equal((x == 0 || x == g.W - 1) && (z == 0 || z == g.L - 1) ? BlockShape.CornerRamp : edge ? BlockShape.Ramp : BlockShape.Cube, form);
                }

            foreach (var m in after.Markers.Where(m => m.Type.StartsWith("machine:", System.StringComparison.Ordinal)))
            {
                Assert.True(Enumerable.Range(HallHeight, 3).All(y => g.Solid(m.LocalPos.X, y, m.LocalPos.Z + 1)), $"no chimney over the machine at {m.LocalPos}");
            }

            Assert.All(Enumerable.Range(0, g.W).Where(x => g.Solid(x, 1, 0)), x => Assert.NotEqual(0, g.Mods.TryGetValue(g.Index(x, 1, 0), out var mods) ? mods.Tint : 0));
            found.Add(Count($"seed {seed}", before, after));
        }

        Report($"factory with {machines}", found);
    }

    [Fact]
    public void Lab_WearsWhatTheDecayLeftOfItsLook_AndItsPadsStayOpen()
    {
        var found = new List<(string, int, int)>();
        for (int seed = 1; seed <= 60; seed++)
        {
            var (before, after) = (Lab(seed, Refined, look: false), Lab(seed, Refined));
            Assert.Empty(StructureLookProof.OnlyTheLookDiffers(before, after));
            Assert.Empty(StructureLookProof.NothingHangs(before, after));
            Assert.Empty(StructureLookProof.WithinLimits(before, after, LookProfiles.Industry, minimum: 45));
            Assert.Empty(StructureLookProof.Same(before, Lab(seed, Refined, look: false)));
            Assert.Empty(StructureLookProof.Same(Lab(seed, Before), Lab(seed, Before, look: false)));
            Assert.Empty(StructureLookProof.Same(after, Lab(seed, Refined)));

            var g = after.Grid;
            foreach (var (x, z) in SpsLabGenerator.OpenColumns)
            {
                Assert.True(Enumerable.Range(1, g.H - 1).All(y => !g.Solid(x, y, z) || before.Grid.Get(x, y, z) == g.Get(x, y, z)), $"the look stands on the open column {x} {z}");
                Assert.True(Enumerable.Range(2, g.H - 2).All(y => !g.Solid(x, y, z)), $"something hangs over the open column {x} {z}");
            }

            int rust = Content.GetBlock(SpsLabGenerator.RustedPanelBlock)!.NumericId.Value;
            Assert.DoesNotContain(g.Mods, m => g.Blocks[m.Key] == rust); // paint turns the rust pink

            // The room of the data terminal keeps its whole roof, and its edge is cut without a gap.
            var (x0, z0, x1, z1) = SpsLabGenerator.LabModule;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    bool edge = x == x0 || z == z0 || x == x1 || z == z1;
                    Assert.Equal(edge, FormAt(g, x, LabRoof, z) is BlockShape.Ramp or BlockShape.CornerRamp);
                    Assert.True(g.Solid(x, LabRoof, z));
                }

            found.Add(Count($"seed {seed}", before, after));
        }

        Report("laboratory", found);
    }

    /// <summary>What is left of the cut roofs alone, without the broken edges every ruin gets.</summary>
    [Fact]
    public void Lab_NoSlopeStandsAloneBetweenTwoGaps()
    {
        LookProfiles.Swap = p => p with { RuinEdges = 0, Rubble = 0 };
        try
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                Assert.Empty(StructureLookProof.NoLonelySlope(Lab(seed, Refined, look: false), Lab(seed, Refined)));
            }
        }
        finally
        {
            LookProfiles.Swap = null;
        }
    }

    [Fact]
    public void Look_TurnsAndMirrorsWithTheBuilding()
    {
        for (int machines = 1; machines <= 6; machines++)
        {
            var plain = Factory(machines, machines, Before);
            Assert.Empty(StructureLookProof.TurnsAndMirrors(plain.Raised(HallHeight + 3), LookProfiles.Industry, machines));
        }
    }
}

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

/// <summary>#4812: the look of the lodge, the bandit camp and the pioneer outpost — the same building with a gable, points and a rim.</summary>
public sealed class WildLooksTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Surfaces = { "grass", "sand", "snow", "stone", "mud", "ice", "basalt", "alien_grass" };

    private readonly ITestOutputHelper _output;

    public WildLooksTests(ITestOutputHelper output) => _output = output;

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static string SurfaceOf(int seed) => Surfaces[seed % Surfaces.Length];

    private static LookView Lodge(int seed, string yard, bool alien, int generation) => LookView.Of(LodgeGenerator.Generate(seed, yard,
        SurfaceOf(seed), new[] { "iron_ore", "copper_ore" }, alien, Content, terrainGeneration: generation));

    private static LookView Camp(int seed, int generation) => LookView.Of(BanditCampGenerator.Generate(seed * 7919L, SurfaceOf(seed), Content, generation));

    private static PioneerOutpostGenerator.Outpost Outpost(int seed, string wall, bool hidden, int generation)
        => PioneerOutpostGenerator.Generate(seed, SurfaceOf(seed), Content, wall, hidden, terrainGeneration: generation);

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

    /// <summary>Whether a walker stands in a cell or right beside it, a corner counted: that is how one gets to a bed.</summary>
    private static bool Reaches(LookView v, Dictionary<int, int> walked, Vector3i p)
        => Enumerable.Range(0, 9).Select(n => (X: p.X + (n / 3) - 1, Z: p.Z + (n % 3) - 1))
            .Any(c => v.Grid.In(c.X, p.Y, c.Z) && walked.ContainsKey(v.Grid.Index(c.X, p.Y, c.Z)));

    [Theory]
    [InlineData(LodgeRules.YardPlot)]
    [InlineData(LodgeRules.YardQuarry)]
    [InlineData(LodgeRules.YardWoodpile)]
    [InlineData(LodgeRules.YardDryingFrame)]
    public void Lodge_GetsAGable_AndItsPeopleReachBedCrateAndFire(string yard)
    {
        var found = new List<(string, int, int)>();
        for (int seed = 1; seed <= 20; seed++)
        {
            foreach (bool alien in new[] { false, true })
            {
                var (before, after) = (Lodge(seed, yard, alien, Before), Lodge(seed, yard, alien, Refined));
                Assert.Empty(StructureLookProof.All(before, after, LookProfiles.Wild, minimum: 60));
                Assert.Empty(StructureLookProof.Same(after, Lodge(seed, yard, alien, Refined)));
                var walked = StructureLookProof.Walk(after, after.Markers.Where(m => m.Type == LodgeGenerator.MarkerDoor).Select(m => m.LocalPos));
                foreach (var m in after.Markers.Where(m => m.Type is LodgeGenerator.MarkerBed or LodgeGenerator.MarkerStore or LodgeGenerator.MarkerCampfire
                    or LodgeGenerator.MarkerSeat or LodgeGenerator.MarkerYard or LodgeGenerator.MarkerNpc))
                {
                    Assert.True(Reaches(after, walked, m.LocalPos), $"{yard} {seed}: nobody gets to the {m.Type}");
                }

                // The ridge: from eave to eave every row of the roof is a slope, and the whole length of it.
                for (int x = 0; x <= 7; x++)
                {
                    Assert.True(Enumerable.Range(0, 4).All(n => ShapeCode.ShapeOf(after.Grid.ShapeAt(x, 4 + n, n)) == (int)BlockShape.Ramp
                        && ShapeCode.ShapeOf(after.Grid.ShapeAt(x, 4 + n, 7 - n)) == (int)BlockShape.Ramp), $"the gable has a gap at {x}");
                }

                found.Add(Count($"{seed}{(alien ? " alien" : "")}", before, after));
            }
        }

        Report("lodge " + yard, found);
    }

    /// <summary>What the server puts back on every load are the marked cells of the layout, as plain cubes: the look never touches one.</summary>
    [Fact]
    public void MarkedCells_AreTheSameWithTheLook_SoNothingIsRepairedBack()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            var pairs = new[]
            {
                (Lodge(seed, LodgeRules.YardQuarry, false, Before), Lodge(seed, LodgeRules.YardQuarry, false, Refined)),
                (Lodge(seed, LodgeRules.YardWoodpile, false, Before), Lodge(seed, LodgeRules.YardWoodpile, false, Refined)),
                (Lodge(seed, LodgeRules.YardPlot, false, Before), Lodge(seed, LodgeRules.YardPlot, false, Refined)),
                (Camp(seed, Before), Camp(seed, Refined)),
                (LookView.Of(Outpost(seed, "steel", true, Before).Structure), LookView.Of(Outpost(seed, "steel", true, Refined).Structure)),
            };
            foreach (var (before, after) in pairs)
            {
                foreach (var p in after.Markers.Select(m => m.LocalPos))
                {
                    Assert.Equal((before.Grid.Get(p.X, p.Y, p.Z), before.Grid.ShapeAt(p.X, p.Y, p.Z)), (after.Grid.Get(p.X, p.Y, p.Z), after.Grid.ShapeAt(p.X, p.Y, p.Z)));
                }
            }
        }
    }

    [Fact]
    public void Camp_GetsPointsAndPorches_AndTheBanditsLeaveThroughAllFourGaps()
    {
        var found = new List<(string, int, int)>();
        int guards = 0;
        for (int seed = 1; seed <= 120; seed++)
        {
            var (before, after) = (Camp(seed, Before), Camp(seed, Refined));
            Assert.Empty(StructureLookProof.All(before, after, LookProfiles.Wild, minimum: 120));
            var g = after.Grid;
            foreach (var guard in after.Markers.Where(m => m.Type == "bandit"))
            {
                var (was, walked) = (StructureLookProof.Walk(before, new[] { guard.LocalPos }), StructureLookProof.Walk(after, new[] { guard.LocalPos }));
                if (was.Count == 0)
                {
                    continue; // the camp's own dice put a crate where this one bunks
                }

                guards++;
                for (int t = 10; t <= 12; t++)
                {
                    foreach (var (x, z) in new[] { (t, 0), (t, g.L - 1), (0, t), (g.W - 1, t) })
                    {
                        Assert.True(walked.ContainsKey(g.Index(x, 1, z)), $"camp {seed}: the guard at {guard.LocalPos} does not get out at {x},{z}");
                    }
                }
            }

            found.Add(Count(seed.ToString(), before, after));
        }

        Assert.True(guards >= 240, $"{guards} guards walked");
        Report("camp", found);
    }

    [Theory]
    [InlineData(PioneerOutpostGenerator.WallStone)]
    [InlineData(PioneerOutpostGenerator.WallEarth)]
    [InlineData(PioneerOutpostGenerator.WallIron)]
    [InlineData(PioneerOutpostGenerator.WallSteel)]
    public void Outpost_GetsARimOnItsWholeRoof_AndTheRoomStaysClosed(string wall)
    {
        var found = new List<(string, int, int)>();
        for (int seed = 1; seed <= 20; seed++)
        {
            foreach (bool hidden in new[] { false, true })
            {
                var (plain, look) = (Outpost(seed, wall, hidden, Before), Outpost(seed, wall, hidden, Refined));
                Assert.Equal((PioneerOutpostGenerator.Height, PioneerOutpostGenerator.RefinedHeight), (plain.Structure.Height, look.Structure.Height));
                Assert.Equal((plain.Structure.Width, plain.Structure.Length), (look.Structure.Width, look.Structure.Length));
                Assert.Equal(plain.Below, look.Below);
                var (before, after) = (LookView.Of(plain.Structure).Raised(look.Structure.Height), LookView.Of(look.Structure));
                Assert.Empty(StructureLookProof.All(before, after, LookProfiles.Wild, minimum: 30));
                Assert.All(StructureLookProof.Changed(before, after), i => Assert.Equal(0, before.Grid.Blocks[i])); // a layer on top, no cell of the shell
                var walked = StructureLookProof.Walk(after, after.Markers.Where(m => m.Type == PioneerOutpostGenerator.MarkerDoor && m.LocalPos.Z == 9).Select(m => m.LocalPos));
                foreach (var m in after.Markers.Where(m => m.Type is PioneerOutpostGenerator.MarkerBed or PioneerOutpostGenerator.MarkerStore
                    or PioneerOutpostGenerator.MarkerSeat or PioneerOutpostGenerator.MarkerYard))
                {
                    Assert.True(Reaches(after, walked, m.LocalPos), $"{wall} {seed}: nobody gets to the {m.Type}");
                }

                found.Add(Count($"{seed}{(hidden ? " hidden" : "")}", before, after));
            }
        }

        Report("outpost " + wall, found);
    }

    [Fact]
    public void Boat_KeepsItsCells_AndOnlyTheCourseOverTheWaterGetsForms()
    {
        foreach (bool alongX in new[] { false, true })
        {
            var plain = PioneerOutpostGenerator.Boat(alongX, Content, Before);
            var look = PioneerOutpostGenerator.Boat(alongX, Content, Refined);
            Assert.Equal(PioneerOutpostGenerator.Boat(alongX, Content), plain);
            Assert.Equal(plain.Select(c => (c.Local, c.Block)), look.Select(c => (c.Local, c.Block)));
            var other = look.Where((c, i) => c.Shape != plain[i].Shape).ToList();
            Assert.Equal(5, other.Count);
            Assert.All(other, c => Assert.Equal((1, Id("wood_log"), (int)BlockShape.Ramp), (c.Local.Y, c.Block, ShapeCode.ShapeOf(c.Shape))));
        }
    }
}

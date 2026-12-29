// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
/// #4810: the look of cities — every building of a planned city, every district of the G.D.S. city and of Earth's metropolises, and
/// whole cities of every kit with their walls and suburbs.
/// </summary>
public sealed class CityLookTests
{
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    /// <summary>What a district may have, and what one that is built on must show: at least as much as one house.</summary>
    private const int DistrictCells = 300, DistrictAdded = 150, DistrictMinimum = 30;

    /// <summary>What a house must show at least; the slim clock tower and the tall house between four corner posts have no more.</summary>
    private const int HouseMinimum = 28;

    /// <summary>The cut top of the wall round a city of one district.</summary>
    private const int WallCells = 120;

    private static readonly GameContent Content = TestContent.Shared;

    private readonly ITestOutputHelper _output;

    public CityLookTests(ITestOutputHelper output) => _output = output;

    private readonly record struct Count(string Key, int Cells, int Added, int Outer);

    private static Count CountOf(string key, LookView before, LookView after)
    {
        var changed = StructureLookProof.Changed(before, after);
        return new Count(key, changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0), StructureLookProof.OuterCells(before));
    }

    private void Report(string kind, List<Count> counts)
    {
        var cells = counts.Select(c => c.Cells).OrderBy(c => c).ToList();
        var added = counts.Select(c => c.Added).OrderBy(c => c).ToList();
        _output.WriteLine($"{kind}: {counts.Count}, cells {cells[0]} / {cells[cells.Count / 2]} / {cells[^1]}, added {added[0]} / {added[added.Count / 2]} / {added[^1]}");
        _output.WriteLine("  poorest: " + string.Join(", ", counts.OrderBy(c => c.Cells).Take(10).Select(c => $"{c.Key} {c.Cells} of {c.Outer}")));
    }

    private void AssertNone(List<string> wrong)
    {
        _output.WriteLine(string.Join("\n", wrong));
        Assert.True(wrong.Count == 0, $"{wrong.Count} findings, first: " + string.Join("\n", wrong.Take(30)));
    }

    /// <summary>The most cells of the look in any 16 by 16 by 16: a world lays its chunks over a city wherever it stands.</summary>
    private static int Densest(LookView before, LookView after)
    {
        const int Size = 16;
        var g = after.Grid;
        var sums = new int[g.W + 1, g.H + 1, g.L + 1];
        foreach (int i in StructureLookProof.Changed(before, after))
        {
            var p = StructureLookProof.CellOf(g, i);
            sums[p.X + 1, p.Y + 1, p.Z + 1] = 1;
        }

        for (int x = 1; x <= g.W; x++)
            for (int y = 1; y <= g.H; y++)
                for (int z = 1; z <= g.L; z++)
                {
                    sums[x, y, z] += sums[x - 1, y, z] + sums[x, y - 1, z] + sums[x, y, z - 1] - sums[x - 1, y - 1, z] - sums[x - 1, y, z - 1]
                        - sums[x, y - 1, z - 1] + sums[x - 1, y - 1, z - 1];
                }

        int most = 0;
        for (int x = 1; x <= g.W; x++)
            for (int y = 1; y <= g.H; y++)
                for (int z = 1; z <= g.L; z++)
                {
                    int a = Math.Max(0, x - Size), b = Math.Max(0, y - Size), c = Math.Max(0, z - Size);
                    most = Math.Max(most, sums[x, y, z] - sums[a, y, z] - sums[x, b, z] - sums[x, y, c] + sums[a, b, z] + sums[a, y, c] + sums[x, b, c] - sums[a, b, c]);
                }

        return most;
    }

    [Theory]
    [InlineData("grass", 3)]
    [InlineData("sand", 40)]
    [InlineData("ice", 77)]
    public void EveryBuildingOfACity_PassesTheProofs_AndShowsTheLook(string surface, long seed)
    {
        var wrong = new List<string>();
        var counts = new List<Count>();
        foreach (var t in CityScenes.Pool.Where(t => t.Tier == "city" && !t.PinOnly))
        {
            for (int n = 0; n < 4; n++)
            {
                LookView Build(bool look) => LookView.Of(CityScenes.Lot(t.Key, surface, seed + (n * 31), look, mirrored: n % 2 == 1, turn: n));
                var (before, after) = (Build(false), Build(true));
                wrong.AddRange(StructureLookProof.All(before, after, LimitsOf(t), OpenGround(t) ? 0 : HouseMinimum).Select(w => $"{t.Key} turned {n}: {w}"));
                counts.Add(CountOf($"{t.Key}/{n}", before, after));
            }
        }

        Report($"city buildings on {surface}", counts);
        AssertNone(wrong);
    }

    /// <summary>The school and the town hall have a gable over the whole house, five courses of slopes on both sides: a roof is never
    /// cut in part, so they have a few cells more than other houses.</summary>
    private static LookProfile LimitsOf(StructureTemplate t)
        => t.Function is "school" or "town_hall" ? LookProfiles.City with { MaxCells = 145 } : LookProfiles.City;

    /// <summary>Places of open ground, not houses.</summary>
    private static bool OpenGround(StructureTemplate t) => t.Function is "spaceport" || t.Key.StartsWith("city_scrapyard_2", StringComparison.Ordinal);

    [Fact]
    public void EveryDistrict_PassesTheProofs_AndShowsTheLook()
    {
        var limits = new LookProfile { MaxCells = DistrictCells + WallCells, MaxAdded = DistrictAdded };
        var wrong = new List<string>();
        var counts = new List<Count>();
        foreach (var t in CityScenes.Districts)
        {
            bool green = t.Function is StructureRoles.CityGarden or StructureRoles.CityPlaza or StructureRoles.CityQuay && t.Key != "earth_civic_square_1";
            for (int seed = 1; seed <= 4; seed++)
            {
                var (before, after) = (LookView.Of(CityScenes.District(t.Key, seed, false)), LookView.Of(CityScenes.District(t.Key, seed, true)));
                wrong.AddRange(StructureLookProof.All(before, after, limits, green ? 0 : DistrictMinimum + WallCells).Select(w => $"{t.Key} seed {seed}: {w}"));
                counts.Add(CountOf($"{t.Key}/{seed}", before, after));
            }
        }

        Report("districts", counts);
        AssertNone(wrong);
    }

    public static IEnumerable<object[]> CityKits => Content.StructureKits.Where(k => k.KindOrDefault == StructureKit.KindCity && !k.Underground).Select(k => new object[] { k.Key });

    private static bool IsEarth(StructureKit kit) => kit.Key.StartsWith("city_earth", StringComparison.Ordinal);

    private static CityLayoutSpec LayoutOf(StructureKit kit, long seed)
        => !IsEarth(kit) ? CityLayoutSpec.FromKit(kit) : MetropolisPlanner.Lay(new MetropolisPlanner.Request
        {
            Grid = 5,
            Plaza = (2, 2),
            Seed = seed,
            Ground = (gx, gz) => gx + gz > 7 ? new MetropolisPlanner.CellGround(0, 0, 1) : gx + gz == 7 ? new MetropolisPlanner.CellGround(0.7, 0, 0.3) : new MetropolisPlanner.CellGround(1, 0, 0),
        }).Layout;

    /// <summary>A whole city of a kit: the G.D.S. ones on their own grid, a metropolis of Earth on a coast.</summary>
    internal static SettlementStructure Whole(StructureKit kit, long seed, bool look, IReadOnlyList<CityGenerator.OpenZone>? zones = null)
    {
        bool earth = IsEarth(kit);
        var layout = LayoutOf(kit, seed);
        return CityGenerator.Generate(seed, Content, zones ?? Array.Empty<CityGenerator.OpenZone>(), null, 0.0, new List<string>(), null, layout, kit, CityScenes.Pool,
            terrainGeneration: Refined, suburbPlans: new List<string>(), materials: earth ? ModuleMaterials.FromPalette(Content, CityScenes.Paris) : null, look: look);
    }

    [Theory]
    [MemberData(nameof(CityKits))]
    public void EveryKit_BuildsACityThatPassesTheProofs_WithinTheBudgetOfAChunk(string key)
    {
        var kit = Content.KitByKey(key)!;
        var wrong = new List<string>();
        for (int seed = 1; seed <= 5; seed++)
        {
            var (plain, refined) = (new Stopwatch(), new Stopwatch());
            plain.Start();
            var before = LookView.Of(Whole(kit, seed, look: false));
            plain.Stop();
            refined.Start();
            var after = LookView.Of(Whole(kit, seed, look: true));
            refined.Stop();
            int densest = Densest(before, after);
            wrong.AddRange(StructureLookProof.All(before, after).Select(w => $"seed {seed}: {w}"));
            if (densest > LookProfiles.City.MaxPerChunk)
            {
                wrong.Add($"seed {seed}: {densest} cells of the look in 16 x 16 x 16");
            }

            var count = CountOf($"{key}/{seed}", before, after);
            _output.WriteLine($"{count}, densest chunk {densest}, composed in {plain.ElapsedMilliseconds} ms plain, {refined.ElapsedMilliseconds} ms with the look");
        }

        AssertNone(wrong);
    }

    /// <summary>The trains of Earth ride through the streets of its cities, a hand's breadth from the houses: no canopy hangs into those,
    /// while the other streets have theirs.</summary>
    [Fact]
    public void NothingOfTheLook_HangsIntoAStreetTheTrainsRideThrough()
    {
        int streets = 0, elsewhere = 0;
        foreach (var kit in Content.StructureKits.Where(k => k.KindOrDefault == StructureKit.KindCity && IsEarth(k)))
            for (int seed = 1; seed <= 6; seed++)
            {
                var zones = CityGenerator.RailStreets(LayoutOf(kit, seed)).ToList();
                var (before, after) = (LookView.Of(Whole(kit, seed, look: false)), LookView.Of(Whole(kit, seed, look: true)));
                streets += zones.Count;
                foreach (int i in StructureLookProof.Changed(before, after).Where(i => before.Grid.Blocks[i] == 0))
                {
                    var p = StructureLookProof.CellOf(before.Grid, i);
                    Assert.False(zones.Any(z => z.Contains(p.X, p.Z)), $"{kit.Key} seed {seed}: {p}");
                    elsewhere++;
                }
            }

        Assert.True(streets > 0 && elsewhere > 0, $"{streets} streets, {elsewhere} cells");
    }

    /// <summary>Planned cities as every planet has them. A gas giant's stands on a deck over the gas: what the look adds stands over a
    /// column of the city and over everybody's head, so nothing hangs out over the edge and no way under it closes.</summary>
    [Fact]
    public void PlannedCities_PassTheProofs_AndAddNothingBesideOrBelowTheirDeck()
    {
        string[] surfaces = { "grass", "sand", "snow", "stone", "ice" };
        var kits = Content.StructureKits.Where(k => k.Tier == "city" && k.Key.StartsWith("city_g", StringComparison.Ordinal) && k.MinTerrainGeneration >= 41).ToList();
        var wrong = new List<string>();
        var counts = new List<Count>();
        for (int n = 0; n < Math.Max(40, kits.Count * 2); n++)
        {
            var kit = kits[n % kits.Count];
            var plan = SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = "city",
                Seed = 100 + n,
                Kit = kit,
                Pool = CityScenes.Pool,
                Ground = n % 3 == 0 ? null : SettlementPlannerTests.Hills,
                Revision = SettlementPlan.RevisionFor(Refined),
            });
            LookView Build(bool look) => LookView.Of(SettlementPlanBaker.Bake(plan, "city", false, 100 + n, surfaces[n % 5], Content, CityScenes.Pool, look: look));
            var (before, after) = (Build(false), Build(true));
            wrong.AddRange(StructureLookProof.All(before, after, LookProfiles.Whole("city")).Select(w => $"{kit.Key} {n}: {w}"));
            foreach (int i in StructureLookProof.Changed(before, after).Where(i => before.Grid.Blocks[i] == 0))
            {
                var p = StructureLookProof.CellOf(before.Grid, i);
                if (p.Y < before.Ground.FloorAt(p.X, p.Z) + 3 || before.Ground.FloorAt(p.X, p.Z) < 0)
                {
                    wrong.Add($"{kit.Key} {n}: {p} was added beside or low over the floor {before.Ground.FloorAt(p.X, p.Z)}");
                }
            }

            int densest = Densest(before, after);
            if (densest > LookProfiles.City.MaxPerChunk)
            {
                wrong.Add($"{kit.Key} {n}: {densest} cells of the look in 16 x 16 x 16");
            }

            counts.Add(CountOf($"{kit.Key}/{n}", before, after));
        }

        Report("planned cities", counts);
        AssertNone(wrong);
    }

    /// <summary>The houses of a planned city carry different things on their roofs, each house picks by its own seed.</summary>
    [Fact]
    public void HousesOfAPlannedCity_DoNotAllCarryTheSame()
    {
        var roofs = Enumerable.Range(0, 40).Select(seed => LookProfiles.House(null, "city", seed)).ToList();
        Assert.All(roofs, roof => Assert.Equal(LookProfiles.City, roof with { Parts = LookProfiles.City.Parts }));
        Assert.True(roofs.GroupBy(roof => roof.Parts).Count(kind => kind.Count() >= 4) >= 3, "three kinds of roofs at least");
        Assert.Equal(roofs[7], LookProfiles.House(null, "city", 7));
    }

    /// <summary>The dials, and the whole head they sit in, are the same blocks with the same dye and glow, and nothing stands before them.</summary>
    [Theory]
    [InlineData("city_clock_tower_1")]
    [InlineData("city_clock_tower_1_alien")]
    [InlineData("earth_civic_square_1")]
    public void TheHeadOfTheClockTower_StaysCellByCell(string key)
    {
        for (int n = 0; n < 4; n++)
        {
            SettlementStructure Build(bool look) => key.StartsWith("earth", StringComparison.Ordinal) ? CityScenes.District(key, n, look)
                : CityScenes.Lot(key, "grass", n, look, mirrored: n % 2 == 1, turn: n);
            var (before, after) = (Build(false), Build(true));
            var clock = Assert.Single(before.Markers, m => m.Type == "clock").LocalPos;
            for (int x = -5; x <= 5; x++)
                for (int y = -2; y <= 2; y++)
                    for (int z = -5; z <= 5; z++)
                    {
                        var p = new Vector3i(clock.X + x, clock.Y + y, clock.Z + z);
                        Assert.Equal((before.Get(p.X, p.Y, p.Z), before.GetShape(p.X, p.Y, p.Z), before.GetModifier(p.X, p.Y, p.Z)),
                            (after.Get(p.X, p.Y, p.Z), after.GetShape(p.X, p.Y, p.Z), after.GetModifier(p.X, p.Y, p.Z)));
                    }
        }
    }

    /// <summary>The landing pad and the crash site belong to another stamper: the look sets nothing over them.</summary>
    [Fact]
    public void OpenZones_StayOpen()
    {
        var zones = new[] { new CityGenerator.OpenZone(112, 112, 143, 143), new CityGenerator.OpenZone(40, 60, 95, 90) };
        var kit = Content.KitByKey("city_gds_modular_1")!;
        var after = Whole(kit, 4, look: true, zones);
        foreach (var zone in zones)
        {
            for (int x = zone.MinX; x <= zone.MaxX; x++)
                for (int y = 1; y < after.Height; y++)
                    for (int z = zone.MinZ; z <= zone.MaxZ; z++)
                    {
                        Assert.Equal(0, after.Get(x, y, z));
                    }
        }
    }

    /// <summary>The wall of the city is cut along its top all the way round, and each of its towers has a cap round its lamp; the houses
    /// of the suburbs before the gates have the look too.</summary>
    [Fact]
    public void TheGrownCity_HasACutWall_AndSuburbsWithTheLook()
    {
        var kit = Content.KitByKey("city_gds_grown_1")!;
        var spec = CityLayoutSpec.FromKit(kit);
        var (before, after) = (LookView.Of(Whole(kit, 1, look: false)), LookView.Of(Whole(kit, 1, look: true)));
        var inside = CityGrowth.Inside(spec);
        int wall = 0, cut = 0, suburbs = 0;
        for (int x = 1; x < spec.Footprint - 1; x++)
            for (int z = 1; z < spec.Footprint - 1; z++)
            {
                bool In(int a, int b) => inside[(a * spec.Footprint) + b];
                bool edge = In(x, z) && !(In(x - 1, z) && In(x + 1, z) && In(x, z - 1) && In(x, z + 1));
                if (edge && before.Grid.Solid(x, CityGenerator.WallHeight, z) && !before.Grid.Solid(x, CityGenerator.WallHeight + 1, z))
                {
                    wall++;
                    cut += after.Grid.ShapeAt(x, CityGenerator.WallHeight, z) != 0 ? 1 : 0;
                }

                for (int y = 1; y < after.Grid.H && !In(x, z); y++)
                {
                    suburbs += after.Grid.ShapeAt(x, y, z) != before.Grid.ShapeAt(x, y, z) ? 1 : 0;
                }
            }

        _output.WriteLine($"wall {wall} cells, {cut} cut; {suburbs} cells of the look outside");
        Assert.True(wall > 500 && cut >= wall * 0.95, $"{cut} of {wall} cells of the wall are cut");
        Assert.True(suburbs >= 100, $"{suburbs} cells of the look in the suburbs");
    }
}

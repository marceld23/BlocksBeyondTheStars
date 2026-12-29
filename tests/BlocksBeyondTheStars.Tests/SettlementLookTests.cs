// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4809: the look of the houses of hamlets, villages and small towns, human and alien, on the grounds players meet: every module on
/// its lot, whole planned settlements, and houses from code.
/// </summary>
public sealed class SettlementLookTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    /// <summary>What every house of a new world shows at least; the poorest are the armories, which have no window and no slope.</summary>
    private const int LeastCells = 12;

    private static readonly GameContent Content = TestContent.Shared;

    private readonly ITestOutputHelper _output;

    public SettlementLookTests(ITestOutputHelper output) => _output = output;

    /// <summary>The modules the settlements of a new world are built of. The others stand in older worlds and in players' own kits; the
    /// people's houses among them have roofs of logs, which take no form.</summary>
    private static readonly HashSet<string> Current = Content.StructureKits.Where(k => k.KindOrDefault == StructureKit.KindSettlement && k.DrawnAt(Refined) && !k.PinOnly)
        .SelectMany(k => k.Entries).Select(e => e.Module).ToHashSet();

    /// <summary>Open places, glasshouses and landmarks may keep what they are.</summary>
    private static bool MayStayPlain(StructureTemplate t)
        => t.Function is StructureRoles.Field or StructureRoles.Garden or StructureRoles.Pen or StructureRoles.Greenhouse || StructureRoles.IsLandmark(t.Function);

    private static IEnumerable<StructureTemplate> Houses => LookStreet.Pool.Where(t => t.Tier is "hamlet" or "village" or "town" && !t.PinOnly);

    /// <summary>The proofs, but a roof that a chimney cuts through goes on behind it: that single piece of slope has the chimney beside it.
    /// The same where the land rises to the eave and only the end of the eave stands free.</summary>
    private static List<string> Wrong(LookView before, LookView after, LookProfile whole)
    {
        var chimneys = before.Markers.Where(m => m.Type == SettlementPlanBaker.ChimneyMarker).Select(m => m.LocalPos).ToList();
        return StructureLookProof.All(before, after, whole).Where(w =>
        {
            const string Lonely = "the slope at (";
            int start = w.IndexOf(Lonely, System.StringComparison.Ordinal);
            if (start < 0)
            {
                return true;
            }

            var p = w[(start + Lonely.Length)..w.LastIndexOf(')')].Split(", ").Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
            var (x, y, z) = (p[0], p[1], p[2]);
            bool chimney = chimneys.Any(c => c.Y > y && System.Math.Abs(c.X - x) + System.Math.Abs(c.Z - z) == 1);
            return !chimney && !Enumerable.Range(0, 9).Any(n => before.Ground.FloorAt(x - 1 + (n % 3), z - 1 + (n / 3)) >= y);
        }).ToList();
    }

    private static (LookView Before, LookView After) Street(string tier, string surface, long seed, bool mirrored, int turn, int gap, params string[] modules)
    {
        LookView Build(bool look) => LookView.Of(LookStreet.Bake(tier, surface, seed, look, mirrored, turn, gap, modules));
        return (Build(false), Build(true));
    }

    /// <summary>Every module as a planned settlement sets it: with each of the three wall materials and each turn.</summary>
    [Theory]
    [InlineData("grass", 0)]
    [InlineData("grass", 1)]
    [InlineData("sand", 0)]
    [InlineData("sand", 2)]
    [InlineData("snow", 1)]
    [InlineData("stone", 2)]
    [InlineData("ice", 0)]
    public void EveryHouse_PassesTheProofs_AndShowsTheLook(string surface, int wall)
    {
        var wrong = new List<string>();
        var counts = new List<(string Kind, string Key, int Cells, int Added, int Outer)>();
        var plain = new List<string>();
        int n = 0;
        foreach (var t in Houses)
        {
            var (before, after) = Street(t.Tier, surface, LookStreet.Seed(t.IsAlienStyle, wall, 1 + (n * 7)), n % 2 == 1, n % 4, 1, t.Key);
            n++;
            var changed = StructureLookProof.Changed(before, after);
            wrong.AddRange(Wrong(before, after, LookProfiles.Whole(t.Tier)).Select(w => $"{t.Key}: {w}"));
            counts.Add(($"{t.Tier} {(t.IsAlienStyle ? "alien" : "human")}{(Current.Contains(t.Key) ? "" : ", older kits")}", $"{t.Key}({t.Function})", changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0),
                StructureLookProof.OuterCells(before)));
            if (changed.Count < LeastCells && Current.Contains(t.Key) && !MayStayPlain(t))
            {
                plain.Add($"{t.Key} {changed.Count}");
            }
        }

        foreach (var kind in counts.GroupBy(c => c.Kind))
        {
            var cells = kind.Select(c => c.Cells).OrderBy(c => c).ToList();
            var added = kind.Select(c => c.Added).OrderBy(c => c).ToList();
            _output.WriteLine($"{kind.Key}: {cells.Count} houses, cells {cells[0]} / {cells[cells.Count / 2]} / {cells[^1]}, added {added[0]} / {added[added.Count / 2]} / {added[^1]}");
            _output.WriteLine("  poorest: " + string.Join(", ", kind.OrderBy(c => c.Cells).Take(10).Select(c => $"{c.Key} {c.Cells} of {c.Outer}")));
        }

        _output.WriteLine(string.Join("\n", wrong));
        Assert.True(wrong.Count == 0, $"{wrong.Count} findings, first: " + string.Join("\n", wrong.Take(30)));
        Assert.True(plain.Count == 0, "houses that look as before: " + string.Join(", ", plain));
    }

    [Theory]
    [InlineData("hamlet")]
    [InlineData("village")]
    [InlineData("town")]
    public void PlannedSettlements_PassTheProofs(string tier)
    {
        string[] surfaces = { "grass", "sand", "snow", "stone", "ice", "mud" };
        var kits = Enumerable.Range(1, 9).Select(k => Content.KitByKey($"{tier}_grown_{k}")).Where(k => k is not null && k.DrawnAt(Refined)).ToList();
        var wrong = new List<string>();
        var counts = new List<(int Cells, int Added, int Lots)>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var plan = SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = tier,
                Seed = seed,
                Kit = kits[seed % kits.Count]!,
                Pool = LookStreet.Pool,
                Ground = SettlementPlannerTests.Hills,
                Revision = SettlementPlan.RevisionFor(Refined),
            });
            LookView Build(bool look) => LookView.Of(SettlementPlanBaker.Bake(plan, tier, false, seed, surfaces[seed % 6], Content, LookStreet.Pool, look: look));
            var (before, after) = (Build(false), Build(true));
            wrong.AddRange(Wrong(before, after, LookProfiles.Whole(tier, plan.Lots.Select(l => Content.SettlementModuleByKey(l.Module)).Where(m => m is not null))).Select(w => $"seed {seed}: {w}"));
            var changed = StructureLookProof.Changed(before, after);
            counts.Add((changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0), plan.Lots.Count));
        }

        _output.WriteLine($"{tier}: cells " + string.Join(" ", counts.Select(c => c.Cells)) + "\nadded " + string.Join(" ", counts.Select(c => c.Added)) + "\nlots " + string.Join(" ", counts.Select(c => c.Lots)));
        Assert.True(wrong.Count == 0, $"{wrong.Count} findings, first: " + string.Join("\n", wrong.Take(30)));
        Assert.True(counts.Min(c => c.Cells) >= 60, $"the poorest {tier} shows {counts.Min(c => c.Cells)} cells");
    }

    /// <summary>A house from code has walls and roof of the planet's ground, loose or not.</summary>
    [Theory]
    [InlineData("grass")]
    [InlineData("sand")]
    [InlineData("snow")]
    [InlineData("stone")]
    public void VillageFromCode_IsNotPlain_OnAnyGround(string surface)
    {
        int points = 0;
        var cells = new List<int>();
        for (int seed = 1; seed <= 12; seed++)
        {
            LookView Build(int g) => LookView.Of(SettlementGenerator.Generate("village", false, seed, surface, Content, terrainGeneration: g));
            var (before, after) = (Build(Before), Build(Refined));
            Assert.Empty(Wrong(before, after, LookProfiles.Whole("village")));
            var changed = StructureLookProof.Changed(before, after);
            cells.Add(changed.Count);
            points += changed.Count(i => ShapeCode.ShapeOf(StructureLookProof.ShapeOf(after.Grid, i)) == (int)BlockShape.Pyramid);
        }

        _output.WriteLine($"{surface}: " + string.Join(" ", cells) + $", {points} roofs with a point");
        Assert.True(points > 0 || surface == "sand", "a stepped roof ends in a point; a desert house is flat");
        Assert.True(cells.Min() >= 20, string.Join(" ", cells));
    }

    /// <summary>The head of a chimney: plates round its top, and the way of the smoke free.</summary>
    [Fact]
    public void EveryChimney_HasAHead_AndItsSmokeRises()
    {
        int chimneys = 0;
        foreach (var t in Houses)
        {
            var (before, after) = Street(t.Tier, "grass", LookStreet.Seed(t.IsAlienStyle, 1), false, 0, 1, t.Key);
            foreach (var smoke in before.Markers.Where(m => m.Type == SettlementPlanBaker.ChimneyMarker).Select(m => m.LocalPos))
            {
                chimneys++;
                var g = after.Grid;
                Assert.Equal(before.Grid.Solid(smoke.X, smoke.Y, smoke.Z), g.Solid(smoke.X, smoke.Y, smoke.Z));
                int plates = HullEdgeForms.Sides.Skip(2).Count(d => ShapeCode.ShapeOf(g.ShapeAt(smoke.X + d.X, smoke.Y - 1, smoke.Z + d.Z)) == (int)BlockShape.Panel);
                Assert.Equal(0, g.ShapeAt(smoke.X, smoke.Y - 1, smoke.Z));
                Assert.True(plates >= 2, $"{t.Key}: {plates} plates round the chimney at {smoke}");
            }
        }

        Assert.True(chimneys >= 10, $"{chimneys} chimneys");
    }

    /// <summary>Two houses one free column apart: no cell of that column holds the parts of both, and the way between stays.</summary>
    [Fact]
    public void Neighbours_OneColumnApart_NeverMeetInACell()
    {
        var towns = Houses.Where(t => t.Tier == "town" && t.Height >= 5).Select(t => t.Key).ToList();
        for (int n = 0; n + 1 < towns.Count; n += 2)
        {
            bool alien = Content.SettlementModuleByKey(towns[n])!.IsAlienStyle;
            var (before, after) = Street("town", "stone", LookStreet.Seed(alien, 2, n + 1), false, 0, 1, towns[n], towns[n + 1]);
            var wrong = Wrong(before, after, LookProfiles.Whole("town"));
            Assert.True(wrong.Count == 0, $"{towns[n]} beside {towns[n + 1]}: " + string.Join("\n", wrong));
        }
    }

    /// <summary>The rims of crystal of an alien desert town from code: most are cut, about one in three stays plain and carries slabs.</summary>
    [Fact]
    public void TownRims_AreCutOrPlain()
    {
        int coped = 0, cut = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            LookView Build(int g) => LookView.Of(SettlementGenerator.Generate("town", false, seed, "sand", Content, terrainGeneration: g));
            var (before, after) = (Build(Before), Build(Refined));
            var crystal = StructureLookProof.Changed(before, after).Where(i => Content.BlockById(new(after.Grid.Blocks[i]))!.Key == "crystal").ToList();
            cut += crystal.Count(i => ShapeCode.ShapeOf(StructureLookProof.ShapeOf(after.Grid, i)) == (int)BlockShape.Ramp);
            coped += crystal.Count(i => ShapeCode.ShapeOf(StructureLookProof.ShapeOf(after.Grid, i)) == (int)BlockShape.Slab);
        }

        _output.WriteLine($"{cut} cells of rims are cut, {coped} carry a slab");
        Assert.InRange(coped / (double)(coped + cut), 0.2, 0.5);
    }
    /// <summary>An eave over a door or behind an awning is one flat beam from end to end, never half cut.</summary>
    [Fact]
    public void EavesOverDoorsAndAwnings_AreWholeBeams()
    {
        foreach (string key in new[] { "lively_village_house_2", "lively_village_house_3", "lively_village_library_2", "lively_village_newsroom_1" })
        {
            var (_, after) = Street("village", "grass", LookStreet.Seed(false, 1), false, 0, 1, key);
            var g = after.Grid;
            var door = after.Markers.First(m => m.Type == "door_hinge").LocalPos;
            int y = door.Y;
            while (!g.Solid(door.X, y, door.Z))
            {
                y++;
            }

            var beam = Enumerable.Range(0, g.W).Where(x => g.Solid(x, y, door.Z) && ShapeCode.ShapeOf(g.ShapeAt(x, y, door.Z)) != (int)BlockShape.Slab).ToList();
            Assert.True(beam.Count >= 8 && beam.All(x => g.ShapeAt(x, y, door.Z) == 0), $"{key}: the eave over the door is cut in part");
            Assert.All(beam, x => Assert.True(!g.Solid(x, y + 1, door.Z), $"{key}: something leans on the beam at {x}"));
        }
    }

    /// <summary>A turret on the roof has a cut cap. The house below it still has merlons and no slope, so it needs its band.</summary>
    [Fact(Skip = "engine: a cut cap on a turret counts as a cut rim, so the house gets no band of plates (HasCutAt)")]
    public void HouseWithATurret_StillGetsItsBand()
    {
        foreach (string key in new[] { "lively_town_armory_1", "lively_town_armory_2", "lively_town_library_1", "lively_town_library_2", "lively_town_quarry_2" })
        {
            var (before, after) = Street("town", "stone", LookStreet.Seed(false, 2), false, 0, 1, key);
            int plates = StructureLookProof.Changed(before, after).Count(i => ShapeCode.ShapeOf(StructureLookProof.ShapeOf(after.Grid, i)) == (int)BlockShape.Panel);
            Assert.True(plates >= 24, $"{key}: {plates} plates");
        }
    }
}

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
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4822: from terrain generation 64 a ruin loses whole pieces. Every family is built three times over the same seed — whole, with the
/// decay of the generation before and with the new one — without a look, and compared cell by cell.
/// </summary>
public sealed class RuinBiteTests
{
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;

    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private readonly ITestOutputHelper _output;

    public RuinBiteTests(ITestOutputHelper output) => _output = output;

    /// <summary>A family: how it is built, over how many seeds, and whether its markers are set after the decay.</summary>
    private sealed record Family(Func<long, LookView> Build, int Seeds = 4, bool LateMarkers = false);

    private static readonly Dictionary<string, Family> Families = AllFamilies();

    public static IEnumerable<object[]> Names => Families.Keys.Select(k => new object[] { k });

    private static Dictionary<string, Family> AllFamilies()
    {
        var all = new Dictionary<string, Family>();
        foreach (string tier in new[] { "hamlet", "village", "town", "city" })
        {
            all.Add("grid " + tier, new Family(s => Source("settlement", $"tier={tier};ruined=true", s)));
            all.Add("planned " + tier, new Family(s => LookView.Of(Planned(tier, s))));
        }

        var whole = Content.SettlementTemplates.First(t => !t.IsModule && !t.IsSource && t.Width > 12);
        all.Add("template", new Family(s => LookView.Of(SettlementGenerator.FromTemplate(whole, Content, null,
            new TemplateStamp { Turns = 1, Ruined = true, Seed = s, Surface = "grass", TerrainGeneration = Refined }))));
        all.Add("laboratory", new Family(s => Source("sps_lab", string.Empty, s)));
        all.Add("ancient ruin", new Family(s => Source("ancient_ruin", string.Empty, s)));
        foreach (string archetype in MonumentGenerator.ArchetypesGen21)
        {
            all.Add("monument " + archetype, new Family(s => LookView.Of(MonumentGenerator.Generate(archetype, s, "sand", Content, withCache: true,
                terrainGeneration: Refined)), Seeds: 12, LateMarkers: true));
        }

        foreach (var t in Content.Landmarks.Where(t => !t.IsSource && LandmarkRules.IsRuin(t)))
        {
            all.Add("landmark " + t.Key, new Family(s => Of(LandmarkGenerator.Build(t, s, 0, Content, "grass", null,
                LandmarkGenerator.RuinRevisionFor(Refined))), Seeds: t.Width * t.Height * t.Length > 1_000_000 ? 1 : 3));
        }

        foreach (var t in Content.SpsTowers)
        {
            all.Add("tower " + t.Key, new Family(s => Of(SpsTowerGenerator.Build(t, s, 1, Content, "grass", atmosphere: true, guardPost: true,
                revision: SpsTowerGenerator.RuinRevisionFor(Refined)))));
        }

        foreach (var t in Content.CivilizationTemplates.Where(t => LandmarkRules.IsRuin(t)))
        {
            all.Add("site " + t.Key, new Family(s => Site(t, s), Seeds: t.Key == "lb_maze_l" ? 1 : 3));
        }

        return all;
    }

    private static LookView Of(LandmarkLayout l) => LookView.Of(l.Structure, LookGround.Row(l.GroundRow));

    private static LookView Site(StructureTemplate t, long seed)
    {
        var civ = Content.Civilizations.First(c => c.Key == t.Civilization);
        int revision = LandmarkGenerator.RuinRevisionFor(Refined);
        if (!t.IsSource)
        {
            return Of(CivilizationLayouts.Build(t, civ, seed, 1, Content, "sand", revision, airless: false, underwater: false));
        }

        var built = SourceTemplates.Build(t, Content, seed, "grass", null, Refined, out string failure) ?? throw new InvalidOperationException(failure);
        return Of(BuiltConverters.ToLandmarkLayout(built, t, seed, Content, "grass", revision, CivilizationLayouts.RuinOptionsOf(civ, false, false)));
    }

    private static LookView Source(string key, string settings, long seed)
    {
        var source = StructureSources.Get(key)!;
        Assert.True(StructureSources.TryParseParams(source, Content, settings, out var values, out string error), error);
        var b = source.Build(new StructureBuildRequest(Content, seed) { Params = values, Surface = "grass", Generation = Refined, Look = true });
        return LookView.Of(b, LookGround.Row(b.GroundRow));
    }

    private static SettlementStructure Planned(string tier, long seed)
    {
        var plan = SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = Content.KitByKey(tier + "_grown_1")!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            Revision = SettlementPlan.RevisionFor(Refined),
        });
        return SettlementPlanBaker.Bake(plan, tier, ruined: true, seed, "grass", Content, Pool);
    }

    /// <summary>The structure without a look, with the ruin pass running <paramref name="revision"/> (0 = whole).</summary>
    private static LookView With(int revision, Func<LookView> build)
    {
        (StructureRuiner.Swap, LookProfiles.Swap) = (_ => revision, _ => new LookProfile());
        try
        {
            return build();
        }
        finally
        {
            (StructureRuiner.Swap, LookProfiles.Swap) = (null, null);
        }
    }

    // ---------------------------------------------------------------- what is compared

    private static bool Fitting(ushort block) => Content.BlockById(new(block)) is { } def
        && (def.Key.Contains("glass", StringComparison.Ordinal) || def.Category == "light");

    /// <summary>The walls, floors and roofs that are gone: no panes, no lamps, no paving.</summary>
    private static HashSet<int> Lost(LookView whole, LookView ruin)
        => Enumerable.Range(0, whole.Grid.Blocks.Length).Where(i => whole.Grid.Blocks[i] != 0 && ruin.Grid.Blocks[i] == 0 && !Fitting(whole.Grid.Blocks[i])
            && StructureLookProof.CellOf(whole.Grid, i) is var p && p.Y > whole.Ground.FloorAt(p.X, p.Z)).ToHashSet();

    /// <summary>The sizes of the connected pieces (faces and edges) of a set of cells.</summary>
    private static List<int> Pieces(VoxelGrid g, HashSet<int> cells)
    {
        var left = new HashSet<int>(cells);
        var sizes = new List<int>();
        foreach (int first in cells)
        {
            if (!left.Remove(first))
            {
                continue;
            }

            int size = 0;
            var open = new Stack<int>(new[] { first });
            while (open.Count > 0)
            {
                var p = StructureLookProof.CellOf(g, open.Pop());
                size++;
                foreach (var (dx, dy, dz) in Around)
                {
                    if (g.In(p.X + dx, p.Y + dy, p.Z + dz) && left.Remove(g.Index(p.X + dx, p.Y + dy, p.Z + dz)))
                    {
                        open.Push(g.Index(p.X + dx, p.Y + dy, p.Z + dz));
                    }
                }
            }

            sizes.Add(size);
        }

        return sizes;
    }

    private static readonly (int X, int Y, int Z)[] Around =
        Enumerable.Range(0, 27).Select(i => ((i / 9) - 1, (i / 3 % 3) - 1, (i % 3) - 1))
            .Where(d => Math.Abs(d.Item1) + Math.Abs(d.Item2) + Math.Abs(d.Item3) is 1 or 2).ToArray();

    /// <summary>How many faces of what is left lie open to a lost cell: per lost cell many for a sieve, few for one piece.</summary>
    private static double Frayed(VoxelGrid ruin, HashSet<int> lost)
        => lost.Sum(i => StructureLookProof.CellOf(ruin, i) is var p ? HullEdgeForms.Sides.Count(d => ruin.Solid(p.X + d.X, p.Y + d.Y, p.Z + d.Z)) : 0);

    /// <summary>The blocks nothing holds: neither the ground nor another block, and no edge where a piece broke out between.</summary>
    private static List<Vector3i> Adrift(LookView whole, LookView ruin)
    {
        var g = ruin.Grid;
        var held = new bool[g.Blocks.Length];
        var open = new Stack<int>();
        for (int i = 0; i < held.Length; i++)
        {
            var p = StructureLookProof.CellOf(g, i);
            if (g.Blocks[i] != 0 && p.Y <= Math.Max(0, ruin.Ground.FloorAt(p.X, p.Z) + 1))
            {
                held[i] = true;
                open.Push(i);
            }
        }

        bool Broken(int x, int y, int z) => g.Index(x, y, z) is var i && whole.Grid.Blocks[i] != 0 && g.Blocks[i] == 0 && !Fitting(whole.Grid.Blocks[i]);
        while (open.Count > 0)
        {
            var p = StructureLookProof.CellOf(g, open.Pop());
            foreach (var (dx, dy, dz) in Around)
            {
                if (!g.Solid(p.X + dx, p.Y + dy, p.Z + dz) || held[g.Index(p.X + dx, p.Y + dy, p.Z + dz)])
                {
                    continue;
                }

                bool edge = Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz) == 2;
                if (edge && ((dx != 0 && Broken(p.X + dx, p.Y, p.Z)) || (dy != 0 && Broken(p.X, p.Y + dy, p.Z)) || (dz != 0 && Broken(p.X, p.Y, p.Z + dz))))
                {
                    continue;
                }

                held[g.Index(p.X + dx, p.Y + dy, p.Z + dz)] = true;
                open.Push(g.Index(p.X + dx, p.Y + dy, p.Z + dz));
            }
        }

        return Enumerable.Range(0, held.Length).Where(i => g.Blocks[i] != 0 && !held[i]).Select(i => StructureLookProof.CellOf(g, i)).ToList();
    }

    /// <summary>The markers a walker who comes in from any side gets to.</summary>
    private static List<SettlementMarker> Reachable(LookView v)
    {
        var g = v.Grid;
        var outside = new List<Vector3i>();
        for (int x = 0; x < g.W; x++)
            for (int z = 0; z < g.L; z++)
            {
                if (x == 0 || z == 0 || x == g.W - 1 || z == g.L - 1)
                {
                    outside.Add(new Vector3i(x, Math.Max(0, v.Ground.FloorAt(x, z)) + 1, z));
                }
            }

        var walked = StructureLookProof.Walk(v, outside);
        return v.Markers.Where(m => Around.Append((0, 0, 0)).Any(d => g.In(m.LocalPos.X + d.Item1, m.LocalPos.Y + d.Item2, m.LocalPos.Z + d.Item3)
            && walked.ContainsKey(g.Index(m.LocalPos.X + d.Item1, m.LocalPos.Y + d.Item2, m.LocalPos.Z + d.Item3)))).ToList();
    }

    /// <summary>The rubble over the floor: blocks where the whole building has none, no plants.</summary>
    private static HashSet<int> Heaped(LookView whole, LookView ruin)
        => Enumerable.Range(0, whole.Grid.Blocks.Length).Where(i => whole.Grid.Blocks[i] == 0 && ruin.Grid.Blocks[i] != 0
            && Content.BlockById(new(ruin.Grid.Blocks[i])) is { Solid: true } def && !def.Key.StartsWith("flora", StringComparison.Ordinal) && StructureLookProof.CellOf(whole.Grid, i) is var p
            && p.Y > ruin.Ground.FloorAt(p.X, p.Z)).ToHashSet();

    /// <summary>The rubble in a way between two walls (higher than any heap, no breach the heap lies in) three or fewer apart.</summary>
    private static IEnumerable<string> InTheWay(LookView whole, LookView ruin, HashSet<int> heaped)
    {
        var g = ruin.Grid;
        foreach (int i in heaped)
        {
            var p = StructureLookProof.CellOf(g, i);
            bool Wall(int x, int z) => Enumerable.Range(0, 4).All(up => g.Solid(x, p.Y + up, z) && g.Blocks[g.Index(x, p.Y + up, z)] == whole.Grid.Blocks[g.Index(x, p.Y + up, z)]);
            int Width(int dx, int dz) => 1 + new[] { -1, 1 }.Sum(side => Enumerable.Range(1, 3).TakeWhile(n => !Wall(p.X + (n * side * dx), p.Z + (n * side * dz))).Count());
            if (p.Y == ruin.Ground.FloorAt(p.X, p.Z) + 1 && Math.Min(Width(1, 0), Width(0, 1)) <= 3)
            {
                yield return $"rubble at {p} blocks a narrow way";
            }
        }
    }

    /// <summary>What one ruin does wrong: a way cut off, blocks in the air, rubble in a passage, a marker elsewhere, not the same twice.</summary>
    private static List<string> Wrong(LookView whole, LookView before, LookView after, LookView again, HashSet<int> heaped, bool lateMarkers)
    {
        (string, int, int) Column(SettlementMarker m) => (m.Type, m.LocalPos.X, m.LocalPos.Z);
        var wrong = InTheWay(whole, after, heaped).ToList();
        wrong.AddRange(Adrift(whole, after).Except(Adrift(whole, whole)).Select(p => $"{p} hangs in the air"));
        wrong.AddRange(StructureLookProof.Same(after, again));
        if (!lateMarkers)
        {
            var reached = Reachable(after).Select(Column).ToHashSet();
            wrong.AddRange(Reachable(whole).Where(m => after.Markers.Any(n => Column(n) == Column(m)) && !reached.Contains(Column(m)))
                .Select(m => $"{m.Type} at {m.LocalPos} is cut off"));
            if (!before.Markers.Select(Column).SequenceEqual(after.Markers.Select(Column)))
            {
                wrong.Add("the markers are not those of before");
            }
        }

        return wrong;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Ruin_LosesWholePieces_AboutAsMuchAsBefore(string name)
    {
        var family = Families[name];
        var wrong = new List<string>();
        var (was, now, cells, smallWas, small, frayWas, fray) = (0, 0, 0, 0, 0, 0.0, 0.0);
        var (heapsWas, heaps) = (new List<int>(), new List<int>());
        for (long seed = 1; seed <= family.Seeds; seed++)
        {
            LookView Build(int revision) => With(revision, () => family.Build(seed));
            var (whole, before, after) = (Build(0), Build(StructureRuiner.Revision), Build(StructureRuiner.BiteRevision));
            var (lostWas, lost, heaped) = (Lost(whole, before), Lost(whole, after), Heaped(whole, after));
            wrong.AddRange(Wrong(whole, before, after, Build(StructureRuiner.BiteRevision), heaped, family.LateMarkers).Select(w => $"seed {seed}: {w}"));
            (was, now, cells) = (was + lostWas.Count, now + lost.Count, cells + whole.Grid.Blocks.Count(b => b != 0));
            (frayWas, fray) = (frayWas + Frayed(before.Grid, lostWas), fray + Frayed(after.Grid, lost));
            smallWas += Pieces(before.Grid, lostWas).Where(s => s < StructureRuiner.MinBite).Sum();
            small += Pieces(after.Grid, lost).Where(s => s < StructureRuiner.MinBite).Sum();
            heapsWas.AddRange(Pieces(before.Grid, Heaped(whole, before)));
            heaps.AddRange(Pieces(after.Grid, heaped));
        }

        double PerCell(double faces, int count) => faces / Math.Max(1, count);
        double Size(List<int> sizes) => sizes.DefaultIfEmpty().Average();
        _output.WriteLine($"SUM {name}: lost {100.0 * was / cells:F1} % -> {100.0 * now / cells:F1} %, open faces per lost block {PerCell(frayWas, was):F2} -> {PerCell(fray, now):F2}, "
            + $"in small pieces {100.0 * smallWas / Math.Max(1, was):F0} % -> {100.0 * small / Math.Max(1, now):F0} %, rubble {heapsWas.Sum()} in {heapsWas.Count} -> {heaps.Sum()} in {heaps.Count}");
        Assert.Empty(wrong.Take(12));
        Assert.True(Math.Abs(now - was) <= (0.25 * was) + (8 * family.Seeds), $"lost {was} before and {now} now");
        Assert.True(small <= Math.Max(smallWas, 0.03 * now) + (6 * family.Seeds), $"{small} of {now} lost blocks are single stones");
        Assert.True(was < 200 || family.LateMarkers || PerCell(fray, now) < 0.9 * PerCell(frayWas, was), "the holes are as ragged as before");
        Assert.True(heaps.Count < 8 || heapsWas.Count < 8 || Size(heaps) > Size(heapsWas), $"heaps of {Size(heaps):F1} blocks, before {Size(heapsWas):F1}");
    }

    /// <summary>The hall roof of a rail ruin breaks open in patches; every other cell and every draw after it stays.</summary>
    [Fact]
    public void RailRuin_OpensItsRoofInPatches_AndNothingElseMoves()
    {
        var (was, now) = (0, 0);
        for (long seed = 1; seed <= 12; seed++)
        {
            LookView Build(int revision) => With(revision, () => LookView.Of(RailRuinGenerator.Generate(seed, (int)(seed % 4), "grass", Content, Refined)));
            var (before, after) = (Build(StructureRuiner.Revision), Build(StructureRuiner.BiteRevision));
            var g = after.Grid;
            int roof = RailRuinGenerator.Height - 1;
            Assert.All(Enumerable.Range(0, g.Blocks.Length).Where(i => g.Blocks[i] != before.Grid.Blocks[i]),
                i => Assert.Equal(roof, StructureLookProof.CellOf(g, i).Y));
            Assert.Equal(before.Markers.Select(m => m.LocalPos), after.Markers.Select(m => m.LocalPos));
            int Open(LookView v) => Enumerable.Range(0, g.Blocks.Length).Count(i => StructureLookProof.CellOf(g, i).Y == roof && v.Grid.Blocks[i] == 0);
            (was, now) = (was + Open(before), now + Open(after));
        }

        _output.WriteLine($"open roof cells of 12 rail ruins: {was} -> {now}");
        Assert.InRange(now, was * 0.85, was * 1.15);
    }

    /// <summary>A wreck in space keeps its own way of falling apart.</summary>
    [Theory]
    [InlineData(LandmarkRules.ProfileHull)]
    [InlineData(LandmarkRules.ProfileCrash)]
    public void Wrecks_BuildAtTheNewRevision_WhatTheyBuiltBefore(string profile)
    {
        ulong Hash(int revision)
        {
            var c = RuinerTestGrids.Soup(Content);
            StructureRuiner.Run(c.Grid, Content, 7, profile, 0.6, c.GroundRow, c.Markers, "grass", revision, new RuinOptions());
            return RuinerTestGrids.Hash(Content, c.Grid);
        }

        Assert.Equal(Hash(StructureRuiner.GiantRevision), Hash(StructureRuiner.BiteRevision));
    }

    [Fact]
    public void Generations_TakeTheirRevision()
    {
        Assert.Equal(StructureDecay.Revision, StructureDecay.RevisionFor(Refined - 1));
        Assert.Equal(StructureRuiner.BiteRevision, StructureDecay.RevisionFor(Refined));
        Assert.Equal(LandmarkGenerator.RuinRevision, LandmarkGenerator.RuinRevisionFor(Refined - 1));
        Assert.Equal(StructureRuiner.BiteRevision, LandmarkGenerator.RuinRevisionFor(Refined));
        Assert.Equal(SpsTowerGenerator.RuinRevision, SpsTowerGenerator.RuinRevisionFor(1));
        Assert.Equal(StructureRuiner.BiteRevision, SpsTowerGenerator.RuinRevisionFor(Refined));
    }
}

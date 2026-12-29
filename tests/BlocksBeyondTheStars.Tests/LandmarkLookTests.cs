// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4815: the look of every landmark, guide tower and site of a lost civilization, standing and fallen.</summary>
public sealed class LandmarkLookTests
{
    private const long Seed = 9;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>What the rule leaves alone; a hand list may still set cells there.</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "earth_pyramid_great", "earth_pyramid_second", "earth_pyramid_third", "eifelnyde", "earth_sydney_opera", "earth_sps_hq_core",
        "earth_sps_hq_servers", "earth_berlin_tv_tower", "earth_toronto_tower", "earth_new_york_statue", "earth_rio_statue",
        "singer_statue", "soundi_statue", "sample_mine", "sample_store", "sample_tower",
    };

    /// <summary>Round and fluted ruins: a hand list does their cornices, the rule only their broken edges.</summary>
    private static readonly HashSet<string> BrokenOnly = new(StringComparer.Ordinal) { "leaning_tower", "porta_nigra", "portasseum" };

    private static readonly Dictionary<string, StructureTemplate> Templates = Content.Landmarks.Concat(Content.SpsTowers).Concat(Content.CivilizationTemplates)
        .Where(t => !t.IsSource).ToDictionary(t => t.Key);

    private readonly ITestOutputHelper _output;

    public LandmarkLookTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> ByRule => Templates.Values.Where(t => !Plain.Contains(t.Key) && !BrokenOnly.Contains(t.Key) && t.PropPool.Length == 0)
        .Select(t => new object[] { t.Key });

    public static IEnumerable<object[]> Fallen => Templates.Values.Where(t => !Plain.Contains(t.Key) && LandmarkRules.IsRuin(t)).Select(t => new object[] { t.Key });

    public static IEnumerable<object[]> LeftAlone => Templates.Values.Where(t => Plain.Contains(t.Key) || t.PropPool.Length > 0).Select(t => new object[] { t.Key });

    private static LookProfile Kind(StructureTemplate t) => Content.SpsTowers.Contains(t) ? LookProfiles.GuideTower : LookProfiles.OfLandmark(t);

    private static LookProfile ProfileOf(StructureTemplate t) => LookProfiles.Of(LookMask.For(t, 0, Content), Kind(t));

    /// <summary>The grid of a template as its generator fills it.</summary>
    private static (LookView View, List<SettlementMarker> Markers) Intact(StructureTemplate t, int turns)
    {
        bool swap = (turns & 1) == 1;
        var grid = new VoxelGrid(swap ? t.Length : t.Width, t.Height, swap ? t.Width : t.Length);
        LandmarkGenerator.FillBlocks(t, turns, grid, Content, ModuleMaterials.ForSettlement("village", "grass", alien: false, Content));
        var markers = LandmarkGenerator.ReadMarkers(t, turns, grid, Content);
        return (new LookView(grid, markers, LookGround.Row(Math.Clamp(t.GroundRow, 0, t.Height - 1))), markers);
    }

    private static VoxelGrid Copy(VoxelGrid g)
    {
        var copy = VoxelGrid.CopyOf(g.W, g.H, g.L, g.Blocks, g.Mods, g.Shapes);
        copy.Keep.Or(g.Keep);
        copy.Cavity.Or(g.Cavity);
        copy.Air.Or(g.Air);
        return copy;
    }

    private static LandmarkLayout Build(StructureTemplate t, long seed, int turns, bool look, bool? ruin = null)
    {
        if (Content.SpsTowers.Contains(t))
        {
            return SpsTowerGenerator.Build(t, seed, turns, Content, "grass", atmosphere: true, guardPost: true, look: look);
        }

        var civ = Content.Civilizations.FirstOrDefault(c => c.Key == t.Civilization);
        return civ is null ? LandmarkGenerator.Build(t, seed, turns, Content, "grass", ruin, LandmarkGenerator.RuinRevision, look)
            : CivilizationLayouts.Build(t, civ, seed, turns, Content, "sand", LandmarkGenerator.RuinRevision, airless: false, underwater: true, look);
    }

    private static LookView ViewOf(LandmarkLayout l) => LookView.Of(l.Structure, LookGround.Row(l.GroundRow));

    [Theory]
    [MemberData(nameof(ByRule))]
    public void Standing_WearsItsLook_AndPassesTheProofs(string key)
    {
        var t = Templates[key];
        var profile = ProfileOf(t);
        var (before, markers) = Intact(t, 0);
        var grid = Copy(before.Grid);
        var plan = LandmarkLook.Plan(t, 0, grid, markers, t.GroundRow, ruined: false, Seed, Content, Kind(t))!;
        plan.Lay(grid);
        var after = before with { Grid = grid };
        _output.WriteLine(Line(t, before, plan));
        Assert.Empty(StructureLookProof.All(before, after, profile, minimum: key.StartsWith("gt_", StringComparison.Ordinal) ? 0 : 20));
        Assert.All(plan.Cells, c => Assert.False(before.Grid.Keep[c.Index] || before.Grid.Air[c.Index] || before.Grid.Cavity[c.Index]));
        AssertPocketsStayShut(before.Grid, grid);
    }

    private static string Line(StructureTemplate t, LookView before, LookPlan plan)
    {
        double best = double.MaxValue;
        for (int n = 0; n < 3; n++)
        {
            var clock = Stopwatch.StartNew();
            LandmarkLook.Plan(t, 0, before.Grid, (List<SettlementMarker>)before.Markers, t.GroundRow, ruined: false, Seed, Content, Kind(t));
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
        }

        int densest = plan.Cells.GroupBy(c => StructureLookProof.CellOf(before.Grid, c.Index) is var p ? (p.X / 16, p.Y / 16, p.Z / 16) : default)
            .Select(g => g.Count()).DefaultIfEmpty().Max();
        string kinds = string.Join(" ", plan.Cells.GroupBy(c => c.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
        return $"{t.Key}\t{plan.Count}\t{plan.Added}\t{densest}\t{StructureLookProof.OuterCells(before)}\t{best:0} ms\t{kinds}";
    }

    /// <summary>What closes an air pocket stays a full cube: its air would run out into the sea.</summary>
    private static void AssertPocketsStayShut(VoxelGrid before, VoxelGrid after)
    {
        for (int i = 0; i < before.Blocks.Length; i++)
        {
            if (!before.Air[i])
            {
                continue;
            }

            var p = StructureLookProof.CellOf(before, i);
            foreach (var d in HullEdgeForms.Sides)
            {
                Assert.Equal(before.ShapeAt(p.X + d.X, p.Y + d.Y, p.Z + d.Z), after.ShapeAt(p.X + d.X, p.Y + d.Y, p.Z + d.Z));
            }
        }
    }

    [Theory]
    [MemberData(nameof(ByRule))]
    public void Turned_WearsTheSameLook(string key)
    {
        var t = Templates[key];
        Dictionary<Shared.Geometry.Vector3i, (LookKind Kind, ushort Block, int Shape)> Look(int turns)
        {
            var (view, markers) = Intact(t, turns);
            return LandmarkLook.Plan(t, turns, view.Grid, markers, t.GroundRow, ruined: false, Seed, Content, Kind(t))!.Cells.Where(c => c.Kind != LookKind.Part)
                .ToDictionary(c => StructureLookProof.CellOf(view.Grid, c.Index), c => (c.Kind, c.Block, c.Shape));
        }

        var look = Look(0);
        for (int turns = 1; turns < 4; turns++)
        {
            var turned = Look(turns);
            Assert.Equal(look.Count, turned.Count);
            foreach (var (p, cell) in look)
            {
                var (x, z) = LandmarkGenerator.Turn(p.X, p.Z, t.Width, t.Length, turns);
                Assert.True(turned.TryGetValue(new(x, p.Y, z), out var other) && other.Kind == cell.Kind && other.Block == cell.Block
                    && StructureLookForms.Same(other.Shape, LookTurns.Turn(cell.Shape, turns)), $"{key} turned {turns}: {p} {cell} is {other}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Fallen))]
    public void Fallen_KeepsBlocksMarkersAndCaves(string key)
    {
        var t = Templates[key];
        for (int turns = 0; turns < 3; turns++)
        {
            LandmarkLayout plain = Build(t, Seed + turns, turns, look: false), look = Build(t, Seed + turns, turns, look: true);
            LookView before = ViewOf(plain), after = ViewOf(look);
            _output.WriteLine($"{key}\t{turns}\t{StructureLookProof.Changed(before, after).Count}");
            Assert.True(StructureLookProof.Changed(before, after).Count > 0 || key == "gt_red_basin", $"{key} has no look"); // a bowl of three walls
            Assert.Empty(StructureLookProof.OnlyTheLookDiffers(before, after));
            Assert.Empty(StructureLookProof.NothingHangs(before, after));
            Assert.Empty(StructureLookProof.WithinLimits(before, after, ProfileOf(t)));
            Assert.Equal((plain.CavityCount, plain.HasAirPockets, plain.GroundRow), (look.CavityCount, look.HasAirPockets, look.GroundRow));
        }
    }

    [Theory]
    [MemberData(nameof(LeftAlone))]
    public void LeftAlone_ChangesOnlyWhereAHandListSaysSo(string key)
    {
        var t = Templates[key];
        LookView before = ViewOf(Build(t, Seed, 1, look: false)), after = ViewOf(Build(t, Seed, 1, look: true));
        int listed = Content.GetStructureTrim(key)?.Cells.Count ?? 0;
        Assert.InRange(StructureLookProof.Changed(before, after).Count, 0, listed);
    }

    [Fact(Skip = "engine: a roof edge is not cut where the space under it is covered, so a cornice over pillars is cut in patches")]
    public void ACorniceOverPillars_IsCutOverItsWholeLength()
    {
        var t = Templates["earth_brandenburg_gate"];
        var (before, markers) = Intact(t, 0);
        var plan = StructureLook.Plan(before.Grid, markers, Content, LookProfiles.Landmark, LookGround.Row(t.GroundRow), Seed)!;
        var cut = plan.Cells.Select(c => StructureLookProof.CellOf(before.Grid, c.Index)).ToHashSet();
        Assert.All(Enumerable.Range(10, 42), x => Assert.Contains(new Shared.Geometry.Vector3i(x, 22, 1), cut));
    }

    [Fact]
    public void EveryNameHere_IsATemplate()
        => Assert.Empty(Plain.Concat(BrokenOnly).Where(k => !Templates.ContainsKey(k)));
}

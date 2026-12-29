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
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4818: the hand lists <c>tools/landmarks/structure_trims.py</c> writes for the giants no rule can refine.</summary>
public sealed class LandmarkTrimListTests
{
    private const int PerChunk = 256;

    private static readonly GameContent Content = TestContent.Shared;

    private static readonly string[] Standing =
    {
        "earth_sydney_opera", "earth_pyramid_second", "earth_pyramid_third", "earth_new_york_statue", "earth_rio_statue", "singer_statue",
        "soundi_statue", "earth_berlin_tv_tower", "earth_toronto_tower",
    };

    private static readonly string[] Ruins = { "leaning_tower", "porta_nigra", "portasseum", "eifelnyde", "earth_pyramid_great" };

    private readonly ITestOutputHelper _output;

    public LandmarkTrimListTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> StandingKeys => Standing.Select(k => new object[] { k });

    public static IEnumerable<object[]> RuinKeys => Ruins.Select(k => new object[] { k });

    public static IEnumerable<object[]> AllKeys => Standing.Concat(Ruins).Select(k => new object[] { k });

    private static StructureTemplate Template(string key) => Content.Landmarks.Single(t => t.Key == key);

    private static LandmarkLayout Build(StructureTemplate t, long seed, int turns, bool look, GameContent? content = null, bool? ruin = null)
        => LandmarkGenerator.Build(t, seed, turns, content ?? Content, "grass", ruin, LandmarkGenerator.RuinRevision, look);

    private static LookView ViewOf(LandmarkLayout l) => LookView.Of(l.Structure, LookGround.Row(l.GroundRow));

    private static int At(VoxelGrid g, StructureTemplate t, StructureTrimCell c, int turns)
    {
        var (x, z) = LandmarkGenerator.Turn(c.X, c.Z, t.Width, t.Length, turns);
        return g.Index(x, c.Y, z);
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void EveryListedCell_CutsAPlainOuterEdge(string key)
    {
        var t = Template(key);
        var cells = Content.GetStructureTrim(key)!.Cells;
        var g = ViewOf(Build(t, 1, 0, look: false, ruin: false)).Grid;
        var listed = cells.Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        var wrong = new List<string>();
        foreach (var c in cells)
        {
            int i = At(g, t, c, 0);
            string at = $"{key} ({c.X}, {c.Y}, {c.Z})";
            if (Content.GetBlock(c.Expect)?.NumericId.Value != g.Blocks[i] || c.Block is not null || c.Tint is not null)
            {
                wrong.Add($"{at} expects {c.Expect}");
            }

            if ((BlockShape)c.Form is not (BlockShape.Ramp or BlockShape.CornerRamp or BlockShape.InnerCornerRamp)
                || (BlockShape)ShapeCode.ShapeOf(StructureLookProof.ShapeOf(g, i)) is not (BlockShape.Cube or BlockShape.Pyramid))
            {
                wrong.Add($"{at} may not become form {c.Form}");
            }

            if (g.Keep[i] || g.Air[i] || g.Cavity[i])
            {
                wrong.Add($"{at} is kept");
            }

            wrong.AddRange(CutSides(c.PackedShape()).Select(s => (s.X + c.X, s.Y + c.Y, s.Z + c.Z))
                .Where(n => g.Solid(n.Item1, n.Item2, n.Item3) && !listed.Contains(n)).Select(n => $"{at} is cut toward the block at {n}"));
        }

        Assert.Empty(wrong.Take(8));
    }

    /// <summary>The sides whose common edge a form takes off over its whole length.</summary>
    private static IEnumerable<Vector3i> CutSides(int shape)
    {
        const int N = StructureLookForms.N;
        bool[] body = StructureLookForms.Of(shape);
        var sides = HullEdgeForms.Sides;
        for (int a = 0; a < 6; a++)
            for (int b = a + 1; b < 6; b++)
            {
                var both = new Vector3i(sides[a].X + sides[b].X, sides[a].Y + sides[b].Y, sides[a].Z + sides[b].Z);
                if ((a ^ 1) == b)
                {
                    continue;
                }

                int Along(int way, int k) => way > 0 ? N - 1 : way < 0 ? 0 : k;
                if (Enumerable.Range(0, N).All(k => !body[(((Along(both.X, k) * N) + Along(both.Y, k)) * N) + Along(both.Z, k)]))
                {
                    yield return sides[a];
                    yield return sides[b];
                }
            }
    }

    [Theory]
    [MemberData(nameof(StandingKeys))]
    public void Standing_WearsItsListOnEveryTurn_AndNothingElse(string key)
    {
        var t = Template(key);
        var cells = Content.GetStructureTrim(key)!.Cells;
        for (int turns = 0; turns < 4; turns++)
        {
            LookView before = ViewOf(Build(t, 5, turns, look: false)), after = ViewOf(Build(t, 5, turns, look: true));
            var changed = StructureLookProof.Changed(before, after);
            Assert.Equal(cells.Select(c => At(after.Grid, t, c, turns)).Order(), changed);
            Assert.All(cells, c => Assert.True(StructureLookForms.Same(StructureLookProof.ShapeOf(after.Grid, At(after.Grid, t, c, turns)),
                LookTurns.Turn(c.PackedShape(), turns)), $"{key} turned {turns}: ({c.X}, {c.Y}, {c.Z})"));
            Assert.Empty(StructureLookProof.OnlyTheLookDiffers(before, after));
            Assert.Empty(StructureLookProof.NothingHangs(before, after));
            Assert.Empty(StructureLookProof.WithinLimits(before, after, LookProfiles.Landmark with { MaxPerChunk = PerChunk }, minimum: 40));
        }
    }

    [Theory]
    [MemberData(nameof(StandingKeys))]
    public void Standing_KeepsItsWaysDoorsAndAir(string key)
    {
        var t = Template(key);
        LookView before = ViewOf(Build(t, 5, 0, look: false)), after = ViewOf(Build(t, 5, 0, look: true));
        Assert.Empty(StructureLookProof.WaysStay(before, after));
        Assert.Empty(StructureLookProof.DoorsStay(before, after));
        Assert.Empty(StructureLookProof.AirStays(before, after));
    }

    [Theory]
    [MemberData(nameof(RuinKeys))]
    public void Ruin_WearsWhatStillStandsOfItsList(string key)
    {
        var t = Template(key);
        var trim = Content.GetStructureTrim(key)!;
        for (int seed = 0; seed < 3; seed++)
        {
            int turns = seed + 1;
            Assert.True(LandmarkRules.IsRuin(t));
            LookView before = ViewOf(Build(t, 40 + seed, turns, look: false)), after = ViewOf(Build(t, 40 + seed, turns, look: true));
            int stands = 0, laid = 0;
            foreach (var c in trim.Cells)
            {
                int i = At(before.Grid, t, c, turns);
                if (before.Grid.Blocks[i] == Content.GetBlock(c.Expect)!.NumericId.Value && (BlockShape)ShapeCode.ShapeOf(StructureLookProof.ShapeOf(before.Grid, i)) is BlockShape.Cube or BlockShape.Pyramid)
                {
                    stands++;
                    laid += StructureLookForms.Same(StructureLookProof.ShapeOf(after.Grid, i), LookTurns.Turn(c.PackedShape(), turns)) ? 1 : 0;
                }
            }

            var changed = StructureLookProof.Changed(before, after);
            _output.WriteLine($"{key}\tseed {40 + seed}\tlisted {trim.Cells.Count}\tstanding {stands}\tlaid {laid}\tlook {changed.Count}\tadded {changed.Count(i => before.Grid.Blocks[i] == 0)}");
            Assert.InRange(laid, stands * 9 / 10, stands);
            Assert.InRange(changed.Count, 1, LookProfiles.Landmark.MaxCells);
            Assert.Empty(StructureLookProof.OnlyTheLookDiffers(before, after));
            Assert.Empty(StructureLookProof.NothingHangs(before, after));
            Assert.Empty(StructureLookProof.WaysStay(before, after));
            Assert.Empty(StructureLookProof.DoorsStay(before, after));
            Assert.Empty(StructureLookProof.WithinLimits(before, after, LookProfiles.ByName(trim.Profile) ?? LookProfiles.Landmark));
        }
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void WithoutTheLook_AListChangesNothing(string key)
    {
        var bare = TestContent.Fresh();
        bare.SetStructureTrims(Array.Empty<StructureTrim>());
        var t = Template(key);
        Assert.Empty(StructureLookProof.Same(ViewOf(Build(t, 7, 1, look: false, bare)), ViewOf(Build(t, 7, 1, look: false))));
    }
}

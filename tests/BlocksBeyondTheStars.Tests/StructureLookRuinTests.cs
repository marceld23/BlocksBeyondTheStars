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

/// <summary>#4813: how a ruin breaks (<see cref="RuinCutter"/>), first on small walls, then on the shipped ruins and monuments.</summary>
public sealed class StructureLookRuinTests
{
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;

    private static readonly LookProfile All = new() { RuinEdges = 1, Rubble = 1 };

    private readonly ITestOutputHelper _output;

    public StructureLookRuinTests(ITestOutputHelper output) => _output = output;

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    // ---------------------------------------------------------------- the rules on small walls

    /// <summary>A grid with a stone floor in row 0, the boxes that stand, and what falls before the look is laid.</summary>
    private static VoxelGrid Fallen(LookProfile profile, (int X, int Y, int Z) size, Action<VoxelGrid> build, Action<VoxelGrid> fall,
        List<SettlementMarker>? markers = null)
    {
        markers ??= new List<SettlementMarker>();
        var grid = new VoxelGrid(size.X, size.Y, size.Z);
        Box(grid, 0, 0, 0, size.X - 1, 0, size.Z - 1, "stone");
        build(grid);
        var plan = StructureLook.Plan(grid, markers, Content, profile, LookGround.Row(0), 3);
        fall(grid);
        plan.LayRuin(grid, markers, LookGround.Row(0));
        return grid;
    }

    private static void Box(VoxelGrid grid, int x0, int y0, int z0, int x1, int y1, int z1, string? key = "bricks")
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                {
                    grid.Set(x, y, z, key is null ? (ushort)0 : Id(key));
                }
    }

    private static int Slope(int flat, int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[low]);

    /// <summary>A wall that came down in steps of one is one slope; the flat rest of its top stays, for a cut there would be a tooth.</summary>
    [Fact]
    public void StepsOfAWall_BecomeOneSlope_AndItsFlatTopStays()
    {
        var g = Fallen(All, (14, 10, 5), g => Box(g, 1, 1, 2, 12, 8, 2), g =>
        {
            for (int n = 0; n < 5; n++)
            {
                Box(g, 8 + n, 7 - n, 2, 8 + n, 8, 2, null);
            }
        });

        for (int n = 1; n < 5; n++)
        {
            Assert.True(StructureLookForms.Same(Slope(0, 2), g.ShapeAt(7 + n, 7 - n, 2)), $"step {n}");
        }

        for (int x = 2; x < 7; x++)
        {
            Assert.Equal(0, g.ShapeAt(x, 8, 2));
        }
    }

    /// <summary>The same stair hanging over a hole breaks at its underside.</summary>
    [Fact]
    public void StepsOverAHole_AreCutFromBelow()
    {
        var g = Fallen(All, (14, 10, 5), g => Box(g, 1, 1, 2, 12, 8, 2), g =>
        {
            for (int n = 0; n < 4; n++)
            {
                Box(g, 5 + n, 1, 2, 5 + n, 2 + n, 2, null);
            }
        });

        for (int n = 0; n < 3; n++)
        {
            Assert.True(StructureLookForms.Same(Slope(1, 2), g.ShapeAt(5 + n, 3 + n, 2)), $"step {n} is {g.ShapeAt(5 + n, 3 + n, 2)}");
        }
    }

    [Fact]
    public void BlockAloneOnAWall_IsSmaller_AndALedgeOfAThickMassBreaksToItsOpenSide()
    {
        var tooth = Fallen(All, (12, 7, 5), g => Box(g, 1, 1, 2, 10, 4, 2), g =>
        {
            Box(g, 1, 4, 2, 4, 4, 2, null);
            Box(g, 6, 4, 2, 10, 4, 2, null);
        });
        Assert.NotEqual(0, tooth.ShapeAt(5, 4, 2));

        var ledge = Fallen(All, (12, 7, 9), g => Box(g, 1, 1, 1, 10, 4, 7), g => Box(g, 1, 3, 1, 10, 4, 4, null));
        var edge = Enumerable.Range(2, 8).Select(x => ledge.ShapeAt(x, 4, 5)).ToList();
        Assert.All(edge, shape => Assert.True(shape == 0 || shape == Slope(0, 5)));
        Assert.True(edge.Contains(0) && edge.Contains(Slope(0, 5)), "a high edge breaks in stretches");
        Assert.All(Enumerable.Range(2, 8), x => Assert.Equal(0, ledge.ShapeAt(x, 4, 6)));

        var step = Fallen(All, (12, 7, 9), g => Box(g, 1, 1, 1, 10, 4, 7), g => Box(g, 1, 4, 1, 10, 4, 4, null));
        Assert.All(Enumerable.Range(2, 8), x => Assert.Equal(Slope(0, 5), step.ShapeAt(x, 4, 5)));
    }

    [Fact]
    public void Rubble_LeansAgainstItsWall_AndIsAPieceInTheOpen()
    {
        var g = Fallen(All, (12, 7, 9), g => Box(g, 1, 1, 2, 10, 5, 2), g =>
        {
            Box(g, 4, 1, 3, 4, 1, 3);
            Box(g, 8, 1, 6, 8, 1, 6);
        });
        var form = (BlockShape)ShapeCode.ShapeOf(g.ShapeAt(4, 1, 3));
        Assert.Contains(form, new[] { BlockShape.Ramp, BlockShape.LowRamp, BlockShape.Slab });
        Assert.True(form == BlockShape.Slab || StructureLookForms.Same(ShapeCode.WithShape(Slope(0, 4), (int)form), g.ShapeAt(4, 1, 3)));
        Assert.Contains((BlockShape)ShapeCode.ShapeOf(g.ShapeAt(8, 1, 6)), new[] { BlockShape.QuarterCube, BlockShape.Slab, BlockShape.LowRamp });
    }

    /// <summary>Every block of a broken wall that must stay whole: under a find, beside a door, a rune, beside a ladder, kept by the
    /// generator, on the wall of a room that is still closed.</summary>
    [Fact]
    public void WhatHoldsSomething_Stays()
    {
        var markers = new List<SettlementMarker> { new("loot", new Vector3i(2, 4, 2)), new("door", new Vector3i(11, 1, 2)) };
        var g = Fallen(All, (24, 8, 7), g => Box(g, 1, 1, 2, 22, 5, 2), g =>
        {
            Box(g, 1, 4, 2, 2, 5, 2, null);   // the find lies on (2, 3, 2)
            Box(g, 11, 1, 2, 11, 5, 2, null);  // the door between (10, …) and (12, …)
            Box(g, 15, 4, 2, 15, 5, 2, null);
            Box(g, 16, 4, 2, 16, 4, 2, "rune_stone");
            Box(g, 18, 5, 2, 22, 5, 2, null);
            g.Keep[g.Index(17, 5, 2)] = true;
            Box(g, 20, 4, 2, 22, 4, 2, null);
            Box(g, 19, 4, 3, 19, 4, 3, "ladder");
        }, markers);
        foreach (var (x, y) in new[] { (2, 3), (10, 1), (10, 2), (10, 3), (12, 1), (12, 2), (12, 3), (16, 4), (15, 3), (17, 5), (19, 4) })
        {
            Assert.True(g.ShapeAt(x, y, 2) == 0, $"({x}, {y}) lost its cube");
        }

        // A tight room with a step in its roof: the roof breaks outside, but not where the room lies beside it.
        var room = Fallen(All, (9, 9, 9), g => { Box(g, 1, 1, 1, 7, 6, 7); Box(g, 2, 1, 2, 6, 4, 6, null); }, g => Box(g, 1, 6, 1, 7, 6, 7, null));
        Assert.All(room.Shapes.Keys, i => Assert.Equal(5, StructureLookProof.CellOf(room, i).Y));
        Assert.All(room.Shapes.Keys, i => Assert.True(StructureLookProof.CellOf(room, i) is var p && (p.X is 1 or 7 || p.Z is 1 or 7)));
    }

    // ---------------------------------------------------------------- the shipped ruins

    /// <summary>The same ruin without a look: every profile emptied, the decay as it is.</summary>
    internal static LookView Plain(Func<LookView> build)
    {
        LookProfiles.Swap = _ => new LookProfile();
        try
        {
            return build();
        }
        finally
        {
            LookProfiles.Swap = null;
        }
    }

    private static LookView FromSource(string key, string settings, long seed, string surface)
    {
        var source = StructureSources.Get(key)!;
        Assert.True(StructureSources.TryParseParams(source, Content, settings, out var values, out string error), error);
        var b = source.Build(new StructureBuildRequest(Content, seed) { Params = values, Surface = surface, Generation = Refined, Look = true });
        return LookView.Of(b, LookGround.Row(b.GroundRow));
    }

    /// <summary>What a ruin must keep whatever its look: blocks, markers, runes; nothing hangs, nothing lies on a form that does not
    /// carry it, no chunk is overfull.</summary>
    private static List<string> Wrong(LookView before, LookView after, LookProfile limits)
    {
        var wrong = StructureLookProof.OnlyTheLookDiffers(before, after);
        wrong.AddRange(StructureLookProof.NothingHangs(before, after));
        wrong.AddRange(StructureLookProof.WithinLimits(before, after, limits));
        var g = after.Grid;
        ushort rune = Id("rune_stone");
        foreach (int i in StructureLookProof.Changed(before, after))
        {
            var p = StructureLookProof.CellOf(g, i);
            int shape = StructureLookProof.ShapeOf(g, i);
            if (before.Grid.Blocks[i] == rune)
            {
                wrong.Add($"the rune at {p} has another form");
            }

            if (before.Grid.Blocks[i] != 0 && ShapeCode.UpFaceOf(shape) == 0 && g.Solid(p.X, p.Y + 1, p.Z))
            {
                wrong.Add($"{p} lost its top under what lies on it");
            }
        }

        return wrong;
    }

    private void Tell(string what, List<int> counts, List<int> added)
    {
        counts.Sort();
        _output.WriteLine($"{what}: look {counts[0]} / {counts[counts.Count / 2]} / {counts[^1]}, added at most {added.Max()}");
    }

    public static IEnumerable<object[]> Monuments => MonumentGenerator.ArchetypesGen21.Select(a => new object[] { a });

    [Theory]
    [MemberData(nameof(Monuments))]
    public void Monument_KeepsRunesCacheAndPlinth(string archetype)
    {
        var (counts, added) = (new List<int>(), new List<int>());
        for (int seed = 1; seed <= 24; seed++)
        {
            string surface = seed % 3 == 0 ? "sand" : seed % 3 == 1 ? "stone" : "grass";
            LookView Build() => LookView.Of(MonumentGenerator.Generate(archetype, seed, surface, Content, withCache: true, terrainGeneration: Refined));
            var (before, after) = (Plain(Build), Build());
            Assert.Empty(Wrong(before, after, MonumentGenerator.IsFossil(archetype) ? LookProfiles.Fossil : LookProfiles.Monument));
            var changed = StructureLookProof.Changed(before, after);
            Assert.DoesNotContain(changed, i => StructureLookProof.CellOf(before.Grid, i).Y == 0);
            Assert.All(changed.Where(i => before.Grid.Blocks[i] == 0), i => Assert.True(archetype == "gate" && StructureLookProof.CellOf(before.Grid, i) is var p
                && before.Grid.Solid(p.X, p.Y - 1, p.Z), "only the gate's cornice gets blocks, on its lintel"));
            counts.Add(changed.Count);
            added.Add(changed.Count(i => before.Grid.Blocks[i] == 0));
        }

        Tell(archetype, counts, added);
    }

    [Theory]
    [InlineData("settlement", "tier=village;ruined=true", 12)]
    [InlineData("fallen_ruin", "tier=town", 12)]
    [InlineData("fallen_ruin", "tier=city", 4)]
    [InlineData("sps_lab", "", 12)]
    [InlineData("ancient_ruin", "", 6)]
    public void Ruin_KeepsBlocksAndMarkers(string source, string settings, int seeds)
    {
        var (counts, added) = (new List<int>(), new List<int>());
        for (int seed = 1; seed <= seeds; seed++)
        {
            LookView Build() => FromSource(source, settings, seed, "grass");
            var (before, after) = (Plain(Build), Build());
            Assert.Empty(Wrong(before, after, new LookProfile()));
            var changed = StructureLookProof.Changed(before, after);
            counts.Add(changed.Count);
            added.Add(changed.Count(i => before.Grid.Blocks[i] == 0));
        }

        Tell(source + " " + settings, counts, added);
        Assert.True(counts[counts.Count / 2] > 0, "most of these ruins have no broken edge");
    }

    /// <summary>A labyrinth as it stands in the world, for the climb test too.</summary>
    internal static LookView Maze(string key, long seed, bool look)
    {
        var site = Content.CivilizationTemplates.First(t => t.Key == key);
        var civ = Content.Civilizations.First(c => c.Key == site.Civilization);
        var built = SourceTemplates.Build(site, Content, seed, "grass", null, Refined, out string failure) ?? throw new InvalidOperationException(failure);
        var l = BuiltConverters.ToLandmarkLayout(built, site, seed, Content, "grass", LandmarkGenerator.RuinRevisionFor(Refined),
            CivilizationLayouts.RuinOptionsOf(civ, airless: false, underwater: false),
            new CivilizationPropDress(civ, seed, Content, CivilizationLayouts.MaterialsOf(civ, "grass", Content)), look);
        return LookView.Of(l.Structure, LookGround.Row(l.GroundRow));
    }

    [Theory]
    [InlineData("lb_maze_s", 3)]
    [InlineData("lb_maze_m", 1)]
    [InlineData("lb_maze_l", 1)]
    public void Labyrinth_ChangesOnlyHeadsAndHighEdges(string key, int seeds)
    {
        var (counts, added) = (new List<int>(), new List<int>());
        for (int seed = 1; seed <= seeds; seed++)
        {
            var (before, after) = (Maze(key, seed, false), Maze(key, seed, true));
            Assert.Empty(Wrong(before, after, LookProfiles.Maze));
            var changed = StructureLookProof.Changed(before, after);
            counts.Add(changed.Count);
            added.Add(changed.Count(i => before.Grid.Blocks[i] == 0));
        }

        Tell(key, counts, added);
        Assert.True(counts[0] > 0 && added.Max() == 0);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4817: the look of the vaults, the Guardian core's chamber, the Singing Shrine, the Sealed Observatory and Soaniri's places. Their
/// builders write cell by cell, so everything here goes through the sinks a server and the editor use.
/// </summary>
public sealed class StoryLookTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;
    private const int Surface = 40;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>What must never take a form: runes, crystals, panes, lamps, and everything that does something.</summary>
    private static readonly HashSet<ushort> Whole = Content.Blocks.Values
        .Where(b => b.Key is "rune_stone" or "glass" or "chime" or "paper_lantern" || b.Category is "ore" or "light" or "machine").Select(b => b.NumericId.Value).ToHashSet();

    public static readonly TheoryData<string, string, int, int> Sites = new()
    {
        { "vault", "", 20, 60 },
        { "vault", "crystal=true", 12, 60 },
        { "vault", "wellhead=true", 30, 60 },
        { "vault", "wellhead=true;crystal=true", 25, 60 },
        { "guardian_core", "", 50, 80 },
        { "singing_shrine", "", 20, 40 },
        { "sealed_observatory", "", 30, 45 },
        { SoaniriBuilder.MirunKey, "", 140, 160 },
        { SoaniriBuilder.OrnasaKey, "", 90, 300 },
        { SoaniriBuilder.ChoirTowerKey, "", 300, 420 },
    };

    private readonly ITestOutputHelper _output;

    public StoryLookTests(ITestOutputHelper output) => _output = output;

    private static LookView Site(string key, string settings, long seed, int generation)
    {
        var source = StructureSources.Get(key)!;
        Assert.True(StructureSources.TryParseParams(source, Content, settings, out var values, out string error), error);
        var b = source.Build(new StructureBuildRequest(Content, seed) { Params = values, Surface = "stone", Generation = generation, Look = true });
        return LookView.Of(b, LookGround.Row(b.GroundRow));
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void EverySite_ShowsTheLook_AndStaysTheSamePlace(string key, string settings, int least, int most)
    {
        var counts = new List<(int Cells, int Added, int Outer)>();
        for (long seed = 1; seed <= 12; seed++)
        {
            var (before, after) = (Site(key, settings, seed, Before), Site(key, settings, seed, Refined));
            var limits = LookProfiles.Story with { MaxCells = most, MaxAdded = 120 };
            var wrong = StructureLookProof.OnlyTheLookDiffers(before, after);
            wrong.AddRange(StructureLookProof.WaysStay(before, after));
            wrong.AddRange(StructureLookProof.AirStays(before, after));
            wrong.AddRange(StructureLookProof.NothingHangs(before, after, buried: key == "vault"));
            wrong.AddRange(StructureLookProof.WithinLimits(before, after, limits, least));
            Assert.True(wrong.Count == 0, $"seed {seed}: " + string.Join(" | ", wrong));
            Assert.Empty(StructureLookProof.Same(after, Site(key, settings, seed, Refined)));
            Assert.All(after.Grid.Shapes.Where(s => s.Value != 0), s => Assert.DoesNotContain(after.Grid.Blocks[s.Key], Whole));
            var changed = StructureLookProof.Changed(before, after);
            counts.Add((changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0), StructureLookProof.OuterCells(before)));
        }

        counts.Sort();
        _output.WriteLine($"{key} {settings}: {counts[0].Cells} / {counts[6].Cells} / {counts[^1].Cells} cells of the look, up to {counts.Max(c => c.Added)} added, {counts[6].Outer} outer cells");
    }

    /// <summary>What stands is smooth: no slope alone, but for the four arms of Mirun's bell post, one to each side.</summary>
    [Theory]
    [InlineData("guardian_core")]
    [InlineData("sealed_observatory")]
    [InlineData("singing_shrine")]
    [InlineData(SoaniriBuilder.MirunKey)]
    [InlineData(SoaniriBuilder.ChoirTowerKey)]
    public void WhatStands_HasNoSlopeAlone(string key)
    {
        var (before, after) = (Site(key, "", 3, Before), Site(key, "", 3, Refined));
        var alone = StructureLookProof.NoLonelySlope(before, after);
        Assert.Equal(key == SoaniriBuilder.MirunKey ? 4 : 0, alone.Count);
    }

    // ---------------------------------------------------------------- a world of hills

    /// <summary>A world with hills (and water up to a row), as a server's sink sees it: every write lands in it, and the loot of a spot is
    /// drawn from the shared stream the moment it is marked.</summary>
    private sealed class Hills : IStructureCellSink
    {
        private readonly Func<int, int, int> _ground;
        private readonly int _water;
        private readonly Random? _loot;

        public Hills(Func<int, int, int> ground, int water = int.MinValue, Random? loot = null) => (_ground, _water, _loot) = (ground, water, loot);

        public Dictionary<Vector3i, (ushort Block, int Shape)> Cells { get; } = new();

        public List<string> Marks { get; } = new();

        public void Set(int x, int y, int z, BlockId block, int tint, int glow, int shape) => Cells[new Vector3i(x, y, z)] = (block.Value, shape);

        public BlockId Get(int x, int y, int z) => Cells.TryGetValue(new Vector3i(x, y, z), out var c) ? new(c.Block)
            : new(y <= _ground(x, z) ? Id("stone") : y <= _water ? Id("water") : (ushort)0);

        public void Mark(string type, int x, int y, int z, string data) => Marks.Add($"{type} {x} {y} {z} {data} {_loot?.Next()}");

        public bool Free(int x, int y, int z) => Get(x, y, z).IsAir;

        public (ushort Block, int Shape) At(int x, int y, int z) => Cells.TryGetValue(new Vector3i(x, y, z), out var c) ? c : (Get(x, y, z).Value, 0);
    }

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static int Hill(int x, int z) => Surface + (int)(3.5 * SoaniriBuilder.Hash("hill", "t", Math.DivRem(x + 300, 4, out _), Math.DivRem(z + 300, 4, out _)));

    /// <summary>What a server does for a vault: build, then the look, then the puzzle through a sink of its own.</summary>
    private static (Hills World, int NextRoll) Vault(int seed, bool look, int? waterTop = null, bool crystal = false)
    {
        var rng = new Random(seed);
        var world = new Hills(waterTop is null ? Hill : (_, _) => Surface, waterTop ?? int.MinValue, rng);
        IStructureCellSink sink = look ? StructureLookSink.For(world, Refined) : StructureLookSink.For(world, Before);
        VaultBuilder.Build(sink, Content, 7, -3, waterTop is null ? Hill(7, -3) : Surface, waterTop, rng, waterTop is null ? Hill : (_, _) => Surface);
        (sink as StructureLookSink)?.Finish("story", Content, seed, VaultBuilder.FloorY(Hill(7, -3)));
        if (crystal)
        {
            VaultBuilder.BuildCrystalPuzzle(world, Content, 7, -3, VaultBuilder.FloorY(waterTop is null ? Hill(7, -3) : Surface));
        }

        return (world, rng.Next());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AVaultsLoot_IsRolledTheSame_AndItsShaftStaysFree(bool well, bool crystal)
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            int? water = well ? Surface + 6 : null;
            var (plain, roll) = Vault(seed, look: false, water, crystal);
            var (fine, sameRoll) = Vault(seed, look: true, water, crystal);
            Assert.Equal(roll, sameRoll);
            Assert.Equal(plain.Marks, fine.Marks);
            Assert.All(plain.Cells.Values, c => Assert.Equal(0, c.Shape));
            foreach (var (cell, c) in plain.Cells.Where(c => c.Value.Block != 0))
            {
                Assert.True(fine.Cells[cell].Block == c.Block, $"seed {seed}: {cell}");
            }

            int surface = water is null ? Hill(7, -3) : Surface, floor = VaultBuilder.FloorY(surface);
            for (int y = floor; y <= (water ?? surface) + 1; y++)
                for (int x = 6; x <= 7; x++)
                    for (int z = -4; z <= -3; z++)
                    {
                        Assert.True(fine.Free(x, y, z), $"seed {seed}: {x} {y} {z} lies in the shaft");
                    }

            foreach (var (cell, c) in fine.Cells.Where(c => c.Value.Shape != 0 && (!plain.Cells.TryGetValue(c.Key, out var was) || was.Block == 0)))
            {
                Assert.True(HullEdgeForms.Sides.Any(d => fine.At(cell.X + d.X, cell.Y + d.Y, cell.Z + d.Z) is var beside && beside.Block != 0
                    && StructureLookForms.Contact(c.Shape, beside.Shape, d.X, d.Y, d.Z) > 0), $"seed {seed}: {cell} hangs free");
                Assert.True(cell.Y < surface || !well || cell.Y > water, $"seed {seed}: {cell} stands in the water");
            }
        }
    }

    [Fact]
    public void ACrystalVaultsWires_LieOpenToTheRoom()
    {
        var (world, _) = Vault(4, look: true, crystal: true);
        int floor = VaultBuilder.FloorY(Hill(7, -3)), wires = 0;
        foreach (var mark in world.Marks.Where(m => m.StartsWith(TemplateDevices.Marker, StringComparison.Ordinal)))
        {
            var at = mark.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(3).Select(int.Parse).ToArray();
            int x = at[0] - 7, z = at[2] + 3;
            if (z == 4 && Math.Abs(x) < 4)
            {
                Assert.True(world.Free(at[0], at[1], at[2] - 1), mark);
                wires++;
            }
            else if (z == 3)
            {
                Assert.True(world.Free(at[0] - Math.Sign(x), at[1], at[2]), mark);
                wires++;
            }
        }

        Assert.Equal(16, wires);
        Assert.NotEqual(0, world.At(7 - 3, floor + 3, -3).Shape); // the other walls keep their cove
        Assert.NotEqual(0, world.At(7, floor + 3, -3 - 3).Shape);
    }

    [Fact]
    public void ThePuzzle_StampedIntoRock_CarvesNothingElse()
    {
        var world = new Hills((_, _) => Surface);
        for (int dx = -3; dx <= 3; dx++)
        {
            for (int y = 10; y <= 14; y++)
            {
                world.Set(dx, y, 3, new(Id("deepslate")), 0, 0, 0);
            }
        }

        VaultBuilder.BuildCrystalPuzzle(world, Content, 0, 0, 10);
        Assert.All(Enumerable.Range(-3, 7), dx => Assert.Equal(Id("deepslate"), world.At(dx, 13, 3).Block));
    }

    [Fact]
    public void TheCoreChamber_KeepsItsShaft_ItsGuardPosts_AndTheWayToTheCore()
    {
        Hills Chamber(int generation)
        {
            var world = new Hills(Hill);
            var sink = StructureLookSink.For(world, generation);
            GuardianCoreBuilder.Build(sink, Content, 0, 0, GuardianCoreBuilder.FloorY(Surface), Surface, Hill);
            (sink as StructureLookSink)?.Finish("story", Content, 1, GuardianCoreBuilder.FloorY(Surface));
            return world;
        }

        var (plain, fine) = (Chamber(Before), Chamber(Refined));
        int floor = GuardianCoreBuilder.FloorY(Surface);
        Assert.Equal(plain.Marks, fine.Marks);
        for (int y = floor + 1; y <= Surface + 1; y++)
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    Assert.True(fine.Free(dx, y, GuardianCoreBuilder.ShaftOffsetZ + dz), $"{dx} {y} {dz} lies in the shaft");
                }

        foreach (int side in new[] { -1, 1 })
        {
            for (int dx = 3; dx <= 4; dx++) // a guard's corner, with room round it
                for (int dz = -4; dz <= -2; dz++)
                    for (int y = floor - 1; y <= floor + 3; y++)
                    {
                        Assert.Equal(plain.At(side * dx, y, dz), fine.At(side * dx, y, dz));
                    }

            var (post, z) = (side * 4, GuardianCoreBuilder.ShaftOffsetZ); // the two on the ground
            Assert.True(fine.Free(post, Hill(post, z) + 1, z) && fine.Free(post, Hill(post, z) + 2, z));
        }

        Assert.All(plain.Cells.Where(c => c.Value.Block != 0), c => Assert.Equal(c.Value.Block, fine.Cells[c.Key].Block));
        Assert.Equal((Id("light_red"), 0), fine.At(0, floor + 1, 0));
    }

    [Theory]
    [InlineData(SoaniriBuilder.MirunKey)]
    [InlineData(SoaniriBuilder.OrnasaKey)]
    [InlineData(SoaniriBuilder.ChoirTowerKey)]
    public void SoaniriInTheHills_KeepsEveryBlock_AndItsStorysPieces(string key)
    {
        Hills Place(int generation)
        {
            var world = new Hills(Hill);
            var sink = StructureLookSink.For(world, generation);
            new SoaniriBuilder(sink, Content, "body-7", Hill).Build(key, 0, Surface + 1, 0);
            (sink as StructureLookSink)?.Finish("story", Content, 7, Surface + 1);
            return world;
        }

        var (plain, fine) = (Place(Before), Place(Refined));
        Assert.Equal(plain.Marks, fine.Marks);
        Assert.All(plain.Cells.Where(c => c.Value.Block != 0), c => Assert.Equal(c.Value.Block, fine.Cells[c.Key].Block));
        Assert.All(fine.Cells.Values.Where(c => c.Shape != 0), c => Assert.DoesNotContain(c.Block, Whole));
        for (int i = 0; key == SoaniriBuilder.OrnasaKey && i < SounderSiteLayout.OrnasaChambers; i++)
        {
            Assert.All(SounderSiteLayout.ChamberSeal(0, Surface + 1, 0, i), s => Assert.Equal((Id("carved_obsidian"), 0), fine.At(s.X, s.Y, s.Z)));
        }

        for (int i = 0; key == SoaniriBuilder.ChoirTowerKey && i < MelodySiteGeometry.Pillars; i++)
        {
            var pipe = SoaniriBuilder.ChoirPipes(0, Surface + 1, 0)[i];
            for (int y = 0; y <= SounderSiteLayout.ChoirPipeStem(i) + 1; y++)
            {
                Assert.Equal(plain.At(pipe.X, pipe.Y + y, pipe.Z), fine.At(pipe.X, pipe.Y + y, pipe.Z));
            }
        }
    }

    [Fact]
    public void TheChoirTowersStair_IsClimbedAsBefore()
    {
        int Steps(LookView v)
        {
            var g = v.Grid;
            int middle = g.W / 2, platform = v.Ground.FloorAt(0, 0) + SounderSiteLayout.ChoirTowerHeight + 2;
            var steps = StructureLookProof.Walk(v, new[] { new Vector3i(middle, v.Ground.FloorAt(0, 0) + 1, (g.L / 2) - 3) });
            return Enumerable.Range(2, 3).Select(d => steps.TryGetValue(g.Index(middle + d, platform, middle), out int n) ? n : int.MaxValue).Min();
        }

        int was = Steps(Site(SoaniriBuilder.ChoirTowerKey, "", 1, Before));
        Assert.InRange(was, 24, 80);
        Assert.Equal(was, Steps(Site(SoaniriBuilder.ChoirTowerKey, "", 1, Refined)));
    }
}

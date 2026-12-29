// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4789: a new body's calibration and rivers are worked out in small pieces ahead of time. Every piece takes the samples the lazy
/// way takes, so each test compares the whole result — every field, bit for bit — with one built at once and past the caches.
/// The caches are process-wide: each test has its own world seeds.
/// </summary>
public sealed class GeneratorPrepareTests
{
    private const int Circumference = 640;

    private static WorldGenerator Generator(long seed, bool cratered = false, int workers = 0)
    {
        var generator = new WorldGenerator(seed, TestContent.Shared);
        generator.SetContinentsEnabled(true);
        generator.SetLavaCoreVolcanoes(true);
        generator.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        generator.SetBuildWorkers(workers);
        generator.SetWorldMode(Circumference, cratered, null, "prepared");
        return generator;
    }

    /// <summary>Runs a walk to its end; the stages it named and how many pieces it had.</summary>
    private static (int Pieces, List<string> Stages) Walk(IEnumerable<PrepareSlice> slices)
    {
        int pieces = 0;
        float progress = 0f;
        var stages = new List<string>();
        foreach (var slice in slices)
        {
            pieces++;
            Assert.InRange(slice.Progress, progress, 1f); // it never falls
            progress = slice.Progress;
            if (stages.Count == 0 || stages[^1] != slice.Stage)
            {
                stages.Add(slice.Stage);
            }
        }

        Assert.Equal(1f, progress);
        return (pieces, stages);
    }

    private static string CalibrationAtOnce(long seed, string key, bool cratered = false)
        => DeepDigest.Of(Generator(seed, cratered).CalibrationForTest(TestContent.Shared.GetPlanet(key)!, fresh: true));

    private static string RiversAtOnce(long seed, string key, int workers = 0)
        => DeepDigest.Of(Generator(seed, workers: workers).BuildRiverFieldForTest(TestContent.Shared.GetPlanet(key)!));

    [Theory]
    [InlineData("rocky", false)]
    [InlineData("rocky", true)] // an airless moon
    [InlineData("ocean", false)]
    [InlineData("lava", false)]
    [InlineData("arena_nigra", false)] // a sand sea, volcanoes
    [InlineData("sol_earth", false)] // a map world
    [InlineData("asteroid", false)]
    public void SlicedCalibration_EqualsTheSerialOne(string key, bool cratered)
    {
        const long seed = 478901;
        var planet = TestContent.Shared.GetPlanet(key)!;
        var sliced = Generator(seed, cratered);
        Walk(sliced.PrepareInSlices(planet, () => false));

        string prepared = DeepDigest.Of(sliced.CalibrationForTest(planet));
        Assert.Equal(CalibrationAtOnce(seed, key, cratered), prepared);
        Assert.Equal(sliced.SortedHeightsForTest(planet)[^1], sliced.HighestSampledSurface(planet));
    }

    /// <summary>Rivers of water and of lava, with and without extra threads; <paramref name="hurryAfter"/>: somebody begins to wait
    /// after that many pieces (-1 = never).</summary>
    [Theory]
    [InlineData("river_lowlands", 0, 0)]
    [InlineData("river_lowlands", 0, -1)]
    [InlineData("river_lowlands", 3, 0)]
    [InlineData("river_lowlands", 3, 290)]
    [InlineData("river_lowlands", 3, -1)]
    [InlineData("ashen", 0, -1)]
    [InlineData("ashen", 3, 0)]
    [InlineData("ashen", 3, 290)]
    public void SlicedRiverField_EqualsSerialAndParallel(string key, int workers, int hurryAfter)
    {
        long seed = 478910 + (workers * 100) + hurryAfter;
        var planet = TestContent.Shared.GetPlanet(key)!;
        var sliced = Generator(seed, workers: workers);
        int pieces = 0;
        foreach (var _ in sliced.PrepareInSlices(planet, () => hurryAfter >= 0 && pieces >= hurryAfter))
        {
            pieces++;
        }

        var rivers = sliced.RiverFieldFor(planet);
        Assert.True(rivers.ColumnCount > 0, "the test world should route rivers");
        string prepared = DeepDigest.Of(rivers);
        Assert.Equal(RiversAtOnce(seed, key), prepared);
        Assert.Equal(RiversAtOnce(seed, key, workers: 3), prepared);
    }

    [Fact]
    public void SomebodyWaits_TheRiverGridIsTakenInOnePiece_OnlyWithExtraThreads()
    {
        var planet = TestContent.Shared.GetPlanet("river_lowlands")!;
        int quiet = Walk(Generator(478921, workers: 3).PrepareInSlices(planet, () => false)).Pieces;
        int hurried = Walk(Generator(478922, workers: 3).PrepareInSlices(planet, () => true)).Pieces;
        int browser = Walk(Generator(478923).PrepareInSlices(planet, () => true)).Pieces;
        Assert.True(hurried < quiet);
        Assert.Equal(quiet, browser); // without threads the grid stays cut into pieces, whoever waits
    }

    /// <summary>The background thread may leave a job in the middle and the tick may go on with it: flags that belong to a thread must
    /// not be left behind or missed.</summary>
    [Theory]
    [InlineData("ocean")]
    [InlineData("lava")]
    public void SliceMayChangeThread(string key)
    {
        const long seed = 478931;
        var planet = TestContent.Shared.GetPlanet(key)!;
        var sliced = Generator(seed);
        using var walk = sliced.PrepareInSlices(planet, () => false).GetEnumerator();
        bool more = true;
        Exception? failure = null;
        void Run()
        {
            try
            {
                for (int i = 0; i < 7 && more; i++)
                {
                    more = walk.MoveNext();
                }
            }
            catch (Exception e)
            {
                (failure, more) = (e, false);
            }
        }

        for (bool elsewhere = true; more; elsewhere = !elsewhere)
        {
            if (elsewhere)
            {
                var thread = new Thread(Run);
                thread.Start();
                thread.Join();
            }
            else
            {
                Run();
            }
        }

        Assert.Null(failure);
        Assert.Equal(CalibrationAtOnce(seed, key), DeepDigest.Of(sliced.CalibrationForTest(planet)));
        Assert.Equal(RiversAtOnce(seed, key), DeepDigest.Of(sliced.RiverFieldFor(planet)));
    }

    /// <summary>Another generator (a map picture, another server) calibrates the body while the pieces run: heights remembered from
    /// before the sea was known must not reach the river grid.</summary>
    [Theory]
    [InlineData("ashen", 5)]
    [InlineData("ashen", 250)]
    [InlineData("ocean", 5)]
    public void CalibrationBuiltByOthersInBetween_StillGivesTheSameRivers(string key, int after)
    {
        long seed = 478941 + after;
        var planet = TestContent.Shared.GetPlanet(key)!;
        var sliced = Generator(seed);
        int pieces = 0;
        foreach (var slice in sliced.PrepareInSlices(planet, () => false))
        {
            if (++pieces == after)
            {
                Assert.NotEqual("rivers", slice.Stage);
                Generator(seed).CalibrationForTest(planet);
            }
        }

        Assert.True(pieces > after);
        Assert.Equal(CalibrationAtOnce(seed, key), DeepDigest.Of(sliced.CalibrationForTest(planet)));
        Assert.Equal(RiversAtOnce(seed, key), DeepDigest.Of(sliced.RiverFieldFor(planet)));
    }

    [Fact]
    public void IsPrepared_AfterTheWalk()
    {
        const long seed = 478951;
        var planet = TestContent.Shared.GetPlanet("ocean")!;
        var generator = Generator(seed);
        Assert.False(generator.IsPrepared(planet));
        var (_, stages) = Walk(generator.PrepareInSlices(planet, () => false));
        Assert.Equal(new[] { "terrain", "heights", "climate", "rivers", "river net", "oil" }, stages);
        Assert.True(generator.IsPrepared(planet));

        var another = Generator(seed); // the results belong to the process, not to the generator
        Assert.True(another.IsPrepared(planet));
        Assert.InRange(Walk(another.PrepareInSlices(planet, () => false)).Pieces, 1, 3);
    }

    [Fact]
    public void AWorldWithoutRivers_IsPreparedToo()
    {
        var planet = TestContent.Shared.GetPlanet("asteroid")!;
        var generator = Generator(478961);
        var (_, stages) = Walk(generator.PrepareInSlices(planet, () => false));
        Assert.DoesNotContain("rivers", stages);
        Assert.True(generator.IsPrepared(planet));
        Assert.Equal(0, generator.RiverFieldFor(planet).ColumnCount);
    }
}

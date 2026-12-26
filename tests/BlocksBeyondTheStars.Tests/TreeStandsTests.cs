// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The tree stands (generation 62 — <c>WorldGenerator.TreeStandsGen62</c>): between the great woods the trees gather, so one sees
/// over the land, and a hectare still holds as many as on generation 61. What has to hold besides: no place is denser than a wood
/// was, a jungle stays closed, ponds have open shores, an oasis has its palms, and a chunk is the same whoever asks first.
/// </summary>
public sealed class TreeStandsTests
{
    private const int Gen = WorldDescription.GrowthFormsGeneration;
    private const int Size = WorldConstants.ChunkSize, Round = WorldConstants.Circumference;
    private static readonly int Lat = WorldConstants.LatitudePeriodFor(Round);
    private static readonly GameContent Content = TestContent.Shared;

    private readonly ITestOutputHelper _output;

    public TreeStandsTests(ITestOutputHelper output) => _output = output;

    private static (WorldGenerator Gen, PlanetType Planet) World(string planet, long seed, int generation)
    {
        var gen = new WorldGenerator(seed, Content);
        gen.SetTerrainGeneration(generation);
        gen.SetWorldMode(Round, false, null, "sys1-p" + seed);
        return (gen, Content.GetPlanet(planet)!);
    }

    /// <summary>Columns spread evenly over a whole world, each of them once.</summary>
    private static IEnumerable<(int X, int Z)> Columns(int count)
        => Enumerable.Range(0, count).Select(i => ((int)(i * 7919L % Round), (int)(i * 6271L % Lat) - (Lat / 2)));

    // ------------------------------------------------------------------ the rule

    [Theory]
    [InlineData("savanna")]
    [InlineData("jungle")]
    [InlineData("meadowlands")]
    public void NoColumnGetsMoreThanAWood_AndAnOlderWorldKeepsItsRule(string planetKey)
    {
        var (now, planet) = World(planetKey, 5, Gen);
        var (old, _) = World(planetKey, 5, Gen - 1);
        var (classic, _) = World(planetKey, 5, Gen);
        classic.ClassicTreesForTest = true;
        int clearings = 0, woods = 0;
        foreach (var (x, z) in Columns(20000))
        {
            double before = old.TreeFactorFor(planet, x, z), after = now.TreeFactorFor(planet, x, z);
            Assert.True(before is 9.0 or 2.0 or 0.15, $"generation {Gen - 1} at {x},{z}: {before}");
            Assert.Equal(before, old.TreeFactorFor(planet, x, z, woodsOnly: true));
            Assert.Equal(before, classic.TreeFactorFor(planet, x, z));
            Assert.InRange(after, 0.0, WorldGenerator.WoodTreeFactor);
            woods += before == 9.0 ? 1 : 0;
            clearings += before == 9.0 && after == 0.0 ? 1 : 0;
        }

        _output.WriteLine($"{planetKey}: {clearings} of {woods} columns in the woods lie in a clearing");
        Assert.InRange(clearings / (double)woods, 0.03, 0.12); // the woods stay woods
    }

    /// <summary>The number of trees: the mean chance over the dry land of whole worlds, cut off at one as the roll does it.</summary>
    [Theory]
    [Trait("Category", "Slow")] // whole worlds of three seeds in two generations
    [InlineData("savanna")]
    [InlineData("boreal")]
    [InlineData("meadowlands")]
    [InlineData("jungle")]
    public void AHectareHoldsAsManyTreesAsBefore(string planetKey)
    {
        double before = 0, after = 0, coarse = 0;
        for (long seed = 1; seed <= 3; seed++)
        {
            var (now, planet) = World(planetKey, seed * 7919, Gen);
            var (old, _) = World(planetKey, seed * 7919, Gen - 1);
            double density = planet.TreeDensity!.Value * 1.2; // the middle of the per-world richness
            foreach (var (x, z) in Columns(40000).Where(c => old.SurfacePondDepth(planet, c.X, c.Z) == 0))
            {
                before += System.Math.Min(1.0, density * old.TreeFactorFor(planet, x, z));
                after += System.Math.Min(1.0, density * now.TreeFactorFor(planet, x, z));
                coarse += System.Math.Min(1.0, density * now.TreeFactorFor(planet, x, z, woodsOnly: true));
            }
        }

        _output.WriteLine($"{planetKey}: trees {(after / before) - 1:+0.0%;-0.0%}, the far picture {(coarse / after) - 1:+0.0%;-0.0%} of that");
        Assert.InRange(after / before, 0.95, 1.05);
        Assert.InRange(coarse / after, 0.92, 1.08); // one set of means for all types
    }

    [Fact]
    public void TheRuleGoesOnAcrossBothSeams()
    {
        var (here, planet) = World("savanna", 5, Gen);
        var (there, _) = World("savanna", 5, Gen);
        for (int i = 0; i < 6000; i++)
        {
            int along = i / 2, across = (i % 60) - 30; // a strip along each seam
            var (x, z) = i % 2 == 0 ? (across, (along % Lat) - (Lat / 2)) : (along * 2, (Lat / 2) + across);
            double factor = here.TreeFactorFor(planet, x, z);
            Assert.Equal(factor, there.TreeFactorFor(planet, x + Round, z));
            Assert.Equal(factor, there.TreeFactorFor(planet, x, z - Lat));
        }
    }

    // ------------------------------------------------------------------ in real chunks

    [Theory]
    [InlineData("savanna", 40, 20)]
    [InlineData("savanna", -2, 11)] // over the seam of the longitude
    [InlineData("jungle", 120, 91)] // over the seam of the latitude
    [InlineData("desert", -160, -30)]
    public void AChunkIsTheSame_WhoeverAsksFirst(string planetKey, int cx, int cz)
    {
        var (together, planet) = World(planetKey, 7919, Gen);
        var field = new List<(ChunkCoord At, ChunkData Chunk)>();
        for (int i = 0; i < 16; i++)
        {
            int x = cx + (i % 4), z = cz + (i / 4);
            int y = WorldConstants.WorldToChunk(together.SurfaceHeight(planet, (x * Size) + 8, (z * Size) + 8) + 1);
            var at = new ChunkCoord(x, y, z);
            field.Add((at, together.Generate(planet, at)));
        }

        foreach (var (at, chunk) in Enumerable.Reverse(field))
        {
            var (alone, _) = World(planetKey, 7919, Gen);
            Assert.Equal(chunk.RawBlocks.ToArray(), alone.Generate(planet, at).RawBlocks.ToArray());
            var (round, _) = World(planetKey, 7919, Gen);
            var wrapped = new ChunkCoord(at.X - (Round / Size), at.Y, at.Z); // not round the poles too: the fruit there rolls by the raw Z
            Assert.Equal(chunk.RawBlocks.ToArray(), round.Generate(planet, wrapped).RawBlocks.ToArray());
        }
    }

    /// <summary>The trees that really stand in a square, from the tree pass itself.</summary>
    private static List<(int X, int Z)> TreesIn(WorldGenerator gen, PlanetType planet, int x0, int z0, int chunks)
    {
        var roots = new HashSet<(int X, int Z)>();
        gen.TreeStampedForTest = (_, x, z) => roots.Add((x - x0, z - z0));
        for (int i = 0; i < chunks * chunks; i++)
        {
            int x = x0 + (i % chunks * Size), z = z0 + (i / chunks * Size);
            var heights = Enumerable.Range(0, 25).Select(k => gen.SurfaceHeight(planet, x + (k % 5 * 15 / 4), z + (k / 5 * 15 / 4))).ToList();
            for (int y = WorldConstants.WorldToChunk(heights.Min() + 1); y <= WorldConstants.WorldToChunk(heights.Max() + 1); y++)
            {
                gen.Generate(planet, new ChunkCoord(WorldConstants.WorldToChunk(x), y, WorldConstants.WorldToChunk(z)));
            }
        }

        gen.TreeStampedForTest = null;
        int edge = chunks * Size;
        return roots.Where(r => r.X >= 0 && r.Z >= 0 && r.X < edge && r.Z < edge).ToList();
    }

    /// <summary>The share of places from which 45 degrees without a break are free of crowns for 64 blocks, the land taken as flat:
    /// a tree hides two blocks to each side.</summary>
    private static double WideViews(List<(int X, int Z)> trees, int edge)
    {
        var crowns = new bool[edge, edge];
        foreach (var (tx, tz) in trees)
        {
            for (int i = 0; i < 25; i++)
            {
                int dx = (i % 5) - 2, dz = (i / 5) - 2;
                if ((dx * dx) + (dz * dz) <= 5 && tx + dx >= 0 && tz + dz >= 0 && tx + dx < edge && tz + dz < edge)
                {
                    crowns[tx + dx, tz + dz] = true;
                }
            }
        }

        const int rays = 72, wide = rays / 8;
        int places = 0, free = 0;
        for (int x = 66; x < edge - 66; x += 9)
        {
            for (int z = 66; z < edge - 66; z += 9)
            {
                if (crowns[x, z])
                {
                    continue;
                }

                places++;
                int run = 0;
                for (int r = 0; r < rays + wide && run < wide; r++)
                {
                    run = Sees(crowns, x, z, r * System.Math.Tau / rays) ? run + 1 : 0;
                }

                free += run >= wide ? 1 : 0;
            }
        }

        return free / (double)places;
    }

    private static bool Sees(bool[,] crowns, int x, int z, double angle)
    {
        var (sin, cos) = System.Math.SinCos(angle);
        for (int d = 1; d <= 64; d++)
        {
            if (crowns[(int)System.Math.Round(x + (cos * d)), (int)System.Math.Round(z + (sin * d))])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One window of each type with ground that carries trees and an average share of woods.</summary>
    [Theory]
    [InlineData("savanna", 31676, -1616, -480)]
    [InlineData("meadowlands", 7919, 2704, 816)]
    [InlineData("jungle", 31676, 976, -1024)]
    public void OneSeesOverTheLandBetweenTheWoods_ButAJungleStaysClosed(string planetKey, long seed, int x, int z)
    {
        const int chunks = 22;
        var (old, planet) = World(planetKey, seed, Gen - 1);
        var (now, _) = World(planetKey, seed, Gen);
        var (then, today) = (TreesIn(old, planet, x, z, chunks), TreesIn(now, planet, x, z, chunks));
        double before = WideViews(then, chunks * Size), after = WideViews(today, chunks * Size);
        _output.WriteLine($"{planetKey}: a wide view at {before:P0} -> {after:P0} of the places, {then.Count} -> {today.Count} trees");
        Assert.InRange(today.Count / (double)then.Count, 0.8, 1.2); // one window only; the mean has its own test
        if (planetKey == "jungle")
        {
            Assert.True(after <= before + 0.08, $"the jungle opened: {before:P0} -> {after:P0}");
        }
        else
        {
            Assert.True(after >= before + 0.12, $"the land did not open: {before:P0} -> {after:P0}");
        }
    }

    // ------------------------------------------------------------------ water

    /// <summary>The dry columns next to ponds, from the first one on the bank out to five blocks.</summary>
    private static IEnumerable<(int X, int Z)> Shores(WorldGenerator gen, PlanetType planet)
    {
        foreach (var (x, z) in Columns(30000))
        {
            if (gen.SurfacePondDepth(planet, x, z) <= 0)
            {
                continue;
            }

            int bank = x + 1;
            while (bank < x + 60 && gen.SurfacePondDepth(planet, bank, z) > 0)
            {
                bank++;
            }

            for (int i = 0; i < 5; i++)
            {
                yield return (bank + i, z);
            }
        }
    }

    [Theory]
    [InlineData("meadowlands")]
    [InlineData("boreal")]
    public void LongStretchesOfAPondsShore_AreOpen(string planetKey)
    {
        int wooded = 0, open = 0;
        for (long seed = 1; seed <= 3; seed++)
        {
            var (gen, planet) = World(planetKey, seed * 7919, Gen);
            var (old, _) = World(planetKey, seed * 7919, Gen - 1);
            foreach (var (x, z) in Shores(gen, planet))
            {
                if (old.TreeFactorFor(planet, x, z) < 9.0)
                {
                    continue; // only where a wood came down to the water before
                }

                double factor = gen.TreeFactorFor(planet, x, z);
                wooded++;
                open += factor > 0.0 && factor < 1.0 ? 1 : 0; // the shore's own factor; a clearing has none at all
            }
        }

        _output.WriteLine($"{planetKey}: {open} of {wooded} shore columns in the woods are open");
        Assert.True(wooded >= 200, $"only {wooded} shore columns in the woods");
        Assert.InRange(open / (double)wooded, 0.3, 0.85);
    }

    [Fact]
    public void AnOasis_HasItsRingOfPalms_OnANewWorldOnly()
    {
        var (now, planet) = World("desert", 7919, Gen);
        var (old, _) = World("desert", 7919, Gen - 1);
        var ring = Columns(400000).Where(c => now.OasisPalmFringeAt(planet, c.X, c.Z)).ToList();
        Assert.NotEmpty(ring);
        var seen = new List<(int X, int Z)>();
        int bareBefore = 0;
        foreach (var (x, z) in ring.Where(c => c.X is > 200 and < Round - 200))
        {
            if (seen.Count >= 3 || seen.Any(s => System.Math.Abs(s.X - x) < 100 && System.Math.Abs(s.Z - z) < 100))
            {
                continue; // an oasis already counted
            }

            seen.Add((x, z));
            int palms = Palms(now, planet, x, z, out int columns), before = Palms(old, planet, x, z, out _);
            _output.WriteLine($"oasis near {x},{z}: {columns} columns of ring, {before} -> {palms} palms");
            Assert.True(palms >= columns * 0.04, $"only {palms} palms on {columns} columns near {x},{z}"); // 0.08 where the ground lets them
            bareBefore += before <= columns * 0.01 ? 1 : 0;
        }

        Assert.True(bareBefore > 0, "no oasis was bare: the older world has to keep its missing palms, bit for bit");
    }

    private static int Palms(WorldGenerator gen, PlanetType planet, int x, int z, out int ring)
    {
        const int chunks = 5;
        int x0 = ((x >> 4) - 2) * Size, z0 = ((z >> 4) - 2) * Size;
        ring = Enumerable.Range(0, chunks * chunks * Size * Size)
            .Count(i => gen.OasisPalmFringeAt(planet, x0 + (i % (chunks * Size)), z0 + (i / (chunks * Size))));
        return TreesIn(gen, planet, x0, z0, chunks).Count(t => gen.OasisPalmFringeAt(planet, x0 + t.X, z0 + t.Z));
    }
}

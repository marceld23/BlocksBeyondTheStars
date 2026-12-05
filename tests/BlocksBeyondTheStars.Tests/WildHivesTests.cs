// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4272 (terrain generation 53): the wild hives — one full hive standing on living ground near trees or flowers. The row
/// is the last of the prop table, its gate is closed below generation 53 and on every lifeless, airless or cratered body,
/// and the measured density is a find rather than litter.
/// </summary>
public sealed class WildHivesTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private readonly ITestOutputHelper _output;

    public WildHivesTests(ITestOutputHelper output) => _output = output;

    private static WorldGenerator Gen(long seed, int generation)
    {
        var gen = new WorldGenerator(seed, Content);
        gen.SetLavaCoreVolcanoes(true);
        gen.SetTerrainGeneration(generation);
        return gen;
    }

    private static ushort HiveId => Content.GetBlock("beehive_full")!.NumericId.Value;

    private static readonly HashSet<ushort> LivingGround = new[] { "grass", "alien_grass", "dirt", "mud" }
        .Select(k => Content.GetBlock(k)!.NumericId.Value).ToHashSet();

    [Fact]
    public void TheWildHiveRow_IsTheLastPropRow()
    {
        var order = WorldGenerator.PropOrderForTest();
        Assert.Equal("wild-hive", order[^1]);
        Assert.Equal("arch-rubble", order[^2]); // appended behind every older row, never between
    }

    [Fact]
    public void TheGate_OpensOnLivingWorldsOfGeneration53_Only()
    {
        foreach (var key in new[] { "meadowlands", "flower_fields", "jungle", "varied" })
        {
            var planet = Content.Planets[key];
            Assert.Contains("wild-hive", Gen(1, WorldDescription.HivesAndGemsGeneration).PropActiveForTest(planet, false, false));
            Assert.DoesNotContain("wild-hive", Gen(1, WorldDescription.HivesAndGemsGeneration - 1).PropActiveForTest(planet, false, false));
        }

        foreach (var planet in Content.Planets.Values)
        {
            bool active = Gen(1, WorldDescription.HivesAndGemsGeneration).PropActiveForTest(planet, false, false).Contains("wild-hive");
            if (planet.IsAirless || !planet.HasLife || planet.Cratered || planet.Void || planet.FloatingIslands)
            {
                Assert.False(active, $"{planet.Key}: a lifeless, airless or cratered body grows no hive");
            }
        }
    }

    [Theory]
    [InlineData("meadowlands", 4.0, 10.0)]
    [InlineData("flower_fields", 4.0, 10.0)]
    [InlineData("jungle", 4.0, 10.0)]
    [InlineData("varied", 3.0, 40.0)] // a mixed world: little dry living ground, so few samples and a loose band
    public void LushWorlds_CarryAFewHives_OnLivingGround(string planetKey, double atLeastOnePer, double atMostOnePer)
    {
        // Measured on three seeds; the target is roughly one hive per 5–8 chunk columns of dry living ground (the
        // ground the site rules accept), and the flower planet in the same band as the meadows.
        var planet = Content.Planets[planetKey];
        int hives = 0, living = 0, chunkColumns = 0;
        foreach (long seed in new long[] { 7, 11, 23 })
        {
            var gen = Gen(seed, WorldDescription.HivesAndGemsGeneration);
            var s = Survey(gen, planet, 12);
            Assert.True(gen.WildHiveSiteForTest(planet, 0, 0).Flowers, $"{planetKey}: the roster flowers");
            _output.WriteLine($"{planetKey} seed {seed}: {s.Hives} hives on {s.ChunkColumns} chunk columns = "
                + $"{s.Hives / (double)s.ChunkColumns:F3}/chunk; {s.LivingColumns / 256.0:F1} chunks of living ground = "
                + $"{(s.LivingColumns == 0 ? 0 : s.Hives / (s.LivingColumns / 256.0)):F3}/living chunk");
            Assert.All(s.Grounds, g => Assert.True(LivingGround.Contains(g), $"{planetKey}: a hive on {Content.BlockById(new BlockId(g))?.Key}"));
            hives += s.Hives;
            living += s.LivingColumns;
            chunkColumns += s.ChunkColumns;
        }

        double perLivingChunk = hives / (living / 256.0);
        _output.WriteLine($"{planetKey} total: {hives} hives, {hives / (double)chunkColumns:F3}/chunk, {perLivingChunk:F3}/living chunk "
            + $"(one per {1.0 / perLivingChunk:F1} living chunks)");
        Assert.InRange(perLivingChunk, 1.0 / atMostOnePer, 1.0 / atLeastOnePer);
    }

    [Theory]
    [InlineData("meadowlands")]
    [InlineData("flower_fields")]
    [InlineData("jungle")]
    public void AHive_TakesOnlyAirOrASmallWildPlant_NeverATreeOrATallPlantsFoot(string planetKey)
    {
        // The same chunks with and without the hive stamp: the only cells that differ are hives, and each stands where
        // the world without it has air or a one-cell wild plant — never a trunk, a crown, a prop or a giant plant's stem,
        // and never a plant that has another plant cell on top of it.
        var planet = Content.Planets[planetKey];
        var with = Gen(11, WorldDescription.HivesAndGemsGeneration);
        var without = Gen(11, WorldDescription.HivesAndGemsGeneration);
        without.WildHivesOffForTest = true;
        int cs = WorldConstants.ChunkSize, hives = 0, intoPlants = 0;
        for (int i = 0; i < 8; i++)
            for (int j = 0; j < 8; j++)
            {
                int ccx = 3 + i * 29, ccz = -16 + j * 4;
                int top = WorldConstants.WorldToChunk(with.SurfaceHeight(planet, ccx * cs + 8, ccz * cs + 8));
                var plain = new Dictionary<int, ChunkData>();
                ChunkData Plain(int cy) => plain.TryGetValue(cy, out var c) ? c : plain[cy] = without.Generate(planet, new ChunkCoord(ccx, cy, ccz));
                for (int cy = top - 1; cy <= top + 2; cy++)
                {
                    var a = with.Generate(planet, new ChunkCoord(ccx, cy, ccz));
                    var b = Plain(cy);
                    var above = Plain(cy + 1);
                    for (int x = 0; x < cs; x++)
                        for (int y = 0; y < cs; y++)
                            for (int z = 0; z < cs; z++)
                            {
                                var was = b.Get(x, y, z);
                                var now = a.Get(x, y, z);
                                if (was == now)
                                {
                                    continue;
                                }

                                Assert.Equal(HiveId, now.Value);
                                hives++;
                                if (was.IsAir)
                                {
                                    continue;
                                }

                                var sp = FloraCatalog.Find(Content.BlockById(was)!.Key);
                                Assert.True(sp is { OnSurface: true, Aquatic: false, Hanging: false, Cultivated: false, Authored: false, Fruit: false, Solid: false },
                                    $"{planetKey}: a hive replaced {Content.BlockById(was)?.Key}");
                                var over = y + 1 < cs ? b.Get(x, y + 1, z) : above.Get(x, 0, z);
                                // A hanging plant or a tree fruit above roots elsewhere; a standing plant on top would float.
                                Assert.True(over.IsAir || FloraCatalog.Find(Content.BlockById(over)!.Key) is not { Hanging: false, Fruit: false },
                                    $"{planetKey}: the replaced plant carried {Content.BlockById(over)?.Key}");
                                intoPlants++;
                            }
                }
            }

        _output.WriteLine($"{planetKey}: {hives} hives, {intoPlants} of them in a plant's cell");
        Assert.True(hives > 0, $"{planetKey}: no hive to check");
    }

    [Theory]
    [InlineData("meadowlands", 52)]
    [InlineData("jungle", 40)]
    [InlineData("asteroid", 53)]
    [InlineData("sol_moon", 53)]
    [InlineData("crystal", 53)]
    public void OlderWorlds_AndAirlessBodies_CarryNoHive(string planetKey, int generation)
    {
        var (hives, _, _, _) = Survey(Gen(7, generation), Content.Planets[planetKey], 6);
        Assert.Equal(0, hives);
    }

    [Fact]
    public void ACrateredMoonOfALivingType_CarriesNoHive()
    {
        var gen = Gen(7, WorldDescription.HivesAndGemsGeneration);
        gen.SetWorldMode(WorldConstants.Circumference, cratered: true, landingPads: null, locationId: "moon-test");
        var (hives, _, _, _) = Survey(gen, Content.Planets["meadowlands"], 6);
        Assert.Equal(0, hives);
    }

    [Fact]
    public void TheHives_AreAPureFunctionOfTheSeed()
    {
        var planet = Content.Planets["meadowlands"];
        var a = Survey(Gen(11, WorldDescription.HivesAndGemsGeneration), planet, 5);
        var b = Survey(Gen(11, WorldDescription.HivesAndGemsGeneration), planet, 5);
        Assert.Equal(a.Hives, b.Hives);
        Assert.Equal(a.Grounds, b.Grounds);
    }

    /// <summary>Counts the hives in an <paramref name="across"/>² grid of chunk columns spread over the world: every chunk that
    /// holds a column's surface cell or the cell above it is generated and scanned. Also counts the columns whose surface
    /// cell is dry living ground, and returns the ground under each hive.</summary>
    private static (int Hives, int ChunkColumns, int LivingColumns, List<ushort> Grounds) Survey(WorldGenerator gen, PlanetType planet, int across)
    {
        int cs = WorldConstants.ChunkSize;
        int hives = 0, living = 0;
        var grounds = new List<ushort>();
        for (int i = 0; i < across; i++)
            for (int j = 0; j < across; j++)
            {
                int ccx = 3 + i * 23, ccz = -across * 2 + j * 4;
                var chunks = new Dictionary<int, ChunkData>();
                ChunkData At(int cy)
                {
                    if (!chunks.TryGetValue(cy, out var c))
                    {
                        chunks[cy] = c = gen.Generate(planet, new ChunkCoord(ccx, cy, ccz));
                    }

                    return c;
                }

                ushort Cell(int x, int y, int z) => At(WorldConstants.WorldToChunk(y)).Get(x, y - WorldConstants.WorldToChunk(y) * cs, z).Value;

                for (int x = 0; x < cs; x++)
                    for (int z = 0; z < cs; z++)
                    {
                        int sy = gen.SurfaceHeight(planet, ccx * cs + x, ccz * cs + z);
                        if (LivingGround.Contains(Cell(x, sy, z)) && IsDry(Content.BlockById(new BlockId(Cell(x, sy + 1, z)))))
                        {
                            living++; // dry living ground: a submerged mud or grass bed does not count
                        }

                        At(WorldConstants.WorldToChunk(sy + 1));
                    }

                foreach (var (cy, chunk) in chunks.ToList())
                    for (int x = 0; x < cs; x++)
                        for (int y = 0; y < cs; y++)
                            for (int z = 0; z < cs; z++)
                            {
                                if (chunk.Get(x, y, z).Value == HiveId)
                                {
                                    hives++;
                                    grounds.Add(Cell(x, cy * cs + y - 1, z));
                                }
                            }
            }

        return (hives, across * across, living, grounds);
    }

    /// <summary>Whether the cell over a ground block is dry: not water, not a still liquid, not a water plant.</summary>
    private static bool IsDry(BlockDefinition? over)
        => over is null || (over.Key != "water" && !over.Liquid && FloraCatalog.Find(over.Key) is not { Aquatic: true });
}

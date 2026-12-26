// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Terrain generation 63 (#4672): the lake in a caldera, a maar, a shield's summit or a trough ends at the lowest point of its
/// rim. No water column stands over lower dry ground, the lakes are still there, they count as water for everything that plans
/// on the ground, and a world of an older generation keeps the lakes it was made with.
/// </summary>
public sealed class RimLakesTests
{
    private const int Gen = WorldDescription.TownLifeGeneration;
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>Types whose worlds carry craters and calderas, two worlds of each.</summary>
    private static readonly (string Type, int Seed)[] Worlds =
        (from type in new[] { "tablelands", "tundra", "flower_fields", "jungle", "highland", "river_lowlands", "savanna", "boreal" }
         from seed in new[] { 0, 1 }
         select (type, seed)).ToArray();

    private static WorldGenerator Generator(string type, int seed, int generation, SiteFlat[]? sites = null, bool lavaCore = false)
    {
        long worldSeed = 1000 + (seed * 7919);
        string body = $"sys{seed}-p{seed}";
        var gen = new WorldGenerator(worldSeed, Content);
        gen.SetContinentsEnabled(true);
        gen.SetLavaCoreVolcanoes(lavaCore);
        gen.SetTerrainGeneration(generation);
        int size = WorldConstants.CircumferenceFor(body, WorldConstants.SizeClassFor(CelestialKind.Planet, type), 0f, worldSeed, Gen);
        gen.SetWorldMode(size, cratered: false, landingPads: null, body, siteFlats: sites);
        return gen;
    }

    private static PlanetType Planet(string type) => Content.GetPlanet(type)!;

    /// <summary>The highest wall a lake's outer columns make: how far their water stands over a neighbour that is dry.</summary>
    private static (int Water, int Wall) Measure(WorldGenerator gen, PlanetType planet, int cx, int cz, int reach, System.Func<int, int, int?> waterTop)
    {
        int side = (2 * reach) + 3;
        var top = new int?[side, side];
        for (int i = 0; i < side; i++)
        {
            for (int j = 0; j < side; j++)
            {
                top[i, j] = waterTop(cx - reach - 1 + i, cz - reach - 1 + j);
            }
        }

        int water = 0, wall = 0;
        for (int i = 1; i < side - 1; i++)
        {
            for (int j = 1; j < side - 1; j++)
            {
                if (top[i, j] is not { } level)
                {
                    continue;
                }

                water++;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (top[i + di, j + dj] is null)
                    {
                        int x = cx - reach - 1 + i + di, z = cz - reach - 1 + j + dj;
                        int beside = gen.TryGetWaterSurface(planet, x, z, out int other, out _) ? other : gen.SurfaceHeight(planet, x, z);
                        wall = Math.Max(wall, level - beside);
                    }
                }
            }
        }

        return (water, wall);
    }

    [Fact]
    public void NoLake_StandsOverTheGroundBesideIt_AndThereAreLakes()
    {
        var walls = new ConcurrentBag<string>();
        int landforms = 0, lakes = 0, wide = 0;
        long columns = 0;
        Parallel.ForEach(Worlds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, world =>
        {
            var gen = Generator(world.Type, world.Seed, Gen);
            var planet = Planet(world.Type);
            foreach (var lake in gen.RimLakesForTest(planet))
            {
                Interlocked.Increment(ref landforms);
                if (lake.Reach == 0)
                {
                    continue; // the hollow drains, or the lake would be a puddle
                }

                var (water, wall) = Measure(gen, planet, lake.X, lake.Z, lake.Reach,
                    (x, z) => gen.TryGetRimLake(planet, x, z, out int top, out _, out _) ? top : null);
                Interlocked.Increment(ref lakes);
                Interlocked.Add(ref columns, water);
                if (water > 20_000)
                {
                    Interlocked.Increment(ref wide);
                }

                if (wall > 0 || water == 0)
                {
                    walls.Add($"{world.Type} {world.Seed}: the {lake.Kind} at {lake.X},{lake.Z} (level {lake.Level}, {water} columns) stands {wall} over the ground beside it");
                }
            }
        });

        Assert.True(walls.IsEmpty, string.Join("\n", walls));
        Assert.True(landforms >= 40, $"only {landforms} hollows in {Worlds.Length} worlds");
        Assert.True(lakes >= 15, $"only {lakes} lakes in {Worlds.Length} worlds");
        Assert.True(wide >= 1, "no wide lake (a caldera's) was measured");
        Assert.True(columns / lakes >= 300, $"the lakes are puddles: {columns / lakes} columns on average");
    }

    [Fact]
    public void AnOlderWorld_KeepsTheLakesItWasMadeWith()
    {
        // The fault itself, still there below generation 63: the same hollows, asked with the generation 62 rules.
        int highest = 0;
        foreach (var (type, seed) in new[] { ("tablelands", 0), ("jungle", 0) })
        {
            var planet = Planet(type);
            var old = Generator(type, seed, Gen - 1);
            Assert.Empty(old.RimLakesForTest(planet));
            foreach (var lake in Generator(type, seed, Gen).RimLakesForTest(planet))
            {
                var (_, wall) = Measure(old, planet, lake.X, lake.Z, 60, (x, z) =>
                    old.Gen1WaterForTest(planet, x, z) is { } body && body.Top > old.SurfaceHeight(planet, x, z) ? body.Top : null);
                highest = Math.Max(highest, wall);
                Assert.False(old.TryGetRimLake(planet, lake.X, lake.Z, out _, out _, out _));
            }
        }

        Assert.True(highest >= 5, $"the old lakes should stand over their rim (highest step {highest})");
    }

    [Fact]
    public void TheGeneratedBlocks_HoldTheLake()
    {
        var (type, seed, planet, gen, lake) = SmallLake();
        ushort water = Content.GetBlock("water")!.NumericId.Value;
        var chunks = new Dictionary<ChunkCoord, ChunkData>();
        BlockId Get(int x, int y, int z)
        {
            var c = new ChunkCoord(WorldConstants.WorldToChunk(x), WorldConstants.WorldToChunk(y), WorldConstants.WorldToChunk(z));
            if (!chunks.TryGetValue(c, out var chunk))
            {
                chunk = gen.Generate(planet, c);
                chunks[c] = chunk;
            }

            var origin = WorldConstants.ChunkOrigin(c);
            return chunk.Get(x - origin.X, y - origin.Y, z - origin.Z);
        }

        int cells = 0;
        for (int x = lake.X - lake.Reach; x <= lake.X + lake.Reach; x++)
        {
            for (int z = lake.Z - lake.Reach; z <= lake.Z + lake.Reach; z++)
            {
                if (!gen.TryGetRimLake(planet, x, z, out int top, out int bed, out _))
                {
                    continue;
                }

                Assert.Equal(lake.Level, top);
                Assert.True(Get(x, top + 1, z).Value != water, $"{type} {seed}: water over the level at {x},{z}");
                for (int y = bed + 1; y <= top; y++)
                {
                    if (Get(x, y, z).Value != water)
                    {
                        continue; // ice, or a landmark standing in the lake
                    }

                    cells++;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        Assert.False(Get(x + dx, y, z + dz).IsAir, $"{type} {seed}: the lake is open at {x + dx},{y},{z + dz}");
                    }

                    Assert.False(Get(x, y - 1, z).IsAir, $"{type} {seed}: the lake has a hole at {x},{y - 1},{z}");
                }
            }
        }

        Assert.True(cells > 200, $"only {cells} water cells in the lake");
    }

    [Fact]
    public void EverythingThatPlansOnTheGround_SeesTheLakeAsWater()
    {
        var (type, seed, planet, gen, lake) = SmallLake();
        var old = Generator(type, seed, Gen - 1);
        var (x, z) = Deepest(gen, planet, lake);
        Assert.True(gen.IsSurfaceWater(planet, x, z), "a town, a pad or a landmark would be planned into the lake");
        Assert.False(old.IsSurfaceWater(planet, x, z), "an older world's plans must not move");
        Assert.True(gen.TryGetWaterSurface(planet, x, z, out int top, out _));
        Assert.Equal(lake.Level, top);
        Assert.Equal(0, gen.SurfacePondDepth(planet, x, z));
        Assert.True(gen.SummarizeSurface(planet, x, z).Pond, "the planet map does not show the lake");
        Assert.False(gen.IsSeaColumn(planet, x, z));
    }

    [Fact]
    public void ATownOnTheShore_NeverOpensTheLake()
    {
        var (type, seed, planet, gen, lake) = SmallLake();
        int shore = Enumerable.Range(lake.X, lake.Reach + 2).First(x => !gen.TryGetRimLake(planet, x, lake.Z, out _, out _, out _)
                                                                      && gen.SurfaceHeight(planet, x, lake.Z) >= lake.Level);

        // A site whose floor lies far below the water cuts as deep as it may - and the lake stays where it is.
        var graded = Generator(type, seed, Gen, new[] { new SiteFlat(shore, lake.Z - 8, 16, 16, lake.Level - 12, 12, 24, 24) });
        graded.ForgetRimLakesForTest(planet); // it finds the lake itself, with the site in place
        Assert.Contains(graded.RimLakesForTest(planet), l => l.X == lake.X && l.Z == lake.Z && l.Level == lake.Level);
        var (water, wall) = Measure(graded, planet, lake.X, lake.Z, lake.Reach,
            (x, z) => graded.TryGetRimLake(planet, x, z, out int top, out _, out _) ? top : null);
        Assert.True(water > 0);
        Assert.Equal(0, wall);
    }

    [Theory]
    [InlineData("tundra", 1)] // a landmark's grade cuts a crater's rim within a caldera's reach
    [InlineData("tablelands", 0)]
    [InlineData("highland", 1)]
    public void AFreshlyStartedWorldWithSites_FindsTheSameLakes(string type, int seed)
    {
        // A restarted server knows its sites before it has found one lake. The rim is read from the ground before the grades, and
        // no step on the way may ask a graded height: that would ask for the very same lake again, without end.
        var planet = Planet(type);
        var free = Generator(type, seed, Gen, lavaCore: true);
        var lakes = free.RimLakesForTest(planet);
        var sites = new List<SiteFlat>();
        foreach (var crater in free.VolcanoesForTest(planet))
        {
            int rimX = crater.X + (int)Math.Round(Math.Max(4.0, crater.Radius * 0.16));
            sites.Add(new SiteFlat(rimX + 14, crater.Z - 20, 40, 40, crater.RimY - 8, 16, 24, 24)); // cuts the column its rim height is read at
        }

        foreach (var lake in lakes.Where(l => l.Reach > 0))
        {
            sites.Add(new SiteFlat(lake.X + lake.Reach + 4, lake.Z - 8, 16, 16, lake.Level - 12, 12, 24, 24));
        }

        var graded = Generator(type, seed, Gen, sites.ToArray(), lavaCore: true);
        graded.ForgetRimLakesForTest(planet);
        Assert.Equal(lakes, graded.RimLakesForTest(planet));
        Assert.Contains(free.VolcanoesForTest(planet), v =>
        {
            int x = v.X + (int)Math.Round(Math.Max(4.0, v.Radius * 0.16));
            return graded.SurfaceHeight(planet, x, v.Z) < v.RimY; // the sites really cut
        });
    }

    [Theory]
    [InlineData("desert", 0)]
    [InlineData("desert", 1)]
    [InlineData("red_desert", 0)]
    public void ATownBesideAnOasis_NeverOpensItsPond(string type, int seed)
    {
        var planet = Planet(type);
        var free = Generator(type, seed, Gen);
        var old = Generator(type, seed, Gen - 1);
        var oases = free.RimLakesForTest(planet, oases: true).Where(l => l.Kind == "Oasis").ToList();
        Assert.NotEmpty(oases);
        Assert.Empty(old.RimLakesForTest(planet, oases: true));

        // A town on every side, its floor six blocks under the water, asked before one oasis is found.
        var sites = new List<SiteFlat>();
        foreach (var pond in oases)
        {
            int edge = pond.Reach - 1;
            sites.Add(new SiteFlat(pond.X + edge, pond.Z - 8, 16, 16, pond.Level - 6, 12, 24, 24));
            sites.Add(new SiteFlat(pond.X - edge - 15, pond.Z - 8, 16, 16, pond.Level - 6, 12, 24, 24));
            sites.Add(new SiteFlat(pond.X - 8, pond.Z + edge, 16, 16, pond.Level - 6, 12, 24, 24));
        }

        var graded = Generator(type, seed, Gen, sites.ToArray());
        graded.ForgetRimLakesForTest(planet);
        int wet = 0, cut = 0;
        foreach (var pond in oases)
        {
            foreach (var gen in new[] { graded, free })
            {
                var (water, wall) = Measure(gen, planet, pond.X, pond.Z, pond.Reach,
                    (x, z) => gen.TryGetWaterSurface(planet, x, z, out int top, out _) ? top : null);
                Assert.True(wall <= 0, $"{type} {seed}: the oasis at {pond.X},{pond.Z} (level {pond.Level}, {water} columns) stands {wall} over the ground beside it, sites: {gen == graded}");
                wet += water;
            }

            cut += Enumerable.Range(pond.X, 40).Count(x => graded.SurfaceHeight(planet, x, pond.Z) < pond.Level);
            if (free.TryGetWaterSurface(planet, pond.X, pond.Z, out int level, out _))
            {
                Assert.Equal(pond.Level, level);
                Assert.True(free.IsSurfaceWater(planet, pond.X, pond.Z), "a town, a chest or a landmark would be planned into the oasis");
                Assert.False(old.IsSurfaceWater(planet, pond.X, pond.Z), "an older world's plans must not move");
            }
        }

        Assert.True(wet > 200, $"only {wet} water columns in {oases.Count} oases");
        Assert.True(cut > 20, "no site cuts below an oasis's water");
    }

    [Fact]
    public void ALakesLevel_IsFoundOnce()
    {
        var (_, _, planet, gen, lake) = SmallLake();
        gen.RimLakesForTest(planet);
        long reads = gen.RimLakeGroundReadsForTest;
        for (int x = lake.X - lake.Reach; x <= lake.X + lake.Reach; x++)
        {
            gen.TryGetRimLake(planet, x, lake.Z, out _, out _, out _);
        }

        Assert.Equal(reads, gen.RimLakeGroundReadsForTest);
    }

    [Theory]
    [InlineData("ocean")]
    [InlineData("frozen_ocean")]
    [InlineData("swamp")]
    [InlineData("highland")]
    public void MarshesPondsAndThawPools_LieNoHigherThanTheGroundBesideThem(string type)
    {
        // The smaller waters on the ground (a marsh, a thaw pond, a frost pond, a spring) used to stand level with each column's
        // own ground, a step over a lower neighbour. Rivers follow their slope and are not asked here.
        var planet = Planet(type);
        var gen = Generator(type, 0, Gen);
        var river = gen.RiverFieldFor(planet);
        bool Still(int x, int z, out int top) => gen.TryGetIceSurface(planet, x, z, out top) || gen.TryGetWaterSurface(planet, x, z, out top, out _);
        int seen = 0, half = WorldConstants.LatitudePeriodFor(gen.Circumference) / 2;
        for (int z = -half + 200; z < half - 200; z += half / 3)
        {
            for (int x = 0; x < gen.Circumference; x++)
            {
                if (gen.IsSeaColumn(planet, x, z) || river.TryGet(x, z, out _) || !Still(x, z, out int top))
                {
                    continue;
                }

                foreach (int nx in new[] { x - 1, x + 1 })
                {
                    if (!Still(nx, z, out _) && !gen.TryGetLavaSurface(planet, nx, z, out _, out _))
                    {
                        seen++;
                        int ground = gen.SurfaceHeight(planet, nx, z);
                        Assert.True(ground >= top, $"{type}: water at {x},{z} stands {top - ground} over the ground at {nx},{z}");
                    }
                }
            }
        }

        Assert.True(seen > 10, $"only {seen} shores");
    }

    [Fact]
    public void APadInTheMiddleOfAWideLake_StandsOnAnIsletOverTheLake()
    {
        string root = Path.Combine(Path.GetTempPath(), "bbts_rimlake_" + Guid.NewGuid().ToString("N"));
        try
        {
            int decided = 0;
            for (int seed = 1; seed <= 8 && decided == 0; seed++)
            {
                using var repo = new SqliteWorldRepository(new SaveGamePaths(root, "lake" + seed));
                var config = new ServerConfig { WorldName = "lake" + seed, Seed = seed, StartPlanet = "tablelands", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
                config.World.TerrainGeneration = Gen;
                var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
                server.Start();
                var planet = server.World.Planet;
                var gen = server.FreshGeneratorForTest();
                gen.SetWorldMode(server.World.Circumference, cratered: false, landingPads: null, server.World.LocationId);
                foreach (var lake in gen.RimLakesForTest(planet))
                {
                    if (lake.Reach < 20 || lake.Lava)
                    {
                        continue;
                    }

                    var (x, z) = Deepest(gen, planet, lake);
                    if (new[] { (0, 0), (-4, -4), (4, -4), (-4, 4), (4, 4) }.Any(d => lake.Level - gen.SurfaceHeight(planet, x + d.Item1, z + d.Item2) < 10))
                    {
                        continue; // too flat for an islet: a pad in shallow water stands on the lake's bed
                    }

                    var pad = server.DecidePadForTest(x, z);
                    Assert.True(pad.Islet && !pad.Wet && !pad.Molten, $"the pad at {x},{z} is {pad}");
                    Assert.InRange(pad.CenterY, lake.Level + 1, lake.Level + 6);
                    decided++;
                }
            }

            Assert.True(decided > 0, "no wide lake found on the start worlds");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static (int X, int Z) Deepest(WorldGenerator gen, PlanetType planet, (string Kind, int X, int Z, int Reach, int Level, bool Lava) lake)
        => (from x in Enumerable.Range(lake.X - lake.Reach, (2 * lake.Reach) + 1)
            from z in Enumerable.Range(lake.Z - lake.Reach, (2 * lake.Reach) + 1)
            where gen.TryGetRimLake(planet, x, z, out _, out _, out _)
            orderby gen.SurfaceHeight(planet, x, z), x, z
            select (x, z)).First();

    /// <summary>The first world whose list holds a small lake of water (a maar's): cheap to read block by block.</summary>
    private static (string Type, int Seed, PlanetType Planet, WorldGenerator Gen, (string Kind, int X, int Z, int Reach, int Level, bool Lava) Lake) SmallLake()
    {
        foreach (var (type, seed) in Worlds)
        {
            var gen = Generator(type, seed, Gen);
            var planet = Planet(type);
            foreach (var lake in gen.RimLakesForTest(planet))
            {
                if (lake.Reach is > 10 and < 60 && !lake.Lava)
                {
                    return (type, seed, planet, gen, lake);
                }
            }
        }

        throw new InvalidOperationException("no small lake found");
    }
}

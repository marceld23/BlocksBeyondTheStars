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
/// Terrain generation 63 (#4685): a living world is never without oil — when its cells rolled no pocket, exactly one is added —
/// and the planet scanner tells what the ground of that very world holds, on worlds of every generation.
/// </summary>
public sealed class OilGuaranteeTests : IDisposable
{
    private const int Gen = WorldDescription.TownLifeGeneration;
    private const int SmallMoon = 1600;
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly ParallelOptions Four = new() { MaxDegreeOfParallelism = 4 };
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_oil63_" + Guid.NewGuid().ToString("N"));

    private static bool Living(PlanetType? planet) => planet is { HasLife: true, IsGasWorld: false, Void: false, Cratered: false };

    private static readonly PlanetType[] LivingTypes = Content.Planets.Values.Where(p => Living(p)).OrderBy(p => p.Key, StringComparer.Ordinal).ToArray();

    private static WorldGenerator Generator(int seed, int size, int generation, string? body = null)
    {
        var gen = new WorldGenerator(1000 + (seed * 7919), Content);
        gen.SetContinentsEnabled(true);
        gen.SetTerrainGeneration(generation);
        gen.SetWorldMode(size, cratered: false, landingPads: null, body ?? "o" + seed);
        return gen;
    }

    private static List<OilPocketSite> AllPockets(WorldGenerator gen, PlanetType planet) => gen.FindOilPocketsNear(planet, 0, 0, 100_000);

    [Fact]
    public void EveryLivingType_HasOil_OnWorldsOfEverySize()
    {
        Assert.True(LivingTypes.Length >= 30, "the content lost its living worlds");
        var bare = new ConcurrentBag<string>();
        int added = 0;
        var worlds = from planet in LivingTypes from size in new[] { SmallMoon, 2400, 4000 } select (planet, size);
        Parallel.ForEach(worlds, Four, world =>
        {
            var (planet, size) = world;
            var gen = Generator(0, size, Gen);
            var pockets = AllPockets(gen, planet);
            if (gen.OilSubstituteForTest(planet) is { } at)
            {
                Interlocked.Increment(ref added);
                if (pockets.Count(p => p.X == at.X && p.Z == at.Z) != 1)
                {
                    bare.Add($"{planet.Key} {size}: the added pocket is not found by the echo");
                }
            }

            if (pockets.Count == 0 || pockets.All(p => p.OilHi < p.OilLo) || !gen.HoldsOilPocket(planet))
            {
                bare.Add($"{planet.Key} {size}: no oil");
            }
        });

        Assert.True(bare.IsEmpty, string.Join("\n", bare));
        Assert.True(added >= 5, $"only {added} worlds needed an added pocket - the small sizes prove nothing");
    }

    [Fact]
    public void AWorldThatRolledNone_GetsExactlyOne_WithRealOil_AwayFromTheFirstPad()
    {
        ushort oil = Content.GetBlock("oil")!.NumericId.Value, tar = Content.GetBlock("tar")!.NumericId.Value;
        int worlds = 0;
        foreach (var planet in LivingTypes)
        {
            var gen = Generator(1, SmallMoon, Gen);
            if (worlds == 4 || gen.OilSubstituteForTest(planet) is not { } at)
            {
                continue;
            }

            worlds++;
            var only = Assert.Single(AllPockets(gen, planet));
            Assert.Equal(at, (only.X, only.Z));
            double fromPad = Math.Sqrt(Math.Pow(WorldConstants.WrapDeltaX((double)at.X, SmallMoon), 2) + Math.Pow(at.Z, 2));
            Assert.True(fromPad >= 150, $"{planet.Key}: the pocket lies {fromPad:F0} from the first pad");

            // The blocks: oil in the middle, a tar shell round it, and the same place from a fresh generator.
            int y = (only.OilLo + only.OilHi) / 2;
            var coord = WorldConstants.WorldToChunk(new Shared.Geometry.Vector3i(at.X, y, at.Z));
            var origin = WorldConstants.ChunkOrigin(coord);
            var chunk = Generator(1, SmallMoon, Gen).Generate(planet, coord);
            Assert.Equal(oil, chunk.Get(at.X - origin.X, y - origin.Y, at.Z - origin.Z).Value);
            Assert.True(gen.TryGetOilPocketSpanForTest(planet, at.X, at.Z, out int lo, out int hi, out int inLo, out int inHi));
            Assert.True(lo < inLo && inHi < hi, $"{planet.Key}: the pocket is not sealed");
            var floor = WorldConstants.WorldToChunk(new Shared.Geometry.Vector3i(at.X, lo, at.Z));
            var floorOrigin = WorldConstants.ChunkOrigin(floor);
            Assert.Equal(tar, gen.Generate(planet, floor).Get(at.X - floorOrigin.X, lo - floorOrigin.Y, at.Z - floorOrigin.Z).Value);
        }

        Assert.True(worlds >= 2, "no small world without a rolled pocket");
    }

    [Fact]
    public void AWorldThatRolledItsOwn_GetsNoMore()
    {
        var planet = Content.GetPlanet("jungle")!;
        var older = AllPockets(Generator(2, WorldConstants.Circumference, Gen - 1), planet);
        var gen = Generator(2, WorldConstants.Circumference, Gen);
        Assert.NotEmpty(older);
        Assert.Null(gen.OilSubstituteForTest(planet));
        Assert.Equal(older.Select(p => (p.X, p.Z)), AllPockets(gen, planet).Select(p => (p.X, p.Z)));
    }

    [Fact]
    public void AnOlderWorld_IsAnsweredHonestly_WithAndWithoutOil()
    {
        int with = 0, without = 0;
        Parallel.ForEach(LivingTypes, Four, planet =>
        {
            var gen = Generator(3, SmallMoon, Gen - 1, "sys0-p1");
            bool real = AllPockets(gen, planet).Count > 0;
            Assert.Null(gen.OilSubstituteForTest(planet));
            Assert.Equal(real, gen.HoldsOilPocket(planet));

            // The survey asks for the same body without touching the world mode of the generator it is called on.
            var elsewhere = Generator(3, WorldConstants.Circumference, Gen - 1, "sys9-p9");
            Assert.Equal(real, elsewhere.SurveyResources(planet, "sys0-p1", 1.0, false, SmallMoon).OilPockets);
            Assert.Equal(WorldConstants.Circumference, elsewhere.Circumference);
            Assert.Equal("sys9-p9", elsewhere.LocationId);
            Interlocked.Increment(ref real ? ref with : ref without);
        });

        Assert.True(with > 0 && without > 0, $"{with} worlds with oil and {without} without - one side is not tested");
    }

    [Fact]
    public void EveryHomeSystem_HasAWorldWithOil()
    {
        foreach (string start in new[] { "varied", "jungle", "tundra" })
        {
            for (int i = 0; i < 6; i++)
            {
                long seed = 77 + (i * 15485863L);
                var description = new WorldDescription { TerrainGeneration = Gen };
                var galaxy = new UniverseGenerator(seed, description, Content, start).Generate();
                var home = galaxy.Systems.First(s => s.Bodies.Any(b => b.Kind == CelestialKind.Planet));
                var body = home.Bodies.First(b => b.Kind == CelestialKind.Planet);
                body.PlanetType = start; // as the server types the start planet
                var gen = new WorldGenerator(seed, Content);
                gen.SetTerrainGeneration(Gen);
                gen.SetWorldMode(WorldConstants.CircumferenceFor(body.Id, WorldConstants.SizeClassFor(body.Kind, start), body.SizeBias, seed, Gen), false, null, body.Id);
                Assert.True(gen.HoldsOilPocket(Content.GetPlanet(start)!), $"seed {seed}: the start planet {start} has no oil");
            }
        }
    }

    [Fact]
    public void TheShipsScan_TellsWhatTheGroundOfThatWorldHolds()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "scan"));
        using (repo)
        {
            var config = new ServerConfig { WorldName = "scan", Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
            config.World.TerrainGeneration = Gen - 1; // a save from before the guarantee
            config.World.StarSystemCount = 120; // enough small living moons that some of them rolled no pocket
            var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
            server.Start();
            var player = server.AddLocalPlayer("Surveyor");
            player.State.AboardShip = true;
            server.Ship.Modules.Add("planet_scanner");

            int with = 0, without = 0;
            foreach (var body in server.Galaxy.AllBodies().Where(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon))
            {
                var planet = Content.GetPlanet(body.PlanetType ?? string.Empty);
                int size = WorldConstants.CircumferenceFor(body.Id, WorldConstants.SizeClassFor(body.Kind, body.PlanetType ?? string.Empty), body.SizeBias, 7, Gen - 1);
                if (!Living(planet) || (size > 3400 && with >= 3))
                {
                    continue; // the small ones are the interesting ones
                }

                var gen = server.FreshGeneratorForTest();
                gen.SetWorldMode(size, cratered: false, landingPads: null, body.Id);
                bool real = gen.HoldsOilPocket(planet!);
                if (real ? with >= 3 : without >= 3)
                {
                    continue;
                }

                player.CurrentLocationId = body.Id;
                var scan = server.PlanetScanForTest("Surveyor", string.Empty, out string reason);
                Assert.True(scan != null, reason);
                Assert.Equal(body.Id, scan!.BodyId);
                Assert.True(scan.OilPockets == real, $"{body.Id} ({body.PlanetType}, {size}): the scan says {scan.OilPockets}, the ground {real}");
                _ = real ? with++ : without++;
                if (with >= 3 && without >= 3)
                {
                    break;
                }
            }

            Assert.True(with > 0 && without > 0, $"{with} bodies with oil and {without} without were scanned");
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}

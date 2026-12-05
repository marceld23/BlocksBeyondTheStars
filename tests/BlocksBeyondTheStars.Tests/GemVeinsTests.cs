// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4274 (terrain generation 53): the quartz and lapis lazuli veins. They sit at the END of their types' ore lists behind a
/// generation gate, so a generation-53 world grows them inside their depth bands, an older world grows neither — and the
/// gate moves nothing: an older world generates block for block what it generated before the veins were added. No other
/// source (the toxic outcrops, the band tops, a lodge's rock face) hands an older world either gem.
/// </summary>
public sealed class GemVeinsTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private static readonly string[] GemOres = { "quartz_ore", "lapis_ore" };

    private readonly ITestOutputHelper _output;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_gems_" + Guid.NewGuid().ToString("N"));

    public GemVeinsTests(ITestOutputHelper output) => _output = output;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static WorldGenerator Gen(GameContent content, long seed, int generation)
    {
        var gen = new WorldGenerator(seed, content);
        gen.SetLavaCoreVolcanoes(true);
        gen.SetTerrainGeneration(generation);
        return gen;
    }

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    [Fact]
    public void TheGemVeins_AreGated_AtTheEndOfTheirLists_AndNeverRareTier()
    {
        int types = 0;
        foreach (var planet in Content.Planets.Values)
        {
            var veins = planet.Ores;
            int firstGem = veins.FindIndex(v => GemOres.Contains(v.Block));
            if (firstGem < 0)
            {
                continue;
            }

            types++;
            for (int i = firstGem; i < veins.Count; i++)
            {
                Assert.True(veins[i].MinTerrainGeneration >= WorldDescription.HivesAndGemsGeneration,
                    $"{planet.Key}: vein {veins[i].Block} after a gem vein is not gated");
            }
        }

        Assert.True(types >= 20, $"only {types} planet types carry a gem vein");

        // The toxic outcrops (OutcropOre) and the band tops pick among the RARE-tier veins without asking the generation,
        // so a gated vein must never be one: then neither can ever hand an older world (or a new one) a gem.
        foreach (var planet in Content.Planets.Values)
        {
            Assert.All(planet.Ores.Where(v => v.MinTerrainGeneration > 0), v => Assert.False(v.RareTier, $"{planet.Key}: {v.Block}"));
        }
    }

    [Fact]
    public void AGeneration53RockyWorld_GrowsBothGems_InsideTheirDepthBands()
    {
        var planet = Content.Planets["rocky"];
        var counts = Underground(Gen(Content, 21, WorldDescription.HivesAndGemsGeneration), planet, out var minDepth, out long solid);
        long quartz = counts.GetValueOrDefault(Id("quartz_ore")), lapis = counts.GetValueOrDefault(Id("lapis_ore"));
        long ores = counts.Where(kv => Content.BlockById(new Shared.Primitives.BlockId(kv.Key))?.Category == "ore").Sum(kv => kv.Value);
        _output.WriteLine($"rocky gen 53: {solid} solid cells to depth 96; quartz {quartz} ({100.0 * quartz / solid:F3} %), "
            + $"lapis {lapis} ({100.0 * lapis / solid:F3} %), all ores {ores} ({100.0 * ores / solid:F3} %)");
        foreach (var kv in counts.OrderByDescending(kv => kv.Value).Take(14))
        {
            _output.WriteLine($"  {Content.BlockById(new Shared.Primitives.BlockId(kv.Key))?.Key}: {kv.Value}");
        }

        Assert.True(quartz > 0, "no quartz in a generation-53 rocky world");
        Assert.True(lapis > 0, "no lapis lazuli in a generation-53 rocky world");
        Assert.True(minDepth[Id("quartz_ore")] >= 6, $"quartz at depth {minDepth[Id("quartz_ore")]}");
        Assert.True(minDepth[Id("lapis_ore")] >= 22, $"lapis at depth {minDepth[Id("lapis_ore")]}");
    }

    [Fact]
    public void AGeneration52World_GrowsNeitherGem_AndItsSurveyListsNeither()
    {
        foreach (var key in new[] { "rocky", "varied" })
        {
            var planet = Content.Planets[key];
            var gen = Gen(Content, 21, WorldDescription.HivesAndGemsGeneration - 1);
            var counts = Underground(gen, planet, out _, out _);
            Assert.Equal(0, counts.GetValueOrDefault(Id("quartz_ore")));
            Assert.Equal(0, counts.GetValueOrDefault(Id("lapis_ore")));
            Assert.DoesNotContain(gen.SurveyResources(planet, "", 1.0, false).Veins, v => GemOres.Contains(v.Block));
            Assert.Contains(Gen(Content, 21, WorldDescription.HivesAndGemsGeneration).SurveyResources(planet, "", 1.0, false).Veins,
                v => v.Block == "quartz_ore");
        }
    }

    [Fact]
    public void TheGate_MovesNothing_OnAGeneration52World()
    {
        // The shipped content against a copy without any generation-53 vein: an older world must not see the difference.
        var stripped = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
        int removed = 0;
        foreach (var planet in stripped.Planets.Values)
        {
            removed += planet.Ores.RemoveAll(v => v.MinTerrainGeneration >= WorldDescription.HivesAndGemsGeneration);
        }

        Assert.True(removed >= 30, $"only {removed} gated veins stripped");
        int generation = WorldDescription.HivesAndGemsGeneration - 1;
        foreach (var key in new[] { "rocky", "meadowlands", "jungle", "varied" })
        {
            var shipped = Gen(Content, 5, generation);
            var bare = Gen(stripped, 5, generation);
            var planet = Content.Planets[key];
            var planetBare = stripped.Planets[key];
            for (int i = 0; i < 4; i++)
            {
                int ccx = 2 + i * 37, ccz = i - 2;
                int top = WorldConstants.WorldToChunk(shipped.SurfaceHeight(planet, ccx * 16 + 8, ccz * 16 + 8));
                for (int cy = top + 1; cy >= top - 5; cy--)
                {
                    var a = shipped.Generate(planet, new ChunkCoord(ccx, cy, ccz));
                    var b = bare.Generate(planetBare, new ChunkCoord(ccx, cy, ccz));
                    AssertSameBlocks(a, b, $"{key} chunk {ccx},{cy},{ccz}");
                }
            }
        }
    }

    [Fact]
    public void ALodgeSource_ShowsTheGems_OnlyOnAGeneration53Build()
    {
        var request = new StructureBuildRequest(Content, 1) { PlanetType = "meadowlands", Generation = WorldDescription.HivesAndGemsGeneration - 1 };
        Assert.DoesNotContain("quartz_ore", LodgeSource.Tier1Ores(request));
        Assert.NotEmpty(LodgeSource.Tier1Ores(request)); // its older tier-1 veins stay

        request.Generation = WorldDescription.HivesAndGemsGeneration;
        Assert.Contains("quartz_ore", LodgeSource.Tier1Ores(request));
    }

    [Fact]
    public void ALodgeRockFace_OfAnOlderWorld_NeverShowsAGem()
    {
        var older = Start("gen52", WorldDescription.HivesAndGemsGeneration - 1, out var r52);
        using (r52)
        {
            var ores = older.LodgeOresForTest();
            Assert.NotEmpty(ores);
            Assert.DoesNotContain(ores, o => GemOres.Contains(o));
            older.Stop();
        }

        var current = Start("gen53", WorldDescription.HivesAndGemsGeneration, out var r53);
        using (r53)
        {
            Assert.Contains("quartz_ore", current.LodgeOresForTest());
            current.Stop();
        }
    }

    private SvGameServer Start(string save, int generation, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, save));
        var config = new ServerConfig
        {
            WorldName = save,
            Seed = 3,
            StartPlanet = "meadowlands",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        };
        config.World.TerrainGeneration = generation;
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static void AssertSameBlocks(ChunkData a, ChunkData b, string where)
    {
        int cs = WorldConstants.ChunkSize;
        for (int x = 0; x < cs; x++)
            for (int y = 0; y < cs; y++)
                for (int z = 0; z < cs; z++)
                {
                    if (a.Get(x, y, z) != b.Get(x, y, z))
                    {
                        Assert.Fail($"{where}: cell {x},{y},{z} differs ({a.Get(x, y, z).Value} vs {b.Get(x, y, z).Value})");
                    }
                }
    }

    /// <summary>Counts every block between one and 96 cells under the surface in a grid of chunk columns, with the
    /// shallowest depth each block was found at (depth = surface height − y) and the number of solid cells.</summary>
    private static Dictionary<ushort, long> Underground(WorldGenerator gen, PlanetType planet, out Dictionary<ushort, int> minDepth, out long solid)
    {
        int cs = WorldConstants.ChunkSize;
        var counts = new Dictionary<ushort, long>();
        minDepth = new Dictionary<ushort, int>();
        solid = 0;
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 3; j++)
            {
                int ccx = 5 + i * 41, ccz = -3 + j * 3;
                var surface = new int[cs, cs];
                int top = int.MinValue, bottom = int.MaxValue;
                for (int x = 0; x < cs; x++)
                    for (int z = 0; z < cs; z++)
                    {
                        surface[x, z] = gen.SurfaceHeight(planet, ccx * cs + x, ccz * cs + z);
                        top = Math.Max(top, surface[x, z]);
                        bottom = Math.Min(bottom, surface[x, z] - 96);
                    }

                for (int cy = WorldConstants.WorldToChunk(bottom); cy <= WorldConstants.WorldToChunk(top); cy++)
                {
                    var chunk = gen.Generate(planet, new ChunkCoord(ccx, cy, ccz));
                    for (int x = 0; x < cs; x++)
                        for (int y = 0; y < cs; y++)
                            for (int z = 0; z < cs; z++)
                            {
                                int depth = surface[x, z] - (cy * cs + y);
                                var block = chunk.Get(x, y, z);
                                if (depth < 1 || depth > 96 || block.IsAir || Content.BlockById(block) is not { } def || def.Liquid)
                                {
                                    continue;
                                }

                                solid++;
                                counts[block.Value] = counts.GetValueOrDefault(block.Value) + 1;
                                minDepth[block.Value] = Math.Min(minDepth.GetValueOrDefault(block.Value, int.MaxValue), depth);
                            }
                }
            }

        return counts;
    }
}

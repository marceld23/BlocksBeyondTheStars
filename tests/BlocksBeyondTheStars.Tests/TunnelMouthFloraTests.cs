// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4402: a worm tunnel that opens a column's surface cell (a cave mouth cut into a hillside) leaves nothing standing over
/// it — no plant, no tree trunk. The world generator rooted both on the column's surface height without asking whether the
/// tunnel carver had taken that cell away, so they stood in the air over the mouth. The two places it was seen are pinned
/// here: the reported site on a generation-25 start planet (thirteen plants and a trunk) and a fern patch on a
/// generation-55 world (six ferns). Both worlds are generated fresh — nothing is mined.
/// </summary>
public sealed class TunnelMouthFloraTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_tunnelmouth_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    [Theory]
    [InlineData(25, -6457353509591164307L, 284, 302, 20, 38)] // the reported site: reeds, glowcaps and a tree trunk
    [InlineData(55, 1L, 1004, 1020, 182, 198)]                 // ferns on a current-generation world
    public void CaveMouth_HasNoPlantOrTrunkStandingOverIt(int generation, long seed, int x0, int x1, int z0, int z1)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, $"mouth{generation}"));
        var config = new ServerConfig { WorldName = $"mouth{generation}", Seed = seed, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        config.World.TerrainGeneration = generation;
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo);
        server.Start();
        var world = server.World;
        var gen = world.Generator;
        var logId = Content.GetBlock("wood_log")!.NumericId;

        int mouths = 0;
        var problems = new List<string>();
        var disagreements = new List<string>();
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                // The generator's probe and its fill agree on every dry column's ground cell (a mouth = the carver opened it).
                int sy = gen.SurfaceHeight(world.Planet, x, z);
                bool carved = world.GetBlock(new Vector3i(x, sy, z)).IsAir && sy + 1 > gen.SeaLevel(world.Planet);
                mouths += carved ? 1 : 0;
                if (carved != gen.TunnelOpensGroundForTest(world.Planet, x, z, sy))
                {
                    disagreements.Add($"probe and fill disagree on {x},{sy},{z} (the fill wrote {KeyOf(world.GetBlock(new Vector3i(x, sy, z)))})");
                }

                // Any standing plant or log one or more cells over air in the column (hanging plants and fruit hang by design).
                for (int y = sy - 8; y <= sy + 10; y++)
                {
                    var cell = world.GetBlock(new Vector3i(x, y, z));
                    if (!world.GetBlock(new Vector3i(x, y - 1, z)).IsAir || cell.IsAir)
                    {
                        continue;
                    }

                    string key = KeyOf(cell);
                    bool standingPlant = key.StartsWith("flora_", StringComparison.Ordinal) && !FloraCatalog.IsHanging(key) && !FloraCatalog.IsFruit(key);
                    bool trunkFoot = cell == logId && world.GetBlock(new Vector3i(x, y + 1, z)) == logId;
                    if (standingPlant || trunkFoot)
                    {
                        problems.Add($"{key} over air at {x},{y},{z}");
                    }
                }
            }

        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
        Assert.True(mouths > 0, "the box no longer holds a cave mouth — the regression is not exercised");
        Assert.True(disagreements.Count == 0, string.Join("\n", disagreements.Take(20)));
    }

    /// <summary>The probe against the fill across the generations, on the generator alone: the first cave mouths the probe
    /// finds in a 512-square are generated, and around each one every dry column's ground cell is open exactly where the
    /// probe says so, and no plant or trunk roots on an open one (a prop's spill-over from a neighbour's ground, a boulder's
    /// second rock or a canopy, is not a root).</summary>
    [Theory]
    [InlineData(0, "rocky", 1L)]
    [InlineData(3, "varied", 1L)]
    [InlineData(24, "rocky", 1L)]
    [InlineData(WorldDescription.CurrentTerrainGeneration, "meadowlands", 1L)]
    public void Probe_AgreesWithTheFill_AcrossGenerations(int generation, string planetKey, long seed)
    {
        var planet = Content.GetPlanet(planetKey)!;
        var gen = new WorldGenerator(seed, Content);
        gen.SetTerrainGeneration(generation);
        int sea = gen.SeaLevel(planet);
        var logId = Content.GetBlock("wood_log")!.NumericId;
        var chunks = new Dictionary<ChunkCoord, ChunkData>();
        BlockId At(int x, int y, int z)
        {
            var c = WorldConstants.WorldToChunk(new Vector3i(x, y, z));
            if (!chunks.TryGetValue(c, out var data))
            {
                chunks[c] = data = gen.Generate(planet, c);
            }

            var o = WorldConstants.ChunkOrigin(c);
            return data.Get(x - o.X, y - o.Y, z - o.Z);
        }

        var mouths = new List<(int X, int Z)>();
        for (int x = 0; x < 512 && mouths.Count < 8; x += 2)
            for (int z = 0; z < 512 && mouths.Count < 8; z += 2)
            {
                if (gen.TunnelOpensGroundForTest(planet, x, z, gen.SurfaceHeight(planet, x, z)))
                {
                    mouths.Add((x, z));
                    x += 24; // spread the samples over the square
                    break;
                }
            }

        var problems = new List<string>();
        foreach (var (mx, mz) in mouths)
            for (int x = mx - 3; x <= mx + 3; x++)
                for (int z = mz - 3; z <= mz + 3; z++)
                {
                    int sy = gen.SurfaceHeight(planet, x, z);
                    if (sy + 1 <= sea)
                    {
                        continue; // a sea column's floor is not a cave mouth
                    }

                    bool open = At(x, sy, z).IsAir;
                    if (open != gen.TunnelOpensGroundForTest(planet, x, z, sy))
                    {
                        problems.Add($"probe and fill disagree on {x},{sy},{z} (the fill wrote {KeyOf(At(x, sy, z))})");
                    }

                    for (int y = sy + 1; open && y <= sy + 3; y++)
                    {
                        var cell = At(x, y, z);
                        string key = KeyOf(cell);
                        bool standingPlant = key.StartsWith("flora_", StringComparison.Ordinal) && !FloraCatalog.IsHanging(key) && !FloraCatalog.IsFruit(key);
                        if (At(x, y - 1, z).IsAir && (standingPlant || (cell == logId && At(x, y + 1, z) == logId)))
                        {
                            problems.Add($"{key} over the mouth at {x},{y},{z}");
                        }
                    }
                }

        Assert.True(mouths.Count > 0, $"no cave mouth in the square on {planetKey} (generation {generation}) — the case exercises nothing");
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
    }

    private static string KeyOf(BlockId id) => id.IsAir ? "air" : Content.BlockById(id)?.Key ?? id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

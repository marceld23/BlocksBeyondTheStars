// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#1820–#1823: the far terrain, its haze, the build overlay, chunk visibility and the build order.</summary>
public sealed class FarTerrainTests
{
    private static GameContent LoadContent() => TestContent.Shared;

    [Fact]
    public void FarViewRange_DefaultsPerPlatform_Normalizes_Cycles_AndClampsToSmallWorlds()
    {
        Assert.Equal(1024, FarViewRange.Normalize(FarViewRange.Unset, browserOrMobile: false));
        Assert.Equal(512, FarViewRange.Normalize(FarViewRange.Unset, browserOrMobile: true));
        Assert.Equal(0, FarViewRange.Normalize(0, false));
        Assert.Equal(512, FarViewRange.Normalize(600, false));
        Assert.Equal(1024, FarViewRange.Normalize(1200, false));
        Assert.Equal(512, FarViewRange.Next(0, highDesktop: false));
        Assert.Equal(1024, FarViewRange.Next(512, highDesktop: false));
        Assert.Equal(0, FarViewRange.Next(1024, highDesktop: false));
        Assert.Equal(1024, FarViewRange.ClampToWorld(1024, 6000, WorldConstants.LatitudePeriodFor(6000)));
        Assert.True(FarViewRange.ClampToWorld(1024, 800, WorldConstants.LatitudePeriodFor(800)) < 400, "an asteroid must not wrap into itself");
    }

    [Fact]
    public void FarViewRange_Maximum_AppliesOnDesktopHighOnly_KeepsTheStoredChoice_AndClampsPerPlanet()
    {
        // #3059: stored values snap to the nearest step, "Maximum" included — on every client, so a preset switch
        // never loses the choice.
        Assert.Equal(512, FarViewRange.Normalize(768, browserOrMobile: false));
        Assert.Equal(1024, FarViewRange.Normalize(769, false));
        Assert.Equal(1024, FarViewRange.Normalize(1536, false));
        Assert.Equal(2048, FarViewRange.Normalize(1537, false));
        Assert.Equal(2048, FarViewRange.Normalize(2048, true));
        Assert.Equal(2048, FarViewRange.Normalize(5000, false));
        Assert.Equal(1024, FarViewRange.Normalize(FarViewRange.Unset, false)); // the desktop default stays 1024

        // In effect: 2048 on desktop High only; everywhere else the far view stops at 1024.
        Assert.Equal(2048, FarViewRange.Effective(FarViewRange.Maximum, highDesktop: true));
        Assert.Equal(1024, FarViewRange.Effective(FarViewRange.Maximum, highDesktop: false));
        Assert.Equal(1024, FarViewRange.Effective(1024, false));
        Assert.Equal(512, FarViewRange.Effective(512, false));
        Assert.Equal(0, FarViewRange.Effective(0, true));

        // The cycle offers Maximum on desktop High only, and counts from the range in effect.
        Assert.Equal(new[] { 512, 1024, 2048, 0 }, Cycle(0, highDesktop: true));
        Assert.Equal(new[] { 512, 1024, 0 }, Cycle(0, highDesktop: false));
        Assert.Equal(0, FarViewRange.Next(2048, highDesktop: false)); // shown as 1024 there, so Off comes next

        // Still clamped per planet: a start planet (≥ 9600) gets all of it, a 6000-block world less.
        Assert.Equal(2048, FarViewRange.ClampToWorld(2048, 9600, WorldConstants.LatitudePeriodFor(9600)));
        int small = FarViewRange.ClampToWorld(2048, 6000, WorldConstants.LatitudePeriodFor(6000));
        Assert.InRange(small, 1025, 2047);

        // The view's patch cap (FarTerrainView.MaxPatches = 480) never cuts the Maximum horizon short.
        foreach (var (x, z) in new[] { (0f, 0f), (63.5f, -100.25f), (127.9f, 255.9f) })
        {
            Assert.InRange(FarTerrainLayout.Desired(x, z, FarViewRange.Maximum).Count, 1, 480);
        }
    }

    /// <summary>The settings cycle from <paramref name="start"/> until it comes back round.</summary>
    private static int[] Cycle(int start, bool highDesktop)
    {
        var seen = new List<int>();
        int value = start;
        do
        {
            value = FarViewRange.Next(value, highDesktop);
            seen.Add(value);
        }
        while (value != start && seen.Count < 10);

        return seen.ToArray();
    }

    [Fact]
    public void TheOverlay_NeverAsksPastTheServersTileRange_AndAnOlderServerStopsAtTheOldFarView()
    {
        // #3059: tiles beyond the server's radius are dropped there; asked for anyway, they would be re-asked every
        // 8 s forever. A server from before #3059 sends no radius (0) and answers out to 1344 blocks.
        const float X = 4800.5f, Z = 0.5f; // the middle of a 9600 world: no seam within 2 km
        var legacy = new FarTerrainOverlay();
        legacy.Reset(9600, 0);
        Assert.Equal(FarTerrainWorldInfo.LegacyMaxTileRangeBlocks, legacy.ServerTileRangeBlocks);
        Assert.Equal(1024, legacy.RequestRangeLimit);
        double legacyFarthest = Farthest(legacy.NextRequest(X, Z, FarViewRange.Maximum, 100_000, now: 1.0), X, Z);
        Assert.InRange(legacyFarthest, 1000, FarTerrainWorldInfo.LegacyMaxTileRangeBlocks);

        var current = new FarTerrainOverlay();
        current.Reset(9600, 2048 + FarTerrainWorldInfo.TileRangeSlackBlocks);
        Assert.Equal(2048, current.RequestRangeLimit);
        double farthest = Farthest(current.NextRequest(X, Z, FarViewRange.Maximum, 100_000, now: 1.0), X, Z);
        Assert.InRange(farthest, 2000, current.ServerTileRangeBlocks);

        // The one-argument reset (a world change before the info arrives) falls back to the legacy radius.
        current.Reset(9600);
        Assert.Equal(1024, current.RequestRangeLimit);
    }

    /// <summary>The farthest tile centre of a request from a scene position (no seam in between).</summary>
    private static double Farthest(int[] pairs, float x, float z)
    {
        Assert.NotEmpty(pairs);
        return Pairs(pairs).Max(t => Math.Sqrt(Math.Pow(t.Item1 * 64 + 32 - x, 2) + Math.Pow(t.Item2 * 64 + 32 - z, 2)));
    }

    [Fact]
    public void FarHaze_OffKeepsTheOldEdge_ThinAirSeesFarther_AndNeverCloserThanTheChunks()
    {
        Assert.Equal(64f * 1.0f, FarHaze.BaseFar(64f, 0, 0f), 3);
        Assert.Equal(64f * 0.85f, FarHaze.BaseFar(64f, 0, 1f), 3);

        float thin = FarHaze.BaseFar(128f, 1024, 0.1f);
        float soupy = FarHaze.BaseFar(128f, 1024, 0.9f);
        Assert.True(thin > soupy, $"thin={thin} soupy={soupy}");
        Assert.True(thin > 800f, "a thin atmosphere shows most of the far range");
        Assert.True(soupy >= 128f);
        Assert.True(FarHaze.BaseFar(256f, 512, 1f) >= 256f, "the haze never ends inside the streamed chunks");
    }

    [Fact]
    public void FarHaze_TheFarLandsOwnHazeFollowsTheAir()
    {
        Assert.Equal(0f, FarHaze.EdgeAir(0f), 3);    // a crystal world: only the very last stretch
        Assert.Equal(0f, FarHaze.EdgeAir(0.15f), 3); // thin air
        Assert.Equal(1f, FarHaze.EdgeAir(0.4f), 3);  // ordinary air
        Assert.Equal(1f, FarHaze.EdgeAir(1f), 3);
        Assert.InRange(FarHaze.EdgeAir(0.27f), 0.3f, 0.6f);

        string shader = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", "FarTerrain.shader"));
        Assert.Contains("float _Sc_FarAir;", shader, StringComparison.Ordinal);
        Assert.Contains("lerp(0.93, 0.80, _Sc_FarAir)", shader, StringComparison.Ordinal);
        string view = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "FarTerrainView.cs"));
        Assert.Contains("Shader.SetGlobalFloat(FarAirId, FarHaze.EdgeAir(", view, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFarSea_MirrorsByTheNearWatersRule()
    {
        string shaders = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders");
        Assert.Contains("lerp(0.06, 0.80, pow(1.0 - saturate(facing), 3.0))", File.ReadAllText(Path.Combine(shaders, "LookSurface.hlsl")), StringComparison.Ordinal);
        foreach (string file in new[] { "BlockAtlasTransparent.shader", "FarTerrain.shader" })
        {
            string shader = File.ReadAllText(Path.Combine(shaders, file));
            Assert.Contains("BbtsWaterMirror(facing, ", shader, StringComparison.Ordinal);
            Assert.Contains("BbtsSunPath(", shader, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheFarTerrainSource_ReproducesTheStreamedTerrain_ColumnForColumn()
    {
        var content = LoadContent();
        using var h = new ClientServerHarness(content, c => c.ViewDistanceChunks = 2);
        FarTerrainWorldInfo? info = null;
        h.Client.FarTerrainWorldInfoReceived += m => info = m;
        h.Join();
        Assert.NotNull(h.JoinAccepted);
        Assert.True(h.PumpUntil(() => info != null && h.Chunks.Count > 40, 80), "world info and chunks should arrive");

        var source = FarTerrainSource.Create(content, h.JoinAccepted!.WorldSeed, info!);
        Assert.NotNull(source);
        int checkedColumns = 0, matching = 0;
        foreach (var chunk in h.Chunks.Values.Take(60))
        {
            var origin = WorldConstants.ChunkOrigin(new ChunkCoord(chunk.Cx, chunk.Cy, chunk.Cz));
            for (int lx = 1; lx < 16; lx += 5)
                for (int lz = 1; lz < 16; lz += 5)
                {
                    int x = origin.X + lx, z = origin.Z + lz;
                    int ground = source!.GroundHeight(x, z);
                    if (WorldConstants.WorldToChunk(ground) != chunk.Cy)
                    {
                        continue; // the column's surface lies in another chunk
                    }

                    checkedColumns++;
                    var top = h.World.GetBlock(x, ground, z);
                    var below = h.World.GetBlock(x, ground - 1, z);
                    if (!top.IsAir && !below.IsAir)
                    {
                        matching++;
                    }
                }
        }

        Assert.True(checkedColumns >= 10, $"too few surface columns sampled ({checkedColumns})");
        Assert.True(matching >= checkedColumns * 0.9, $"the far terrain disagrees with the streamed chunks: {matching}/{checkedColumns}");
    }

    [Fact]
    public void TheOverlay_KeepsTheNewestTile_WrapsLookups_AndPlansRequestsNearestFirstOnce()
    {
        var overlay = new FarTerrainOverlay();
        overlay.Reset(6000);
        var tile = new FarTerrainTile
        {
            TileX = 0,
            TileZ = 0,
            Version = 2,
            Cells = new byte[] { 0, 17 },
            TopY = new short[] { 120, 90 },
            Blocks = new ushort[] { 5, 6 },
            Tints = new[] { 0, 0x00FF00 },
        };
        Assert.True(overlay.Apply(tile));
        Assert.True(overlay.TryGetTop(1, 1, out var top));
        Assert.Equal(121, top.Top);
        Assert.True(overlay.TryGetTop(6000 + 5, 5, out var wrapped), "a lookup one lap east wraps to the same tile");
        Assert.Equal(91, wrapped.Top);
        Assert.False(overlay.Apply(new FarTerrainTile { TileX = 0, TileZ = 0, Version = 1 }), "an older version is ignored");
        Assert.True(overlay.TryGetTopInArea(0, 0, 8, out var best));
        Assert.Equal(121, best.Top);

        var first = overlay.NextRequest(100f, 100f, 256, 4, now: 10.0);
        Assert.Equal(8, first.Length);
        Assert.Equal((1, 1), (first[0], first[1])); // the tile under (100, 100)
        var second = overlay.NextRequest(100f, 100f, 256, 1000, now: 11.0);
        Assert.DoesNotContain((first[2], first[3]), Pairs(second));

        // An unanswered request is asked again after the retry window; an answered tile (0,0) is not.
        var retry = overlay.NextRequest(100f, 100f, 256, 1000, now: 11.0 + FarTerrainOverlay.RetryAfterSeconds + 1);
        Assert.Contains((first[2], first[3]), Pairs(retry));
        Assert.DoesNotContain((0, 0), Pairs(retry));
    }

    private static IEnumerable<(int, int)> Pairs(int[] flat)
    {
        for (int i = 0; i + 1 < flat.Length; i += 2)
        {
            yield return (flat[i], flat[i + 1]);
        }
    }

    [Fact]
    public void TheLayout_CoversThePlayer_AndKeepsTheFarLevelOutOfTheNearDisc()
    {
        var keys = FarTerrainLayout.Desired(500f, -300f, 1024);
        Assert.Contains(keys, k => k.Level == 0 && k.OriginX <= 500 && k.OriginX + 128 > 500 && k.OriginZ <= -300 && k.OriginZ + 128 > -300);
        Assert.Contains(keys, k => k.Level == 1);
        float inner = FarTerrainLayout.InnerRadius(1, 1024);
        foreach (var k in keys.Where(k => k.Level == 1))
        {
            int size = FarTerrainLayout.PatchSize(1);
            float farDx = Math.Max(Math.Abs(k.OriginX - 500f), Math.Abs(k.OriginX + size - 500f));
            float farDz = Math.Max(Math.Abs(k.OriginZ + 300f), Math.Abs(k.OriginZ + size + 300f));
            Assert.True(farDx * farDx + farDz * farDz >= inner * inner, $"{k} lies wholly inside the near disc");
        }

        Assert.Empty(FarTerrainLayout.Desired(0f, 0f, 0));
        Assert.DoesNotContain(FarTerrainLayout.Desired(0f, 0f, 256), k => k.Level == 1);
    }

    [Fact]
    public void CoarseOnly_CoversTheWholeDisc_WithoutAHole()
    {
        // #4792: a browser sees the land from the air in the far level's cells alone, and nothing is cut out of its middle.
        foreach (int range in new[] { 256, 512, 1024 })
        {
            var keys = FarTerrainLayout.Desired(500f, -300f, range, coarseOnly: true);
            Assert.All(keys, k => Assert.Equal(FarTerrainLayout.CoarseLevel, k.Level));
            for (int x = -range; x <= range; x += 32)
                for (int z = -range; z <= range; z += 32)
                {
                    if ((x * x) + (z * z) <= range * range)
                    {
                        Assert.Contains(keys, k => k.OriginX <= 500 + x && k.OriginX + 256 > 500 + x && k.OriginZ <= -300 + z && k.OriginZ + 256 > -300 + z);
                    }
                }

            Assert.True(range < 1024 || keys.Count < FarTerrainLayout.Desired(500f, -300f, range).Count, "the coarse layout is the cheaper one");
        }

        Assert.Equal(0f, FarTerrainLayout.InnerRadius(FarTerrainLayout.CoarseLevel, 1024));
        Assert.Equal(0f, FarTerrainLayout.FloatInnerRadius(FarTerrainLayout.CoarseLevel, 1024));
        Assert.Equal(384f, FarTerrainLayout.FloatInnerRadius(1, 1024));
        Assert.Equal(FarTerrainLayout.PatchSize(1), FarTerrainLayout.PatchSize(FarTerrainLayout.CoarseLevel)); // FarTerrainView.Shown counts on
        Assert.Equal(2 * FarTerrainLayout.PatchSize(0), FarTerrainLayout.PatchSize(1));                       // the shared grid
        Assert.Equal(FarTerrainLayout.Desired(500f, -300f, 1024), FarTerrainLayout.Desired(500f, -300f, 1024, coarseOnly: false));
    }

    [Fact]
    public void APatch_IsAClosedGridWithSkirts_AndABuildRaisesItsVertex()
    {
        var content = LoadContent();
        var info = new FarTerrainWorldInfo { WorldId = 1, LocationId = "sys0-p1", PlanetType = "rocky", Circumference = 6000 };
        var source = FarTerrainSource.Create(content, 424242, info)!;
        var overlay = new FarTerrainOverlay();
        overlay.Reset(6000);
        var key = new FarPatchKey(0, 0, 0);

        var plain = new FarPatchBuilder(key, 512, source).BuildGeometry(overlay, (s, e, t) => 0xFF808080);
        Assert.Equal(17 * 17 + 4 * 17, plain.GridVertexCount); // #3958: a free band over this patch adds slab vertices after it
        Assert.True(plain.Indices.Length >= 16 * 16 * 6 + 4 * 16 * 6);
        Assert.All(plain.Indices, i => Assert.InRange(i, 0, plain.VertexCount - 1));

        // A 400-block tower in the cell under vertex (1, 1) = world (8, 8).
        overlay.Apply(new FarTerrainTile
        {
            TileX = 0,
            TileZ = 0,
            Version = 1,
            Cells = new byte[] { (byte)(2 * FarTerrainTile.CellsPerSide + 2) },
            TopY = new short[] { 400 },
            Blocks = new ushort[] { 3 },
            Tints = new[] { 0 },
        });
        var built = new FarPatchBuilder(key, 512, source).BuildGeometry(overlay, (s, e, t) => e ? 0xFF0000FFu : 0xFF808080u);
        int v = 1 * 17 + 1;
        Assert.True(built.Positions[v * 3 + 1] > 390f, $"the tower should raise its vertex (y={built.Positions[v * 3 + 1]})");
        Assert.Equal(0xFF0000FFu, built.Colors[v]);
    }

    // #2333 / #3958: the bands of a sky world live in FarTerrainFloatTests.

    /// <summary>#2956: the reported tundra world — a sea frozen under a sheet of ice read as open water from afar (the
    /// shader tinted it violet), and the land as bare dirt and stone where the chunks wear snow and ice. Now a frozen sea
    /// column is ice at the ice's top on both levels, and the far land matches the streamed chunks' top block.</summary>
    [Fact]
    public void TheFarTerrainSource_SeesAFrozenSeaAsIce_AndColdLandAsTheChunksCoverIt()
    {
        const long seed = 580745895170260519;
        var content = LoadContent();
        var info = new FarTerrainWorldInfo
        {
            WorldId = 1,
            LocationId = "sys0-p1",
            PlanetType = "tundra",
            Circumference = 9712,
            ContinentsEnabled = true,
            TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
        };
        var source = FarTerrainSource.Create(content, seed, info)!;
        Assert.False(source.SeaLevel == int.MinValue, "the tundra world has a sea");
        var planet = content.GetPlanet("tundra")!;
        var generator = new BlocksBeyondTheStars.WorldGeneration.WorldGenerator(seed, content);
        generator.SetContinentsEnabled(true);
        generator.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        generator.SetWorldMode(9712, false, new List<BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten>(), "sys0-p1");
        ushort ice = content.GetBlock("ice")!.NumericId.Value;

        // The reported sea (around 3170, 1015).
        int frozen = 0;
        for (int x = 2800; x < 3600 && frozen < 20; x += 37)
            for (int z = 700; z < 1300 && frozen < 20; z += 41)
            {
                if (generator.SurfaceHeight(planet, x, z) <= source.SeaLevel && generator.TryGetIceSurface(planet, x, z, out int iceTop))
                {
                    foreach (bool detail in new[] { true, false })
                    {
                        var sample = source.Sample(x, z, detail);
                        Assert.Equal(FarSurface.Ground, sample.Surface);
                        Assert.Equal(ice, sample.Block);
                        Assert.Equal(iceTop + 1, sample.Top);
                    }

                    frozen++;
                }
            }

        // The land, wherever the continents rise on the world — enough columns that one bog (peat under the snow line, which
        // the far land does not know) cannot decide the share.
        int land = 0, landMatching = 0;
        for (int x = 0; x < 9712 && land < 250; x += 97)
            for (int z = -2000; z < 2000 && land < 250; z += 89)
            {
                int ground = generator.SurfaceHeight(planet, x, z);
                if (ground <= source.SeaLevel || generator.SurfacePondDepth(planet, x, z) > 0 || generator.SurfaceRiverDepth(planet, x, z) > 0
                    || generator.TryGetHighestBand(planet, x, z, out _))
                {
                    continue;
                }

                var chunk = generator.Generate(planet, new ChunkCoord(x >> 4, ground >> 4, z >> 4));
                var top = chunk.Get(x & 15, ground & 15, z & 15);
                if (top.IsAir)
                {
                    continue; // a plant or a structure's gap on the column — not the ground this test compares
                }

                land++;
                if (source.Sample(x, z, detail: true).Block == top.Value)
                {
                    landMatching++;
                }
            }

        Assert.True(frozen >= 10, $"the tundra sea should be frozen in the scanned area ({frozen} columns)");
        Assert.True(land >= 10, $"too few land columns sampled ({land})");
        Assert.True(landMatching >= land * 0.8, $"the far land disagrees with the chunks' cover: {landMatching}/{land}");

        // A warm world's sea stays water.
        var warmInfo = new FarTerrainWorldInfo
        {
            WorldId = 2,
            LocationId = "sys0-p0",
            PlanetType = "ocean",
            Circumference = 6000,
            TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
        };
        var warm = FarTerrainSource.Create(content, 424242, warmInfo)!;
        int water = 0;
        for (int x = 0; x < 3000 && water < 5; x += 53)
        {
            if (warm.GroundHeight(x, 0) < warm.SeaLevel)
            {
                Assert.Equal(FarSurface.Water, warm.Sample(x, 0, detail: true).Surface);
                water++;
            }
        }

        Assert.True(water > 0, "the ocean world should have sea columns on the scanned line");
    }

    /// <summary>Ground exactly at sea level carries no water in the chunks, so the far land draws it as shore and not as sea.</summary>
    [Fact]
    public void GroundExactlyAtSeaLevel_IsDryShoreFromAfarToo()
    {
        var content = LoadContent();
        var info = new FarTerrainWorldInfo
        {
            WorldId = 2,
            LocationId = "sys0-p0",
            PlanetType = "ocean",
            Circumference = 6000,
            TerrainGeneration = WorldDescription.CurrentTerrainGeneration,
        };
        var source = FarTerrainSource.Create(content, 424242, info)!;
        var planet = content.GetPlanet("ocean")!;
        var generator = new BlocksBeyondTheStars.WorldGeneration.WorldGenerator(424242, content);
        generator.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        generator.SetWorldMode(6000, false, new List<BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten>(), "sys0-p0");
        ushort water = content.GetBlock("water")!.NumericId.Value;

        int shore = 0;
        for (int x = 0; x < 6000 && shore < 12; x += 7)
            for (int z = -600; z < 600 && shore < 12; z += 61)
            {
                if (generator.SurfaceHeight(planet, x, z) != source.SeaLevel || generator.TryGetHighestBand(planet, x, z, out _))
                {
                    continue;
                }

                int above = source.SeaLevel + 1;
                var chunk = generator.Generate(planet, new ChunkCoord(x >> 4, above >> 4, z >> 4));
                Assert.NotEqual(water, chunk.Get(x & 15, above & 15, z & 15).Value);
                Assert.Equal(FarSurface.Ground, source.Sample(x, z, detail: false).Surface);
                shore++;
            }

        Assert.True(shore > 0, "the ocean world should have ground exactly at sea level in the scanned area");
    }

    [Fact]
    public void Connectivity_OpenSolidAndATunnel()
    {
        Assert.Equal(ChunkVisibility.AllConnected, ChunkVisibility.ComputeConnectivity((x, y, z) => true));
        Assert.Equal(0, ChunkVisibility.ComputeConnectivity((x, y, z) => false));

        // A straight tunnel along X at y = z = 8: only −X and +X connect.
        ushort tunnel = ChunkVisibility.ComputeConnectivity((x, y, z) => y == 8 && z == 8);
        Assert.True(ChunkVisibility.Connects(tunnel, ChunkVisibility.NegX, ChunkVisibility.PosX));
        Assert.False(ChunkVisibility.Connects(tunnel, ChunkVisibility.NegX, ChunkVisibility.PosY));
        Assert.False(ChunkVisibility.Connects(tunnel, ChunkVisibility.NegZ, ChunkVisibility.PosZ));
    }

    [Fact]
    public void TheWalk_StopsAtSolidRock_ButSeesThroughOpenAir()
    {
        var camera = new ChunkCoord(0, 0, 0);
        var sealedCave = new List<ChunkCoord>();
        ChunkVisibility.Walk(camera, c => c == camera ? ChunkVisibility.AllConnected : 0, 4, -4, 4, sealedCave);
        Assert.Contains(new ChunkCoord(1, 0, 0), sealedCave);      // the rock around the cave is seen (its faces)
        Assert.DoesNotContain(new ChunkCoord(3, 0, 0), sealedCave); // nothing behind it
        Assert.DoesNotContain(new ChunkCoord(0, 3, 0), sealedCave); // no surface above a sealed cave

        var openAir = new List<ChunkCoord>();
        ChunkVisibility.Walk(camera, c => ChunkVisibility.AllConnected, 2, -1, 1, openAir);
        Assert.Equal(5 * 3 * 5, openAir.Count);

        var unloaded = new List<ChunkCoord>();
        ChunkVisibility.Walk(camera, c => Math.Abs(c.X) <= 1 ? ChunkVisibility.AllConnected : ChunkVisibility.Blocked, 4, 0, 0, unloaded);
        Assert.DoesNotContain(unloaded, c => Math.Abs(c.X) > 1);

        // The vertical-LOD case: a ridge 6 chunks east whose loaded band sits 3 chunks above the camera, the air between
        // never streamed. Passable air above every column's band lets the walk reach the ridge over the top; the ridge's
        // rock (loaded, solid) is drawn, the passable air is not.
        var ridge = new List<ChunkCoord>();
        ChunkVisibility.Walk(camera, c =>
        {
            if (c.X == 0 && c.Y == 0) return ChunkVisibility.AllConnected; // the camera's column at ground level (air)
            if (c.X == 6 && c.Y == 3) return 0;                            // the ridge's surface band chunk (solid)
            if (c.X == 6) return c.Y > 3 ? ChunkVisibility.Passable : ChunkVisibility.Blocked;
            return c.Y > 0 ? ChunkVisibility.Passable : ChunkVisibility.Blocked;
        }, 8, -2, 5, ridge);
        Assert.Contains(new ChunkCoord(6, 3, 0), ridge);
        Assert.DoesNotContain(ridge, c => c.Y > 0 && c.X != 6); // pass-through air is never "visible"
    }

    [Fact]
    public void BuildPriority_NearFirst_ThenAheadBeforeBehind()
    {
        float footing = ChunkBuildPriority.Key(8, -16, 8, 1f, 0f, 0f, 0f);
        float farAhead = ChunkBuildPriority.Key(64, 0, 0, 1f, 0f, 0f, 0f);
        float farBehind = ChunkBuildPriority.Key(-64, 0, 0, 1f, 0f, 0f, 0f);
        Assert.True(footing < farAhead && farAhead < farBehind);

        float movingAhead = ChunkBuildPriority.Key(0, 0, 96, 0f, 0f, 0f, 48f);
        float movingBehind = ChunkBuildPriority.Key(0, 0, -64, 0f, 0f, 0f, 48f);
        Assert.True(movingAhead < movingBehind, "the look-ahead pulls the chunks the player flies into forward");
    }
}

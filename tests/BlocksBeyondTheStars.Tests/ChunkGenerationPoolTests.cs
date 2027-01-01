// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #1817: first-visit chunks are generated on worker threads, each owning a sibling generator. The streamed world
/// must be bit-for-bit the world inline generation makes, and a streaming pass must send exactly what it sent before.
/// #1818: the streaming order prefers the direction of view and travel, and the near ring always comes first.
/// </summary>
public sealed class ChunkGenerationPoolTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_genpool_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SiblingGenerators_OnParallelThreads_ProduceTheSingleThreadChunks()
    {
        var planet = Content.GetPlanet("varied")!;
        var template = new WorldGenerator(20260912, Content);
        template.SetWorldOptionFactors(1.4, 0.7);
        template.SetContinentsEnabled(true);
        template.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);

        var coords = new List<ChunkCoord>();
        for (int cx = -3; cx <= 4; cx++)
            for (int cz = -2; cz <= 2; cz++)
                for (int cy = 2; cy <= 5; cy++)
                {
                    coords.Add(new ChunkCoord(cx, cy, cz));
                }

        var serial = template.CreateSibling();
        serial.SetWorldMode(5472, cratered: false, landingPads: null, locationId: "pool-test:body");
        var expected = coords.Select(c => WorldGenerationGoldenTests.HashChunk(serial.Generate(planet, c))).ToArray();

        var actual = new ulong[coords.Count];
        Parallel.For(0, 4, new ParallelOptions { MaxDegreeOfParallelism = 4 }, worker =>
        {
            var gen = template.CreateSibling();
            gen.SetWorldMode(5472, cratered: false, landingPads: null, locationId: "pool-test:body");
            for (int i = 0; i < coords.Count; i++)
            {
                if (i % 4 == worker)
                {
                    actual[i] = WorldGenerationGoldenTests.HashChunk(gen.Generate(planet, coords[i]));
                }
            }
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void PooledStreaming_SendsTheSameChunks_WithTheSameBlocks_AsInlineStreaming()
    {
        var inline = Stream("inline", workers: 0, out var inlineServer, out var inlineRepo);
        var pooled = Stream("pooled", workers: 2, out var pooledServer, out var pooledRepo);
        try
        {
            // Same passes, same budgets → the same chunk sets and the same order of arrival.
            Assert.Equal(inline.Order, pooled.Order);
            foreach (var coord in inline.Order)
            {
                Assert.Equal(WorldGenerationGoldenTests.HashChunk(inlineServer.World.GetOrLoadChunk(coord)),
                    WorldGenerationGoldenTests.HashChunk(pooledServer.World.GetOrLoadChunk(coord)));
            }

            Assert.True(pooledServer.ChunksFromWorkersForTest > 0, "no chunk came from a worker thread");
            Assert.Equal(0, inlineServer.ChunksFromWorkersForTest);
        }
        finally
        {
            inlineServer.Stop();
            pooledServer.Stop();
            inlineRepo.Dispose();
            pooledRepo.Dispose();
        }
    }

    private (List<ChunkCoord> Order, int Dummy) Stream(string name, int workers, out SvGameServer server, out SqliteWorldRepository repo,
        int ticks = 12)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = "pool",
            Seed = 77,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            ViewDistanceChunks = 3,
            ChunkStreamPerTick = 16,
            ChunkGenWorkers = workers,
        }.Lean();
        server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var p = server.AddLocalPlayer("Walker");
        var order = new List<ChunkCoord>();
        var seen = new HashSet<ChunkCoord>();
        for (int tick = 0; tick < ticks; tick++)
        {
            server.TickForTest(0.1);
            // SentChunks is a set; rebuild the arrival order by diffing after each pass.
            foreach (var c in p.Streaming.SentChunks.OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Z))
            {
                if (seen.Add(c))
                {
                    order.Add(c);
                }
            }
        }

        return (order, 0);
    }

    /// <summary>#3799: about half of the suite's tests never stop their server. A worker thread is a GC root; while
    /// it could reach the pool's jobs it held their world, and the world's block events point back at the server —
    /// so every forgotten server stayed alive whole (threads, generators, worlds, chunks) until the process ended,
    /// and the test host grew by 1.5–2 GB a minute. A dropped server must be collected, and its threads must end.
    /// The test also fails when anything else starts to hold a dropped server (a static list, a timer, an event of
    /// a longer-lived object): measured without worker threads, such a server is gone at the first collection.</summary>
    [Fact]
    public void ADroppedServer_IsCollected_AndItsWorkerThreadsEnd()
    {
        var (server, threads) = StreamAndDrop("dropped");
        Assert.Equal(2, threads.Length);

        // The workers first finish what was still queued (a queued job names its world); then a collection finds
        // the server unreachable and the pool's guard stops the threads. Typically well under a second.
        var deadline = DateTime.UtcNow.AddSeconds(30);
        bool gone = false;
        while (!gone && DateTime.UtcNow < deadline)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            gone = !server.IsAlive && threads.All(t => !t.IsAlive);
            if (!gone)
            {
                Thread.Sleep(50);
            }
        }

        Assert.False(server.IsAlive, "the dropped server is still reachable — something holds it");
        Assert.All(threads, t => Assert.False(t.IsAlive, $"{t.Name} still runs after its server was collected"));
    }

    /// <summary>Its own frame, so no local of the test keeps the server alive (a Debug build holds locals to the
    /// end of their method).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (WeakReference Server, Thread[] Threads) StreamAndDrop(string name)
    {
        // Three passes: the pool starts with the first one, and the view's next chunks are queued behind it.
        Stream(name, workers: 2, out var server, out var repo, ticks: 3);
        var threads = server.ChunkWorkerThreadsForTest;
        repo.Dispose(); // what such a test typically does — and then forgets server.Stop()
        return (new WeakReference(server), threads);
    }

    /// <summary>#4911: work ahead runs below normal, and a chunk the tick waits for does not — else a machine whose cores are all
    /// busy gives the workers no time and the tick stands still for seconds.</summary>
    [Fact]
    public void AWorker_RunsBelowNormal_OnlyForWorkAhead()
    {
        using var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "priority"));
        var world = PoolWorld(repo);
        using var pool = ChunkGenerationPool.TryStart(PoolGenerator(), workers: 2)!;
        pool.PatienceMsForTest = 600_000;
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<ChunkCoord, ThreadPriority>();
        pool.BeforeJobForTest = coord => seen[coord] = Thread.CurrentThread.Priority;

        var ahead = Enumerable.Range(0, 6).Select(i => new ChunkCoord(10 + i, 4, 3)).ToList();
        pool.Prefetch(world, ahead);
        foreach (var coord in ahead)
        {
            Assert.True(SpinWait.SpinUntil(() => pool.TryAdopt(world, coord), TimeSpan.FromSeconds(60)), $"{coord} never came");
        }

        Assert.All(ahead, c => Assert.Equal(ThreadPriority.BelowNormal, seen[c]));

        seen.Clear();
        var needed = Enumerable.Range(0, 9).Select(i => new ChunkCoord(40 + i, 4, 3)).ToList();
        pool.EnsureGenerated(world, needed);
        Assert.All(needed, c => Assert.True(world.IsChunkLoaded(c)));
        Assert.NotEmpty(seen); // the tick made some of them itself, the workers the rest
        Assert.All(seen, s => Assert.Equal(ThreadPriority.Normal, s.Value));
    }

    /// <summary>#4911: a chunk a worker began as work ahead and the tick then needs: that worker comes up to normal at once.</summary>
    [Fact]
    public void AWorkerInTheMiddleOfWorkAhead_ComesUp_WhenTheTickWaitsForIt()
    {
        using var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "raised"));
        var world = PoolWorld(repo);
        using var pool = ChunkGenerationPool.TryStart(PoolGenerator(), workers: 1)!;
        pool.PatienceMsForTest = 600_000;
        var coord = new ChunkCoord(12, 4, 5);
        using var begun = new ManualResetEventSlim();
        ThreadPriority first = ThreadPriority.Lowest, last = ThreadPriority.Lowest;
        pool.BeforeJobForTest = _ =>
        {
            first = Thread.CurrentThread.Priority;
            begun.Set();
            SpinWait.SpinUntil(() => Thread.CurrentThread.Priority == ThreadPriority.Normal, TimeSpan.FromSeconds(8));
            last = Thread.CurrentThread.Priority;
        };

        pool.Prefetch(world, new[] { coord });
        Assert.True(begun.Wait(TimeSpan.FromSeconds(60)));
        pool.EnsureGenerated(world, new[] { coord });

        Assert.Equal(ThreadPriority.BelowNormal, first);
        Assert.Equal(ThreadPriority.Normal, last);
        Assert.True(world.IsChunkLoaded(coord));
        Assert.Equal(1, pool.AdoptedFromWorkers);
    }

    /// <summary>#4911: work ahead that gets no time comes up by itself — it may hold a cache of the generator that the tick needs
    /// outside the pool, and Windows leaves a starved thread alone for four seconds. Two in a row: the watch goes on.</summary>
    [Fact]
    public void WorkAheadThatTakesTooLong_ComesUp_WithoutTheTickAsking()
    {
        using var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "starved"));
        var world = PoolWorld(repo);
        using var pool = ChunkGenerationPool.TryStart(PoolGenerator(), workers: 1)!;
        var last = new System.Collections.Concurrent.ConcurrentQueue<ThreadPriority>();
        pool.BeforeJobForTest = _ =>
        {
            SpinWait.SpinUntil(() => Thread.CurrentThread.Priority == ThreadPriority.Normal, TimeSpan.FromSeconds(8));
            last.Enqueue(Thread.CurrentThread.Priority);
        };

        var ahead = new[] { new ChunkCoord(20, 4, 5), new ChunkCoord(22, 4, 5) };
        pool.Prefetch(world, ahead);
        foreach (var coord in ahead)
        {
            Assert.True(SpinWait.SpinUntil(() => pool.TryAdopt(world, coord), TimeSpan.FromSeconds(60)), $"{coord} never came");
        }

        Assert.Equal(new[] { ThreadPriority.Normal, ThreadPriority.Normal }, last);
    }

    private static WorldGenerator PoolGenerator()
    {
        var generator = new WorldGenerator(4911, Content);
        generator.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        return generator;
    }

    private static ServerWorld PoolWorld(MemoryWorldRepository repo)
        => new(Content, PoolGenerator(), repo, Content.GetPlanet("rocky")!, "pool-test:priority", 5472);

    [Fact]
    public void StreamPriority_PrefersTheDirectionOfView_AtEqualDistance()
    {
        // Looking along +X (yaw 90°): a chunk 3 ahead streams before the chunk 3 behind and the one 3 beside.
        int ahead = SvGameServer.StreamPriorityKey(3, 0, 0, 1f, 0f, 0f, 0f);
        int beside = SvGameServer.StreamPriorityKey(0, 0, 3, 1f, 0f, 0f, 0f);
        int behind = SvGameServer.StreamPriorityKey(-3, 0, 0, 1f, 0f, 0f, 0f);
        Assert.True(ahead < beside && beside < behind, $"ahead={ahead} beside={beside} behind={behind}");
    }

    [Fact]
    public void StreamPriority_LooksAheadAlongTheVelocity()
    {
        // Flying +Z at 2 chunks of look-ahead: the chunk 4 ahead now outranks the chunk 3 behind.
        int ahead4 = SvGameServer.StreamPriorityKey(0, 0, 4, 0f, 0f, 0f, 2f);
        int behind3 = SvGameServer.StreamPriorityKey(0, 0, -3, 0f, 0f, 0f, 2f);
        Assert.True(ahead4 < behind3, $"ahead4={ahead4} behind3={behind3}");
    }

    [Fact]
    public void StreamPriority_NearRingAlwaysFirst_AndStandingStillIsNearestFirst()
    {
        // The footing column (Chebyshev ≤ 1) beats any far chunk, even one dead ahead on the look-ahead anchor.
        int footing = SvGameServer.StreamPriorityKey(1, -3, 1, 0f, 1f, 0f, 0f);
        int farAheadOnAnchor = SvGameServer.StreamPriorityKey(0, 0, 4, 0f, 1f, 0f, 4f);
        Assert.True(footing < farAheadOnAnchor, $"footing={footing} far={farAheadOnAnchor}");

        // No look direction, no motion: the order is plain distance.
        var offsets = new (int, int, int)[] { (2, 0, 0), (3, 1, 0), (0, 0, -5), (4, -2, 4), (6, 0, 1) };
        var byKey = offsets.OrderBy(o => SvGameServer.StreamPriorityKey(o.Item1, o.Item2, o.Item3, 0f, 0f, 0f, 0f)).ToArray();
        var byDistance = offsets.OrderBy(o => o.Item1 * o.Item1 + o.Item2 * o.Item2 + o.Item3 * o.Item3).ToArray();
        Assert.Equal(byDistance, byKey);
    }

    [Fact]
    public void ChunkGenWorkers_DefaultsToTwo_MapsFromCliAndEnv_AndClamps()
    {
        Assert.Equal(2, new ServerConfig().Lean().ChunkGenWorkers);
        var cli = new ServerConfig().Lean();
        var applied = cli.ApplyCommandLine(new[] { "--chunk-gen-workers", "4" });
        Assert.Equal(4, cli.ChunkGenWorkers);
        Assert.Contains("chunk-gen-workers", applied);
        Assert.Equal(ServerConfig.ChunkGenWorkersCeiling, new ServerConfig { ChunkGenWorkers = 99 }.Lean().ChunkGenWorkers);
        Assert.Equal(0, new ServerConfig { ChunkGenWorkers = -3 }.Lean().ChunkGenWorkers);
    }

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
            // a SQLite handle can linger on Windows — the temp folder is harmless
        }
    }
}

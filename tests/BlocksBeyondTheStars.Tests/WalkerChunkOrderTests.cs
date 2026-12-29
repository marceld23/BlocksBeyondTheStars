// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The chunk rules for flying ships (#4791) must not touch anybody on foot: a walker gets the same chunks in the same order, tick by
/// tick, as before there were any. <c>Fixtures/walker_chunk_order.txt</c> was written down with the code of v2026.12.29 + #4788;
/// <c>BBTS_UPDATE_WALKER_CHUNKS=1</c> rewrites it when the walker's own rules, or the world of this seed, change on purpose.
/// </summary>
public sealed class WalkerChunkOrderTests : IDisposable
{
    private const string FixturePath = "tests/BlocksBeyondTheStars.Tests/Fixtures/walker_chunk_order.txt";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_walker_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    [Fact]
    public void AWalker_GetsTheSameChunks_InTheSameOrder()
    {
        string path = Path.Combine(TestPaths.RepoRoot(), FixturePath);
        var now = Walk();
        if (Environment.GetEnvironmentVariable("BBTS_UPDATE_WALKER_CHUNKS") == "1")
        {
            File.WriteAllText(path, string.Join("\n", now) + "\n");
        }

        var recorded = File.ReadAllLines(path);
        Assert.Equal(recorded.Length, now.Count);
        for (int i = 0; i < recorded.Length; i++)
        {
            Assert.Equal(recorded[i], now[i]);
        }
    }

    /// <summary>One line per tick with the chunks it sent: standing on the seam, fast west across it, north, and still again, past a
    /// far-chunk sweep.</summary>
    private List<string> Walk()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "walker"));
        var link = new LoopbackLink { PassObjects = true };
        var config = new ServerConfig
        {
            WorldName = "walker",
            Seed = 1,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            ViewDistanceChunks = 5,
            ChunkGenWorkers = 0, // no thread decides anything
        };
        var server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(link), repo);
        server.Start();
        var walker = server.AddLocalPlayer("Walker");
        link.DrainToClient();

        // The yaw stays at 0: its sine and cosine are exact on every platform.
        var spawn = walker.State.Position;
        double x = spawn.X, z = spawn.Z;
        int circumference = server.World.Circumference;
        var lines = new List<string>();
        for (int tick = 0; tick < 160; tick++)
        {
            x -= tick is >= 40 and < 80 ? 4 : 0;
            z += tick is >= 80 and < 120 ? 4 : 0;
            walker.State.Yaw = 0f;
            walker.State.Position = new Vector3f((float)WorldConstants.WrapX(x, circumference), spawn.Y + 10f, (float)WorldConstants.WrapZ(z, circumference));
            server.TickForTest(0.1);
            lines.Add(string.Join(" ", link.DrainToClient().OfType<ChunkDataMessage>().Select(m => $"{m.Cx},{m.Cy},{m.Cz}")));
        }

        server.Stop();
        return lines;
    }
}

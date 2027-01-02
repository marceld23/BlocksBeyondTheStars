// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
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
/// #4911: a player whose client has not got the ground yet walks on over a stand-in floor, through what is a hill or a building
/// on the server. The rescue from solid rock must not take that for being sealed in — and must still free who really is.
/// </summary>
public sealed class GroundArrivalTests : IDisposable
{
    private const int Round = 6000;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_arrival_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ } catch (UnauthorizedAccessException) { /* best effort */ }
    }

    // ---- the rule ----

    /// <summary>A body in rock, looked at once a second.</summary>
    private sealed class Body
    {
        public GroundArrival Rule { get; } = new();
        public HashSet<ChunkCoord> Sent { get; } = new();
        public Vector3f At { get; set; } = new(8f, 20f, 8f);
        public double Now { get; private set; } = 100;

        public void Send(params ChunkCoord[] chunks)
        {
            foreach (var chunk in chunks)
            {
                Sent.Add(chunk);
                Rule.Sent(chunk, Now);
            }
        }

        /// <summary>How many of the next seconds the rescue waits in a row.</summary>
        public int Held(int seconds, float walk = 0f)
        {
            for (int i = 0; i < seconds; i++)
            {
                At = new Vector3f((float)WorldConstants.WrapX((double)(At.X + walk), Round), At.Y, At.Z);
                Rule.Reported(At);
                bool holds = Rule.HoldsRescue(At, sealedIn: true, Sent, Round, Now);
                Now++;
                if (!holds)
                {
                    return i;
                }
            }

            return seconds;
        }
    }

    [Fact]
    public void WhoWalksWhereNothingWasSent_IsNeverStopped_RoundTheWholeWorld()
        => Assert.Equal(4000, new Body().Held(4000, walk: 1.7f));

    [Fact]
    public void AfterTheChunkWasSent_ABodyStandingInRock_IsFreedInTenSeconds()
    {
        var body = new Body();
        Assert.Equal(5, body.Held(5, walk: 0.9f));
        body.Send(WorldConstants.WorldToChunk(body.At.ToBlock()));
        Assert.Equal((int)GroundArrival.ArrivalSeconds, body.Held(60));
    }

    [Fact]
    public void ASlowBrowser_WalksOnAfterTheChunkWasSent_ForAWhile()
    {
        var body = new Body { At = new Vector3f(0.5f, 20f, 8f) };
        body.Send(Enumerable.Range(0, 20).Select(x => new ChunkCoord(x, 1, 0)).ToArray());
        int held = body.Held(200, walk: 1.5f);
        Assert.InRange(held, GroundArrival.ArrivalSeconds + GroundArrival.PatienceSeconds - 2, GroundArrival.ArrivalSeconds + GroundArrival.PatienceSeconds + 1);
    }

    [Fact]
    public void ABodyThatStandsStill_IsFreedAfterHalfAMinute_EvenIfItsChunkNeverGoesOut()
        => Assert.Equal((int)GroundArrival.PatienceSeconds, new Body().Held(200));

    [Theory]
    [InlineData(20f, 1)]
    [InlineData(16f, 0)]    // the chunk under the feet counts
    [InlineData(31.2f, 2)]  // … and that of the head
    public void WhoseChunksAreLongThere_IsFreedAtOnce_AndNoneMayBeMissing(float y, int last)
    {
        var body = new Body { At = new Vector3f(Round - 0.2f, y, 8f) };
        int cx = WorldConstants.CanonicalChunkX((Round / WorldConstants.ChunkSize) - 1, Round);
        body.Send(Enumerable.Range(0, 3).Where(cy => cy != last).Select(cy => new ChunkCoord(cx, cy, 0)).ToArray());
        Assert.Equal(20, body.Held(20));
        body.Send(new ChunkCoord(cx, last, 0));
        Assert.Equal((int)GroundArrival.ArrivalSeconds, body.Held(60));
        Assert.Equal(0, body.Held(60));
    }

    [Fact]
    public void WhomTheServerPutThere_IsFreedAtOnce()
    {
        var rule = new GroundArrival();
        var at = new Vector3f(8f, 20f, 8f);
        Assert.False(rule.HoldsRescue(at, sealedIn: true, new HashSet<ChunkCoord>(), Round, 1));
        rule.Reported(new Vector3f(9f, 20f, 8f)); // a report from somewhere else is none from here
        Assert.False(rule.HoldsRescue(at, sealedIn: true, new HashSet<ChunkCoord>(), Round, 2));
    }

    // ---- the server ----

    private SvGameServer Started(string world, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = world,
            Seed = 9,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            ViewDistanceChunks = 1,
        }, TestContent.Shared, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static void Report(SvGameServer server, PlayerSession p, Vector3f at)
    {
        p.AwaitingSpawnAdopt = false;
        server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new MoveIntent { X = at.X, Y = at.Y, Z = at.Z }));
        Assert.Equal(at, p.State.Position);
    }

    private static ChunkCoord[] Around(SvGameServer server, Vector3f at)
        => new[] { -1f, 0f, 1f }.Select(up => WorldConstants.CanonicalChunk(
            WorldConstants.WorldToChunk(new Vector3f(at.X, at.Y + up, at.Z).ToBlock()), server.World.Circumference)).Distinct().ToArray();

    private static PlayerSession Join(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        return p;
    }

    [Theory]
    [InlineData(false)] // the rock beside a cave
    [InlineData(true)]  // a building that was not loaded
    public void CarriedThroughMissingGround_ThePlayerIsLeftAlone_WhileASecondOneWhoHasItIsDugOut(bool building)
    {
        var server = Started(building ? "building" : "cave", out var repo);
        using (repo)
        {
            var late = Join(server, "Late");
            var stuck = Join(server, "Stuck");
            var spawn = late.State.Position;
            var at = new Vector3f((float)Math.Floor(spawn.X) + 3.5f, (float)Math.Floor(spawn.Y) + (building ? 0f : -12f), (float)Math.Floor(spawn.Z) + 0.5f);
            var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
            for (int dy = 0; dy < 3; dy++)
            {
                server.World.SetBlock(new Vector3i((int)Math.Floor(at.X), (int)at.Y + dy, (int)Math.Floor(at.Z)), stone);
            }

            Assert.True(server.IsEntombedForTest(at));
            late.Streaming.SentChunks.ExceptWith(Around(server, at));
            stuck.Streaming.SentChunks.UnionWith(Around(server, at)); // long ago: nothing of it is under way
            Report(server, late, at);
            Report(server, stuck, at);

            server.RunVoidRescueForTest();

            Assert.Equal(at, late.State.Position);
            Assert.False(late.AwaitingSpawnAdopt);
            Assert.False(server.IsEntombedForTest(stuck.State.Position));
            Assert.True(stuck.AwaitingSpawnAdopt);
        }
    }

    /// <summary>A stand-in floor lets a body down at 6 blocks/s. Faster than 8 it is no floor but the fall the rescue is for.</summary>
    [Theory]
    [InlineData(6f, true)]
    [InlineData(9f, false)]
    public void WhoSinksSlowly_IsLeftAlone_AndWhoFalls_IsFreedOnTheNextLook(float blocksPerSecond, bool held)
    {
        var server = Started("fall_" + (int)blocksPerSecond, out var repo);
        using (repo)
        {
            var p = Join(server, "Ada");
            var buried = new Vector3f(p.State.Position.X, p.State.Position.Y - 12f, p.State.Position.Z);
            p.Streaming.SentChunks.ExceptWith(Around(server, buried));
            Report(server, p, new Vector3f(buried.X, buried.Y + blocksPerSecond, buried.Z));
            server.AdvanceUptimeForTest(1.0);
            Report(server, p, buried);
            Assert.True(server.IsEntombedForTest(buried));
            server.RunVoidRescueForTest();
            Assert.Equal(held, p.State.Position.Equals(buried));
            Assert.Equal(held, server.IsEntombedForTest(p.State.Position));
        }
    }

    /// <summary>After a respawn, a beam or a join the server's own place is not one the client walked to: no waiting.</summary>
    [Fact]
    public void PutIntoRockByTheServer_ThePlayerIsDugOutAtOnce_ThoughNothingWasSentYet()
    {
        var server = Started("placed", out var repo);
        using (repo)
        {
            var p = Join(server, "Beamed");
            Report(server, p, p.State.Position);
            p.Streaming.SentChunks.Clear();
            var buried = new Vector3f(p.State.Position.X, p.State.Position.Y - 12f, p.State.Position.Z);
            p.State.Position = buried;
            Assert.True(server.IsEntombedForTest(buried));
            server.RunVoidRescueForTest();
            Assert.False(server.IsEntombedForTest(p.State.Position));
        }
    }

    /// <summary>The whole way with the real streaming: the chunk goes out in the first tick, the body does not get out by itself,
    /// the server frees it.</summary>
    [Fact]
    public void WhoReallySitsInRock_IsFreedAfterAWhile()
    {
        var server = Started("stuck", out var repo);
        using (repo)
        {
            var p = Join(server, "Stuck");
            p.Streaming.SentChunks.Clear();
            var buried = new Vector3f(p.State.Position.X, p.State.Position.Y - 12f, p.State.Position.Z);
            Assert.True(server.IsEntombedForTest(buried));
            Report(server, p, buried);
            double waited = 0;
            while (p.State.Position.Equals(buried) && waited < 60)
            {
                server.Tick(0.25);
                waited += 0.25;
            }

            Assert.InRange(waited, GroundArrival.ArrivalSeconds - 1, GroundArrival.ArrivalSeconds + 4);
            Assert.True(p.AwaitingSpawnAdopt);
        }
    }

    // ---- waiting for a background thread ----

    [Fact]
    public void AThreadThatIsWaitedFor_ComesUp_AndOneThatHasEndedIsNoError()
    {
        var seen = ThreadPriority.Lowest;
        var thread = new Thread(() =>
        {
            SpinWait.SpinUntil(() => Thread.CurrentThread.Priority == ThreadPriority.Normal, TimeSpan.FromSeconds(20));
            seen = Thread.CurrentThread.Priority;
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
        };
        thread.Start();
        AwaitedThread.Join(thread);
        Assert.Equal(ThreadPriority.Normal, seen);
        AwaitedThread.Join(thread);
    }

    [Theory]
    [InlineData("GameServerGiantDerelictBuilds.cs", "private GiantBuildParts TakeGiantBuild(")]
    [InlineData("GameServer.cs", "private void FinishFormatterWarmUp(")]
    public void TheTickAndTheStart_WaitThatWay(string file, string method)
    {
        string text = File.ReadAllText(Path.Combine(TestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.GameServer", file));
        int from = text.IndexOf(method, StringComparison.Ordinal);
        Assert.True(from >= 0);
        Assert.Contains("AwaitedThread.Join(thread);", text[from..text.IndexOf("\n    }\n", from, StringComparison.Ordinal)]);
    }
}

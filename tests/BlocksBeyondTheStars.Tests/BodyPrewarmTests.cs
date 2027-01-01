// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4789: a body a pilot heads for, or whose pad list a pilot looks at, is calculated ahead of time — by one background thread, or a
/// few milliseconds per tick where the server has none (the browser). Each test has a world seed of its own: what a body's
/// calculation gives is kept for the whole process.
/// </summary>
public sealed class BodyPrewarmTests : IDisposable
{
    private readonly List<SvGameServer> _servers = new();
    private readonly HashSet<SvGameServer> _threaded = new();
    private readonly GameContent _content = TestContent.Fresh(); // the pads found are shared by the servers of one content object

    public void Dispose() => _servers.ForEach(s => s.Stop());

    private (SvGameServer Server, RecordingTransport Transport) Start(long seed, int workers = 0, GameContent? content = null)
    {
        var config = new ServerConfig
        {
            WorldName = "prewarm",
            Seed = seed,
            StartPlanet = "asteroid",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = false,
            ChunkGenWorkers = workers,
            ChunkStreamBudgetMs = workers == 0 ? 1 : 0, // small, as in the browser: a body takes many ticks
        }.Lean();
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, content ?? _content, transport,
            new MemoryWorldRepository(new SaveGamePaths(Path.GetTempPath(), "prewarm_" + Guid.NewGuid().ToString("N"))));
        server.Start();
        _servers.Add(server);
        if (workers > 0)
        {
            _threaded.Add(server);
        }

        return (server, transport);
    }

    /// <summary>Bodies nobody has calculated yet, those with rivers first.</summary>
    private static List<string> Bodies(SvGameServer server)
        => server.Galaxy.AllBodies()
            .Where(b => b.Kind == CelestialKind.Planet && b.Id != server.ActiveLocationId)
            .Select(b => (b.Id, Type: TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty)))
            .Where(b => b.Type is { Void: false, IsGasWorld: false, HasTerrainMap: false, LandingPadCount: 0 })
            .OrderByDescending(b => (b.Type!.WaterAbundance ?? 0.0) >= 0.6)
            .Select(b => b.Id).ToList();

    private static void Ask(SvGameServer server, PlayerSession pilot, string body)
        => server.HandlePayloadForTest(pilot.ConnectionId, NetCodec.Encode(new RequestLandingPadsIntent { BodyId = body }));

    private static List<LandingPadList> Lists(RecordingTransport transport, PlayerSession pilot, string body)
        => transport.To<LandingPadList>(pilot).Where(l => l.BodyId == body).ToList();

    private void TickUntil(SvGameServer server, Func<bool> done)
    {
        var limit = DateTime.UtcNow.AddSeconds(90);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < limit, "still not done after 90 s");
            server.TickForTest(0.05);
            if (_threaded.Contains(server))
            {
                Thread.Sleep(2); // the background thread works below normal priority
            }
        }
    }

    private static string PinnedPads(SvGameServer server, string body) => server.Metadata.BodyLandingPads.GetValueOrDefault(body, string.Empty);

    /// <summary>The pads a held world finds, where nothing is calculated ahead.</summary>
    private string PadsAtOnce(long seed, string body)
    {
        var (server, transport) = Start(seed, content: TestContent.Fresh());
        var pilot = server.AddLocalPlayer("Alone");
        server.PauseForTest(pilot, true);
        Ask(server, pilot, body);
        Assert.Single(Lists(transport, pilot, body)); // a held world runs no slices, so the answer comes at once
        Assert.Empty(server.BodyPrewarmForTest.JobsForTest);
        return PinnedPads(server, body);
    }

    [Theory]
    [InlineData(47893001, 0)]
    [InlineData(47893002, 2)]
    public void ParkedPadRequest_IsAnsweredWhenTheSearchIsDone(long seed, int workers)
    {
        var (server, transport) = Start(seed, workers);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        Ask(server, pilot, body);
        Ask(server, pilot, body); // a client that has waited for a while asks again
        Assert.Equal(new[] { body }, server.BodyPrewarmForTest.JobsForTest);
        if (workers == 0)
        {
            server.TickForTest(0.05);
            Assert.Empty(Lists(transport, pilot, body));
        }

        TickUntil(server, () => Lists(transport, pilot, body).Count > 0);
        for (int i = 0; i < 5; i++)
        {
            server.TickForTest(0.05);
        }

        var list = Assert.Single(Lists(transport, pilot, body)); // one answer for both
        Assert.NotEmpty(list.Pads);
        Assert.Empty(server.BodyPrewarmForTest.JobsForTest);
        Assert.False(server.HasWorldLoadedForTest(body));
        string pinned = PinnedPads(server, body);
        Assert.Equal(pinned.Split(';').Select(p => string.Join(",", p.Split(',')[1..3])), list.Pads.Select(p => $"{p.X},{p.Z}"));
        Assert.Equal(PadsAtOnce(seed, body), pinned);
    }

    /// <summary>Who waits for a pad list sees how far it is: at once, then growing, and to the end of the calculation.</summary>
    [Fact]
    public void ParkedPadRequest_IsToldHowFarItIs()
    {
        var (server, transport) = Start(47893006);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        Ask(server, pilot, body);
        var first = Assert.Single(transport.To<WorldLoadProgress>(pilot));
        Assert.Equal((body, false), (first.BodyId, first.Failed));
        Assert.InRange(first.Step, 0, WorldLoadRun.PrepareParts - 1);

        TickUntil(server, () => Lists(transport, pilot, body).Count > 0);
        for (int i = 0; i < 10; i++)
        {
            server.TickForTest(0.05);
        }

        var said = transport.To<WorldLoadProgress>(pilot).Select(p => p.Step).ToList();
        Assert.True(said.Count > 3, $"only {said.Count} messages");
        Assert.Equal(said.Order(), said);
        Assert.Equal(WorldLoadRun.PrepareParts, said[^1]); // the world itself is not loaded
        Assert.False(server.HasWorldLoadedForTest(body));
    }

    [Fact]
    public void WithThread_SamePadsAsWithout()
    {
        const long seed = 47893010;
        var results = new List<string>();
        foreach (int workers in new[] { 0, 2 })
        {
            var (server, transport) = Start(seed, workers, TestContent.Fresh());
            var pilot = server.AddLocalPlayer("Pilot");
            var bodies = Bodies(server).Take(3).ToList();
            server.BodyPrewarmForTest.Wish(pilot.State.PlayerId, bodies[1]);
            server.TickForTest(0.05);
            foreach (string body in bodies)
            {
                Ask(server, pilot, body);
                TickUntil(server, () => Lists(transport, pilot, body).Count > 0);
            }

            results.Add(string.Join("\n", bodies.Select(b => b + " " + PinnedPads(server, b))));
        }

        Assert.Equal(results[0], results[1]);
    }

    [Fact]
    public void OneWishPerPilot()
    {
        var (server, _) = Start(47893020);
        var pilot = server.AddLocalPlayer("Pilot");
        var other = server.AddLocalPlayer("Other");
        var (id, bodies, system) = (pilot.State.PlayerId, Bodies(server), server.BodyPrewarmForTest);
        system.Wish(id, bodies[0]);
        system.Tick(0.05);
        Assert.Equal(new[] { bodies[0] }, system.JobsForTest);
        Assert.InRange(system.ProgressOf(bodies[0]), 0.0001f, 0.9999f);

        system.Wish(id, bodies[1]);
        system.Tick(0.05);
        Assert.Equal(new[] { bodies[1] }, system.JobsForTest);
        Assert.Equal(1f, system.ProgressOf(bodies[0])); // nothing is being calculated there

        system.Wish(other.State.PlayerId, bodies[1]);
        system.Wish(id, string.Empty);
        system.Tick(0.05);
        Assert.Equal(new[] { bodies[1] }, system.JobsForTest); // the other pilot still heads there

        system.Wish(other.State.PlayerId, string.Empty);
        system.Tick(0.05);
        Assert.Empty(system.JobsForTest);
    }

    [Fact]
    public void TwoPilots_ShareOneJob()
    {
        var (server, transport) = Start(47893030);
        var first = server.AddLocalPlayer("First");
        var second = server.AddLocalPlayer("Second");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        Ask(server, first, body);
        server.TickForTest(0.05);
        var job = system.Ensure(body, waiting: false);
        Ask(server, second, body);
        Assert.Same(job, system.Ensure(body, waiting: false));

        TickUntil(server, () => Lists(transport, first, body).Count > 0);
        Assert.Single(Lists(transport, first, body));
        Assert.Single(Lists(transport, second, body)); // in the same tick
    }

    [Fact]
    public void NothingIsWrittenToTheSave()
    {
        var (server, transport) = Start(47893040);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        string before = JsonSerializer.Serialize(server.Metadata);
        var job = system.Ensure(body, waiting: true)!;
        for (int i = 0; i < 100_000 && !job.Done; i++)
        {
            system.Tick(0.05);
        }

        Assert.True(job.Done);
        Assert.Null(job.Failure);
        Assert.NotEmpty(job.Pads!);
        Assert.Equal(before, JsonSerializer.Serialize(server.Metadata));
        Assert.False(server.HasWorldLoadedForTest(body));
        Assert.Null(system.Ensure(body, waiting: true)); // nothing is left to calculate …

        Ask(server, pilot, body);
        Assert.Single(Lists(transport, pilot, body)); // … so the list is answered at once,
        Assert.NotEmpty(PinnedPads(server, body));    // and only now the save remembers the pads
    }

    [Fact]
    public void Pause_StopsTheTickSlices()
    {
        var (server, transport) = Start(47893050);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        Ask(server, pilot, body);
        server.TickForTest(0.05);
        var job = server.BodyPrewarmForTest.Ensure(body, waiting: false)!;
        int slices = job.Slices;
        Assert.True(slices > 0);

        server.PauseForTest(pilot, true);
        for (int i = 0; i < 10; i++)
        {
            server.TickForTest(0.05);
        }

        Assert.Equal(slices, job.Slices);
        Assert.Empty(Lists(transport, pilot, body));
        Ask(server, pilot, body); // asked again out of the pause menu: answered here and now, from the job begun
        Assert.Single(Lists(transport, pilot, body));
        Assert.True(job.Done);

        server.PauseForTest(pilot, false);
        server.TickForTest(0.05);
        Assert.Single(Lists(transport, pilot, body)); // the first request is not answered a second time
        Assert.Empty(server.BodyPrewarmForTest.JobsForTest);
    }

    [Fact]
    public void HeavySlice_WaitsForAWaitingPilot()
    {
        var (server, transport) = Start(47893060);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        system.Wish(pilot.State.PlayerId, body);
        var job = system.Ensure(body, waiting: false)!;
        for (int i = 0; i < 100_000 && !job.NextIsHeavy; i++)
        {
            system.Tick(0.05);
        }

        Assert.True(job.NextIsHeavy);
        int slices = job.Slices;
        for (int i = 0; i < 5; i++)
        {
            system.Tick(0.05);
        }

        Assert.Equal(slices, job.Slices);
        Assert.False(job.Done);

        Ask(server, pilot, body);
        TickUntil(server, () => Lists(transport, pilot, body).Count > 0);
        Assert.True(job.Done);
    }

    [Fact]
    public void FinishNow_TakesOverFromTheThread()
    {
        var (server, transport) = Start(47893070, workers: 2);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        system.Wish(pilot.State.PlayerId, body);
        var job = system.Ensure(body, waiting: false)!;
        system.Tick(0.05);
        Assert.True(SpinWait.SpinUntil(() => job.Slices > 0, TimeSpan.FromSeconds(30)), "the thread did not begin");

        system.FinishNow(body);
        Assert.True(job.Done);
        Assert.Null(job.Failure);
        Assert.Equal(1f, job.Progress);
        Assert.Empty(system.JobsForTest);

        Ask(server, pilot, body);
        Assert.Single(Lists(transport, pilot, body));
        Assert.Equal(1, SvGameServer.SharedPadResultHitsForTest(_content)); // the pads found, not a search of its own
    }

    /// <summary>#4911: a thread below normal priority gets no time on a machine whose cores are all busy; the tick that waits for
    /// its slice would stand still for seconds.</summary>
    [Fact]
    public void FinishNow_RaisesTheThreadItWaitsFor()
    {
        var (server, _) = Start(47893071, workers: 2);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        system.Wish(pilot.State.PlayerId, body);
        var job = system.Ensure(body, waiting: false)!;
        using var begun = new ManualResetEventSlim();
        var (first, last) = (ThreadPriority.Highest, ThreadPriority.Highest);
        job.BeforeSliceForTest = () =>
        {
            if (!begun.IsSet)
            {
                first = Thread.CurrentThread.Priority;
                begun.Set();
                SpinWait.SpinUntil(() => Thread.CurrentThread.Priority == ThreadPriority.Normal, TimeSpan.FromSeconds(20));
                last = Thread.CurrentThread.Priority;
            }
        };
        system.Tick(0.05);
        Assert.True(begun.Wait(TimeSpan.FromSeconds(30)), "the thread did not begin");
        system.FinishNow(body);
        Assert.True(job.Done);
        Assert.Equal((ThreadPriority.BelowNormal, ThreadPriority.Normal), (first, last));
    }

    /// <summary>#4911: a pilot who waits for the body waits for the thread, too — below normal only while it works ahead.</summary>
    [Fact]
    public void TheThread_RunsBelowNormal_OnlyWhileNobodyWaits()
    {
        var (server, _) = Start(47893072, workers: 2);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        var system = server.BodyPrewarmForTest;
        system.Wish(pilot.State.PlayerId, body);
        var job = system.Ensure(body, waiting: false)!;
        int priority = -1;
        job.BeforeSliceForTest = () =>
        {
            Volatile.Write(ref priority, (int)Thread.CurrentThread.Priority);
            Thread.Sleep(5); // the body is not done before the test is
        };
        foreach (bool waits in new[] { false, true, false })
        {
            job.Waiting = waits;
            system.Tick(0.05);
            int expected = (int)(waits ? ThreadPriority.Normal : ThreadPriority.BelowNormal);
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref priority) == expected, TimeSpan.FromSeconds(30)), $"waited for: {waits}");
            Assert.False(job.Done);
        }

        job.BeforeSliceForTest = null;
    }

    [Fact]
    public void Stop_EndsTheThreadsJob()
    {
        var (server, _) = Start(47893080, workers: 2);
        var pilot = server.AddLocalPlayer("Pilot");
        var system = server.BodyPrewarmForTest;
        system.Wish(pilot.State.PlayerId, Bodies(server)[0]);
        var job = system.Ensure(Bodies(server)[0], waiting: false)!;
        system.Tick(0.05);
        server.Stop();
        int slices = job.Slices;
        Thread.Sleep(30);
        Assert.True(job.Done);
        Assert.Equal(slices, job.Slices);
        Assert.Empty(system.JobsForTest);
    }

    [Fact]
    public void PlayerLeaves_ParkedRequestIsDropped()
    {
        var (server, transport) = Start(47893090);
        var stays = server.AddLocalPlayer("Stays");
        var leaves = server.AddLocalPlayer("Leaves");
        var bodies = Bodies(server);
        Ask(server, leaves, bodies[0]);
        server.BodyPrewarmForTest.Wish(leaves.State.PlayerId, bodies[1]);
        Ask(server, stays, bodies[2]);
        server.TickForTest(0.05);
        Assert.Equal(3, server.BodyPrewarmForTest.JobsForTest.Count);

        server.DisconnectLocalPlayerForTest(leaves.State.PlayerId);
        server.TickForTest(0.05);
        Assert.Equal(new[] { bodies[2] }, server.BodyPrewarmForTest.JobsForTest);
        TickUntil(server, () => Lists(transport, stays, bodies[2]).Count > 0);
        Assert.Empty(Lists(transport, leaves, bodies[0]));
    }

    /// <summary>A save knows the pads of a body somebody has been on, but its rivers have to be worked out again after every start.</summary>
    [Fact]
    public void VisitedBodyAfterRestart_PreparesTheRivers()
    {
        var (server, transport) = Start(47893100);
        var pilot = server.AddLocalPlayer("Pilot");
        string body = Bodies(server)[0];
        server.Metadata.BodyLandingPads[body] = "0,40,-24,71,8,0,0;1,300,16,68,8,0,0";
        var system = server.BodyPrewarmForTest;
        var job = system.Ensure(body, waiting: true)!;
        for (int i = 0; i < 100_000 && !job.Done; i++)
        {
            system.Tick(0.05);
        }

        Assert.True(job.Done);
        Assert.Null(job.Failure);
        Assert.Null(job.Pads); // none were searched
        Assert.Null(system.Ensure(body, waiting: true));
        Ask(server, pilot, body);
        Assert.Equal(new[] { (40, -24), (300, 16) }, Assert.Single(Lists(transport, pilot, body)).Pads.Select(p => (p.X, p.Z)));
    }

    [Fact]
    public void NoGroundOrNoBody_HasNothingToCalculate()
    {
        var (server, transport) = Start(47893110);
        var pilot = server.AddLocalPlayer("Pilot");
        var system = server.BodyPrewarmForTest;
        Assert.Null(system.Ensure("no_such_body", waiting: true));
        Assert.Equal(1f, system.ProgressOf("no_such_body"));
        system.FinishNow("no_such_body");
        system.Wish(pilot.State.PlayerId, "no_such_body");
        system.Tick(0.05);
        Assert.Empty(system.JobsForTest);
        Ask(server, pilot, "no_such_body");
        Assert.Empty(Assert.Single(Lists(transport, pilot, "no_such_body")).Pads);
    }

    [Fact]
    public void AFailure_EndsTheJob_AndKeepsNoPads()
    {
        var generator = new WorldGenerator(47893120, TestContent.Shared);
        generator.SetWorldMode(640, false, null, "failing");
        var job = new BodyPreparation("failing", TestContent.Shared.GetPlanet("asteroid")!, generator, new LandingPadSearch(null!), 640, 4);
        job.Finish();
        Assert.True(job.Done);
        Assert.IsType<NullReferenceException>(job.Failure);
        Assert.Null(job.Pads);
        Assert.False(job.RunSlice());
        Assert.InRange(job.Progress, 0.6f, 0.9999f);
    }

    [Theory]
    [InlineData(0, 6, 30)] // a server of its own
    [InlineData(6, 6, 30)] // the browser
    [InlineData(3, 3, 15)] // a phone's browser
    public void Budgets_FollowTheStreamBudget(double stream, double quiet, double waiting)
    {
        var config = new ServerConfig { ChunkStreamBudgetMs = stream };
        Assert.Equal(quiet, PrepareBudgets.Quiet(config));
        Assert.Equal(waiting, PrepareBudgets.Waiting(config));
    }
}

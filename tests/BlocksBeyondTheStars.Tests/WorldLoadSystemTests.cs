// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The loading of worlds over many ticks (#4789): which one, how fast, who is told about it, and when a world nobody uses
/// goes.</summary>
public sealed class WorldLoadSystemTests : IDisposable
{
    private const int AllSteps = WorldLoadRun.PrepareParts + WorldLoadRun.StepParts;

    private readonly WorldLoadArena _arena = new(c => c.Lean());

    public void Dispose() => _arena.Dispose();

    // ------------------------------------------------------------------ the steps

    [Fact]
    public void ATick_RunsOneStepAtLeast_AndMoreWhenThereIsTime()
    {
        string first = Moon(0), second = Moon(1);
        Assert.True(_arena.Loads.Begin(first));
        _arena.Tick();
        var run = _arena.Loads.Find(first)!;
        for (int step = 1; step < 6; step++)
        {
            Assert.Equal(step, run.StepIndex);
            _arena.Tick();
        }

        _arena.LoadInSteps(first);
        int steps = run.StepCount;
        _arena.Loads.StepBudgetMsForTest = 1e9;
        Assert.True(_arena.Loads.Begin(second));
        _arena.Tick();
        Assert.True(_arena.Loads.Find(second)!.Ready);
        Assert.Equal(steps, _arena.Loads.Find(second)!.StepCount);
    }

    [Fact]
    public void WithoutBackgroundThreads_TheSameStepsRun()
    {
        using var browser = new WorldLoadArena(c =>
        {
            c.Lean();
            c.ChunkGenWorkers = 0;
            c.ChunkStreamBudgetMs = 6;
        });
        browser.Loads.StepBudgetMsForTest = null;
        string body = browser.Body(CelestialKind.Moon, "varied");
        browser.LoadInSteps(body, browser.Server.AddLocalPlayer("Ada"));

        Assert.Equal(Moon(0), body);
        Assert.True(_arena.Server.VisitBodyForTest(body));
        WorldLoadArena.AssertSame(_arena.Look(body), browser.Look(body));
    }

    [Fact]
    public void ASecondBody_IsRefusedUntilTheFirstIsDone()
    {
        string first = Moon(0), second = Moon(1);
        Assert.True(_arena.Loads.Begin(first));
        _arena.Tick();
        Assert.False(_arena.Loads.Begin(second));
        Assert.Null(_arena.Loads.Find(second));
        Assert.True(_arena.Loads.Begin(first)); // the same one again: it runs on

        _arena.LoadInSteps(first);
        Assert.True(_arena.Loads.Begin(second));
        Assert.True(_arena.Loads.Begin(first)); // it is there already
        Assert.True(_arena.Loads.Find(first)!.Ready);
        Assert.False(_arena.Loads.Begin("nowhere"));
        Assert.False(_arena.Loads.Begin(string.Empty));
    }

    [Fact]
    public void Pause_StopsTheStepsAndTheClock()
    {
        var ada = _arena.Server.AddLocalPlayer("Ada");
        string body = Moon(0);
        Assert.True(_arena.Loads.Begin(body));
        _arena.Tick();
        _arena.Tick();
        var run = _arena.Loads.Find(body)!;
        int step = run.StepIndex;
        double progressAt = _arena.Loads.LastProgressAt;

        _arena.Server.PauseForTest(ada, true);
        _arena.Tick(seconds: 30);
        Assert.Equal(step, run.StepIndex);
        Assert.Equal(progressAt, _arena.Loads.LastProgressAt);
        Assert.True(_arena.Server.UptimeForTest - progressAt < 1); // so nobody who measures the silence gives up

        _arena.Server.PauseForTest(ada, false);
        _arena.LoadInSteps(body);
    }

    /// <summary>A long step gives the tick back when its time is up, and goes on from there in the next one.</summary>
    [Fact]
    public void ALongStep_StopsWhenItsTimeIsUp()
    {
        using var arena = new WorldLoadArena(c =>
        {
            c.Seed = 5;
            c.World.SettlementTemplateUse = Frequency.Frequent;
        });
        arena.CutEverywhere(tickMs: 0);
        string body = arena.Body(CelestialKind.Moon, "varied");
        Assert.True(arena.Loads.Begin(body));
        var run = arena.Loads.Find(body)!;
        while (run.LastCut.Length == 0)
        {
            Assert.False(run.Ready || run.Failed);
            arena.Tick();
        }

        (int step, int done) = (run.StepIndex, run.StepsDone);
        double at = run.LastProgressAt;
        arena.Tick();
        Assert.Equal((step, done), (run.StepIndex, run.StepsDone));
        Assert.True(run.LastProgressAt > at); // whoever measures the silence sees that it goes on
    }

    // ------------------------------------------------------------------ with the real calculation

    /// <summary>Two thirds of the way are the calculation: the progress grows through it in many small parts and never falls.</summary>
    [Theory]
    [InlineData(47894001, 0)]
    [InlineData(47894002, 2)]
    public void Progress_GrowsThroughTheRealCalculation_ToTheEnd(long seed, int workers)
    {
        using var arena = Uncalculated(seed, workers);
        var ada = Pilot("Ada", arena);
        string body = BodyNearby(arena, 0);
        Enter(ada, body);
        Assert.True(arena.Loads.Begin(body));
        var run = arena.Loads.Find(body)!;
        Assert.False(run.Prepared);
        arena.Loads.SendProgress(ada, body);
        var seen = new List<int> { run.StepsDone };
        arena.LoadInSteps(body, beforeTick: _ =>
        {
            seen.Add(run.StepsDone);
            Assert.True(run.World is null ? run.StepsDone <= WorldLoadRun.PrepareParts : run.StepsDone >= WorldLoadRun.PrepareParts);
            if (workers > 0 && !run.Prepared)
            {
                Thread.Sleep(2); // the background thread works below normal priority
            }
        });
        arena.Tick(seconds: 1);

        Assert.Null(run.Preparation!.Failure);
        Assert.Equal(seen.Order(), seen);
        Assert.InRange(seen.Where(step => step < WorldLoadRun.PrepareParts).Distinct().Count(), 5, WorldLoadRun.PrepareParts);
        Assert.Equal(AllSteps, run.StepsDone);
        var said = arena.Transport.To<WorldLoadProgress>(ada).Select(p => p.Step).ToList();
        Assert.Equal(said.Order(), said);
        Assert.InRange(said[0], 0, WorldLoadRun.PrepareParts - 1);
        Assert.Equal(AllSteps, said[^1]);
    }

    /// <summary>Who turns away gives the calculation back: it goes on only for a pilot who still heads there, and no longer before
    /// everything else.</summary>
    [Theory]
    [InlineData(47894011, false)]
    [InlineData(47894012, true)]
    public void TurnedAway_TheCalculationWaitsForNobody(long seed, bool anotherHeadsThere)
    {
        using var arena = Uncalculated(seed, workers: 0);
        var ada = Pilot("Ada", arena);
        var ben = Pilot("Ben", arena);
        string body = BodyNearby(arena, 0);
        var calculations = arena.Server.BodyPrewarmForTest;
        if (anotherHeadsThere)
        {
            calculations.Wish(ben.State.PlayerId, body);
        }

        Enter(ada, body);
        Assert.True(arena.Loads.Begin(body));
        arena.Tick();
        var job = arena.Loads.Find(body)!.Preparation!;
        Assert.True(job.Waiting);
        Assert.False(job.Done);

        ada.Flight.Clear();
        arena.Loads.Cancel(body);
        Assert.False(job.Waiting);
        Assert.Null(arena.Loads.Find(body));
        arena.Tick();
        Assert.Equal(anotherHeadsThere ? new[] { body } : Array.Empty<string>(), calculations.JobsForTest);
        Assert.Equal(!anotherHeadsThere, job.Cancelled);

        Enter(ada, body); // and back again
        Assert.True(arena.Loads.Begin(body));
        Assert.True(arena.Loads.Find(body)!.Preparation!.Waiting);
        Assert.Equal(anotherHeadsThere, ReferenceEquals(job, arena.Loads.Find(body)!.Preparation));
    }

    /// <summary>A pilot dives at one body, turns away and dives at another: the second is calculated now, although somebody else still
    /// heads for the first.</summary>
    [Fact]
    public void TurnedAway_AndDivedAtAnotherBody_ThatOneIsCalculatedFirst()
    {
        using var arena = Uncalculated(47894031, workers: 0);
        var ada = Pilot("Ada", arena);
        var ben = Pilot("Ben", arena);
        string first = BodyNearby(arena, 0), second = BodyNearby(arena, 1);
        arena.Server.BodyPrewarmForTest.Wish(ben.State.PlayerId, first);
        Enter(ada, first);
        Assert.True(arena.Loads.Begin(first));
        arena.Tick();
        var left = arena.Loads.Find(first)!.Preparation!;
        Assert.False(left.Done);

        ada.Flight.Clear();
        arena.Loads.Cancel(first);
        Enter(ada, second);
        Assert.True(arena.Loads.Begin(second));
        var wanted = arena.Loads.Find(second)!.Preparation!;
        (int leftSlices, int wantedSlices) = (left.Slices, wanted.Slices);
        arena.Tick();
        Assert.Equal(leftSlices, left.Slices);
        Assert.True(wanted.Slices > wantedSlices);
        Assert.False(left.Cancelled); // the other pilot still heads there
    }

    /// <summary>Another pilot dives into the same body, or waits for its pad list: the calculation goes on for them.</summary>
    [Theory]
    [InlineData(47894041, true)]
    [InlineData(47894042, false)]
    public void TurnedAway_TheCalculationGoesOn_ForWhoeverStillWaits(long seed, bool dives)
    {
        using var arena = Uncalculated(seed, workers: 0);
        var ada = Pilot("Ada", arena);
        var ben = Pilot("Ben", arena);
        string body = BodyNearby(arena, 0);
        Enter(ada, body);
        Assert.True(arena.Loads.Begin(body));
        if (dives)
        {
            Enter(ben, body);
        }
        else
        {
            Assert.True(arena.Server.BodyPrewarmForTest.Park(ben, body, body));
        }

        arena.Tick();
        var job = arena.Loads.Find(body)!.Preparation!;
        ada.Flight.Clear();
        arena.Loads.Cancel(body);
        int slices = job.Slices;
        arena.Tick();
        Assert.Equal(dives, job.Waiting);
        Assert.False(job.Cancelled);
        Assert.True(job.Slices > slices);
    }

    [Fact]
    public void ALoadNobodyEnters_GivesWayToTheNext_AndItsCalculationWaitsForNobody()
    {
        using var arena = Uncalculated(47894021, workers: 0);
        arena.Server.AddLocalPlayer("Ada");
        string first = arena.Body(CelestialKind.Planet, "varied"), second = arena.Body(CelestialKind.Planet, "varied", 1);
        Assert.True(arena.Loads.Begin(first));
        var job = arena.Loads.Find(first)!.Preparation!;
        Assert.True(arena.Loads.Begin(second));
        Assert.False(job.Waiting);
        Assert.True(arena.Loads.Find(second)!.Preparation!.Waiting);
        arena.Tick();
        Assert.Equal(new[] { second }, arena.Server.BodyPrewarmForTest.JobsForTest);
    }

    // ------------------------------------------------------------------ turned away, and worlds nobody uses

    [Fact]
    public void TurnedAway_TheLoadEnds_AndTheWorldGoesAfterFiveMinutes()
    {
        var ada = Pilot("Ada");
        string body = Moon(0);
        Enter(ada, body);
        Assert.True(_arena.Loads.Begin(body));
        _arena.Tick();
        _arena.Loads.Cancel(body); // he still counts as one who enters: which of the two comes first does not matter
        ada.Flight.Clear();

        for (int i = 0; i < 100 && !_arena.Server.Galaxy.AllBodies().Any(b => b.Id == body && _arena.Server.WorldAt(b.Id) is not null); i++)
        {
            _arena.Tick();
        }

        Assert.NotNull(_arena.Server.WorldAt(body)); // half a world is finished, not torn down
        PassTime(WorldLoadSystem.IdleUnloadSeconds - 20);
        Assert.NotNull(_arena.Server.WorldAt(body));
        PassTime(100);
        Assert.Null(_arena.Server.WorldAt(body));
        Assert.Null(_arena.Loads.Find(body));
    }

    [Fact]
    public void TheIdleRule_KeepsHome_TheOccupied_TheOneSomebodyComesTo_AndTheFlyers()
    {
        _arena.Server.AddLocalPlayer("Ada");
        var ben = Pilot("Ben");
        var cleo = Pilot("Cleo");
        string flown = SystemBody(0), approached = SystemBody(1), left = SystemBody(2);
        foreach (string body in new[] { flown, approached, left })
        {
            _arena.LoadInSteps(body);
        }

        ben.CurrentLocationId = flown; // he flies over it
        _arena.Server.LeaveSpace(ben.State.PlayerId);
        ben.Flight.Phase = AirFlightPhase.Airborne;
        _arena.Loads.Approach(cleo, approached);
        PassTime(1000);

        Assert.NotNull(_arena.Server.WorldAt(_arena.Home));
        Assert.NotNull(_arena.Server.WorldAt(flown));
        Assert.NotNull(_arena.Server.WorldAt(approached));
        Assert.Null(_arena.Server.WorldAt(left));
    }

    [Fact]
    public void AtMostTwoWorlds_WaitIdle_TheOldestGoesFirst()
    {
        _arena.Server.AddLocalPlayer("Ada");
        _arena.Loads.StepBudgetMsForTest = 60_000; // each load in a tick or two: on a busy machine the first world was old before the last one came
        var bodies = Enumerable.Range(0, 4).Select(Moon).ToArray();
        foreach (string body in bodies)
        {
            _arena.LoadInSteps(_arena.Calculated(body));
            _arena.Server.AdvanceUptimeForTest(1);
        }

        _arena.Tick(seconds: 12);
        Assert.All(bodies, body => Assert.NotNull(_arena.Server.WorldAt(body))); // each was loaded for somebody a moment ago
        PassTime(WorldLoadSystem.FreshSeconds + 25);
        Assert.Equal(bodies[2..], bodies.Where(body => _arena.Server.WorldAt(body) is not null));
    }

    [Fact]
    public void TheWorldAPilotJumpedAwayFrom_GoesToo()
    {
        _arena.Server.AddLocalPlayer("Ada");
        var ben = _arena.Server.AddLocalPlayer("Ben");
        _arena.Server.SetInstantTravelForTest(true);
        string body = SystemBody(0);
        Assert.True(_arena.Server.QuickTravelForTest("Ben", body));
        _arena.Tick();
        _arena.Server.JumpIntoGuardianSystemForTest(ben);
        PassTime(WorldLoadSystem.IdleUnloadSeconds + 30);
        Assert.Null(_arena.Server.WorldAt(body));
        Assert.NotNull(_arena.Server.WorldAt(_arena.Home));
    }

    /// <summary>The last player leaves a body in the moment another one dives into it: he must not find it gone.</summary>
    [Fact]
    public void TheLastOneLeaves_WhileAnotherComes_AndTheWorldStays()
    {
        _arena.Server.AddLocalPlayer("Ada");
        var ben = _arena.Server.AddLocalPlayer("Ben");
        var cleo = Pilot("Cleo");
        _arena.Server.SetInstantTravelForTest(true);
        string body = SystemBody(0), next = SystemBody(1);
        Assert.True(_arena.Server.QuickTravelForTest("Ben", body));
        Assert.Equal(body, ben.CurrentLocationId);
        Enter(cleo, body);
        Assert.True(_arena.Loads.Begin(body));
        Assert.True(_arena.Server.QuickTravelForTest("Ben", next));
        Assert.NotNull(_arena.Server.WorldAt(body));
        PassTime(1000);
        Assert.NotNull(_arena.Server.WorldAt(body));

        cleo.Flight.Clear();
        PassTime(1000);
        Assert.Null(_arena.Server.WorldAt(body));
    }

    // ------------------------------------------------------------------ who is told

    [Fact]
    public void Progress_NeverFalls_ComesAtMostFiveTimesASecond_AndEndsReady()
    {
        var ada = Pilot("Ada");
        string body = SystemBody(0);
        Enter(ada, body);
        Assert.True(_arena.Loads.Begin(body));
        _arena.Server.WorldLoadsForTest.SendProgress(ada, body);
        Assert.Single(_arena.Transport.To<WorldLoadProgress>(ada)); // at once
        int ticks = _arena.LoadInSteps(body);
        _arena.Tick(seconds: 1);

        var said = _arena.Transport.To<WorldLoadProgress>(ada);
        Assert.All(said, p => Assert.Equal((body, AllSteps, false), (p.BodyId, p.Steps, p.Failed)));
        Assert.Equal(said.Select(p => p.Step).Order(), said.Select(p => p.Step));
        Assert.Equal(AllSteps, said[^1].Step);
        Assert.InRange(said.Count, 5, 2 + ((ticks + 10) / 2)); // a tick is a tenth of a second

        int before = said.Count;
        _arena.Tick(seconds: 21);
        Assert.InRange(_arena.Transport.To<WorldLoadProgress>(ada).Count - before, 4, 5); // a sign of life every 5 seconds

        ada.Flight.Clear();
        _arena.Tick();
        _arena.Transport.Sent.Clear();
        _arena.Tick(seconds: 20);
        Assert.Empty(_arena.Transport.To<WorldLoadProgress>(ada));
    }

    [Fact]
    public void ALoadThatBreaksOff_IsSaidOnce_AndTheNextTryStartsAgain()
    {
        var ada = Pilot("Ada");
        string body = SystemBody(0);
        Enter(ada, body);
        _arena.Loads.FailWorldLoadAtStepForTest = 4;
        Assert.True(_arena.Loads.Begin(body));
        _arena.Loads.SendProgress(ada, body);
        _arena.Tick(seconds: 3, dt: 0.1);
        var said = _arena.Transport.To<WorldLoadProgress>(ada);
        Assert.True(said[^1].Failed);
        Assert.Single(said, p => p.Failed);

        Assert.Equal(AirFlightPhase.None, ada.Flight.Phase); // the dive ended with it

        _arena.Loads.FailWorldLoadAtStepForTest = -1;
        Enter(ada, body);
        Assert.True(_arena.Loads.Begin(body));
        _arena.Loads.SendProgress(ada, body);
        Assert.False(_arena.Transport.To<WorldLoadProgress>(ada)[^1].Failed);
        _arena.LoadInSteps(body);
        _arena.Tick(seconds: 1);
        Assert.Equal((AllSteps, false), (_arena.Transport.To<WorldLoadProgress>(ada)[^1].Step, _arena.Transport.To<WorldLoadProgress>(ada)[^1].Failed));
    }

    [Fact]
    public void TheLand_ComesTwice_AndMatchesTheLoadedWorld()
    {
        var ada = Pilot("Ada");
        string body = SystemBody(0);
        Assert.True(_arena.Server.FreePadsForTest(body) > 0); // its pads are known
        _arena.Loads.Approach(ada, body);
        var early = Assert.Single(_arena.Transport.To<BodyLandInfo>(ada));
        Assert.False(early.GroundReady);
        Assert.Equal(body, early.Land.LocationId);

        _arena.LoadInSteps(body);
        _arena.Tick(seconds: 12);
        var both = _arena.Transport.To<BodyLandInfo>(ada);
        Assert.Equal(2, both.Count);
        Assert.True(both[1].GroundReady);

        Assert.True(_arena.Server.VisitBodyForTest(body));
        var loaded = _arena.Server.BuildFarTerrainWorldInfo();
        Assert.Equal(Text(loaded), Text(both[1].Land));
        Assert.NotEmpty(loaded.Pads);

        early.Land.WorldId = loaded.WorldId; // it has no meaning before the world is there
        early.Land.Sites = loaded.Sites;     // and the building sites are only known then
        Assert.Equal(Text(loaded), Text(early.Land));
    }

    [Fact]
    public void Approach_TellsThePilotAtOnce_UntilHeTurnsAway()
    {
        var ada = Pilot("Ada");
        string body = SystemBody(0);
        _arena.Loads.Approach(ada, body);
        Assert.Equal(body, Assert.Single(_arena.Transport.To<WorldLoadProgress>(ada)).BodyId);
        _arena.Loads.Approach(ada, body); // the client repeats itself every few seconds
        Assert.Single(_arena.Transport.To<WorldLoadProgress>(ada));

        _arena.Loads.Approach(ada, string.Empty);
        _arena.Tick(seconds: 20);
        Assert.Single(_arena.Transport.To<WorldLoadProgress>(ada));
        Assert.Null(_arena.Loads.Find(body)); // a wish loads nothing
    }

    [Fact]
    public void Approach_IsIgnored_ForOtherSystems_Observers_AndWhoIsNotInSpace()
    {
        string near = SystemBody(0);
        string far = _arena.Server.Galaxy.AllBodies().First(b => b.Kind == CelestialKind.Planet && b.SystemId != _arena.HomeSystem).Id;
        var ada = Pilot("Ada");
        _arena.Loads.Approach(ada, far);
        _arena.Loads.Approach(ada, "nowhere");

        var ben = _arena.Server.AddLocalPlayer("Ben"); // stands on the ground
        _arena.Loads.Approach(ben, near);

        var cleo = Pilot("Cleo");
        cleo.Spectating = true;
        _arena.Loads.Approach(cleo, near);

        var dana = Pilot("Dana");
        Enter(dana, far);
        _arena.Loads.Approach(dana, near); // already on her way down

        Assert.All(new[] { ada, ben, cleo, dana }, who => Assert.Empty(_arena.Transport.To<WorldLoadProgress>(who)));
    }

    /// <summary>The same words over the wire, from a client that can fly over planets and from one that cannot: the second one gets
    /// no answer, now and later.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Approach_OverTheWire_OnlyWorksForClientsThatCanFly(bool canFly)
    {
        var server = _arena.Server;
        server.HandlePayloadForTest(7, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Ada",
            Features = canFly ? new[] { ClientFeatures.AtmosphereFlight1 } : Array.Empty<string>(),
        }));
        var ada = server.Sessions[7];
        ada.State.AboardShip = true;
        server.EnterSpace(ada.State.PlayerId);
        Assert.True(server.InSpace(ada.State.PlayerId));

        string body = SystemBody(0);
        Assert.True(server.FreePadsForTest(body) > 0); // its pads are known
        server.HandlePayloadForTest(7, NetCodec.Encode(new AtmosphereApproachIntent { BodyId = body, X = 10, Z = 20 }));
        _arena.LoadInSteps(body);
        _arena.Tick(seconds: 12);

        Assert.Equal(canFly, _arena.Transport.To<WorldLoadProgress>(ada).Count > 0);
        Assert.Equal(canFly ? 2 : 0, _arena.Transport.To<BodyLandInfo>(ada).Count);
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>A server that calculates in small slices. What a calculation gives is kept for the whole process, so each test that needs
    /// a body nobody has calculated has a seed of its own.</summary>
    private static WorldLoadArena Uncalculated(long seed, int workers) => new(c =>
    {
        c.Lean();
        c.Seed = seed;
        c.ChunkGenWorkers = workers;
        c.ChunkStreamBudgetMs = workers == 0 ? 1 : 0;
    });

    private static string Text(FarTerrainWorldInfo info) => JsonSerializer.Serialize(info);

    private string Moon(int index) => _arena.Calculated(_arena.Body(CelestialKind.Moon, "varied", index));

    /// <summary>A body a pilot who starts at home can fly to.</summary>
    private string SystemBody(int index) => _arena.Calculated(BodyNearby(_arena, index));

    private static string BodyNearby(WorldLoadArena arena, int index)
    {
        var body = arena.Server.Galaxy.AllBodies()
            .Where(b => b.SystemId == arena.HomeSystem && b.Id != arena.Home && b.Kind is (CelestialKind.Planet or CelestialKind.Moon))
            .ElementAt(index);
        body.PlanetType = "varied";
        return body.Id;
    }

    private PlayerSession Pilot(string name) => Pilot(name, _arena);

    private static PlayerSession Pilot(string name, WorldLoadArena arena)
    {
        var session = arena.Server.AddLocalPlayer(name);
        session.State.AboardShip = true;
        arena.Server.EnterSpace(session.State.PlayerId);
        Assert.True(arena.Server.InSpace(session.State.PlayerId));
        return session;
    }

    /// <summary>A pilot on the way down who never gets there: these tests are about the load, not about the change of world.</summary>
    private static void Enter(PlayerSession session, string bodyId)
    {
        session.Flight.Phase = AirFlightPhase.Entering;
        session.Flight.EntryBodyId = bodyId;
        session.Flight.EntryStartedAt = double.PositiveInfinity;
    }

    /// <summary>Lets the clock run in jumps: the idle rule looks every ten seconds.</summary>
    private void PassTime(double seconds)
    {
        for (double t = 0; t < seconds; t += 10)
        {
            _arena.Server.AdvanceUptimeForTest(9.9);
            _arena.Tick();
        }
    }
}

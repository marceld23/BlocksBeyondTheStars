// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="WorldLoadSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented explicitly
/// by <c>GameServer</c> in <c>GameServerWorldPrepare.cs</c>.</summary>
internal interface IWorldLoadHost : IServerHost
{
    /// <summary>The calculation of a body somebody waits for; null when nothing is left to calculate.</summary>
    BodyPreparation? PrepareForLoad(string bodyId);

    /// <summary>How far the calculation of a body is, 0 to 1; 1 when nothing is left to calculate.</summary>
    float PreparedShare(string bodyId);

    /// <summary>The body a pilot heads for, to be calculated ahead of time; empty = none.</summary>
    void WishPreparation(string playerId, string bodyId);

    /// <summary>Whether this pilot may ask for the land of this body: one he could fly down to, in his own star system.</summary>
    bool MayApproach(PlayerSession session, string bodyId);

    /// <summary>Whether this is a known body with a world to build.</summary>
    bool CanLoadInSteps(string bodyId);

    /// <summary>Creates the world of a run and its list of steps.</summary>
    void OpenWorldLoad(WorldLoadRun run);

    /// <summary>The last step is done: the world is resident from here on.</summary>
    void AdoptWorld(WorldLoadRun run);

    /// <summary>A step threw: the half world goes away.</summary>
    void FailWorldLoad(WorldLoadRun run, Exception error);

    /// <summary>Whether nobody needs a resident world any more.</summary>
    bool MayDropWorld(string locationId);

    void SaveBeforeUnload();

    /// <summary>Whether the landing pads of a body are known without a search.</summary>
    bool LandingPadsKnown(string bodyId);

    /// <summary>Sends the body's land (<c>BodyLandInfo</c>) to a pilot who heads for it.</summary>
    void SendLandInfo(PlayerSession session, string bodyId);
}

/// <summary>
/// Loads a world in steps while the others play on (#4789) — one at a time for the whole server — tells the waiting pilots how far
/// it is, and drops worlds nobody uses.
/// <para>The steps run after the per-world loop of the tick, with the active cursor on the loading world and put back afterwards, so no
/// world is in the middle of its own tick. A load nobody waits for any more is still finished once its steps have begun: taking back a
/// half built body is the way out of a crash, not an ordinary case. The world then goes by the idle rule.</para>
/// </summary>
internal sealed class WorldLoadSystem
{
    /// <summary>A world nobody needs goes after this many seconds …</summary>
    internal const double IdleUnloadSeconds = 300;

    /// <summary>… and at most this many wait for it; the one idle for longest goes first.</summary>
    internal const int MaxIdleWorlds = 2;

    /// <summary>A world that was just loaded for somebody is not idle yet: he is on his way in.</summary>
    internal const double FreshSeconds = 60;

    private const double SweepSeconds = 10;
    private const double ProgressMinSeconds = 0.2;
    private const double ProgressMaxSeconds = 5;
    private const double SlowStepMs = 100;

    private readonly IWorldLoadHost _host;
    private readonly ServerConfig _config;
    private readonly IGameLogger _log;

    /// <summary>The one load that runs in steps.</summary>
    private WorldLoadRun? _open;

    /// <summary>Somebody who waited for <see cref="_open"/> has turned away; it goes on only while another pilot waits for it.</summary>
    private bool _turnedAway;

    /// <summary>What became of the loads since: ready as long as the world is resident, failed until somebody tries again.</summary>
    private readonly Dictionary<string, WorldLoadRun> _closed = new(StringComparer.Ordinal);

    private readonly List<Watch> _watches = new();
    private double _sweepAt = SweepSeconds;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal WorldLoadSystem(IWorldLoadHost host, ServerConfig config, IGameLogger log)
    {
        _host = host;
        _config = config;
        _log = log;
    }

    /// <summary>Somebody who is told about a body: a pilot who heads for it, one who dives into it, or one who waits for its pads.</summary>
    private sealed class Watch
    {
        public required PlayerSession Session { get; init; }
        public required string BodyId { get; init; }

        /// <summary>He said he heads for the body (<see cref="AtmosphereApproachIntent"/>).</summary>
        public bool Approaches { get; set; }

        /// <summary>He dived into it: when that is over he knows it, and needs no last word.</summary>
        public bool Dived { get; set; }

        public double SentAt { get; set; } = double.NegativeInfinity;
        public int SentStep { get; set; }
        public bool SentFailed { get; set; }

        public double LandAskedAt { get; set; } = double.NegativeInfinity;
        public bool PadsSent { get; set; }
        public bool GroundSent { get; set; }
    }

    /// <summary>Test seam: what a tick may spend on steps, none of which stops on its way; 0 = exactly one step per tick.</summary>
    internal double? StepBudgetMsForTest { get; set; }

    /// <summary>Test seam: how long a step goes on at a stretch; 0 = it stops wherever it can.</summary>
    internal double? SliceMsForTest { get; set; }

    /// <summary>Test seam: the step of this index throws instead of running, in whichever way the world is loaded; -1 = none.</summary>
    internal int FailWorldLoadAtStepForTest { get; set; } = -1;

    /// <summary>The server's uptime at the last progress of any open run.</summary>
    internal double LastProgressAt { get; private set; }

    /// <summary>Starts to load a body's world. True: it is resident or its load runs; false: unknown body, or another load runs.</summary>
    internal bool Begin(string bodyId)
    {
        if (string.IsNullOrEmpty(bodyId))
        {
            return false;
        }

        double now = _host.Uptime;
        if (_host.Worlds.IsLoaded(bodyId))
        {
            _closed[bodyId] = ReadyRun(bodyId, now);
            return true;
        }

        if (_open is { } open)
        {
            if (string.Equals(open.LocationId, bodyId, StringComparison.Ordinal))
            {
                _turnedAway = false;
                return true;
            }

            if (open.World is not null || AnybodyEnters(open.LocationId))
            {
                return false;
            }

            Drop(open); // it still calculates, and nobody waits for it
        }

        if (!_host.CanLoadInSteps(bodyId))
        {
            return false;
        }

        _closed.Remove(bodyId);
        _turnedAway = false;
        _open = new WorldLoadRun(bodyId, _host.PrepareForLoad(bodyId), now);
        LastProgressAt = now;
        return true;
    }

    /// <summary>The load of a body; null when there is none, or when its world has been dropped since.</summary>
    internal WorldLoadRun? Find(string bodyId)
    {
        if (_open is { } open && string.Equals(open.LocationId, bodyId, StringComparison.Ordinal))
        {
            return open;
        }

        if (!_closed.TryGetValue(bodyId, out var run) || run.Ready == _host.Worlds.IsLoaded(bodyId))
        {
            return run;
        }

        _closed.Remove(bodyId);
        return run.Ready ? null : _closed[bodyId] = ReadyRun(bodyId, _host.Uptime); // it failed, and was loaded in another way since
    }

    /// <summary>Nobody waits for this body any more. A load that still calculates ends — unless another pilot dives into the same body;
    /// one that builds is finished, and the idle rule drops the world later.</summary>
    internal void Cancel(string bodyId)
    {
        if (!AnybodyEnters(bodyId))
        {
            _closed.Remove(bodyId);
        }

        if (_open is { } open && string.Equals(open.LocationId, bodyId, StringComparison.Ordinal))
        {
            _turnedAway = true; // the caller may still count as one who enters: the next tick looks again
            DropWhenNobodyWaits(open);
        }
    }

    /// <summary>Hands a body's open run to somebody who finishes it at once; null when there is none. Whoever watches it finds it under
    /// its body as before.</summary>
    internal WorldLoadRun? TakeRun(string bodyId)
    {
        if (_open is not { } open || !string.Equals(open.LocationId, bodyId, StringComparison.Ordinal))
        {
            return null;
        }

        Close(open);
        return open;
    }

    /// <summary>A pilot in space heads for a body; empty = turned away. The same body again changes nothing.</summary>
    internal void Approach(PlayerSession session, string bodyId)
    {
        if (!session.SupportsAtmosphereFlight || session.Flight.Phase != AirFlightPhase.None)
        {
            return; // he cannot fly there, or he is on his way down or in the air already
        }

        bodyId ??= string.Empty;
        var before = _watches.Find(w => ReferenceEquals(w.Session, session) && w.Approaches);
        if (before is not null && string.Equals(before.BodyId, bodyId, StringComparison.Ordinal))
        {
            return;
        }

        bool heads = bodyId.Length > 0 && _host.MayApproach(session, bodyId);
        if (before is not null)
        {
            _watches.Remove(before);
        }

        if (before is not null || heads)
        {
            _host.WishPreparation(session.State.PlayerId, heads ? bodyId : string.Empty);
        }

        if (heads)
        {
            WatchOf(session, bodyId).Approaches = true;
            SendProgress(session, bodyId);
        }
    }

    /// <summary>Tells a player how far a body is, at once, and keeps telling him while he heads for it, dives into it or its
    /// calculation runs.</summary>
    internal void SendProgress(PlayerSession session, string bodyId)
    {
        if (session.SupportsAtmosphereFlight && !string.IsNullOrEmpty(bodyId))
        {
            Tell(WatchOf(session, bodyId), _host.Uptime, atOnce: true);
        }
    }

    internal void Tick(double dt)
    {
        double now = _host.Uptime;
        if (now >= _sweepAt)
        {
            _sweepAt = now + SweepSeconds;
            SweepIdleWorlds(now);
        }

        if (_open is { } run && !DropWhenNobodyWaits(run))
        {
            Advance(run, now);
        }

        TellWatchers(now);
    }

    /// <summary>The open load in a few words, for logs and reports; empty when there is none.</summary>
    internal string Describe()
        => _open is not { } run ? string.Empty
            : run.World is null ? $"calculating {run.LocationId} {run.StepsDone} %"
            : $"loading {run.LocationId} {run.StepIndex + 1}/{run.StepCount} {run.StepName}";

    /// <summary>Runs the next step of a load — or the rest of one that stopped on its way — for both ways to load a world, with the
    /// active cursor on that world.</summary>
    internal void RunStep(WorldLoadRun run)
    {
        _host.Worlds.Active = run.World!;
        if (run.StepIndex == FailWorldLoadAtStepForTest)
        {
            throw new InvalidOperationException($"The test lets step '{run.StepName}' fail.");
        }

        run.RunNext(_host.Uptime);
    }

    // ------------------------------------------------------------------ the open load

    private static WorldLoadRun ReadyRun(string bodyId, double now)
    {
        var run = new WorldLoadRun(bodyId, null, now);
        run.MarkReady(now);
        return run;
    }

    private bool AnybodyEnters(string bodyId)
    {
        foreach (var session in _host.Sessions.Values)
        {
            if (session.Joined && Enters(session, bodyId))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Enters(PlayerSession session, string bodyId)
        => session.Flight.Phase == AirFlightPhase.Entering && string.Equals(session.Flight.EntryBodyId, bodyId, StringComparison.Ordinal);

    private bool DropWhenNobodyWaits(WorldLoadRun run)
    {
        if (!_turnedAway || run.World is not null || AnybodyEnters(run.LocationId))
        {
            return false;
        }

        Drop(run);
        return true;
    }

    /// <summary>Ends a load that still calculates. The calculation itself may go on for whoever comes next, but no longer before
    /// everything else.</summary>
    private void Drop(WorldLoadRun run)
    {
        _open = null;
        if (run.Preparation is { } preparation)
        {
            preparation.Waiting = false;
        }
    }

    private void Close(WorldLoadRun run)
    {
        _open = null;
        _turnedAway = false;
        _closed[run.LocationId] = run;
    }

    private void Advance(WorldLoadRun run, double now)
    {
        run.FollowPreparation(now);
        LastProgressAt = Math.Max(LastProgressAt, run.LastProgressAt);
        if (!run.Prepared)
        {
            return;
        }

        var worlds = _host.Worlds;
        var previous = worlds.Active;
        try
        {
            RunSteps(run);
            LastProgressAt = now;
            if (!run.StepsLeft)
            {
                _host.AdoptWorld(run);
                Close(run);
                _log.Info($"[world] '{run.LocationId}' ready after {now - run.BegunAt:F1} s.");
            }
        }
        catch (Exception ex)
        {
            worlds.Active = previous;
            Close(run);
            _host.FailWorldLoad(run, ex);
        }
        finally
        {
            worlds.Active = previous;
        }
    }

    private void RunSteps(WorldLoadRun run)
    {
        double budget = StepBudgetMs(run);
        var clock = Stopwatch.StartNew();
        if (run.World is null)
        {
            _host.OpenWorldLoad(run);
        }

        do
        {
            string name = run.StepName;
            double before = clock.Elapsed.TotalMilliseconds;
            SetPace(run.Pace, budget - before);
            RunStep(run);
            double ms = clock.Elapsed.TotalMilliseconds - before;
            if (ms > SlowStepMs)
            {
                _log.Info($"[world] '{run.LocationId}' step '{name}' {ms:F0} ms, until '{run.LastCut}'");
            }
        }
        while (run.StepsLeft && clock.Elapsed.TotalMilliseconds < budget);
    }

    /// <summary>A step goes on until the budget of the tick is spent, and for a moment at least.</summary>
    private void SetPace(WorldLoadPace pace, double left)
    {
        if (SliceMsForTest is null && StepBudgetMsForTest is not null)
        {
            pace.RunThrough();
        }
        else
        {
            pace.Begin(SliceMsForTest ?? Math.Max(PrepareBudgets.ShortestSlice, left));
        }
    }

    private double StepBudgetMs(WorldLoadRun run)
        => StepBudgetMsForTest
           ?? (_config.ChunkGenWorkers > 0 ? PrepareBudgets.StepsWithWorkers
               : AnybodyEnters(run.LocationId) ? PrepareBudgets.Waiting(_config) : PrepareBudgets.Quiet(_config));

    // ------------------------------------------------------------------ worlds nobody uses

    private void SweepIdleWorlds(double now)
    {
        var worlds = _host.Worlds;
        var idle = new List<LoadedWorld>();
        foreach (var world in worlds.Loaded)
        {
            if (ReferenceEquals(world, worlds.Active) || !_host.MayDropWorld(world.LocationId) || OnTheWay(world.LocationId))
            {
                world.IdleSince = now;
            }
            else if (!JustLoaded(world.LocationId))
            {
                idle.Add(world);
            }
        }

        idle.Sort((a, b) => a.IdleSince.CompareTo(b.IdleSince));
        int tooMany = idle.Count - MaxIdleWorlds;
        bool saved = false;
        for (int i = 0; i < idle.Count; i++)
        {
            if (i >= tooMany && now - idle[i].IdleSince < IdleUnloadSeconds)
            {
                break; // sorted: the rest has been idle for a shorter time
            }

            if (!saved)
            {
                saved = true;
                _host.SaveBeforeUnload();
            }

            worlds.Unload(idle[i].LocationId);
            _log.Info($"[world] '{idle[i].LocationId}' dropped, idle.");
        }

        ForgetOldRuns(now);
    }

    /// <summary>Whether a pilot is on his way to a body, so its world must stay although nobody is there yet: he heads for it, dives
    /// into it, or it has just been loaded for him.</summary>
    internal bool SomebodyComes(string bodyId) => OnTheWay(bodyId) || JustLoaded(bodyId);

    private bool OnTheWay(string bodyId)
        => AnybodyEnters(bodyId) || _watches.Exists(w => w.Approaches && string.Equals(w.BodyId, bodyId, StringComparison.Ordinal));

    private bool JustLoaded(string bodyId)
        => _closed.TryGetValue(bodyId, out var run) && run.Ready && _host.Uptime - run.ReadyAt < FreshSeconds;

    private void ForgetOldRuns(double now)
    {
        List<string>? old = null;
        foreach (var (bodyId, run) in _closed)
        {
            if (now - run.LastProgressAt >= FreshSeconds && !AnybodyEnters(bodyId))
            {
                (old ??= new List<string>()).Add(bodyId);
            }
        }

        foreach (string bodyId in old ?? new List<string>())
        {
            _closed.Remove(bodyId);
        }
    }

    // ------------------------------------------------------------------ who is told

    private Watch WatchOf(PlayerSession session, string bodyId)
    {
        var watch = _watches.Find(w => ReferenceEquals(w.Session, session) && string.Equals(w.BodyId, bodyId, StringComparison.Ordinal));
        if (watch is null)
        {
            watch = new Watch { Session = session, BodyId = bodyId };
            _watches.Add(watch);
        }

        return watch;
    }

    private void TellWatchers(double now)
    {
        for (int i = _watches.Count - 1; i >= 0; i--)
        {
            var watch = _watches[i];
            bool stays = StillWatches(watch);
            if (stays || (!watch.Approaches && !watch.Dived && IsHere(watch.Session)))
            {
                Tell(watch, now, atOnce: !stays); // the last word of a calculation he waited for must not be held back
            }

            if (!stays)
            {
                _watches.RemoveAt(i);
                if (watch.Approaches)
                {
                    _host.WishPreparation(watch.Session.State.PlayerId, string.Empty);
                }
            }
        }
    }

    private bool IsHere(PlayerSession session)
        => session.Joined && _host.Sessions.TryGetValue(session.ConnectionId, out var known) && ReferenceEquals(known, session);

    private bool StillWatches(Watch watch)
    {
        var session = watch.Session;
        if (!IsHere(session))
        {
            return false;
        }

        if (Enters(session, watch.BodyId))
        {
            watch.Dived = true;
            return true;
        }

        if (session.Flight.Phase != AirFlightPhase.None)
        {
            return false;
        }

        return watch.Approaches
            ? _host.InSpace(session.State.PlayerId) && _host.MayApproach(session, watch.BodyId)
            : !watch.Dived && !_host.Worlds.IsLoaded(watch.BodyId) && _host.PreparedShare(watch.BodyId) < 1f;
    }

    /// <summary>How far a body is: the whole way when its world is there, else its load, else what is calculated ahead of time.</summary>
    private (int Step, bool Failed) ProgressOf(string bodyId)
    {
        if (_host.Worlds.IsLoaded(bodyId))
        {
            return (WorldLoadRun.PrepareParts + WorldLoadRun.StepParts, false);
        }

        if (Find(bodyId) is { } run)
        {
            return (run.StepsDone, run.Failed);
        }

        return ((int)(Math.Clamp(_host.PreparedShare(bodyId), 0f, 1f) * WorldLoadRun.PrepareParts), false);
    }

    private void Tell(Watch watch, double now, bool atOnce)
    {
        var (step, failed) = ProgressOf(watch.BodyId);
        if (!failed && !watch.SentFailed)
        {
            step = Math.Max(step, watch.SentStep); // it never falls — only a new attempt starts again
        }

        bool changed = step != watch.SentStep || failed != watch.SentFailed;
        double since = now - watch.SentAt;
        if (atOnce ? changed || since > 0 : since >= (changed ? ProgressMinSeconds : ProgressMaxSeconds))
        {
            watch.SentAt = now;
            watch.SentStep = step;
            watch.SentFailed = failed;
            _host.Send(watch.Session, new WorldLoadProgress
            {
                BodyId = watch.BodyId,
                Step = step,
                Steps = WorldLoadRun.PrepareParts + WorldLoadRun.StepParts,
                Failed = failed,
            });
        }

        if (watch.Approaches || Enters(watch.Session, watch.BodyId))
        {
            TellLand(watch, now);
        }
    }

    /// <summary>The land of the body: once when its landing pads are known, once more when its world is there.</summary>
    private void TellLand(Watch watch, double now)
    {
        if (watch.GroundSent)
        {
            return;
        }

        bool ground = _host.Worlds.IsLoaded(watch.BodyId);
        if (!ground)
        {
            if (watch.PadsSent || now - watch.LandAskedAt < ProgressMinSeconds)
            {
                return;
            }

            watch.LandAskedAt = now;
            if (!_host.LandingPadsKnown(watch.BodyId))
            {
                return;
            }
        }

        watch.PadsSent = true;
        watch.GroundSent = ground;
        _host.SendLandInfo(watch.Session, watch.BodyId);
    }
}

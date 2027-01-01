// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="BodyPrewarmSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerBodyPrewarm.cs</c>.</summary>
internal interface IBodyPrewarmHost : IServerHost
{
    /// <summary>The job of a body, or null when there is nothing to calculate.</summary>
    BodyPreparation? CreatePreparation(string bodyId);

    /// <summary>Keeps the pads a finished job has searched for the whole process.</summary>
    void KeepSearchedPads(BodyPreparation job);

    /// <summary>Answers a pad request that waited for the calculation.</summary>
    void AnswerLandingPads(PlayerSession session, string requestedId, string bodyId);
}

/// <summary>
/// Calculates bodies ahead of time (#4789): a pilot who heads for one, looks at its pad list or waits for its world gets the slow
/// part done in small pieces.
/// <para>With background threads (<see cref="ServerConfig.ChunkGenWorkers"/> above 0) one thread works on one body at a time: below
/// the tick's priority while it works ahead, at normal priority while a pilot or the tick waits for it (#4911). Without them — the browser
/// runs the server in the picture's thread — the tick itself runs slices for a few milliseconds (<see cref="PrepareBudgets"/>), and
/// a slice that cannot be cut short waits until somebody waits for the body. Same slices, same results. Nothing here touches the
/// save.</para>
/// </summary>
internal sealed class BodyPrewarmSystem : IDisposable
{
    private readonly IBodyPrewarmHost _host;
    private readonly ServerConfig _config;
    private readonly IGameLogger _log;

    private readonly Dictionary<string, BodyPreparation> _jobs = new(StringComparer.Ordinal);

    /// <summary>The body each pilot heads for, the oldest wish first; one per pilot.</summary>
    private readonly List<(string PlayerId, string BodyId)> _wishes = new();

    /// <summary>Pad requests that wait for a job, the oldest first; one per session (a client asks again after a while).</summary>
    private readonly List<(PlayerSession Session, string RequestedId, string BodyId)> _parked = new();

    private Worker? _worker;
    private bool _noThreads;

    /// <summary>The one background thread and the job it works on.</summary>
    private sealed class Worker
    {
        private bool _awaited;

        internal Worker(BodyPreparation job, bool awaited)
        {
            Job = job;
            _awaited = awaited;
            Thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "world-prepare",
                Priority = awaited ? ThreadPriority.Normal : ThreadPriority.BelowNormal, // ahead: the tick (and a client on the same machine) come first
            };
        }

        internal BodyPreparation Job { get; }

        internal Thread Thread { get; }

        /// <summary>Another body comes first: the thread ends after its slice.</summary>
        internal volatile bool Stop;

        /// <summary>#4911: whether somebody waits for this thread now — for its job, or for its end so that another job can begin.</summary>
        internal void Await(bool awaited)
        {
            if (_awaited != awaited)
            {
                _awaited = awaited;
                AwaitedThread.Set(Thread, awaited);
            }
        }

        private void Run()
        {
            while (!Stop && !Job.LeaveToOthers && Job.RunSlice())
            {
            }
        }
    }

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal BodyPrewarmSystem(IBodyPrewarmHost host, ServerConfig config, IGameLogger log)
    {
        _host = host;
        _config = config;
        _log = log;
        _noThreads = config.ChunkGenWorkers <= 0;
    }

    /// <summary>The body a pilot heads for; empty = none. Replaces the pilot's older wish.</summary>
    internal void Wish(string playerId, string bodyId)
    {
        int known = _wishes.FindIndex(w => w.PlayerId == playerId);
        if (known >= 0 && _wishes[known].BodyId != bodyId)
        {
            _wishes.RemoveAt(known);
            known = -1;
        }

        if (string.IsNullOrEmpty(bodyId))
        {
            return;
        }

        if (known < 0)
        {
            _wishes.Add((playerId, bodyId));
        }

        Ensure(bodyId, waiting: false);
    }

    /// <summary>The job of a body, started when it is not running yet; null when there is nothing to calculate.
    /// <paramref name="waiting"/>: a world load waits for it (<see cref="BodyPreparation.Waiting"/>); without, the job lives as long
    /// as a wish or a pad request for the body.</summary>
    internal BodyPreparation? Ensure(string bodyId, bool waiting)
    {
        if (!_jobs.TryGetValue(bodyId, out var job) || job.Cancelled)
        {
            job = _host.CreatePreparation(bodyId);
            if (job is null)
            {
                return null;
            }

            _jobs[bodyId] = job;
        }

        if (waiting)
        {
            job.Waiting = true;
        }

        return job;
    }

    /// <summary>0 to 1; 1 when nothing is left to calculate.</summary>
    internal float ProgressOf(string bodyId) => _jobs.TryGetValue(bodyId, out var job) ? job.Progress : 1f;

    /// <summary>Lets a pad request wait for the calculation. True: the answer follows by itself.</summary>
    internal bool Park(PlayerSession session, string requestedId, string bodyId)
    {
        Unpark(session);
        if (Ensure(bodyId, waiting: false) is null)
        {
            return false;
        }

        _parked.Add((session, requestedId, bodyId));
        return true;
    }

    /// <summary>Forgets a session's waiting pad request.</summary>
    internal void Unpark(PlayerSession session) => _parked.RemoveAll(p => ReferenceEquals(p.Session, session));

    /// <summary>Runs the rest of a body's job at once; without a job nothing happens.</summary>
    internal void FinishNow(string bodyId)
    {
        if (_jobs.TryGetValue(bodyId, out var job))
        {
            if (_worker is { } worker && ReferenceEquals(worker.Job, job))
            {
                worker.Await(true); // #4911: Finish waits for its running slice; the thread ends after that one
            }

            job.Finish();
            Complete(job);
        }
    }

    internal void Tick(double dt)
    {
        DropWhatNobodyNeeds();
        CompleteFinishedJobs();
        if (Choose(out bool waited) is not { } job)
        {
            StopWorker();
        }
        else if (!RunOnThread(job, waited))
        {
            RunInTick(job, waited);
            CompleteFinishedJobs();
        }

        AnswerParked();
    }

    /// <summary>Stops the background work.</summary>
    public void Dispose()
    {
        _wishes.Clear();
        _parked.Clear();
        foreach (var job in _jobs.Values)
        {
            job.Cancel();
        }

        _jobs.Clear();
        StopWorker();
        if (_worker is { } worker)
        {
            AwaitedThread.Join(worker.Thread, TimeSpan.FromSeconds(2));
        }

        _worker = null;
    }

    /// <summary>Test seam: answers every waiting pad request now, the rest of its calculation included.</summary>
    internal void AnswerParkedForTest()
    {
        foreach (var request in _parked.ToArray())
        {
            FinishNow(request.BodyId);
        }

        AnswerParked();
    }

    /// <summary>Test seam: the bodies being calculated now.</summary>
    internal IReadOnlyCollection<string> JobsForTest => _jobs.Keys;

    private void DropWhatNobodyNeeds()
    {
        _wishes.RemoveAll(w => _host.FindSessionByPlayerId(w.PlayerId) is null);
        _parked.RemoveAll(p => !p.Session.Joined || !_host.Sessions.TryGetValue(p.Session.ConnectionId, out var s) || !ReferenceEquals(s, p.Session));
        foreach (var job in _jobs.Values.ToArray())
        {
            if (!job.Done && !job.Waiting && !_wishes.Exists(w => w.BodyId == job.BodyId) && !_parked.Exists(p => p.BodyId == job.BodyId))
            {
                job.Cancel();
            }
        }
    }

    private void CompleteFinishedJobs()
    {
        foreach (var job in _jobs.Values.ToArray())
        {
            if (job.Done)
            {
                Complete(job);
            }
        }
    }

    private void Complete(BodyPreparation job)
    {
        _jobs.Remove(job.BodyId);
        if (job.Failure is { } failure)
        {
            _log.Warn($"[world] '{job.BodyId}' could not be prepared ahead of time: {failure}");
            return;
        }

        if (job.Pads is not null)
        {
            _host.KeepSearchedPads(job);
        }

        if (job.Progress >= 1f)
        {
            _log.Info($"[world] prepared '{job.BodyId}' in {job.Milliseconds:0} ms ({job.Slices} slices)");
        }
    }

    /// <summary>Answers the pad requests whose body has no job any more: finished, or failed — then the ordinary way calculates.</summary>
    private void AnswerParked()
    {
        foreach (var request in _parked.FindAll(p => !_jobs.ContainsKey(p.BodyId)))
        {
            _parked.Remove(request); // first: an answer that throws must not come again every tick
            _host.AnswerLandingPads(request.Session, request.RequestedId, request.BodyId);
        }
    }

    /// <summary>What to work on: a body somebody waits for, else the oldest wish. In the tick a wish whose next slice is long is left
    /// alone until somebody waits.</summary>
    private BodyPreparation? Choose(out bool waited)
    {
        waited = true;
        foreach (var request in _parked)
        {
            if (_jobs.TryGetValue(request.BodyId, out var asked))
            {
                return asked;
            }
        }

        foreach (var job in _jobs.Values)
        {
            if (job.Waiting)
            {
                return job;
            }
        }

        waited = false;
        foreach (var wish in _wishes)
        {
            if (_jobs.TryGetValue(wish.BodyId, out var wished) && !(_noThreads && wished.NextIsHeavy))
            {
                return wished;
            }
        }

        return null;
    }

    private void RunInTick(BodyPreparation job, bool waited)
    {
        double budget = waited ? PrepareBudgets.Waiting(_config) : PrepareBudgets.Quiet(_config);
        long start = Stopwatch.GetTimestamp();
        do
        {
            if ((job.NextIsHeavy && !waited) || !job.RunSlice())
            {
                return;
            }
        }
        while ((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency < budget);
    }

    /// <summary>Gives a job to the background thread; one that works on another body ends first. False: there are no threads.</summary>
    private bool RunOnThread(BodyPreparation job, bool waited)
    {
        if (_noThreads)
        {
            return false;
        }

        if (_worker is { Thread: { IsAlive: true } } busy)
        {
            busy.Stop |= !ReferenceEquals(busy.Job, job);
            busy.Await(waited);
            return true;
        }

        try
        {
            var worker = new Worker(job, waited);
            worker.Thread.Start();
            _worker = worker;
            return true;
        }
        catch (Exception)
        {
            _noThreads = true; // no threads on this platform: the tick does the work from here on
            return false;
        }
    }

    private void StopWorker()
    {
        if (_worker is { } worker)
        {
            worker.Stop = true;
        }
    }
}

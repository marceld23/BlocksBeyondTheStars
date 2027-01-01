// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The calculation of one body before its world is built (#4789) — calibration, rivers, landing pads — cut into slices. Any thread
/// may run a slice, one at a time. It touches nothing of the server: it reads the content and its own generator and writes its own
/// result and the generator's process-wide caches.
/// </summary>
internal sealed class BodyPreparation
{
    /// <summary>The generator's part of the progress; the pad search takes the rest.</summary>
    private const float GeneratorShare = 0.7f;

    private readonly PlanetType _planet;
    private readonly WorldGenerator _generator;
    private readonly LandingPadSearch? _search;
    private readonly int _circumference;
    private readonly int _padCount;
    private readonly Lock _gate = new();
    private readonly IEnumerator<float> _walk;
    private volatile bool _done;
    private volatile bool _cancelled;
    private volatile bool _urgent;
    private volatile bool _waiting;
    private volatile bool _nextIsHeavy;
    private volatile float _progress;
    private Exception? _failure;
    private List<GameServer.LandingPad>? _pads;
    private long _ticks;

    /// <param name="generator">A generator of the job's own, configured for the body and without pads.</param>
    /// <param name="search">The pad search on the same generator; null when the pads are known already.</param>
    internal BodyPreparation(string bodyId, PlanetType planet, WorldGenerator generator, LandingPadSearch? search, int circumference, int padCount)
    {
        BodyId = bodyId;
        _planet = planet;
        _generator = generator;
        _search = search;
        _circumference = circumference;
        _padCount = padCount;
        _walk = Walk().GetEnumerator();
    }

    internal string BodyId { get; }

    /// <summary>A world load waits for this job. It keeps the job alive and lets its long slices run in the tick; a load that is
    /// given up puts it back.</summary>
    internal bool Waiting
    {
        get => _waiting;
        set => _waiting = value;
    }

    /// <summary>The next slice takes long enough to be felt.</summary>
    internal bool NextIsHeavy => _nextIsHeavy;

    /// <summary>Finished, failed or cancelled.</summary>
    internal bool Done => _done || _cancelled;

    internal bool Cancelled => _cancelled;

    /// <summary>Why the job ended early. Nothing is lost: the ordinary way calculates again and throws where it always did.</summary>
    internal Exception? Failure => _done ? _failure : null;

    /// <summary>0 to 1.</summary>
    internal float Progress => _progress;

    /// <summary>The time spent so far.</summary>
    internal double Milliseconds => Interlocked.Read(ref _ticks) * 1000.0 / Stopwatch.Frequency;

    internal int Slices { get; private set; }

    /// <summary>The pads that were searched; null when none were, or not to the end.</summary>
    internal List<GameServer.LandingPad>? Pads => _done ? _pads : null;

    /// <summary>Somebody takes the job over or gives it up: the background thread stops after its slice.</summary>
    internal bool LeaveToOthers => _urgent || _cancelled;

    /// <summary>Test seam (#4911): runs before every slice, on the thread that runs it.</summary>
    internal Action? BeforeSliceForTest { get; set; }

    /// <summary>Runs one slice; false when the job is done.</summary>
    internal bool RunSlice()
    {
        lock (_gate)
        {
            BeforeSliceForTest?.Invoke();
            return Step();
        }
    }

    /// <summary>Runs the rest at once on this thread; waits for a running slice first.</summary>
    internal void Finish()
    {
        _urgent = true;
        lock (_gate)
        {
            while (Step())
            {
            }
        }
    }

    /// <summary>Stops the job after the running slice.</summary>
    internal void Cancel() => _cancelled = true;

    private bool Step()
    {
        if (Done)
        {
            return false;
        }

        long start = Stopwatch.GetTimestamp();
        try
        {
            if (_walk.MoveNext())
            {
                _progress = Math.Max(_progress, _walk.Current);
                Slices++;
            }
            else
            {
                _progress = 1f;
                _done = true;
            }
        }
        catch (Exception e)
        {
            _failure = e;
            _pads = null;
            _done = true;
        }

        Interlocked.Add(ref _ticks, Stopwatch.GetTimestamp() - start);
        return !_done;
    }

    private IEnumerable<float> Walk()
    {
        float share = _search is null ? 1f : GeneratorShare;
        foreach (var slice in _generator.PrepareInSlices(_planet, () => _urgent))
        {
            _nextIsHeavy = slice.NextIsHeavy;
            yield return share * slice.Progress;
        }

        _nextIsHeavy = false;
        if (_search is null)
        {
            yield break;
        }

        var pads = new List<GameServer.LandingPad>(_padCount);
        foreach (float done in _search.SearchInSlices(_planet, BodyId, _circumference, _padCount, pads))
        {
            yield return share + ((1f - share) * done);
        }

        _pads = pads;
    }
}

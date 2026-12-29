// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>One step of a world load. <c>Structure</c>: it may set blocks of a building. <c>Walk</c> does the work: null when it is done
/// with the call, else the places where it stopped because its time was up (<see cref="WorldLoadPace"/>).</summary>
internal readonly record struct WorldLoadStep(string Name, bool Structure, Func<WorldLoadPace, IEnumerable<string>?> Walk)
{
    internal WorldLoadStep(string name, bool structure, Action run)
        : this(name, structure, _ =>
        {
            run();
            return null;
        })
    {
    }
}

/// <summary>One world load (#4789): first the calculation of the body, then the steps that build its world.</summary>
internal sealed class WorldLoadRun
{
    /// <summary>The calculation counts as this many parts of the progress …</summary>
    internal const int PrepareParts = 100;

    /// <summary>… and all steps together as this many.</summary>
    internal const int StepParts = 50;

    private IReadOnlyList<WorldLoadStep> _steps = Array.Empty<WorldLoadStep>();
    private double _preparedMs;

    /// <summary>The step that runs, when it stopped on its way.</summary>
    private IEnumerator<string>? _walk;

    internal WorldLoadRun(string locationId, BodyPreparation? preparation, double now)
    {
        LocationId = locationId;
        Preparation = preparation;
        BegunAt = now;
        LastProgressAt = now;
        FollowPreparation(now);
    }

    public string LocationId { get; }

    /// <summary>Never falls.</summary>
    public int StepsDone { get; private set; }

    public int StepsTotal => PrepareParts + StepParts;

    public bool Ready { get; private set; }

    public bool Failed { get; private set; }

    /// <summary>The server's uptime at the last slice or step; it stands still in a pause.</summary>
    public double LastProgressAt { get; private set; }

    internal double BegunAt { get; }

    /// <summary>The uptime when the world was there; 0 before.</summary>
    internal double ReadyAt { get; private set; }

    /// <summary>The step that runs next — while it runs and after it threw, that one — for logs and reports.</summary>
    internal string StepName => World is null ? "calculation" : StepsLeft ? _steps[StepIndex].Name : string.Empty;

    /// <summary>How many steps of the list are through.</summary>
    internal int StepIndex { get; private set; }

    internal int StepCount => _steps.Count;

    /// <summary>How long the steps of this run may go on at a stretch; without anybody setting it, to their end.</summary>
    internal WorldLoadPace Pace { get; } = new();

    /// <summary>Where in the step the last slice stopped; empty when it reached the end of the step.</summary>
    internal string LastCut { get; private set; } = string.Empty;

    internal BodyPreparation? Preparation { get; }

    /// <summary>The calculation is through — also when it threw: the steps then calculate again, and throw where it matters.</summary>
    internal bool Prepared => Preparation is not { Done: false };

    /// <summary>The world being built; null while only the calculation runs.</summary>
    internal LoadedWorld? World { get; private set; }

    internal bool StepsLeft => StepIndex < _steps.Count;

    internal bool NextIsStructure => StepsLeft && _steps[StepIndex].Structure;

    /// <summary>Takes over how far the calculation is. A slice that moves the share by less than one part is progress all the same.</summary>
    internal void FollowPreparation(double now)
    {
        if (World is not null)
        {
            return;
        }

        int done = Prepared ? PrepareParts : Math.Clamp((int)(Preparation!.Progress * PrepareParts), 0, PrepareParts);
        double spent = Preparation?.Milliseconds ?? 0;
        if (done > StepsDone || spent > _preparedMs)
        {
            LastProgressAt = now;
        }

        StepsDone = Math.Max(StepsDone, done);
        _preparedMs = Math.Max(_preparedMs, spent);
    }

    /// <summary>The calculation is done: from here on the steps build this world.</summary>
    internal void Attach(LoadedWorld world, IReadOnlyList<WorldLoadStep> steps)
    {
        World = world;
        _steps = steps;
        StepsDone = PrepareParts;
    }

    /// <summary>Runs the next step, or goes on with the one that stopped, as long as <see cref="Pace"/> allows; the progress moves only
    /// when it did not throw.</summary>
    internal void RunNext(double now)
    {
        LastProgressAt = now;
        _walk ??= _steps[StepIndex].Walk(Pace)?.GetEnumerator();
        if (_walk is not null && _walk.MoveNext())
        {
            LastCut = _walk.Current;
            return;
        }

        EndWalk();
        StepIndex++;
        StepsDone = PrepareParts + (StepParts * StepIndex / _steps.Count);
    }

    private void EndWalk()
    {
        _walk?.Dispose();
        _walk = null;
        LastCut = string.Empty;
    }

    /// <summary>The world is there. (A run that finds the world resident already is ready from the start.)</summary>
    internal void MarkReady(double now)
    {
        StepsDone = StepsTotal;
        Ready = true;
        ReadyAt = now;
        LastProgressAt = now;
    }

    internal void MarkFailed(double now)
    {
        EndWalk();
        Failed = true;
        LastProgressAt = now;
    }
}

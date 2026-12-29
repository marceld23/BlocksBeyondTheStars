// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>One step of a world load. <c>Structure</c>: it may set blocks of a building.</summary>
internal readonly record struct WorldLoadStep(string Name, bool Structure, Action Run);

/// <summary>One world load (#4789): first the calculation of the body, then the steps that build its world.</summary>
internal sealed class WorldLoadRun
{
    /// <summary>The calculation counts as this many parts of the progress …</summary>
    internal const int PrepareParts = 100;

    /// <summary>… and all steps together as this many.</summary>
    internal const int StepParts = 50;

    private IReadOnlyList<WorldLoadStep> _steps = Array.Empty<WorldLoadStep>();
    private double _preparedMs;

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

    /// <summary>Runs one step; the progress moves only when it did not throw.</summary>
    internal void RunNext(double now)
    {
        _steps[StepIndex].Run();
        StepIndex++;
        StepsDone = PrepareParts + (StepParts * StepIndex / _steps.Count);
        LastProgressAt = now;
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
        Failed = true;
        LastProgressAt = now;
    }
}

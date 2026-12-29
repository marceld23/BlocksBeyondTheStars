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

    internal WorldLoadRun(string locationId, BodyPreparation? preparation, double now)
    {
        LocationId = locationId;
        Preparation = preparation;
        LastProgressAt = now;
    }

    public string LocationId { get; }

    public int StepsDone { get; private set; }

    public int StepsTotal => PrepareParts + StepParts;

    public bool Ready { get; internal set; }

    public bool Failed { get; internal set; }

    /// <summary>The server's uptime at the last slice or step; it stands still in a pause.</summary>
    public double LastProgressAt { get; private set; }

    internal double ReadyAt { get; private set; }

    /// <summary>The step that runs next, for logs and reports.</summary>
    internal string StepName { get; private set; } = string.Empty;

    internal BodyPreparation? Preparation { get; }

    /// <summary>The world being built; null while only the calculation runs.</summary>
    internal LoadedWorld? World { get; private set; }

    internal bool StepsLeft => false;

    internal bool NextIsStructure => false;

    /// <summary>The calculation is done: from here on the steps build this world.</summary>
    internal void Attach(LoadedWorld world, IReadOnlyList<WorldLoadStep> steps) => World = world;

    /// <summary>Runs one step; the progress moves only when it did not throw.</summary>
    internal void RunNext(double now)
    {
    }
}

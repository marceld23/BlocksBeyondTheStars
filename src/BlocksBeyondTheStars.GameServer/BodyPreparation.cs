// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The calculation of one body before its world is built (#4789) — rivers, calibration, landing pads — cut into slices. Any
/// thread may run a slice, one at a time.</summary>
internal sealed class BodyPreparation
{
    internal BodyPreparation(string bodyId)
    {
        BodyId = bodyId;
    }

    internal string BodyId { get; }

    /// <summary>A pilot waits for this body: a pad list or a world load.</summary>
    internal bool Waiting { get; set; }

    /// <summary>The next slice takes long enough to be felt.</summary>
    internal bool NextIsHeavy => false;

    /// <summary>Finished, failed or cancelled.</summary>
    internal bool Done => true;

    internal Exception? Failure => null;

    /// <summary>0 to 1.</summary>
    internal float Progress => 1f;

    /// <summary>The time spent so far.</summary>
    internal double Milliseconds => 0;

    /// <summary>The pads that were searched; null when none were.</summary>
    internal List<GameServer.LandingPad>? Pads => null;

    /// <summary>Runs one slice; false when the job is done.</summary>
    internal bool RunSlice() => false;

    /// <summary>Runs the rest at once on this thread.</summary>
    internal void Finish()
    {
    }

    /// <summary>Stops the job after the running slice.</summary>
    internal void Cancel()
    {
    }
}

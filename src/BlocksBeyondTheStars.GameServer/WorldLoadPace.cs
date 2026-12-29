// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Diagnostics;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>When a long step of a world load has to give the tick back (#4789). The step asks <see cref="Due"/> wherever it could
/// stop and yields there; the next tick goes on from that place. A step that is never told to stop runs in one go.</summary>
internal sealed class WorldLoadPace
{
    /// <summary>For whoever builds outside a load, on the spot.</summary>
    internal static readonly WorldLoadPace Whole = new();

    internal bool Due => Deadline != long.MaxValue && Stopwatch.GetTimestamp() >= Deadline;

    /// <summary>The same moment as a <see cref="Stopwatch"/> timestamp.</summary>
    internal long Deadline { get; private set; } = long.MaxValue;

    internal void Begin(double milliseconds)
        => Deadline = Stopwatch.GetTimestamp() + (long)(Math.Max(0, milliseconds) * Stopwatch.Frequency / 1000.0);

    internal void RunThrough() => Deadline = long.MaxValue;
}

/// <summary>What a function that can stop on its way has found; it can neither return it nor give it out.</summary>
internal sealed class Outcome<T>
{
    internal T? Value { get; set; }
}

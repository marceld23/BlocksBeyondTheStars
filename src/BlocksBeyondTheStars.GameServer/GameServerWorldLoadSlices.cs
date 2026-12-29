// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Long stampers in slices (#4789). A stamper that may take longer than a tick is an iterator: it yields where it could stop — always
/// the name of what it is at, for the log — as soon as <see cref="WorldLoadPace.Due"/> says so, and is called again by a later tick.
/// Loaded at once, or called by somebody who needs the building now (<see cref="Finish"/>), the same code runs through.
/// <para>What an iterator must keep to: everything it needs after a yield is a local of its own or part of the loading world. In
/// between, other worlds tick, are loaded and dropped, and the save is written; so it never yields inside a transaction, nor while it
/// enumerates a list of the server that others may change. The order of the writes and of the random draws is the same with and without
/// cuts.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Runs a stamper to its end, on the spot.</summary>
    private static void Finish(IEnumerable<string> walk)
    {
        foreach (string _ in walk)
        {
        }
    }

    /// <summary>Block writes in slices, each in a transaction of its own. Whoever marks the building as stamped does so after the last.</summary>
    private IEnumerable<string> InTransactions(IEnumerable<string> writes)
    {
        using var walk = writes.GetEnumerator();
        bool more = true;
        while (more)
        {
            _repo.RunInTransaction(() => more = walk.MoveNext());
            if (more)
            {
                yield return walk.Current;
            }
        }
    }

    /// <summary>The build of a big structure's cells (<see cref="WorldGeneration.LandmarkGenerator"/>), stopping when the time is up.</summary>
    private static IEnumerable<string> Raise(IEnumerable<int> build, WorldLoadPace pace)
    {
        foreach (int _ in build)
        {
            if (pace.Due)
            {
                yield return "raising a building";
            }
        }
    }

    /// <summary>The cells a builder has left in a buffer (inside the caller's transactions).</summary>
    private static IEnumerable<string> WriteBuffered(BufferedCellSink cells, string what, WorldLoadPace pace)
    {
        while (!cells.WriteUntil(pace.Deadline))
        {
            yield return what;
        }
    }

    /// <summary><see cref="BootDetail(string, Action)"/> for a stamper in slices; the start of the server reports it in one piece.</summary>
    private IEnumerable<string> BootDetail(string name, IEnumerable<string> walk)
    {
        if (_boot is null)
        {
            return walk;
        }

        _boot.Detail(name, () => Finish(walk));
        return Array.Empty<string>();
    }
}

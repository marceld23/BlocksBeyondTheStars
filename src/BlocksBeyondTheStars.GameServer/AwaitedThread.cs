// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Threading;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4911: waiting for a background thread that runs below normal priority. On a machine whose cores are all busy such a
/// thread gets no time, and whoever waits for it — the tick, the start of the server — stands still for seconds. So it comes up
/// to normal the moment it is waited for (<see cref="ChunkGenerationPool"/> does the same for its workers).</summary>
internal static class AwaitedThread
{
    internal static void Join(Thread thread)
    {
        try
        {
            thread.Priority = ThreadPriority.Normal;
        }
        catch (ThreadStateException)
        {
            // It has ended already: nothing to wait for.
        }

        thread.Join();
    }
}

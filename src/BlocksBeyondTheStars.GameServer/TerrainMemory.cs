// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4582: how much of the process's memory the terrain generators may use to remember columns. A hosted world's
/// container gives the .NET heap about 420 MB (#1704), a player's PC gives it gigabytes — the budget follows that.</summary>
internal static class TerrainMemory
{
    private const long Megabyte = 1L << 20;

    /// <summary>The smallest and the largest budget, whatever the machine. More brings nothing: a view of 1445 chunks took one
    /// generator as long with 24 MB as with a gigabyte (measured 2026-12-23).</summary>
    internal const long MinBytes = 24 * Megabyte;

    internal const long MaxBytes = 64 * Megabyte;

    /// <summary>The budget where the runtime cannot tell its limit (the in-browser server).</summary>
    internal const long UnknownBytes = 48 * Megabyte;

    /// <summary>An eighth of what the garbage collector may use: the heap limit where one is set, the memory of the container or
    /// the machine otherwise.</summary>
    internal static long ColumnMemoBytes()
    {
#if NET
        return BytesFor(System.GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
#else
        return UnknownBytes;
#endif
    }

    internal static long BytesFor(long available)
        => available <= 0 ? UnknownBytes : System.Math.Min(MaxBytes, System.Math.Max(MinBytes, available / 8));
}

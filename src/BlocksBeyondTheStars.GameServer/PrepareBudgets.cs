// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>How many milliseconds of one tick the preparation of worlds may take (#4789). A host that gives chunk streaming a
/// budget shares its tick with the picture (the browser: 6 ms, a phone 3), so that budget is the measure there.</summary>
internal static class PrepareBudgets
{
    /// <summary>Load steps where background threads did the calculation.</summary>
    internal const double StepsWithWorkers = 10.0;

    /// <summary>What a load step gets at least when hardly anything is left of the tick, so that it is worth taking up.</summary>
    internal const double ShortestSlice = 1.0;

    /// <summary>Nobody waits: the game must not feel it.</summary>
    internal static double Quiet(ServerConfig config) => config.ChunkStreamBudgetMs > 0 ? config.ChunkStreamBudgetMs : 6.0;

    /// <summary>A pilot looks at a waiting pad list or at closed clouds.</summary>
    internal static double Waiting(ServerConfig config) => config.ChunkStreamBudgetMs > 0 ? 5.0 * config.ChunkStreamBudgetMs : 30.0;
}

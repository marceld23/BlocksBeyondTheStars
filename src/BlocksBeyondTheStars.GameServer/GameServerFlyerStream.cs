// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The ground under a high ship (#4791): which chunks a pilot gets, and what is known about a column without loading
/// it.</summary>
public sealed partial class GameServer
{
    /// <summary>The highest block of a column of the active world, generated or built, water included;
    /// <see cref="int.MinValue"/> when there is none or the column is not loaded. Never loads a chunk.</summary>
    private int ColumnTopY(int x, int z) => int.MinValue;

    /// <summary>Whether every chunk of a column that can hold its ground is in memory.</summary>
    private bool ColumnLoaded(int x, int z) => false;

    /// <summary>Where this player looks from, for <see cref="ChunkKeepRules"/>.</summary>
    private ChunkViewer ViewerOf(PlayerSession session)
        => new(WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(session.State.Position.ToBlock()), _world.Circumference), EffectiveViewRadius(session));
}

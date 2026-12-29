// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>How high each chunk column is built (#4791), kept with the far tiles: the same read of the save answers both. A ship over
/// a tower gets the tower whole, which no rule about the terrain can know.</summary>
internal sealed partial class FarTerrainSystem
{
    /// <summary>Chunk columns along one side of a tile.</summary>
    private const int ColumnsPerSide = FarTerrainTile.TileBlocks / WorldConstants.ChunkSize;

    /// <summary>The highest edited block of a chunk column (canonical coordinates), <see cref="int.MinValue"/> when nothing was built
    /// there. False when the tile was never read; with <paramref name="buildNow"/> it is read now, one query on the save.</summary>
    internal bool TryBuiltTop(LoadedWorld world, int canonicalCx, int canonicalCz, bool buildNow, out int topY)
    {
        topY = int.MinValue;
        int x = canonicalCx * WorldConstants.ChunkSize, z = canonicalCz * WorldConstants.ChunkSize;
        var (tx, tz) = FarTileOf(x, z);
        if (!world.FarTiles.TryGetValue((tx, tz), out var state) || state.ColumnTops is null)
        {
            if (!buildNow)
            {
                return false;
            }

            FarTileMessage(world, tx, tz, _host.WorldIdOf(world.LocationId));
            state = world.FarTiles[(tx, tz)];
        }

        short top = state.ColumnTops![ColumnIndex(x, z)];
        topY = top == short.MinValue ? int.MinValue : top;
        return true;
    }

    /// <summary>The place of a world column's chunk in its tile's <see cref="FarTerrainTileState.ColumnTops"/>.</summary>
    private static int ColumnIndex(int worldX, int worldZ)
        => ((worldZ >> 4 & (ColumnsPerSide - 1)) * ColumnsPerSide) + (worldX >> 4 & (ColumnsPerSide - 1)); // ChunkSize = 16; the shift floors negatives

    private static short[] BuiltTopsOf(IReadOnlyList<EditColumnTop> tops)
    {
        var columns = new short[ColumnsPerSide * ColumnsPerSide];
        for (int i = 0; i < columns.Length; i++)
        {
            columns[i] = short.MinValue;
        }

        foreach (var top in tops)
        {
            Raise(columns, top.X, top.Y, top.Z);
        }

        return columns;
    }

    /// <summary>An edit in a tile that was read: the column is at least this high from now on, without another query. A block that was
    /// taken away leaves the old height until the tile is read again, which costs a chunk of air and nothing else.</summary>
    private static void RaiseBuiltTop(FarTerrainTileState state, Vector3i cell)
    {
        if (state.ColumnTops is { } columns)
        {
            Raise(columns, cell.X, cell.Y, cell.Z);
        }
    }

    private static void Raise(short[] columns, int x, int y, int z)
    {
        int index = ColumnIndex(x, z);
        columns[index] = Math.Max(columns[index], (short)Math.Clamp(y, short.MinValue + 1, short.MaxValue));
    }
}

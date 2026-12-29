// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What stands on a square of ground (#4794), read from loaded blocks, from the outline of a great tree and from the box
/// of a parked ship. A square is <see cref="FlightHeights.CellSize"/> blocks wide and named by its middle.</summary>
public static class GroundTops
{
    private const int Half = FlightHeights.CellSize / 2;
    private const int Size = WorldConstants.ChunkSize;

    /// <summary>The upper face of the highest block of the square between two heights; false when no loaded chunk has one.</summary>
    public static bool TryLoaded(ClientWorld world, int x, int z, int fromY, int downToY, out float top)
    {
        int cx = WorldConstants.WorldToChunk(x);
        int cz = WorldConstants.WorldToChunk(z);
        int x0 = (x - Half) - cx * Size;
        int z0 = (z - Half) - cz * Size;
        for (int cy = WorldConstants.WorldToChunk(fromY); cy >= WorldConstants.WorldToChunk(downToY); cy--)
        {
            if (world.TryGetChunk(new ChunkCoord(cx, cy, cz), out var chunk) && chunk != null && TopRow(chunk.RawBlocks, x0, z0) is >= 0 and var y)
            {
                top = cy * Size + y + 1;
                return true;
            }
        }

        top = 0f;
        return false;
    }

    // The highest row of a chunk with a block in the square, -1 without one.
    private static int TopRow(ReadOnlySpan<ushort> blocks, int x0, int z0)
    {
        for (int y = Size - 1; y >= 0; y--)
        {
            for (int z = z0; z < z0 + FlightHeights.CellSize; z++)
            {
                foreach (ushort block in blocks.Slice((y * Size + z) * Size + x0, FlightHeights.CellSize))
                {
                    if (block != 0)
                    {
                        return y;
                    }
                }
            }
        }

        return -1;
    }

    /// <summary>The top of the highest of these great trees whose crown reaches the square, minus infinity without one.</summary>
    public static float Trees(List<LoneGreatTree> trees, int x, int z)
    {
        float top = float.NegativeInfinity;
        foreach (var tree in trees)
        {
            float reach = tree.Size.CrownRadius + FlightHeights.CellSize;
            float dx = tree.X - x;
            float dz = tree.Z - z;
            if (dx * dx + dz * dz <= reach * reach)
            {
                top = Math.Max(top, tree.BaseY + tree.Size.Height + tree.Size.CrownHalfHeight + 2);
            }
        }

        return top;
    }

    /// <summary>Whether a box of blocks that begins at (<paramref name="originX"/>, <paramref name="originZ"/>) covers a part of
    /// the square, across both seams.</summary>
    public static bool Covers(int originX, int originZ, int width, int length, int x, int z, int circumference)
    {
        double dx = WorldConstants.WrapDeltaX((double)x - (originX + width * 0.5), circumference);
        double dz = WorldConstants.WrapDeltaZ((double)z - (originZ + length * 0.5), circumference);
        return Math.Abs(dx) < width * 0.5 + Half && Math.Abs(dz) < length * 0.5 + Half;
    }
}

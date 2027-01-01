// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// #4921, #4922: how the flight view draws rocks. Near ones with every block, the rest of a field as coarse skins (one cell
/// for 2³ blocks), so a field is seen as a whole from any of its edges at a few hundred triangles a rock. A rock of up to
/// radius 7 is one mesh, wherever its blocks lie in the chunk grid.
/// </summary>
public static class RockViewRules
{
    /// <summary>One cell of a far skin stands for this many blocks a side.</summary>
    public const int SkinStep = 2;

    /// <summary>How far a field's rocks are seen: across the whole field.</summary>
    public const float SkinRange = 460f;

    /// <summary>A rock keeps its blocks this much further out than it gets them, so it does not flicker at the edge.</summary>
    public const float Hysteresis = 15f;

    private static readonly float[] BlockRange = { 80f, 95f, 120f, 150f };

    /// <summary>Within this distance a rock is drawn with its blocks. <paramref name="tier"/>: the graphics preset, 0 (Potato) to
    /// 3 (High); the browser builds its meshes in the frame and never goes past the old distance.</summary>
    public static float BlocksWithin(int tier, bool browser)
    {
        float range = BlockRange[Math.Max(0, Math.Min(BlockRange.Length - 1, tier))];
        return browser ? Math.Min(range, 95f) : range;
    }

    /// <summary>Whether a rock this many blocks across is drawn from afar: on Potato only the big ones.</summary>
    public static bool HasSkin(int tier, float extent) => tier > 0 || extent >= 8f;

    /// <summary>Where a rock's blocks fit into one chunk: the cell that goes to the chunk's corner; null for a bigger body.</summary>
    public static Vector3i? OneChunkCorner(IEnumerable<Vector3i> cells)
    {
        if (cells is null)
        {
            return null;
        }

        int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
        foreach (var c in cells)
        {
            minX = Math.Min(minX, c.X);
            minY = Math.Min(minY, c.Y);
            minZ = Math.Min(minZ, c.Z);
            maxX = Math.Max(maxX, c.X);
            maxY = Math.Max(maxY, c.Y);
            maxZ = Math.Max(maxZ, c.Z);
        }

        int most = WorldConstants.ChunkSize;
        bool fits = maxX >= minX && (long)maxX - minX < most && (long)maxY - minY < most && (long)maxZ - minZ < most;
        return fits ? new Vector3i(minX, minY, minZ) : null;
    }
}

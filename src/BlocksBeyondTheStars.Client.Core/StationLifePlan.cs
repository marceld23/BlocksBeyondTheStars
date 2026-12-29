// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The lively places: where the flight view puts the signs of life on a lived-in station's hull — worked out once per hull
/// from the cells the client already holds (no protocol change), so the per-frame part only blinks and turns:
/// <list type="bullet">
/// <item><see cref="NavLights"/> — up to four position lights on the hull's outermost cells: red on the −X side, green on
/// the +X side (port and starboard, as on a ship), white fore and aft (−Z / +Z). Each sits on the highest cell of its
/// side's outermost column, so it stands free; where the hull's edge is cut to a slope, the light sits lower.</item>
/// <item><see cref="DishCell"/> — the highest cell over the hull's middle, where a small dish turns: a full block with nothing on it.</item>
/// </list>
/// The small parts on a hull (vents, pipes, a slim mast) carry neither.
/// Deterministic from the cells alone, so every client shows the same picture. A hull too small to tell its sides apart
/// (under <see cref="MinSpan"/> blocks) gets nothing.
/// </summary>
public sealed class StationLifePlan
{
    /// <summary>The smallest hull (in blocks along X and along Z) that carries lights.</summary>
    public const int MinSpan = 6;

    /// <summary>How far (in blocks, along X and Z) from the box's centre column a cell still counts as "over the middle".</summary>
    private const double MiddleReach = 5.5;

    /// <summary>The sides, in the order of <see cref="NavLights"/>: 0 −X (red), 1 +X (green), 2 −Z (white), 3 +Z (white).</summary>
    public const int Port = 0, Starboard = 1, Fore = 2, Aft = 3;

    private StationLifePlan(List<(Vector3i Cell, int Side, bool Sloped)> lights, Vector3i? dish)
    {
        NavLights = lights;
        DishCell = dish;
    }

    public IReadOnlyList<(Vector3i Cell, int Side, bool Sloped)> NavLights { get; }

    public Vector3i? DishCell { get; }

    /// <summary><paramref name="shapes"/>: the form of every cell that is no plain cube (null = all are).</summary>
    public static StationLifePlan Build(IReadOnlyDictionary<Vector3i, BlockId> cells, IReadOnlyDictionary<Vector3i, int>? shapes = null)
    {
        int ShapeAt(Vector3i c) => shapes is not null && shapes.TryGetValue(c, out int shape) ? shape : 0;
        var lights = new List<(Vector3i, int, bool)>();
        var (minX, maxX, minZ, maxZ) = Footprint(cells, ShapeAt);
        if (cells.Count == 0 || maxX - minX + 1 < MinSpan || maxZ - minZ + 1 < MinSpan)
        {
            return new StationLifePlan(lights, null);
        }

        double midX = (minX + maxX) / 2.0, midZ = (minZ + maxZ) / 2.0;
        var best = new Vector3i?[5];   // the four sides, then the dish
        var from = new double[5];
        foreach (var c in cells.Keys)
        {
            bool cube = ShapeCode.IsCube(ShapeAt(c));
            if (!cube && !IsSlope(ShapeAt(c)))
            {
                continue;
            }

            double offX = System.Math.Abs(c.X - midX), offZ = System.Math.Abs(c.Z - midZ);
            if (c.X == minX)
            {
                Consider(ref best[Port], ref from[Port], c, offZ);
            }

            if (c.X == maxX)
            {
                Consider(ref best[Starboard], ref from[Starboard], c, offZ);
            }

            if (c.Z == minZ)
            {
                Consider(ref best[Fore], ref from[Fore], c, offX);
            }

            if (c.Z == maxZ)
            {
                Consider(ref best[Aft], ref from[Aft], c, offX);
            }

            if (cube && offX <= MiddleReach && offZ <= MiddleReach && !cells.ContainsKey(new Vector3i(c.X, c.Y + 1, c.Z)))
            {
                Consider(ref best[4], ref from[4], c, (offX * offX) + (offZ * offZ));
            }
        }

        for (int side = 0; side < 4; side++)
        {
            if (best[side] is { } cell)
            {
                lights.Add((cell, side, IsSlope(ShapeAt(cell))));
            }
        }

        return new StationLifePlan(lights, best[4]);
    }

    /// <summary>A cut edge of the hull, as against a small part on it.</summary>
    private static bool IsSlope(int shape)
        => (BlockShape)ShapeCode.ShapeOf(shape) is BlockShape.Ramp or BlockShape.CornerRamp or BlockShape.InnerCornerRamp;

    /// <summary>The hull's extent in X and Z without its small parts (an empty hull: an extent of nothing).</summary>
    private static (int MinX, int MaxX, int MinZ, int MaxZ) Footprint(IReadOnlyDictionary<Vector3i, BlockId> cells, System.Func<Vector3i, int> shapeAt)
    {
        if (cells.Count == 0)
        {
            return (0, -1, 0, -1);
        }

        int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
        foreach (var c in cells.Keys)
        {
            if (!ShapeCode.IsCube(shapeAt(c)) && !IsSlope(shapeAt(c)))
            {
                continue;
            }

            minX = System.Math.Min(minX, c.X);
            maxX = System.Math.Max(maxX, c.X);
            minZ = System.Math.Min(minZ, c.Z);
            maxZ = System.Math.Max(maxZ, c.Z);
        }

        return (minX, maxX, minZ, maxZ);
    }

    /// <summary>Keeps the higher cell; at the same height the one nearer the middle (<paramref name="fromMiddle"/>), then the
    /// one with the smaller coordinates — never the dictionary's order.</summary>
    private static void Consider(ref Vector3i? current, ref double currentFrom, Vector3i c, double fromMiddle)
    {
        if (current is { } had)
        {
            if (c.Y < had.Y)
            {
                return;
            }

            bool smaller = c.X < had.X || (c.X == had.X && c.Z < had.Z);
            if (c.Y == had.Y && (fromMiddle > currentFrom || (fromMiddle == currentFrom && !smaller)))
            {
                return;
            }
        }

        current = c;
        currentFrom = fromMiddle;
    }
}

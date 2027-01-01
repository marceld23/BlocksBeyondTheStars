// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What a cell means to the figure that looks for a place to float (<see cref="AquarisSpots"/>).</summary>
internal enum AquarisCell : byte
{
    /// <summary>Air, water or a plant: it floats here.</summary>
    Open,

    /// <summary>Another liquid (its own red fluid, lava): one can get past, but it does not stay in it.</summary>
    Passable,

    /// <summary>A block.</summary>
    Blocked,

    /// <summary>Not loaded.</summary>
    Unknown,
}

/// <summary>
/// #4924: where a woken Grand Technician floats. Its body takes 2 × 2 × 2 cells (<see cref="Size"/>); a spot is named by the
/// low corner of that box. Most small eyes of the ruins sit in a floor or a wall, so the search walks from the eye's own cell —
/// free the moment it wakes — through the free cells round it and never ends up behind a wall it cannot pass. Pure: it reads the
/// world through a function, so the tests run it over whole ruins without a server.
/// </summary>
internal static class AquarisSpots
{
    /// <summary>The edge of its body, in cells.</summary>
    internal const int Size = 2;

    /// <summary>How far from the eye (the middles, in blocks) it may wake.</summary>
    internal const int WakeRadius = 4;

    /// <summary>A spot with fewer free cells in reach than this counts as walled in.</summary>
    internal const int RoomyCells = 64;

    /// <summary>How far a walled-in one looks for a better place.</summary>
    internal const int MoveRadius = 12;

    private static readonly Vector3i[] Steps =
    {
        new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1),
    };

    private static Vector3i[]? _around;

    /// <summary>The middle of its feet over a box corner.</summary>
    internal static Vector3f Feet(Vector3i corner) => new(corner.X + 1f, corner.Y, corner.Z + 1f);

    /// <summary>The box corner of a place it floats at (the inverse of <see cref="Feet"/>).</summary>
    internal static Vector3i Corner(Vector3f feet)
        => new((int)Math.Floor(feet.X + 0.01f) - 1, (int)Math.Floor(feet.Y + 0.01f), (int)Math.Floor(feet.Z + 0.01f) - 1);

    /// <summary>
    /// The spot beside <paramref name="eye"/>: the nearest free box within <see cref="WakeRadius"/> that the free cells join to
    /// the eye — first one that <paramref name="viewer"/> (the eyes of whoever wakes it, in the same frame as the eye) can see
    /// and does not stand in. Null when nothing round the eye is free.
    /// </summary>
    internal static Vector3i? NearEye(Func<Vector3i, AquarisCell> read, Vector3i eye, Vector3f? viewer)
    {
        AquarisCell Cell(Vector3i c) => c == eye ? AquarisCell.Open : read(c);
        var reached = Reach(Cell, eye, WakeRadius + 1);
        Vector3i? best = null;
        double bestScore = double.MaxValue;
        for (int dx = -WakeRadius - 1; dx <= WakeRadius; dx++)
        {
            for (int dy = -WakeRadius - 1; dy <= WakeRadius; dy++)
            {
                for (int dz = -WakeRadius - 1; dz <= WakeRadius; dz++)
                {
                    double distSq = Square(dx + 0.5) + Square(dy + 0.5) + Square(dz + 0.5); // box middle to eye middle
                    var corner = new Vector3i(eye.X + dx, eye.Y + dy, eye.Z + dz);
                    if (distSq > WakeRadius * WakeRadius || distSq >= bestScore || !IsFree(Cell, corner) || !Touches(reached, corner))
                    {
                        continue;
                    }

                    double score = distSq + (viewer is { } v ? ViewPenalty(Cell, eye, corner, v) : 0);
                    if (score < bestScore)
                    {
                        (best, bestScore) = (corner, score);
                    }
                }
            }
        }

        return best;
    }

    /// <summary>The nearest place round <paramref name="corner"/> that is free and not walled in (unloaded cells never count),
    /// within <see cref="MoveRadius"/>; null when there is none.</summary>
    internal static Vector3i? Elsewhere(Func<Vector3i, AquarisCell> read, Vector3i corner)
    {
        foreach (var d in _around ??= Around(MoveRadius))
        {
            var c = new Vector3i(corner.X + d.X, corner.Y + d.Y, corner.Z + d.Z);
            if (IsFree(read, c) && IsRoomy(read, c))
            {
                return c;
            }
        }

        return null;
    }

    /// <summary>Whether all eight cells of the box are open.</summary>
    internal static bool IsFree(Func<Vector3i, AquarisCell> read, Vector3i corner)
    {
        foreach (var c in Box(corner))
        {
            if (read(c) != AquarisCell.Open)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether at least <see cref="RoomyCells"/> free cells can be reached from the box (a cell that is not loaded
    /// counts as the open world).</summary>
    internal static bool IsRoomy(Func<Vector3i, AquarisCell> read, Vector3i corner)
    {
        var seen = new HashSet<Vector3i>();
        var queue = new Queue<Vector3i>();
        foreach (var c in Box(corner))
        {
            seen.Add(c);
            queue.Enqueue(c);
        }

        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var step in Steps)
            {
                var next = new Vector3i(at.X + step.X, at.Y + step.Y, at.Z + step.Z);
                if (seen.Contains(next))
                {
                    continue;
                }

                var cell = read(next);
                if (cell == AquarisCell.Unknown)
                {
                    return true;
                }

                if (cell == AquarisCell.Blocked)
                {
                    continue;
                }

                seen.Add(next);
                if (seen.Count >= RoomyCells)
                {
                    return true;
                }

                queue.Enqueue(next);
            }
        }

        return false;
    }

    /// <summary>The cells of the box at <paramref name="corner"/>.</summary>
    internal static IEnumerable<Vector3i> Box(Vector3i corner)
    {
        for (int i = 0; i < Size * Size * Size; i++)
        {
            yield return new Vector3i(corner.X + (i & 1), corner.Y + ((i >> 1) & 1), corner.Z + ((i >> 2) & 1));
        }
    }

    /// <summary>A spot the viewer stands in comes last, one behind a corner before that. Seen only through the small hole the
    /// eye leaves in a wall counts as behind it.</summary>
    private static double ViewPenalty(Func<Vector3i, AquarisCell> read, Vector3i eye, Vector3i corner, Vector3f viewer)
    {
        bool holdsEye = eye.X - corner.X is 0 or 1 && eye.Y - corner.Y is 0 or 1 && eye.Z - corner.Z is 0 or 1;
        AquarisCell Sight(Vector3i c) => c == eye && !holdsEye ? AquarisCell.Blocked : read(c);
        var feet = Feet(corner);
        bool inside = Math.Abs(feet.X - viewer.X) < 1.4f && Math.Abs(feet.Z - viewer.Z) < 1.4f
                      && viewer.Y > feet.Y - 0.3f && viewer.Y - 1.6f < feet.Y + Size;
        return (inside ? 1000 : 0) + (InSight(Sight, new Vector3f(feet.X, feet.Y + 1f, feet.Z), viewer) ? 0 : 100);
    }

    private static bool InSight(Func<Vector3i, AquarisCell> read, Vector3f from, Vector3f to)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Z - from.Z;
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) * 4));
        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            if (read(new Vector3f(from.X + (dx * t), from.Y + (dy * t), from.Z + (dz * t)).ToBlock()) == AquarisCell.Blocked)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The cells one gets to from <paramref name="start"/> without passing a block, within a cube.</summary>
    private static HashSet<Vector3i> Reach(Func<Vector3i, AquarisCell> read, Vector3i start, int radius)
    {
        var seen = new HashSet<Vector3i> { start };
        var queue = new Queue<Vector3i>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var step in Steps)
            {
                var next = new Vector3i(at.X + step.X, at.Y + step.Y, at.Z + step.Z);
                if (Math.Abs(next.X - start.X) <= radius && Math.Abs(next.Y - start.Y) <= radius && Math.Abs(next.Z - start.Z) <= radius
                    && !seen.Contains(next) && read(next) is AquarisCell.Open or AquarisCell.Passable)
                {
                    seen.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    private static bool Touches(HashSet<Vector3i> reached, Vector3i corner)
    {
        foreach (var c in Box(corner))
        {
            if (reached.Contains(c))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every offset within <paramref name="radius"/> blocks, the nearest first (ties in a fixed order).</summary>
    private static Vector3i[] Around(int radius)
    {
        var list = new List<Vector3i>();
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    if ((x * x) + (y * y) + (z * z) <= radius * radius)
                    {
                        list.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        list.Sort((a, b) =>
        {
            int d = ((a.X * a.X) + (a.Y * a.Y) + (a.Z * a.Z)).CompareTo((b.X * b.X) + (b.Y * b.Y) + (b.Z * b.Z));
            return d != 0 ? d : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z);
        });
        return list.ToArray();
    }

    private static double Square(double v) => v * v;
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Shared.Geometry;

/// <summary>
/// #4921: where a ship's shot meets a rock. The server bites its crater there and measures the weapon's range to it, the
/// flight view ends its beam there — one piece of geometry, so both agree. The cells are in the rock's own grid, where cell
/// <c>k</c> fills the unit box from <c>k</c> to <c>k + 1</c> (<see cref="VoxelSurface"/>).
/// </summary>
public static class RockAim
{
    /// <summary>How far a shot is followed — longer than any weapon reaches.</summary>
    public const float MaxReach = 400f;

    /// <summary>The block a shot from <paramref name="from"/> along <paramref name="dir"/> (any length) lands on. A nose that
    /// points past the rock (the aim helps) shoots at its middle, and where a hole goes right through the middle at the block
    /// nearest to the ship. False only for a rock without blocks.</summary>
    public static bool TryHit(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3f centre, Vector3f from, Vector3f dir,
        out Vector3i cell, out Vector3f point)
    {
        cell = default;
        point = from;
        if (cells is null || cells.Count == 0 || !Finite(from) || !Finite(centre))
        {
            return false;
        }

        if (Finite(dir) && TryRay(cells, from, dir, MaxReach, out cell, out point))
        {
            return true;
        }

        var toCentre = new Vector3f(centre.X - from.X, centre.Y - from.Y, centre.Z - from.Z);
        return TryRay(cells, from, toCentre, MaxReach, out cell, out point) || Nearest(cells, from, out cell, out point);
    }

    /// <summary>The first block a ray meets, at most <paramref name="reach"/> away, and where it enters it.</summary>
    public static bool TryRay(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3f from, Vector3f dir, float reach,
        out Vector3i cell, out Vector3f point)
    {
        cell = new Vector3i(Floor(from.X), Floor(from.Y), Floor(from.Z));
        point = from;
        float length = (float)Math.Sqrt((dir.X * dir.X) + (dir.Y * dir.Y) + (dir.Z * dir.Z));
        if (!(length > 1e-5f))
        {
            return false;
        }

        float dx = dir.X / length, dy = dir.Y / length, dz = dir.Z / length;
        var (stepX, nextX, perX) = Axis(from.X, dx);
        var (stepY, nextY, perY) = Axis(from.Y, dy);
        var (stepZ, nextZ, perZ) = Axis(from.Z, dz);
        float at = 0f;
        while (at <= reach)
        {
            if (cells.ContainsKey(cell))
            {
                point = new Vector3f(from.X + (dx * at), from.Y + (dy * at), from.Z + (dz * at));
                return true;
            }

            if (nextX <= nextY && nextX <= nextZ)
            {
                at = nextX;
                nextX += perX;
                cell = new Vector3i(cell.X + stepX, cell.Y, cell.Z);
            }
            else if (nextY <= nextZ)
            {
                at = nextY;
                nextY += perY;
                cell = new Vector3i(cell.X, cell.Y + stepY, cell.Z);
            }
            else
            {
                at = nextZ;
                nextZ += perZ;
                cell = new Vector3i(cell.X, cell.Y, cell.Z + stepZ);
            }
        }

        return false;
    }

    /// <summary>How far a weapon at <paramref name="from"/> has to reach to hit the rock; <paramref name="otherwise"/> for a rock without
    /// blocks. Beyond <paramref name="range"/> the answer is only a lower bound that is beyond it too, and costs no block: the
    /// flight view asks for every rock of a field in every frame.</summary>
    /// <param name="cells">The rock's blocks.</param>
    /// <param name="centre">The middle of their box.</param>
    /// <param name="halfDiagonal">Half the diagonal of that box.</param>
    /// <param name="from">The ship in the rock's grid.</param>
    /// <param name="range">The range the caller compares with.</param>
    /// <param name="otherwise">The answer for a rock without blocks.</param>
    public static float Distance(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3f centre, float halfDiagonal, Vector3f from, float range,
        float otherwise)
    {
        float atLeast = (float)Math.Sqrt(centre.DistanceSquared(from)) - halfDiagonal;
        if (atLeast > range)
        {
            return atLeast;
        }

        return TryHit(cells, centre, from, Vector3f.Zero, out _, out var point) ? (float)Math.Sqrt(point.DistanceSquared(from)) : otherwise;
    }

    /// <summary>The blocks a shot at <paramref name="hit"/> takes out of a rock: the <paramref name="count"/> nearest to it, so a
    /// crater grows there. Of blocks equally near the outer ones go first; the order is the same everywhere.</summary>
    public static List<Vector3i> Crater(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3i hit, int count)
    {
        if (cells is null || count <= 0)
        {
            return new List<Vector3i>();
        }

        var order = new List<Vector3i>(cells.Keys);
        if (count < order.Count)
        {
            order.Sort((a, b) =>
            {
                int byHit = Square(a.X - hit.X, a.Y - hit.Y, a.Z - hit.Z).CompareTo(Square(b.X - hit.X, b.Y - hit.Y, b.Z - hit.Z));
                if (byHit != 0)
                {
                    return byHit;
                }

                int byOut = Square(b.X, b.Y, b.Z).CompareTo(Square(a.X, a.Y, a.Z));
                return byOut != 0 ? byOut : a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z.CompareTo(b.Z);
            });
            order.RemoveRange(count, order.Count - count);
        }

        return order;
    }

    private static bool Nearest(IReadOnlyDictionary<Vector3i, BlockId> cells, Vector3f from, out Vector3i cell, out Vector3f point)
    {
        cell = default;
        point = from;
        float best = float.MaxValue;
        foreach (var c in cells.Keys)
        {
            var q = new Vector3f(Clamp(from.X, c.X), Clamp(from.Y, c.Y), Clamp(from.Z, c.Z));
            float dsq = q.DistanceSquared(from);
            if (dsq < best || (dsq == best && Before(c, cell)))
            {
                best = dsq;
                cell = c;
                point = q;
            }
        }

        return best < float.MaxValue;
    }

    private static (int Step, float Next, float Per) Axis(float from, float d)
    {
        if (Math.Abs(d) < 1e-7f)
        {
            return (0, float.MaxValue, float.MaxValue);
        }

        float edge = d > 0f ? Floor(from) + 1 - from : from - Floor(from);
        return (d > 0f ? 1 : -1, edge / Math.Abs(d), 1f / Math.Abs(d));
    }

    private static bool Before(Vector3i a, Vector3i b)
        => a.X != b.X ? a.X < b.X : a.Y != b.Y ? a.Y < b.Y : a.Z < b.Z;

    private static int Square(int x, int y, int z) => (x * x) + (y * y) + (z * z);

    private static int Floor(float v) => (int)Math.Floor(v);

    private static float Clamp(float v, int cell) => v < cell ? cell : v > cell + 1 ? cell + 1 : v;

    private static bool Finite(Vector3f v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Revision 4's rubble: what fell in a stretch of <see cref="HeapStretch"/> columns lies as ONE heap on the nearest free ground, a cone
/// a player walks over. Never in a doorway or another narrow way (nor right before it), on a road the caller names, beside a marker, a
/// ladder or a stair, over the mouth of a shaft, or so high that nobody passes under what is above.
/// </summary>
internal sealed partial class StructureRuiner
{
    private const long LaneHeap = 0x55;

    private const int HeapStretch = 7;

    /// <summary>So many cells must have fallen in a stretch for a heap, and the share of them that lies in it.</summary>
    private const int HeapFrom = 10;

    private const double HeapShare = 0.2;

    /// <summary>A way between two walls at most this wide stays clear.</summary>
    private const int NarrowWay = 3;

    private IEnumerable<int> Heaps() => InOrder(HeapSteps());

    private IEnumerable<IEnumerable<int>> HeapSteps()
    {
        if (_t.HeapRows == 0)
        {
            yield break;
        }

        var blocked = new bool[_fallen.Length];
        var rows = new int[_fallen.Length];
        var what = new ushort[_fallen.Length];
        yield return Slabs(x => NoHeapHere(x, blocked));
        yield return Slabs(x => PlanHeaps(x, blocked, rows, what));
        yield return Slabs(x => PileUp(x, rows, what));
    }

    private void PlanHeaps(int x, bool[] blocked, int[] rows, ushort[] what)
    {
        for (int z = 0; x % HeapStretch == 0 && z < _g.L; z += HeapStretch)
        {
            PlanHeap(x, z, blocked, rows, what);
        }
    }

    private void PileUp(int x, int[] rows, ushort[] what)
    {
        for (int z = 0; z < _g.L; z++)
        {
            if (rows[Column(x, z)] > 0)
            {
                PileUp(x, z, rows[Column(x, z)], what[Column(x, z)]);
            }
        }
    }

    /// <summary>The heap of the stretch from (<paramref name="x0"/>, <paramref name="z0"/>): on the free column nearest to where most of it
    /// came down.</summary>
    private void PlanHeap(int x0, int z0, bool[] blocked, int[] rows, ushort[] what)
    {
        int fell = 0, from = -1;
        for (int x = x0; x < System.Math.Min(_g.W, x0 + HeapStretch); x++)
        {
            for (int z = z0; z < System.Math.Min(_g.L, z0 + HeapStretch); z++)
            {
                int c = Column(x, z);
                fell += _fallen[c];
                from = from < 0 || _fallen[c] > _fallen[from] ? c : from;
            }
        }

        int site = fell < HeapFrom ? -1 : NearestFree(from, blocked);
        if (site < 0)
        {
            return;
        }

        ushort block = _fallenBlock[from] != 0 ? _fallenBlock[from] : _rock;
        double size = 1.5 + (System.Math.Min(30.0, fell * HeapShare) / 14.0);
        int sx = site / _g.L, sz = site % _g.L, reach = (int)size + 1;
        for (int x = System.Math.Max(0, sx - reach); x <= System.Math.Min(_g.W - 1, sx + reach); x++)
        {
            for (int z = System.Math.Max(0, sz - reach); z <= System.Math.Min(_g.L - 1, sz + reach); z++)
            {
                int c = Column(x, z), dx = x - sx, dz = z - sz;
                double away = size + (0.8 * Noise.Value2D(_seed + LaneHeap, x / 1.9, z / 1.9)) - 0.2;
                int high = System.Math.Min(_t.HeapRows, HeapHeight((dx * dx) + (dz * dz), away));
                if (!blocked[c] && high > rows[c])
                {
                    (rows[c], what[c]) = (high, _fallenBlock[c] != 0 ? _fallenBlock[c] : block);
                }
            }
        }
    }

    /// <summary>How many rows a cone of slope 1 has at the squared distance <paramref name="d2"/> from its middle.</summary>
    private static int HeapHeight(int d2, double size)
    {
        int high = 0;
        while (high < 3 && size - high - 1 >= 0 && d2 <= (size - high - 1) * (size - high - 1))
        {
            high++;
        }

        return high;
    }

    /// <summary>The free column nearest to <paramref name="c"/> (at most four away), -1 when there is none.</summary>
    private int NearestFree(int c, bool[] blocked)
    {
        int cx = c / _g.L, cz = c % _g.L, best = -1, near = 17;
        for (int x = System.Math.Max(0, cx - 4); x <= System.Math.Min(_g.W - 1, cx + 4); x++)
        {
            for (int z = System.Math.Max(0, cz - 4); z <= System.Math.Min(_g.L - 1, cz + 4); z++)
            {
                int d2 = ((x - cx) * (x - cx)) + ((z - cz) * (z - cz));
                if (d2 < near && !blocked[Column(x, z)] && !_g.Solid(x, Ground(x, z) + 1, z))
                {
                    (best, near) = (Column(x, z), d2);
                }
            }
        }

        return best;
    }

    /// <summary>Fills a column up to <paramref name="rows"/> rows over the ground row, two free cells below whatever is above.</summary>
    private void PileUp(int x, int z, int rows, ushort block)
    {
        int ground = Ground(x, z), y = ground;
        while (y <= ground + rows && _g.Solid(x, y, z))
        {
            y++;
        }

        int top = System.Math.Min(ground + rows, _g.H - 1);
        while (top >= y && (_g.Solid(x, top + 1, z) || _g.Solid(x, top + 2, z)))
        {
            top--;
        }

        for (; y <= top; y++)
        {
            int i = _g.Index(x, y, z);
            if (_g.Blocks[i] != 0 || _markerCell[i] || _g.Cavity[i] || _g.Air[i] || Protected(y) || (block == 0 && _t.RubbleTotal == 0))
            {
                return;
            }

            _g.Set(x, y, z, _t.RubbleTotal > 0 ? PickRubble(x, y, z) : block);
        }
    }

    // ---------------------------------------------------------------- where no heap lies

    private void NoHeapHere(int x, bool[] blocked)
    {
        for (int z = 0; z < _g.L; z++)
        {
            if (HangsInTheAir(x, z) || (_t.WayAt?.Invoke(x, z) ?? false))
            {
                blocked[Column(x, z)] = true;
            }

            if (IsNarrow(x, z) || HoldsAWay(x, z))
            {
                BlockAround(blocked, x, z);
            }
        }
    }

    private void BlockAround(bool[] blocked, int x, int z)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (_g.In(x + dx, 0, z + dz))
                {
                    blocked[Column(x + dx, z + dz)] = true;
                }
            }
        }
    }

    /// <summary>Whether a marker, a ladder, a stair or a shaft's mouth lies in the column near the ground.</summary>
    private bool HoldsAWay(int x, int z)
    {
        int ground = Ground(x, z);
        for (int y = ground; y <= System.Math.Min(_g.H - 1, ground + 3); y++)
        {
            int i = _g.Index(x, y, z);
            if (_markerCell[i] || _g.Cavity[i] || (_g.Blocks[i] != 0
                && (KindOf(_g.Blocks[i]) == 3 || ShapeCode.ShapeOf(_g.ShapeAt(x, y, z)) == (int)BlockShape.Stairs)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the free column lies between two walls at most <see cref="NarrowWay"/> apart: a doorway, a passage.</summary>
    private bool IsNarrow(int x, int z)
        => !_g.Solid(x, Ground(x, z) + 1, z) && (WayWidth(x, z, 1, 0) <= NarrowWay || WayWidth(x, z, 0, 1) <= NarrowWay);

    private int WayWidth(int x, int z, int dx, int dz)
    {
        int free = 1, foot = Ground(x, z) + 1;
        foreach (int side in new[] { -1, 1 })
        {
            int n = 1;
            while (n <= NarrowWay && !_g.Solid(x + (n * side * dx), foot, z + (n * side * dz)))
            {
                n++;
            }

            free += n - 1;
        }

        return free;
    }
}

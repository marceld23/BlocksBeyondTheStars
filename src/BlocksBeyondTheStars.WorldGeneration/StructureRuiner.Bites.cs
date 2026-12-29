// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Revision 4 of the pass (terrain generation 64, #4822): a ruin loses WHOLE PIECES. Revisions 1 and 2 take single stones all over a
/// wall; here the same amount is broken out as a few coherent bites — a wall, a corner, a stretch of roof — and the rest stands whole.
/// Changes the profiles <c>masonry</c>, <c>underground</c> and <c>lattice</c> only; a wreck builds what revision 3 builds.
/// <list type="bullet">
/// <item><b>How much</b> is what the erosion of revision 1 would have taken (<see cref="WornCells"/>: strength, height, spared plots and
/// zones count as they always did), and one of these cells is the middle of every bite.</item>
/// <item><b>Bites</b> — balls whose outline is noise, each one connected piece of at least <see cref="MinBite"/> cells; a thin
/// strip left over one falls with it, and so does a tooth that sticks out of the edge.</item>
/// <item><b>Shafts</b> through roofs and floors are cut clean, their outline is noise too; panes break window by window.</item>
/// <item><b>Settle</b> — a stone hangs on the edge of another only where nothing was broken out between the two.</item>
/// <item><b>Heaps</b> instead of single blocks of rubble (StructureRuiner.Heaps.cs).</item>
/// </list>
/// </summary>
internal sealed partial class StructureRuiner
{
    /// <summary>The revision that breaks whole pieces out — the newest the pass knows.</summary>
    public const int BiteRevision = 4;

    /// <summary>For tests on the current thread: the revision that runs instead of the one asked for; 0 leaves the structure whole.</summary>
    [ThreadStatic]
    internal static Func<int, int>? Swap;

    private const long LaneBitePick = 0x50, LaneBiteShape = 0x51, LaneBiteEdge = 0x52, LaneShaftRim = 0x53, LanePanes = 0x54;

    /// <summary>The fewest cells a bite takes: less is a hole of single stones again. In a small box, a monument's, four do.</summary>
    internal const int MinBite = 6, SmallBite = 4;

    private const int SmallBox = 1800;

    /// <summary>The largest radius a bite has in a structure of any size.</summary>
    private const int MaxBiteRadius = 8;

    private const int MaxBiteTries = 6000;

    private readonly bool _bites;      // revision 4 on a profile it changes
    private readonly List<int>? _lost; // revision 4: every cell the decay took, in order

    /// <summary>The revision that runs when <paramref name="revision"/> is asked for (<see cref="Swap"/>).</summary>
    internal static int Asked(int revision) => Swap?.Invoke(revision) ?? revision;

    /// <summary>What revision 4 runs instead of crumbling, erosion, collapse spots and openings.</summary>
    private IEnumerable<int> BreakInPieces() => InOrder(BreakSteps());

    private IEnumerable<IEnumerable<int>> BreakSteps()
    {
        bool lattice = _profile == LandmarkRules.ProfileLattice;
        if (!lattice)
        {
            yield return Slabs(Crumble);
        }

        var worn = new List<int>();
        yield return Slabs(x => WornCells(x, lattice, worn));
        yield return Whole(CollapseSpots);
        yield return Bite(worn, lattice);
        yield return TakeTeeth();
        yield return Whole(Breaks);
        yield return Parts(_g.Blocks.Length, BreakPanes);
    }

    /// <summary>The row of the ground in a column (<see cref="RuinOptions.GroundAt"/>).</summary>
    private int Ground(int x, int z) => System.Math.Max(_ground, _t.GroundAt?.Invoke(x, z) ?? _ground);

    /// <summary>The lowest row the decay takes anything from in a column.</summary>
    private int Lowest(int x, int z) => Ground(x, z) + _t.WholeRows + 1;

    /// <summary>Adds the cells of a slab the erosion of revision 1 would take now.</summary>
    private void WornCells(int x, bool lattice, List<int> worn)
    {
        for (int y = _floor; y < _g.H; y++)
        {
            double frac = (double)(y - _ground) / _above;
            for (int z = 0; z < _g.L; z++)
            {
                int i = _g.Index(x, y, z);
                if (_g.Blocks[i] != 0 && y >= Lowest(x, z) && Erodible(x, y, z, _g.Blocks[i]) && Wears(x, y, z, frac, lattice))
                {
                    worn.Add(i);
                }
            }
        }
    }

    // ---------------------------------------------------------------- bites

    /// <summary>One bite after another, each around a worn cell that still stands and lies open, until as much is gone as the worn
    /// cells were.</summary>
    private IEnumerable<int> Bite(List<int> all, bool lattice)
    {
        int left = 0, least = _g.Blocks.Length < SmallBox ? SmallBite : MinBite;
        var worn = new List<int>(); // those of them a bite may begin at
        foreach (int cut in Parts(all.Count, (from, to) => left += OpenCells(from, to, all, worn)))
        {
            yield return cut;
        }

        int maxR = lattice ? 2 : System.Math.Clamp(IntCubeRoot((long)_g.W * _g.H * _g.L) / 9, 2, MaxBiteRadius);
        maxR = System.Math.Min(maxR, System.Math.Max(2, _above / 3));
        maxR = _t.MaxSpotRadius > 0 ? System.Math.Min(maxR, _t.MaxSpotRadius) : maxR;
        int tries = System.Math.Min(MaxBiteTries, 20 + (worn.Count * 4));
        for (int k = 0; k < tries && left >= least; k++)
        {
            int at = worn[(int)(U(LaneBitePick, k, 0, 0) * worn.Count)];
            if (_g.Blocks[at] == 0)
            {
                continue;
            }

            int r = System.Math.Min(2, maxR) + (int)(U(LaneBitePick, k, 1, 0) * (maxR - 1));
            var piece = PieceAround(at, r, k);
            while (piece.Count > left + (left / 6) + 3 && r > 1)
            {
                piece = PieceAround(at, --r, k);
            }

            if (piece.Count >= least)
            {
                piece.ForEach(FellCell);
                left -= piece.Count;
            }

            yield return k;
        }
    }

    /// <summary>Adds those of a part of <paramref name="all"/> that lie open. Returns how many of the part still stand.</summary>
    private int OpenCells(int from, int to, List<int> all, List<int> open)
    {
        int standing = 0;
        for (int k = from; k < to; k++)
        {
            if (_g.Blocks[all[k]] != 0)
            {
                standing++;
                if (LiesOpen(all[k]))
                {
                    open.Add(all[k]);
                }
            }
        }

        return standing;
    }

    private void FellCell(int i)
    {
        int layer = _g.H * _g.L;
        Fell(i / layer, (i % layer) / _g.L, i % _g.L);
    }

    /// <summary>Whether a face of the cell is free.</summary>
    private bool LiesOpen(int i)
    {
        int layer = _g.H * _g.L, x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
        foreach (var (dx, dy, dz) in Faces)
        {
            if (!_g.Solid(x + dx, y + dy, z + dz))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The connected piece around a cell that bite <paramref name="k"/> of radius <paramref name="r"/> breaks out, with the
    /// thin strips it would leave standing on nothing over itself.</summary>
    private List<int> PieceAround(int at, int r, int k)
    {
        int layer = _g.H * _g.L;
        var centre = (X: at / layer, Y: (at % layer) / _g.L, Z: at % _g.L);
        double tall = 1.0 + (0.5 * U(LaneBitePick, k, 2, 0));
        var piece = new List<int> { at };
        var seen = new HashSet<int> { at };
        for (int n = 0; n < piece.Count; n++)
        {
            int i = piece[n], x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            foreach (var (dx, dy, dz) in Neighbours)
            {
                if (_g.In(x + dx, y + dy, z + dz) && !seen.Contains(_g.Index(x + dx, y + dy, z + dz))
                    && InBite(centre, x + dx, y + dy, z + dz, r, tall) && MayBreak(x + dx, y + dy, z + dz, k))
                {
                    int next = _g.Index(x + dx, y + dy, z + dz);
                    seen.Add(next);
                    piece.Add(next);
                }
            }
        }

        if (_profile != LandmarkRules.ProfileLattice)
        {
            AddThinTops(piece, seen, System.Math.Max(1, r / 2), k);
        }

        return piece;
    }

    /// <summary>The outline of a bite: a ball, up to half as high again as wide, its radius rolling by a quarter in long waves and by
    /// half a cell in short ones.</summary>
    private bool InBite((int X, int Y, int Z) centre, int x, int y, int z, int r, double tall)
    {
        double dx = x - centre.X, dy = (y - centre.Y) / tall, dz = z - centre.Z;
        double wave = System.Math.Max(2.0, r * 0.8);
        double reach = (r * (0.75 + (0.5 * Noise.Value3D(_seed + LaneBiteShape, x / wave, y / wave, z / wave))))
            + (1.2 * (Noise.Value3D(_seed + LaneBiteEdge, x / 1.7, y / 1.7, z / 1.7) - 0.5));
        return (dx * dx) + (dy * dy) + (dz * dz) <= reach * reach;
    }

    /// <summary>Whether bite or shaft <paramref name="k"/> may take the cell. Shaped pieces go with the wall they are part of, stairs and
    /// ladders stay; a spared column is spared by the whole bite or not at all.</summary>
    private bool MayBreak(int x, int y, int z, int k)
    {
        int i = _g.Index(x, y, z);
        if (_g.Blocks[i] == 0 || y < Lowest(x, z) || !Takeable(x, y, z) || KindOf(_g.Blocks[i]) == 3
            || ShapeCode.ShapeOf(_g.ShapeAt(x, y, z)) == (int)BlockShape.Stairs)
        {
            return false;
        }

        double f = _t.StrengthAt?.Invoke(x, z) ?? 1.0;
        return f >= 1.0 || U(LaneSpare, k, -1, 0) < f;
    }

    private void AddThinTops(List<int> piece, HashSet<int> seen, int thin, int k)
    {
        int layer = _g.H * _g.L, broken = piece.Count;
        for (int n = 0; n < broken; n++)
        {
            int i = piece[n], x = i / layer, y = (i % layer) / _g.L, z = i % _g.L, rows = 0;
            while (rows <= thin && _g.Solid(x, y + rows + 1, z) && !seen.Contains(i + ((rows + 1) * _g.L)) && MayBreak(x, y + rows + 1, z, k))
            {
                rows++;
            }

            if (rows <= thin && !_g.Solid(x, y + rows + 1, z))
            {
                for (int up = 1; up <= rows; up++)
                {
                    seen.Add(i + (up * _g.L));
                    piece.Add(i + (up * _g.L));
                }
            }
        }
    }

    /// <summary>A block at the edge of a breach that only one other still holds, with two or more broken away from it, goes too.</summary>
    private IEnumerable<int> TakeTeeth()
    {
        int from = 0;
        for (int round = 0; round < 3 && from < _lost!.Count; round++)
        {
            int first = from, to = _lost.Count;
            var teeth = new List<int>();
            foreach (int cut in Parts(to - first, (a, b) => TeethAround(first + a, first + b, teeth)))
            {
                yield return cut;
            }

            teeth.ForEach(FellCell);
            from = to;
        }
    }

    /// <summary>Adds the teeth beside a part of the lost cells.</summary>
    private void TeethAround(int from, int to, List<int> teeth)
    {
        int layer = _g.H * _g.L;
        for (int n = from; n < to; n++)
        {
            int i = _lost![n], x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            foreach (var (dx, dy, dz) in Faces)
            {
                if (_g.Solid(x + dx, y + dy, z + dz) && IsTooth(x + dx, y + dy, z + dz))
                {
                    teeth.Add(_g.Index(x + dx, y + dy, z + dz));
                }
            }
        }
    }

    private bool IsTooth(int x, int y, int z)
    {
        if (y < Lowest(x, z) || !Takeable(x, y, z) || KindOf(_g.Get(x, y, z)) == 3)
        {
            return false;
        }

        int holds = 0, broken = 0;
        foreach (var (dx, dy, dz) in Faces)
        {
            if (_g.Solid(x + dx, y + dy, z + dz))
            {
                holds++;
            }
            else if (_g.In(x + dx, y + dy, z + dz) && _breach![_g.Index(x + dx, y + dy, z + dz)])
            {
                broken++;
            }
        }

        return holds <= 1 && broken >= 2;
    }

    // ---------------------------------------------------------------- shafts, panes, what holds

    /// <summary>A shaft through roofs and floors whose outline and foot roll in noise; everything in it is gone.</summary>
    private void CleanShaft(int cx, int y0, int cz, int r, int k)
    {
        int reach = r + 1;
        for (int x = cx - reach; x <= cx + reach; x++)
        {
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                double rim = r * (0.72 + (0.55 * Noise.Value2D(_seed + LaneShaftRim, x / 2.5, z / 2.5)));
                if (!_g.In(x, 0, z) || ((x - cx) * (x - cx)) + ((z - cz) * (z - cz)) > rim * rim)
                {
                    continue;
                }

                int foot = y0 - 1 + (int)(Noise.Value2D(_seed + LaneShaftRim, (x / 3.0) + 100, z / 3.0) * 3);
                for (int y = System.Math.Max(_floor, foot); y < _g.H; y++)
                {
                    if (MayBreak(x, y, z, MaxBiteTries + k))
                    {
                        Fell(x, y, z);
                    }
                }
            }
        }
    }

    /// <summary>The openings: as many panes and lights as ever, but the panes break in patches, so a window is broken or whole.</summary>
    private void BreakPanes(int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            ushort b = _g.Blocks[i];
            int kind = b == 0 || _g.Keep[i] ? 0 : KindOf(b);
            if (kind is not (1 or 2))
            {
                continue;
            }

            int layer = _g.H * _g.L, x = i / layer, y = (i % layer) / _g.L, z = i % _g.L;
            if (Protected(y))
            {
                continue;
            }

            if (kind == 1 && Noise.Value3D(_seed + LanePanes, x / 3.0, y / 3.0, z / 3.0) < 0.42 + (0.25 * S(x, z)))
            {
                _g.Clear(x, y, z);
            }
            else if (kind == 2 && U(LaneLight, x, y, z) < 0.5 + (0.4 * S(x, z)))
            {
                ushort off = DeadLight(x, y, z, b);
                _g.Set(x, y, z, off, shape: off != 0 ? _g.ShapeAt(x, y, z) : 0);
            }
        }
    }

    /// <summary>Whether something was broken out between two blocks that touch along an edge only: then neither holds the other.</summary>
    private bool TornApart(int x, int y, int z, int dx, int dy, int dz)
    {
        if (!_bites || (dx != 0 ? 1 : 0) + (dy != 0 ? 1 : 0) + (dz != 0 ? 1 : 0) < 2)
        {
            return false;
        }

        return dx == 0 ? _breach![_g.Index(x, y + dy, z)] || _breach[_g.Index(x, y, z + dz)]
            : dy == 0 ? _breach![_g.Index(x + dx, y, z)] || _breach[_g.Index(x, y, z + dz)]
            : _breach![_g.Index(x + dx, y, z)] || _breach[_g.Index(x, y + dy, z)];
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The edges: roof and terrace edges, rims, under sides, upright edges, and the corners where they meet.</summary>
internal sealed partial class LookPlanner
{
    private readonly Dictionary<int, int> _rims = new();  // a cell of a rim one block thick -> its low side
    private readonly Dictionary<int, int> _eaves = new(); // an edge made of logs -> the roof block above it

    private void FindEdges()
    {
        if (!(_p.RoofEdges || _p.ThinRims || _p.UnderSides || _p.UprightEdges))
        {
            return;
        }

        foreach (int i in _blocks)
        {
            if (MayBeCut(i) && Allowed(i, _p.KeepRows) && !_steps.Contains(i) && !_cells.ContainsKey(i)
                && _f.Sides(i, _p.HollowRoofs, out int open, out int hollow, porches: true) && open != 0)
            {
                _f.Open[i] = (byte)open;
                _f.Hollow[i] = (byte)hollow;
                _edges.Add(i);
            }
        }

        if (_p.ThinRims)
        {
            FindRims();
        }

        FindRuns();
        LayEdges(Up);
        LayEdges(Down);
        LayInnerCorners();
        LayCaps();
        if (_p.UprightEdges)
        {
            LayUprights();
        }

        DropSingles();
    }

    /// <summary>On a tight curve the ends of a short run may belong to the upright edges; the one slope left between them stays a cube.</summary>
    private void DropSingles()
    {
        bool Slopes(int at) => _cells.TryGetValue(at, out var cell) && ShapeCode.ShapeOf(cell.Shape) is (int)BlockShape.Ramp or (int)BlockShape.CornerRamp
            or (int)BlockShape.InnerCornerRamp;
        var single = _edges.FindAll(i => _cells.TryGetValue(i, out var cell) && ShapeCode.ShapeOf(cell.Shape) == (int)BlockShape.Ramp);
        for (int side = 0; side < 6; side++)
        {
            single.RemoveAll(i => _f.Next(i, side, out int next) && Slopes(next));
        }

        single.ForEach(i => _cells.Remove(i));
    }

    private bool MayBeCut(int i)
    {
        if (!_f.Is(i, LookField.Full) || _f.Is(i, LookField.Formed))
        {
            return false;
        }

        if (Material(_g.Blocks[i]))
        {
            return true;
        }

        if (!_f.Blocks.Is(_g.Blocks[i], LookBlocks.Log) || !_f.LooksOut(i, Up) || Has(_never, _g.Blocks[i]))
        {
            return false;
        }

        int roof = RoofAbove(i);
        if (roof >= 0)
        {
            _eaves[i] = roof;
        }

        return roof >= 0;
    }

    /// <summary>The roof course over an eave: of the blocks round the cell above it the one with the lowest id, so a mirrored house
    /// finds the same.</summary>
    private int RoofAbove(int i)
    {
        var p = _f.CellOf(i);
        int found = -1;
        for (int x = p.X - 1; x <= p.X + 1; x++)
            for (int z = p.Z - 1; z <= p.Z + 1; z++)
            {
                if (_g.In(x, p.Y + 1, z) && _g.Index(x, p.Y + 1, z) is var at && PlainCube(at) && (found < 0 || _g.Blocks[at] < _g.Blocks[found]))
                {
                    found = at;
                }
            }

        return found;
    }

    // ---------------------------------------------------------------- which edges are cut

    /// <summary>Whether a block is part of the edge that falls from <paramref name="flat"/> to <paramref name="low"/>.</summary>
    private bool OnEdge(int i, int flat, int low)
    {
        int open = _f.Open[i], edge = Bits(flat, low), back = LookField.Back(low), along = AlongOf(flat, low);
        if ((open & edge) != edge || (open & Bits(along, along ^ 1)) == Bits(along, along ^ 1) || (flat == Down && (open & (1 << Up)) != 0))
        {
            return false; // no edge, or the end of a strip one block wide
        }

        return (open & (1 << back)) == 0 ? flat == Down ? _p.UnderSides : _p.RoofEdges
            : flat == Up && _rims.TryGetValue(i, out int rim) && rim == low;
    }

    private static int FlatOf(int open) => (open & (1 << Up)) != 0 ? Up : Down;

    private void FindRuns()
    {
        var run = new List<int>();
        for (int flat = Up; flat <= Down; flat++)
        {
            foreach (int i in _edges)
            {
                for (int low = 2; low < 6; low++)
                {
                    int along = AlongOf(flat, low);
                    if (!OnEdge(i, flat, low) || (_f.Next(i, along ^ 1, out int before) && OnEdge(before, flat, low)))
                    {
                        continue;
                    }

                    run.Clear();
                    for (int at = i; ;)
                    {
                        run.Add(at);
                        if (!_f.Next(at, along, out at) || !OnEdge(at, flat, low))
                        {
                            break;
                        }
                    }

                    if (Calm(run, flat, low, along))
                    {
                        run.ForEach(at => _f.Cut[at] |= (byte)(1 << low));
                    }
                }
            }
        }
    }

    /// <summary>Whether a run is worth a cut: long, or closed at both ends by a corner to another such edge or by a wall. On the steps
    /// of a tight curve every single slope would stand there as a tooth.</summary>
    private bool Calm(List<int> run, int flat, int low, int along)
    {
        var (longRun, shortRun) = _p.Runs;
        return run.Count >= longRun || (run.Count >= shortRun && EndCloses(run[^1], along, flat, low) && EndCloses(run[0], along ^ 1, flat, low));
    }

    private bool EndCloses(int end, int along, int flat, int low)
    {
        int shortRun = _p.Runs.Short;
        if ((_f.Open[end] & (1 << along)) != 0)
        {
            return RunLength(end, flat, along) >= shortRun;
        }

        if (!_f.Next(end, along, out int next) || _f.Open[next] != 1 << flat)
        {
            return true;
        }

        return !_f.Next(next, low, out int beside) || (_f.Open[beside] & Bits(flat, along ^ 1)) != Bits(flat, along ^ 1)
            || RunLength(beside, flat, along ^ 1) >= shortRun;
    }

    /// <summary>How long the edge through a block is, counted up to the long run each way; 0 = it is on no such edge.</summary>
    private int RunLength(int i, int flat, int low)
    {
        if (!OnEdge(i, flat, low))
        {
            return 0;
        }

        int along = AlongOf(flat, low), cells = 1;
        for (int way = along; way <= along + 1; way++)
        {
            for (int at = i, n = 0; n < _p.LongRun && _f.Next(at, way, out at) && OnEdge(at, flat, low); n++)
            {
                cells++;
            }
        }

        return cells;
    }

    /// <summary>
    /// Rims one block thick look out on both sides. A whole strip falls toward the side that drops deeper — the street, not the roof
    /// behind it; when both drop alike, toward the nearer side of the building; a strip in the very middle stays a wall.
    /// </summary>
    private void FindRims()
    {
        var strip = new List<int>();
        foreach (int i in _edges)
        {
            for (int side = 2; side < 6; side += 2)
            {
                int along = AlongOf(Up, side);
                if (!IsRim(i, side) || (_f.Next(i, along ^ 1, out int before) && IsRim(before, side)))
                {
                    continue;
                }

                strip.Clear();
                int lean = 0;
                for (int at = i; ;)
                {
                    strip.Add(at);
                    lean += Drop(at, side) - Drop(at, side ^ 1);
                    if (!_f.Next(at, along, out at) || !IsRim(at, side))
                    {
                        break;
                    }
                }

                lean = lean != 0 ? lean : Nearer(i, side);
                if (lean != 0)
                {
                    strip.ForEach(at => _rims[at] = lean > 0 ? side : side ^ 1);
                }
            }
        }
    }

    private bool IsRim(int i, int side)
    {
        int along = AlongOf(Up, side), open = _f.Open[i], both = Bits(side, side ^ 1) | (1 << Up);
        return (open & both) == both && (open & Bits(along, along ^ 1)) != Bits(along, along ^ 1);
    }

    /// <summary>How far it goes down beside a block, at most 16.</summary>
    private int Drop(int i, int side)
    {
        if (!_f.Next(i, side, out int at))
        {
            return 16;
        }

        int rows = 0;
        while (rows < 16 && _g.Blocks[at] == 0 && _f.Next(at, Down, out at))
        {
            rows++;
        }

        return rows;
    }

    private int Nearer(int i, int side)
    {
        var p = _f.CellOf(i);
        return side == 2 ? (p.X - _region.X0) - (_region.X1 - p.X) : (p.Z - _region.Z0) - (_region.Z1 - p.Z);
    }

    // ---------------------------------------------------------------- the forms

    private void LayEdges(int flat)
    {
        foreach (int i in _edges)
        {
            int cut = _f.Cut[i], open = _f.Open[i];
            if (cut == 0 || FlatOf(open) != flat)
            {
                continue;
            }

            int a = First(cut), b = First(cut & ~(1 << a));
            int along = AlongOf(flat, a), end = (open & (1 << along)) != 0 ? along : (open & (1 << (along ^ 1))) != 0 ? along ^ 1 : -1;
            bool corner = b >= 0 || (end >= 0 && StepsIn(i, flat, a, end));
            b = b >= 0 ? b : end;
            if (!corner && b >= 0 && _p.UprightEdges && Upright(i, a, b))
            {
                continue; // the upright edge goes on to the top
            }

            // A ramp's back and its foot are closed faces, so a hollow may lie behind them; a corner's sides are not.
            int closed = corner ? 1 << LookField.Back(flat) : Bits(LookField.Back(flat), LookField.Back(a));
            if ((_f.Hollow[i] & ~closed) == 0)
            {
                int shape = corner ? HullEdgeForms.OuterCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]) : Slope(flat, a);
                AddCut(i, flat == Up ? LookKind.Edge : LookKind.Under, shape);
            }
        }
    }

    private void AddCut(int i, LookKind kind, int shape)
    {
        if (_eaves.TryGetValue(i, out int roof))
        {
            Add(i, kind, 0, shape, _g.Blocks[roof], roof);
        }
        else
        {
            Add(i, kind, 0, shape);
        }
    }

    private static int First(int bits)
    {
        for (int side = 0; side < 6; side++)
        {
            if ((bits & (1 << side)) != 0)
            {
                return side;
            }
        }

        return -1;
    }

    private bool IsCut(int i, int flat, int low) => (_f.Cut[i] & (1 << low)) != 0 && FlatOf(_f.Open[i]) == flat;

    /// <summary>Whether the edge toward <paramref name="a"/> that ends here at <paramref name="b"/> goes on one cell further in.</summary>
    private bool StepsIn(int i, int flat, int a, int b)
        => _f.Next(i, LookField.Back(a), out int inner) && _f.Open[inner] == 1 << flat && _f.Next(inner, b, out int on) && IsCut(on, flat, a);

    /// <summary>A block that is open above only, where two cut edges meet round a corner that turns inward, or where one steps in.</summary>
    private void LayInnerCorners()
    {
        foreach (int i in _edges)
        {
            int open = _f.Open[i], flat = FlatOf(open);
            if ((open & (1 << flat)) == 0 || _f.Cut[i] != 0 || (flat == Down && !_p.UnderSides))
            {
                continue;
            }

            for (int a = 2; a < 6; a++)
                for (int b = 2; b < 6; b++)
                {
                    if (a / 2 != b / 2 && !_cells.ContainsKey(i) && (_f.Hollow[i] & Bits(a, b)) == 0 && TurnsInward(i, flat, a, b))
                    {
                        AddCut(i, flat == Up ? LookKind.Edge : LookKind.Under,
                            HullEdgeForms.InnerCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]));
                    }
                }
        }
    }

    private bool TurnsInward(int i, int flat, int a, int b)
    {
        if ((_f.Open[i] & Bits(a, b)) != 0 || !_f.Next(i, a, out int atA) || !_f.Next(i, b, out int atB))
        {
            return false;
        }

        bool turns = a < b && IsCut(atA, flat, b) && IsCut(atB, flat, a) && _cells.ContainsKey(atA) && _cells.ContainsKey(atB);
        bool steps = _f.Open[i] == 1 << flat && _f.Open[atA] == (Bits(flat, a) | (1 << b)) && IsCut(atA, flat, a) && IsCut(atB, flat, a);
        return turns || steps;
    }

    /// <summary>A free top two by two becomes a cap of four corners.</summary>
    private void LayCaps()
    {
        if (!_p.HouseRuns || !_p.RoofEdges)
        {
            return;
        }

        foreach (int i in _edges)
        {
            if (_f.Open[i] != (Bits(3, 5) | (1 << Up)) || !_f.Next(i, 2, out int x) || !_f.Next(i, 4, out int z) || !_f.Next(x, 4, out int xz)
                || _f.Open[x] != (Bits(2, 5) | (1 << Up)) || _f.Open[z] != (Bits(3, 4) | (1 << Up)) || _f.Open[xz] != (Bits(2, 4) | (1 << Up)))
            {
                continue;
            }

            foreach (var (at, a, b) in new[] { (i, 3, 5), (x, 2, 5), (z, 3, 4), (xz, 2, 4) })
            {
                AddCut(at, LookKind.Edge, HullEdgeForms.OuterCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]));
            }
        }
    }

    // ---------------------------------------------------------------- upright edges

    private void LayUprights()
    {
        foreach (int i in _edges)
        {
            int walls = _f.Open[i] & 0b111100, a = First(walls);
            int b = a < 0 ? -1 : First(walls & ~(1 << a));
            if (b >= 0 && a / 2 != b / 2 && walls == Bits(a, b) && !_cells.ContainsKey(i) && _f.Hollow[i] == 0 && Upright(i, a, b))
            {
                AddCut(i, LookKind.Upright, HullEdgeForms.Slope(HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]));
            }
        }
    }

    /// <summary>Whether the upright edge between two walls is worth a cut here: high enough, or a step of a curve that goes on.</summary>
    private bool Upright(int i, int a, int b)
    {
        int edge = Bits(a, b), cells = 1;
        for (int way = Up; way <= Down; way++)
        {
            for (int at = i; cells < _p.ShortRun && _f.Next(at, way, out at) && (_f.Open[at] & 0b111100) == edge;)
            {
                cells++;
            }
        }

        return cells >= _p.ShortRun || GoesOnBeside(i, a, b) || GoesOnBeside(i, b, a);
    }

    /// <summary>Whether the edge goes on at the next step of a curve: up to a short run in, and one cell out toward
    /// <paramref name="q"/>.</summary>
    private bool GoesOnBeside(int i, int p, int q)
    {
        int back = LookField.Back(p);
        for (int cells = 0; cells < _p.ShortRun && _f.Next(i, back, out i); cells++)
        {
            if (_f.Open[i] == 0)
            {
                return false;
            }

            if ((_f.Open[i] & (1 << q)) == 0)
            {
                return _f.Next(i, q, out int beside) && (_f.Open[beside] & Bits(p, q)) == Bits(p, q);
            }
        }

        return false;
    }
}

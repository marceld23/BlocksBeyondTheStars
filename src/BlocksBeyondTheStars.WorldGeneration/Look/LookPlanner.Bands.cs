// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Bands of plates round a building whose rim cannot be cut, and canopies over its doors.</summary>
internal sealed partial class LookPlanner
{
    private readonly Func<int, bool>?[] _walls = new Func<int, bool>?[6]; // by side: what belongs to a wall there
    private Dictionary<int, List<int>>? _courses;

    /// <summary>How many cells of the look a visitor sees: the dark base is no form.</summary>
    private int Seen()
    {
        int seen = 0;
        foreach (var cell in _cells.Values)
        {
            seen += cell.Kind != LookKind.Base ? 1 : 0;
        }

        return seen;
    }

    /// <summary>
    /// A fence, merlons or lamps on the rim leave a building without one slope. It then gets plates round the course its top deck lies
    /// in, and, when that is still less than the profile's minimum, a second row on the street side at the next deck below.
    /// The cut cap of a turret is a roof of its own and takes nothing from the walls beside it.
    /// </summary>
    private void FindBands()
    {
        int top = TopCourse();
        if (top < 0)
        {
            return;
        }

        var cut = CutRoofs(top);
        bool Bare(List<int> wall) => wall.Exists(EndsHere) && !wall.Exists(cut.Contains);
        bool bare = false;
        for (int side = 2; side < 6; side++)
        {
            bare |= Course(top).Exists(i => WholeSide(i, side) is { } wall && Bare(wall));
            Band(top, side, LookKind.Band, Bare);
        }

        if (!bare)
        {
            return;
        }

        int street = StreetSide();
        if (Seen() >= _p.MinCells || street < 0)
        {
            return;
        }

        for (int y = top - 1; y > _region.Y0; y--)
        {
            if (IsDeckCourse(y, street) && Band(y, street, LookKind.SecondBand))
            {
                return;
            }
        }
    }

    /// <summary>The blocks from <paramref name="row"/> up that share a roof with a cut: level with it, or one step up or down from block to
    /// block. What stands on a block, a fence or a merlon, ends the way over it.</summary>
    private HashSet<int> CutRoofs(int row)
    {
        var roofs = new HashSet<int>();
        var open = new Stack<int>();
        bool Covered(int at) => _f.Next(at, Up, out int over) && _g.Blocks[over] != 0;
        void Reach(int at)
        {
            if (_f.Is(at, LookField.Full) && _f.RowOf(at) >= row && roofs.Add(at) && !Covered(at))
            {
                open.Push(at);
            }
        }

        foreach (var cell in _cells.Values)
        {
            if (cell.Kind is LookKind.Edge or LookKind.Fill or LookKind.Coping)
            {
                Reach(cell.Added ? cell.Index + _f.Step(Down) : cell.Index); // a fill and a slab lie on the roof
            }
        }

        while (open.TryPop(out int at))
        {
            for (int side = 2; side < 6; side++)
            {
                if (_f.Next(at, side, out int beside))
                {
                    Reach(beside);
                    for (int way = Up; way <= Down; way++)
                    {
                        if (_f.Next(beside, way, out int step) && !Covered(step))
                        {
                            Reach(step);
                        }
                    }
                }
            }
        }

        return roofs;
    }

    /// <summary>The row in which most of the building's walls end; -1 = no whole side ends high enough.</summary>
    private int TopCourse()
    {
        var ends = new SortedDictionary<int, int>();
        for (int n = 0; n < _blocks.Count; n++)
        {
            int i = _blocks[n], shows = _shows[n];
            for (int side = 2; side < 6; side++)
            {
                if ((shows & (1 << side)) != 0 && WholeSide(i, side) is { } wall)
                {
                    int y = _f.RowOf(i);
                    int open = wall.FindAll(EndsHere).Count;
                    if (open > 0)
                    {
                        ends[y] = (ends.TryGetValue(y, out int cells) ? cells : 0) + open;
                    }
                }
            }
        }

        int top = -1, most = 0;
        foreach (var end in ends)
        {
            (top, most) = end.Value >= most ? (end.Key, end.Value) : (top, most);
        }

        return top;
    }

    /// <summary>Whether a wall goes no higher than this block; a fence on it is no wall.</summary>
    private bool EndsHere(int i) => !_f.Next(i, Up, out int over) || !_f.Is(over, LookField.Full);

    /// <summary>The blocks of one row of a wall from corner to corner, from its first one on; null when it is short, broken or low.</summary>
    private List<int>? WholeSide(int first, int side)
    {
        int along = AlongOf(Up, side);
        if (Continues(first, along ^ 1))
        {
            return null;
        }

        var fits = _walls[side] ??= at => _f.Is(at, LookField.Full) && _f.LooksOut(at, side) && HighEnough(at, UpperRow);
        return Line(first, along, fits) is { Count: >= StepRun } wall && !Continues(wall[^1], along) ? wall : null;
    }

    /// <summary>The blocks of one row, in index order.</summary>
    private List<int> Course(int row)
    {
        if (_courses is null)
        {
            _courses = new Dictionary<int, List<int>>();
            foreach (int i in _blocks)
            {
                int y = _f.RowOf(i);
                if (!_courses.TryGetValue(y, out var course))
                {
                    _courses[y] = course = new List<int>();
                }

                course.Add(i);
            }
        }

        return _courses.TryGetValue(row, out var found) ? found : new List<int>();
    }

    private bool Continues(int i, int side) => _f.Next(i, side, out int next) && _g.Blocks[next] != 0;

    private bool Band(int row, int side, LookKind kind, Predicate<List<int>>? fits = null)
    {
        bool laid = false;
        foreach (int i in Course(row))
        {
            if (WholeSide(i, side) is not { } wall || fits?.Invoke(wall) == false)
            {
                continue;
            }

            bool Plate(int at) => PlainCube(at) && !_cells.ContainsKey(at) && _f.Next(at, side, out int spot) && FreeSpot(spot, UpperRow - 1);
            if (wall.TrueForAll(Plate))
            {
                _group++;
                wall.ForEach(at => Add(at + _f.Step(side), kind, _group, ShapeCode.Pack(BlockShape.Panel, 0, side), _g.Blocks[at], at));
                laid = true;
            }
        }

        return laid;
    }

    /// <summary>Whether a deck lies behind most of a wall's row.</summary>
    private bool IsDeckCourse(int row, int side)
    {
        int walls = 0, decks = 0;
        foreach (int i in Course(row))
        {
            if (_f.Is(i, LookField.Full) && _f.LooksOut(i, side))
            {
                walls++;
                decks += _f.Next(i, LookField.Back(side), out int behind) && _f.Is(behind, LookField.Full) ? 1 : 0;
            }
        }

        return walls >= StepRun && decks * 2 > walls;
    }

    // ---------------------------------------------------------------- doors

    /// <summary>The side of the building its first street door is in; -1 = none.</summary>
    private int StreetSide()
    {
        foreach (var m in _f.Doors)
        {
            if (StreetDoor(m) is { } door)
            {
                return door.Side;
            }
        }

        return -1;
    }

    /// <summary>A door that leads out: the side it opens to and its gap along the wall.</summary>
    private (int Side, int Along, int Lo, int Hi, int At)? StreetDoor(SettlementMarker m)
    {
        var p = m.LocalPos;
        if (!_region.Contains(p.X, p.Y, p.Z) || !_g.In(p.X, p.Y, p.Z))
        {
            return null;
        }

        var fit = DoorProbe.Measure(_g.Solid, p.X, p.Y, p.Z, m.DoorAxis == DoorWall.Unknown ? null : m.DoorAxis == DoorWall.AlongX);
        int at = _g.Index(p.X, p.Y, p.Z), side = fit.AxisX ? 4 : 2;
        bool one = OpensOut(at, side), other = OpensOut(at, side ^ 1);
        return one == other ? null : (one ? side : side ^ 1, fit.AxisX ? 2 : 4, fit.Lo, fit.Hi, at);
    }

    /// <summary>Whether three cells before a door lie outside, or the box ends there.</summary>
    private bool OpensOut(int at, int side)
    {
        for (int n = 0; n < 3; n++)
        {
            if (!_f.Next(at, side, out at))
            {
                return true;
            }

            if (!_f.Is(at, LookField.Outside))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A row of low ramps on the wall over a street door, one wider than it on both sides where there is room, so it sits in the
    /// middle.</summary>
    private void FindCanopies()
    {
        foreach (var m in _f.Doors)
        {
            if (StreetDoor(m) is not { } door)
            {
                continue;
            }

            int over = door.At;
            while (_g.Blocks[over] == 0 && _f.Next(over, Up, out int next))
            {
                over = next;
            }

            while (!HighEnough(over, UpperRow) && _f.Next(over, Up, out int next))
            {
                over = next;
            }

            bool Fits(int n) => Beside(over, door.Along, n, out int wall) && PlainCube(wall) && _f.Next(wall, door.Side, out int spot)
                && FreeSpot(spot, UpperRow - 1, nearDoors: true);
            int lo = door.Lo, hi = door.Hi;
            if (Fits(lo - 1) && Fits(hi + 1))
            {
                (lo, hi) = (lo - 1, hi + 1);
            }

            bool all = HighEnough(over, UpperRow);
            for (int n = lo; n <= hi; n++)
            {
                all &= Fits(n);
            }

            _group++;
            for (int n = lo; all && n <= hi; n++)
            {
                Beside(over, door.Along, n, out int wall);
                Add(wall + _f.Step(door.Side), LookKind.Canopy, _group, LowRamp(door.Side), _g.Blocks[wall], wall);
            }
        }
    }

    private bool Beside(int i, int along, int cells, out int at)
    {
        at = i;
        for (int n = Math.Abs(cells); n > 0; n--)
        {
            if (!_f.Next(at, cells > 0 ? along : along ^ 1, out at))
            {
                return false;
            }
        }

        return true;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// A grid as the look sees it: which free cells are outside, which blocks close a side, which cells are guarded by a marker. One field
/// serves every region of the grid; the working arrays are cleared after each (<see cref="LookPlanner"/>).
/// </summary>
internal sealed class LookField
{
    /// <summary>A free cell outside the building.</summary>
    public const byte Outside = 1;

    /// <summary>A plain cube that closes a side.</summary>
    public const byte Full = 2;

    /// <summary>A block that already has a form.</summary>
    public const byte Shaped = 4;

    /// <summary>In the ring of a marker.</summary>
    public const byte Guarded = 8;

    /// <summary>In the ring of a door or an entrance.</summary>
    public const byte DoorGuarded = 16;

    /// <summary>A cell of the look already lies here.</summary>
    public const byte Taken = 32;

    /// <summary>A free cell this many straight ways out of the box lies outside.</summary>
    private const int OutsideWays = 3;

    /// <summary>A closed void of at most this many cells is a hollow of the roof, no room.</summary>
    private const int LargestHollow = 160;

    private readonly Dictionary<int, bool> _hollows = new();
    private readonly Dictionary<int, bool> _porches = new();
    private readonly IReadOnlyList<SettlementMarker> _markers;
    private HashSet<int>? _doorways;
    private readonly HashSet<int> _markerCells = new();
    private readonly int _stepX;
    private readonly byte[] _border; // the sides of a cell that lie on the box

    public LookField(VoxelGrid grid, in LookGround ground, GameContent content, IReadOnlyList<SettlementMarker> markers, int joints = 0)
    {
        Grid = grid;
        Ground = ground;
        Content = content;
        _markers = markers;
        Blocks = LookBlocks.For(content);
        Joints = joints;
        _stepX = grid.H * grid.L;
        State = new byte[grid.Blocks.Length];
        _border = new byte[State.Length];
        Open = new byte[State.Length];
        Hollow = new byte[State.Length];
        Cut = new byte[State.Length];
        foreach (var m in markers)
        {
            if (grid.In(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z))
            {
                _markerCells.Add(grid.Index(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z));
            }
        }

        FindBorder();
        FindOutside();
        FindWalls();
    }

    public VoxelGrid Grid { get; }

    public LookGround Ground { get; }

    public GameContent Content { get; }

    public LookBlocks Blocks { get; }

    /// <summary>Box sides (bits, order of <see cref="HullEdgeForms.Sides"/>) where another part joins: closed.</summary>
    public int Joints { get; }

    public byte[] State { get; }

    /// <summary>The open sides of every block of the current region that may take a form (0 = none).</summary>
    public byte[] Open { get; }

    /// <summary>Its closed sides that touch a hollow of the roof.</summary>
    public byte[] Hollow { get; }

    /// <summary>The low sides of the kept edges through a block.</summary>
    public byte[] Cut { get; }

    public static int Back(int side) => side ^ 1;

    public int Step(int side) => side switch
    {
        0 => Grid.L,
        1 => -Grid.L,
        2 => _stepX,
        3 => -_stepX,
        4 => 1,
        _ => -1,
    };

    public Vector3i CellOf(int i) => new(i / _stepX, i / Grid.L % Grid.H, i % Grid.L);

    public bool Is(int i, byte flag) => (State[i] & flag) != 0;

    /// <summary>The cell beside <paramref name="i"/>; false at the edge of the box.</summary>
    public bool Next(int i, int side, out int next)
    {
        next = i + Step(side);
        return (_border[i] & (1 << side)) == 0;
    }

    /// <summary>Whether what lies over the edge of the box on this side is closed: rock below, or the next part.</summary>
    public bool ClosedBeyond(int side) => (Joints & (1 << side)) != 0 || (side == 1 && Ground.Grounded);

    /// <summary>Whether a free cell looks outside here: a cell outside, or the open edge of the box.</summary>
    public bool LooksOut(int i, int side) => Next(i, side, out int next) ? Is(next, Outside) : !ClosedBeyond(side);

    /// <summary>The sides of a block that look outside and those that touch a hollow; false when another side is neither closed by a
    /// full block nor by the rock under the floor. With <paramref name="porches"/> the open air under a roof counts as a hollow below: the
    /// lower face of an upper edge stays closed.</summary>
    public bool Sides(int i, bool hollows, out int open, out int hollow, bool porches = false)
    {
        open = hollow = 0;
        for (int side = 0; side < 6; side++)
        {
            if (!Next(i, side, out int next))
            {
                open |= ClosedBeyond(side) ? 0 : 1 << side;
            }
            else if (Is(next, Outside))
            {
                open |= 1 << side;
            }
            else if (!Is(next, Full) && !UnderFloor(next))
            {
                if (!(hollows && IsHollow(next)) && !(porches && side == 1 && IsPorch(next)))
                {
                    return false;
                }

                hollow |= 1 << side;
            }
        }

        return true;
    }

    /// <summary>The closed sides of a cell that a block stands on now: the look is laid only while they still stand.</summary>
    public int Standing(int i)
    {
        int stand = 0;
        for (int side = 0; side < 6; side++)
        {
            stand |= Next(i, side, out int next) && Grid.Blocks[next] != 0 ? 1 << side : 0;
        }

        return stand;
    }

    public bool UnderFloor(int i)
    {
        var p = CellOf(i);
        return Ground.Grounded && Grid.Blocks[i] == 0 && p.Y < Ground.FloorAt(p.X, p.Z);
    }

    /// <summary>Whether a free cell belongs to a small void that nothing but full blocks closes and no marker lies in.</summary>
    public bool IsHollow(int i)
    {
        if (_hollows.TryGetValue(i, out bool known))
        {
            return known;
        }

        var seen = new HashSet<int> { i };
        var open = new Stack<int>(seen);
        bool closed = Grid.Blocks[i] == 0;
        while (closed && open.Count > 0)
        {
            int at = open.Pop();
            closed = !Is(at, Outside) && !_markerCells.Contains(at) && seen.Count <= LargestHollow;
            for (int side = 0; closed && side < 6; side++)
            {
                if (!Next(at, side, out int next))
                {
                    closed = ClosedBeyond(side);
                }
                else if (Grid.Blocks[next] != 0)
                {
                    closed = Is(next, Full);
                }
                else if (seen.Add(next))
                {
                    open.Push(next);
                }
            }
        }

        foreach (int cell in seen)
        {
            _hollows[cell] = closed;
        }

        return closed;
    }

    /// <summary>Whether a covered free cell is open air and no room: a way through free cells leads outside past no door.</summary>
    private bool IsPorch(int i)
    {
        if (_porches.TryGetValue(i, out bool known))
        {
            return known;
        }

        var doorways = _doorways ??= Doorways();
        bool Free(int at) => Grid.Blocks[at] == 0 && !Grid.Cavity[at] && !Grid.Air[at] && !doorways.Contains(at);
        var seen = new HashSet<int> { i };
        var open = new Queue<int>(seen);
        bool outside = false;
        while (!outside && Free(i) && open.TryDequeue(out int at))
        {
            for (int side = 0; side < 6; side++)
            {
                if (!Next(at, side, out int next))
                {
                    outside |= !ClosedBeyond(side);
                }
                else if (Free(next) && seen.Add(next))
                {
                    outside |= Is(next, Outside);
                    open.Enqueue(next);
                }
            }
        }

        foreach (int cell in seen)
        {
            _porches[cell] = outside;
        }

        return outside;
    }

    /// <summary>The free cells the doors hang in.</summary>
    private HashSet<int> Doorways()
    {
        var cells = new HashSet<int>();
        var doors = _markers.Where(m => RoomFurnisher.IsDoorMarker(m.Type)).Select(m => m.LocalPos);
        foreach (var lane in RoomFurnisher.DoorLanes(Grid.Get, Grid.W, Grid.H, Grid.L, doors))
        {
            foreach (var (x, z) in lane.Gap)
            {
                for (int y = lane.FootY; Grid.In(x, y, z) && Grid.Blocks[Grid.Index(x, y, z)] == 0; y++)
                {
                    cells.Add(Grid.Index(x, y, z));
                }
            }
        }

        return cells;
    }

    /// <summary>Marks the ring round every marker near a region.</summary>
    public void Guard(LookRegion region, IReadOnlyList<SettlementMarker> markers)
    {
        int reach = Math.Max(region.Profile.MarkerRing, region.Profile.EntranceRing) + 1;
        foreach (var m in markers)
        {
            var p = m.LocalPos;
            if (p.X < region.X0 - reach || p.X > region.X1 + reach || p.Z < region.Z0 - reach || p.Z > region.Z1 + reach
                || p.Y < region.Y0 - reach || p.Y > region.Y1 + reach)
            {
                continue;
            }

            bool door = IsWayIn(m.Type);
            int ring = door ? region.Profile.EntranceRing : region.Profile.MarkerRing;
            for (int x = Math.Max(0, p.X - ring); x <= Math.Min(Grid.W - 1, p.X + ring); x++)
                for (int y = Math.Max(0, p.Y - ring); y <= Math.Min(Grid.H - 1, p.Y + ring); y++)
                    for (int z = Math.Max(0, p.Z - ring); z <= Math.Min(Grid.L - 1, p.Z + ring); z++)
                    {
                        State[Grid.Index(x, y, z)] |= door ? DoorGuarded : Guarded;
                    }
        }
    }

    /// <summary>Whether anything of a block shows.</summary>
    public bool LooksOut(int i)
    {
        for (int side = 0; side < 6; side++)
        {
            if (LooksOut(i, side))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsWayIn(string marker) => marker == "entrance" || RoomFurnisher.IsDoorMarker(marker);

    // ---------------------------------------------------------------- the outside

    private void FindBorder()
    {
        var g = Grid;
        for (int x = 0; x < g.W; x++)
            for (int y = 0; y < g.H; y++)
            {
                int line = g.Index(x, y, 0);
                int sides = (y == g.H - 1 ? 1 : 0) | (y == 0 ? 2 : 0) | (x == g.W - 1 ? 4 : 0) | (x == 0 ? 8 : 0);
                if (sides != 0)
                {
                    Array.Fill(_border, (byte)sides, line, g.L);
                }

                _border[line + g.L - 1] |= 16;
                _border[line] |= 32;
            }
    }

    private void FindOutside()
    {
        var g = Grid;
        var free = new bool[_stepX];
        for (int side = 0; side < 6; side++)
        {
            if (!ClosedBeyond(side))
            {
                LookIn(side, free, side == 0 ? OutsideWays : 1); // the sky alone is enough
            }
        }

        for (int i = 0; i < State.Length; i++)
        {
            State[i] = State[i] >= OutsideWays ? Outside : (byte)0;
        }

        for (int x = 0; x < g.W; x++)
            for (int z = 0; z < g.L; z++)
                for (int y = Math.Min(Ground.FloorAt(x, z), g.H) - 1; y >= 0; y--)
                {
                    State[g.Index(x, y, z)] = 0;
                }
    }

    /// <summary>Counts <paramref name="ways"/> for every free cell a straight look in through one side of the box reaches. It goes row by
    /// row in the order the cells lie in memory: across the strides of a giant's box every single step would miss the cache.</summary>
    private void LookIn(int side, bool[] free, int ways)
    {
        var g = Grid;
        if (side is 2 or 3)
        {
            Array.Fill(free, true);
            for (int n = 0; n < g.W; n++)
            {
                Row(g.Index(side == 2 ? g.W - 1 - n : n, 0, 0), free, _stepX, ways);
            }

            return;
        }

        for (int x = 0; x < g.W; x++)
        {
            Array.Fill(free, true, 0, g.L);
            for (int n = 0; n < g.H; n++)
            {
                int line = g.Index(x, side == 0 ? g.H - 1 - n : n, 0);
                if (side < 2)
                {
                    Row(line, free, g.L, ways);
                    continue;
                }

                int step = side == 4 ? -1 : 1;
                for (int i = side == 4 ? line + g.L - 1 : line, k = 0; k < g.L && g.Blocks[i] == 0; k++, i += step)
                {
                    State[i] += (byte)ways;
                }
            }
        }
    }

    /// <summary>One row of cells beside each other, each seen through the cell before it.</summary>
    private void Row(int first, bool[] free, int count, int ways)
    {
        var blocks = Grid.Blocks;
        for (int k = 0; k < count; k++)
        {
            if (free[k])
            {
                if (blocks[first + k] == 0)
                {
                    State[first + k] += (byte)ways;
                }
                else
                {
                    free[k] = false;
                }
            }
        }
    }
    private void FindWalls()
    {
        var blocks = Grid.Blocks;
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != 0 && Blocks.Is(blocks[i], LookBlocks.Full))
            {
                State[i] = Full;
            }
        }

        foreach (var shape in Grid.Shapes)
        {
            if (Grid.Blocks[shape.Key] != 0 && shape.Value != 0)
            {
                State[shape.Key] = ShapeCode.IsCube(shape.Value) ? State[shape.Key] : Shaped;
            }
        }
    }
}

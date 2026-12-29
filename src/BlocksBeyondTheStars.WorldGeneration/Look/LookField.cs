// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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

    /// <summary>Listed in <see cref="VoxelGrid.Shapes"/>, be it as a cube: the block has been formed already.</summary>
    public const byte Formed = 64;

    /// <summary>A free cell this many straight ways out of the box lies outside.</summary>
    private const int OutsideWays = 3;

    /// <summary>A closed void of at most this many cells is a hollow of the roof, no room.</summary>
    private const int LargestHollow = 160;

    // What is known of a free cell, found out once and only where a block asks for it.
    private const byte HollowKnown = 1, Hollows = 2, PorchKnown = 4, Porch = 8, Seen = 16, Doorway = 32;

    private readonly List<int> _seen = new();
    private readonly Stack<int> _open = new();
    private byte[]? _air;
    private bool _doorsKnown;
    private int[]? _slabs;
    private readonly HashSet<int> _markerCells = new();
    private readonly int _stepX;
    private readonly byte[] _border; // the sides of a cell that lie on the box

    public LookField(VoxelGrid grid, in LookGround ground, GameContent content, IReadOnlyList<SettlementMarker> markers, int joints = 0)
    {
        Grid = grid;
        Ground = ground;
        Content = content;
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
            if (RoomFurnisher.IsDoorMarker(m.Type))
            {
                Doors.Add(m);
            }

            if (grid.In(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z))
            {
                _markerCells.Add(grid.Index(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z));
            }
        }

        FindBorder();
        FindOutside();
        FindForms();
    }

    public VoxelGrid Grid { get; }

    public LookGround Ground { get; }

    public GameContent Content { get; }

    public LookBlocks Blocks { get; }

    /// <summary>The door markers, in the order of all markers.</summary>
    public List<SettlementMarker> Doors { get; } = new();

    /// <summary>The highest row anything stands in; -1 = the box is empty.</summary>
    public int Top { get; private set; } = -1;

    /// <summary>The slabs that lie flat at the bottom of their cell, in index order.</summary>
    public int[] Slabs => _slabs ??= FindSlabs();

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

    public Vector3i CellOf(int i)
    {
        int x = i / _stepX, rest = i - (x * _stepX), y = rest / Grid.L;
        return new Vector3i(x, y, rest - (y * Grid.L));
    }

    public int RowOf(int i) => i / Grid.L % Grid.H;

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

    private byte[] Air => _air ??= new byte[State.Length];

    /// <summary>Whether a free cell belongs to a small void that nothing but full blocks closes and no marker lies in.</summary>
    public bool IsHollow(int i)
    {
        var air = Air;
        if ((air[i] & HollowKnown) != 0)
        {
            return (air[i] & Hollows) != 0;
        }

        _open.Clear();
        _seen.Clear();
        _open.Push(i);
        _seen.Add(i);
        air[i] |= Seen;
        bool closed = Grid.Blocks[i] == 0;
        while (closed && _open.Count > 0)
        {
            int at = _open.Pop();
            closed = !Is(at, Outside) && !_markerCells.Contains(at) && _seen.Count <= LargestHollow;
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
                else if ((air[next] & Seen) == 0)
                {
                    air[next] |= Seen;
                    _seen.Add(next);
                    _open.Push(next);
                }
            }
        }

        return Known(HollowKnown, Hollows, closed);
    }

    /// <summary>Whether a covered free cell is open air and no room: a way through free cells leads outside past no door.</summary>
    private bool IsPorch(int i)
    {
        if (!_doorsKnown)
        {
            _doorsKnown = true;
            FindDoorways();
        }

        var air = Air;
        if ((air[i] & PorchKnown) != 0)
        {
            return (air[i] & Porch) != 0;
        }

        _seen.Clear();
        _seen.Add(i);
        air[i] |= Seen;
        bool outside = false;
        for (int n = 0; !outside && IsFree(i) && n < _seen.Count; n++)
        {
            for (int side = 0; side < 6; side++)
            {
                if (!Next(_seen[n], side, out int next))
                {
                    outside |= !ClosedBeyond(side);
                }
                else if ((air[next] & Seen) == 0 && IsFree(next))
                {
                    air[next] |= Seen;
                    _seen.Add(next);
                    outside |= Is(next, Outside);
                }
            }
        }

        return Known(PorchKnown, Porch, outside);
    }

    private bool IsFree(int i) => Grid.Blocks[i] == 0 && (Air[i] & Doorway) == 0 && !Grid.Cavity[i] && !Grid.Air[i];

    /// <summary>Writes the answer into every cell the search came through.</summary>
    private bool Known(byte known, byte flag, bool answer)
    {
        foreach (int cell in _seen)
        {
            Air[cell] = (byte)((Air[cell] & ~(Seen | flag)) | known | (answer ? flag : 0));
        }

        return answer;
    }

    /// <summary>The free cells the doors hang in.</summary>
    private void FindDoorways()
    {
        foreach (var lane in RoomFurnisher.DoorLanes(Grid.Get, Grid.W, Grid.H, Grid.L, Doors.ConvertAll(m => m.LocalPos)))
        {
            foreach (var (x, z) in lane.Gap)
            {
                for (int y = lane.FootY; Grid.In(x, y, z) && Grid.Blocks[Grid.Index(x, y, z)] == 0; y++)
                {
                    Air[Grid.Index(x, y, z)] |= Doorway;
                }
            }
        }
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

    /// <summary>The sides of a block that look outside; 0 = nothing of it shows.</summary>
    public int Shows(int i)
    {
        int sides = 0;
        for (int side = 0; side < 6; side++)
        {
            sides |= LooksOut(i, side) ? 1 << side : 0;
        }

        return sides;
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

    /// <summary>Marks the full blocks, and the free cells that see the sky or look out of the box in three of the other directions. How far
    /// in the box is free is read off once per line, from both ends; nearly all of a city's box is air over its roofs.</summary>
    private void FindOutside()
    {
        var g = Grid;
        var x = new Ends(g.H * g.L, g.W);
        var y = new Ends(g.W * g.L, g.H);
        var z = new Ends(g.W * g.H, g.L);
        for (int a = 0; a < g.W; a++)
            for (int b = 0; b < g.H; b++)
            {
                var line = new ReadOnlySpan<ushort>(g.Blocks, g.Index(a, b, 0), g.L);
                for (int c = NextBlock(line, 0); c < g.L; c = NextBlock(line, c + 1))
                {
                    x.Take((b * g.L) + c, a);
                    y.Take((a * g.L) + c, b);
                    z.Take((a * g.H) + b, c);
                    Top = Math.Max(Top, b);
                }
            }

        var floors = new int[g.W * g.L];
        int highest = Top;
        for (int n = 0; n < floors.Length; n++)
        {
            floors[n] = Ground.FloorAt(n / g.L, n % g.L);
            highest = Math.Max(highest, floors[n]);
        }

        bool sky = !ClosedBeyond(0);
        for (int a = 0; a < g.W; a++)
            for (int b = 0; b < g.H; b++)
            {
                int first = g.Index(a, b, 0), column = a * g.L;
                if (sky && b > highest)
                {
                    Array.Fill(State, Outside, first, g.L);
                    continue;
                }

                for (int c = 0; c < g.L; c++)
                {
                    ushort block = g.Blocks[first + c];
                    if (block != 0)
                    {
                        State[first + c] = Blocks.Is(block, LookBlocks.Full) ? Full : (byte)0;
                    }
                    else if (b >= floors[column + c] && ((sky && b > y.Last[column + c]) || WaysOut(a, b, c, x, y, z) >= OutsideWays))
                    {
                        State[first + c] = Outside;
                    }
                }
            }
    }

    /// <summary>In how many directions but up a free cell looks straight out of the box.</summary>
    private int WaysOut(int a, int b, int c, in Ends x, in Ends y, in Ends z)
    {
        int inX = (b * Grid.L) + c, inY = (a * Grid.L) + c, inZ = (a * Grid.H) + b;
        return (b < y.First[inY] && !ClosedBeyond(1) ? 1 : 0) + (a > x.Last[inX] && !ClosedBeyond(2) ? 1 : 0) + (a < x.First[inX] && !ClosedBeyond(3) ? 1 : 0)
            + (c > z.Last[inZ] && !ClosedBeyond(4) ? 1 : 0) + (c < z.First[inZ] && !ClosedBeyond(5) ? 1 : 0);
    }

    /// <summary>The next block of a line of cells from <paramref name="at"/> on, or its end. Air is passed four cells at once.</summary>
    public static int NextBlock(ReadOnlySpan<ushort> line, int at)
    {
        var fours = MemoryMarshal.Cast<ushort, ulong>(line);
        while (at < line.Length && line[at] == 0)
        {
            at++;
            while ((at & 3) == 0 && at / 4 < fours.Length && fours[at / 4] == 0)
            {
                at += 4;
            }
        }

        return at;
    }

    private void FindForms()
    {
        foreach (var shape in Grid.Shapes)
        {
            if (Grid.Blocks[shape.Key] != 0 && shape.Value != 0 && !ShapeCode.IsCube(shape.Value))
            {
                State[shape.Key] = Shaped;
            }

            State[shape.Key] |= Formed;
        }
    }

    private int[] FindSlabs()
    {
        var slabs = new List<int>();
        foreach (var shape in Grid.Shapes)
        {
            if (Grid.Blocks[shape.Key] != 0 && ShapeCode.ShapeOf(shape.Value) == (int)BlockShape.Slab && ShapeCode.UpFaceOf(shape.Value) == 0
                && ShapeCode.WithoutCell(ShapeCode.WithoutDesign(shape.Value)) == shape.Value)
            {
                slabs.Add(shape.Key);
            }
        }

        slabs.Sort();
        return slabs.ToArray();
    }

    /// <summary>The first and the last block of every line of cells along one axis.</summary>
    private readonly struct Ends
    {
        public Ends(int lines, int length)
        {
            First = new int[lines];
            Last = new int[lines];
            Array.Fill(First, length);
            Array.Fill(Last, -1);
        }

        public int[] First { get; }

        public int[] Last { get; }

        /// <summary>Takes the next block of a line; they come in order.</summary>
        public void Take(int line, int at)
        {
            if (Last[line] < 0)
            {
                First[line] = at;
            }

            Last[line] = at;
        }
    }
}

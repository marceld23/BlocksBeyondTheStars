// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Broken edges and rubble (#4813). A dice per block would give a wall with teeth, so the form follows from what is left round a block:
/// the end of a wall falls away from the wall, steps of one become one slope, a single block on a wall wears down, and along a thick mass
/// neighbours break together. A flat wall top stays flat. Over a hole the same rules work upside down.
/// </summary>
internal sealed class RuinCutter
{
    private const int Patch = 3;          // this many blocks along each axis break alike
    private const double Own = 0.2;       // the share of blocks that go their own way
    private const double AlongMass = 0.5; // of the share of wall ends: a long edge keeps most of its blocks
    private const int DeepDrop = 8;
    private const byte Breaking = LookBlocks.Material | LookBlocks.Log; // a log that broke may show its rings, an eave may not

    private static readonly int HalfBlock = ShapeCode.Pack(BlockShape.Slab, 0);

    private enum Side : byte
    {
        Shut,
        Open,

        /// <summary>A room that is still closed, water, a pane, a carving: the face there stays whole.</summary>
        Odd,
    }

    private readonly LookField _field;
    private readonly GameContent _content;
    private readonly BitArray _wasSolid;
    private readonly HashSet<int> _clear;
    private readonly RuinClimb? _guard;
    private readonly List<int> _laid;
    private readonly Dictionary<int, bool> _reachesOut = new();
    private readonly Side[] _sides = new Side[6];

    public RuinCutter(LookField field, GameContent content, BitArray wasSolid, HashSet<int> clear, RuinClimb? guard, List<int> laid)
        => (_field, _content, _wasSolid, _clear, _guard, _laid) = (field, content, wasSolid, clear, guard, laid);

    /// <summary>Breaks the edges of one building, within what its profile allows beside the look that is laid already.</summary>
    public int Break(LookRegion region)
    {
        var found = Find(region);
        var chunks = new Dictionary<(int, int, int), int>();
        int room = region.Profile.MaxCells;
        foreach (int i in _laid)
        {
            var p = _field.CellOf(i);
            chunks[ChunkOf(i)] = chunks.GetValueOrDefault(ChunkOf(i)) + 1;
            room -= region.Contains(p.X, p.Y, p.Z) ? 1 : 0;
        }

        int broken = 0;
        foreach (var (i, shape, _) in found.OrderBy(f => f.Roll).ThenBy(f => f.Cell)) // what is over the limit goes evenly
        {
            int inChunk = chunks.GetValueOrDefault(ChunkOf(i));
            if (broken < room && inChunk < region.Profile.MaxPerChunk)
            {
                chunks[ChunkOf(i)] = inChunk + 1;
                _field.Grid.Shapes[i] = shape;
                _laid.Add(i);
                broken++;
            }
        }

        return broken;
    }

    private (int X, int Y, int Z) ChunkOf(int i) => _field.CellOf(i) is var p ? (p.X / 16, p.Y / 16, p.Z / 16) : default;

    /// <summary>Every block of a region that breaks, judged on the ruin as it stands: no block looks at a neighbour already cut here.</summary>
    private List<(int Cell, int Shape, ulong Roll)> Find(LookRegion region)
    {
        var found = new List<(int, int, ulong)>();
        var g = _field.Grid;
        ulong seed = StableHashing.Mixed("look:ruin", region.Seed);
        ulong Roll(int x, int y, int z, ulong salt) => StableHashing.Mix64(seed ^ salt ^ ((ulong)(uint)x << 40) ^ ((ulong)(uint)y << 20) ^ (uint)z);
        for (int x = System.Math.Max(0, region.X0); x <= System.Math.Min(g.W - 1, region.X1); x++)
            for (int y = System.Math.Max(1, region.Y0); y <= System.Math.Min(g.H - 1, region.Y1); y++)
                for (int z = System.Math.Max(0, region.Z0); z <= System.Math.Min(g.L - 1, region.Z1); z++)
                {
                    int i = g.Index(x, y, z);
                    var (dx, dy, dz) = (x - region.X0, y - region.Y0, z - region.Z0);
                    if (!region.Owns(x, z) || !Breakable(i) || region.Mask?.Covers(dx, dy, dz) == true)
                    {
                        continue;
                    }

                    ulong roll = Roll(dx, dy, dz, 0);
                    ulong form = StableHashing.Mix64(roll);
                    bool own = StableHashing.Unit(form) < Own;
                    double chance = StableHashing.Unit(own ? roll : Roll(dx / Patch, dy / Patch, dz / Patch, 1UL << 62));
                    int shape = !_wasSolid[i] ? StableHashing.Unit(roll) < region.Profile.Rubble ? Rubble(i, form) : 0
                        : y > _field.Ground.FloorAt(x, z) + region.Profile.RuinKeepRows ? Edge(i, form, chance, region.Profile.RuinEdges) : 0;
                    if (shape != 0 && KeepsOddFaces(shape) && _guard?.MayLower(i) != false)
                    {
                        found.Add((i, shape, roll));
                    }
                }

        return found;
    }

    /// <summary>A plain block of the building that shows its top or its underside. Leaves its sides in <see cref="_sides"/>.</summary>
    private bool Breakable(int i)
    {
        if (!_field.Is(i, LookField.Full) || !_field.Blocks.Is(_field.Grid.Blocks[i], Breaking) || _field.Grid.Shapes.ContainsKey(i)
            || _field.Grid.Keep[i] || _clear.Contains(i))
        {
            return false;
        }

        for (int side = 0; side < 6; side++)
        {
            _sides[side] = SideOf(i, side);
            if (_sides[side] == Side.Odd && Hangs(i, side))
            {
                return false;
            }
        }

        return _sides[0] == Side.Open || _sides[1] == Side.Open;
    }

    /// <summary>Whether a ladder, a door, a plant or a slim lamp holds on to a side: its wall stays a cube, whichever face it uses.</summary>
    private bool Hangs(int i, int side)
        => _field.Next(i, side, out int next) && _field.Grid.Blocks[next] is var block and not 0
            && _content.BlockById(new BlockId(block)) is { Solid: false, Liquid: false };

    /// <summary>Whether a form leaves every face whole that a closed room, a pane or a lamp lies at: a ramp its foot and its back, any
    /// other form its foot.</summary>
    private bool KeepsOddFaces(int shape)
    {
        var (x, y, z) = BlockShapeFacts.Turn(shape, 0, -1, 0);
        var (bx, by, bz) = BlockShapeFacts.Turn(shape, 0, 0, 1);
        bool ramp = ShapeCode.ShapeOf(shape) == (int)BlockShape.Ramp;
        for (int side = 0; side < 6; side++)
        {
            var d = HullEdgeForms.Sides[side];
            if (_sides[side] == Side.Odd && (d.X, d.Y, d.Z) != (x, y, z) && !(ramp && (d.X, d.Y, d.Z) == (bx, by, bz)))
            {
                return false;
            }
        }

        return true;
    }

    private Side SideOf(int i, int side)
    {
        if (!_field.Next(i, side, out int next))
        {
            return _field.ClosedBeyond(side) ? Side.Shut : Side.Open;
        }

        var g = _field.Grid;
        if (g.Blocks[next] != 0)
        {
            return _field.Blocks.Is(g.Blocks[next], LookBlocks.Full) ? Side.Shut : Side.Odd;
        }

        return _field.UnderFloor(next) ? Side.Shut : !g.Air[next] && !g.Cavity[next] && ReachesOut(next) ? Side.Open : Side.Odd;
    }

    /// <summary>Whether air gets from a free cell to the outside: a room whose roof fell in counts, a room that is still tight does not.</summary>
    private bool ReachesOut(int i)
    {
        if (_field.Is(i, LookField.Outside))
        {
            return true;
        }

        if (_reachesOut.TryGetValue(i, out bool known))
        {
            return known;
        }

        var seen = new HashSet<int> { i };
        var open = new Stack<int>(seen);
        bool found = false;
        while (!found && open.Count > 0)
        {
            int at = open.Pop();
            for (int side = 0; !found && side < 6; side++)
            {
                if (!_field.Next(at, side, out int next))
                {
                    found = !_field.ClosedBeyond(side);
                }
                else if (_field.Grid.Blocks[next] == 0 && !_field.UnderFloor(next) && seen.Add(next))
                {
                    found = _field.Is(next, LookField.Outside) || _reachesOut.GetValueOrDefault(next);
                    open.Push(next);
                }
            }
        }

        foreach (int cell in seen)
        {
            _reachesOut[cell] = found;
        }

        return found;
    }

    // ---------------------------------------------------------------- what is left standing

    /// <summary>The form of a block where something broke away, 0 = it stays. <paramref name="chance"/> is drawn per patch.</summary>
    private int Edge(int i, ulong form, double chance, double share)
    {
        if (chance >= share || !Fresh(i))
        {
            return 0;
        }

        if (_sides[0] == Side.Open && _sides[1] == Side.Open)
        {
            return Stub(i, form, chance < share * AlongMass);
        }

        int flat = _sides[0] == Side.Open ? 0 : 1; // the face it breaks at: its top, or over a hole its underside
        if (flat == 1 && (_guard is not null || !StandsFull(i, 0)))
        {
            return 0;
        }

        var open = Enumerable.Range(2, 4).Where(s => _sides[s] == Side.Open).ToList();
        switch (open.Count)
        {
            case 1:
                return chance < share * AlongMass || Drop(i, open[0], flat) == 1 ? Slope(flat, open[0]) : 0;
            case 2:
                return (open[0] ^ 1) == open[1] ? 0 : Corner(i, flat, open[0], open[1]);
            case 3:
                int low = Enumerable.Range(2, 4).First(s => _sides[s] != Side.Open) ^ 1;
                return flat == 1 || Drop(i, low, flat) == 1 ? Slope(flat, low) : WallEnd(form, low);
            case 4 when flat == 0:
                return Tooth(i, form);
            default:
                return 0;
        }
    }

    /// <summary>Whether something that stood beside, on or under a block broke away.</summary>
    private bool Fresh(int i)
    {
        for (int side = 0; side < 6; side++)
        {
            if (_sides[side] == Side.Open && _field.Next(i, side, out int next) && _wasSolid[next])
            {
                return true;
            }
        }

        return false;
    }

    private bool StandsFull(int i, int side) => _field.Next(i, side, out int next) && _field.Is(next, LookField.Full);

    /// <summary>Whether a block lies on the ground of the world: the row of the floor is free there, and the terrain fills it.</summary>
    private bool OnTheGround(int i)
        => _field.CellOf(i) is var p && _field.Ground.Grounded && p.Y - 1 <= System.Math.Max(0, _field.Ground.FloorAt(p.X, p.Z))
            && _field.Next(i, 1, out int under) && _field.Grid.Blocks[under] == 0;

    /// <summary>How far it goes down beside a block (<paramref name="flat"/> 1: up, over a hole): 1 = the next step of a stair.</summary>
    private int Drop(int i, int side, int flat)
    {
        int drop = 0;
        for (bool inside = _field.Next(i, side, out int at); inside && drop < DeepDrop && _field.Grid.Blocks[at] == 0; inside = _field.Next(at, flat ^ 1, out at))
        {
            drop++;
        }

        return drop;
    }

    private static int Slope(int flat, int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[low]);

    private static int LowSlope(int low) => ShapeCode.WithShape(Slope(0, low), (int)BlockShape.LowRamp);

    /// <summary>The corner of a thick mass. Where one side goes down in steps it follows the stair; the corner of two thin walls stays.</summary>
    private int Corner(int i, int flat, int a, int b)
    {
        if (!_field.Next(i, a ^ 1, out int back) || !_field.Next(back, b ^ 1, out int inner) || !_field.Is(inner, LookField.Full))
        {
            return 0;
        }

        int down = Drop(i, a, flat) - Drop(i, b, flat);
        return down < 0 ? Slope(flat, a) : down > 0 ? Slope(flat, b)
            : HullEdgeForms.OuterCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);
    }

    /// <summary>The end of a wall over a deep gap: mostly a slope, now and then half a block.</summary>
    private static int WallEnd(ulong form, int low)
        => (form & 15) switch { < 10 => Slope(0, low), < 13 => LowSlope(low), _ => HalfBlock };

    /// <summary>A block with nothing over or under it: one that sticks out of a wall tapers away from the wall, the edge of a floor or
    /// roof with a hole in it tapers to the hole in stretches (<paramref name="worn"/>), one that holds on by an edge alone keeps the
    /// faces at that edge.</summary>
    private int Stub(int i, ulong form, bool worn)
    {
        var held = Enumerable.Range(2, 4).Where(s => _sides[s] != Side.Open).ToList();
        if (held.Count > 0)
        {
            var open = Enumerable.Range(2, 4).Except(held).ToList();
            return held.Count == 1 ? Slope(_guard is null ? (int)(form & 1) : 0, held[0] ^ 1)
                : !worn || open.Count == 0 || held[0] == (held[^1] ^ 1) ? 0
                : open.Count == 1 ? Slope(0, open[0]) : Corner(i, 0, open[0], open[1]);
        }

        int below = AcrossAnEdge(i, 1), above = AcrossAnEdge(i, 0);
        if (below >= 0 && above == (below ^ 1)) // a link of a slanting chain (a rib): one bar from the block below to the one above
        {
            return _guard is null && (form & 1) == 0 ? Slope(1, above) : Slope(0, below);
        }

        return below >= 0 ? Slope(0, below ^ 1) : above >= 0 && _guard is null ? Slope(1, above ^ 1) : 0;
    }

    /// <summary>The side on which a block lies one row up (<paramref name="flat"/> 0) or down (1), touching along an edge; -1 = none.</summary>
    private int AcrossAnEdge(int i, int flat)
    {
        for (int side = 2; side < 6; side++)
        {
            if (_field.Next(i, side, out int beside) && StandsFull(beside, flat))
            {
                return side;
            }
        }

        return -1;
    }

    /// <summary>One block alone on a wall leans to where the wall goes on; the head of a pillar wears down to any side.</summary>
    private int Tooth(int i, ulong form)
    {
        int low = 2 + (int)(form >> 8 & 3);
        bool onWall = false;
        for (int n = 0; n < 4 && !onWall; n++)
        {
            int side = 2 + (((int)(form >> 8 & 3) + n) % 4);
            onWall = Drop(i, side, 0) == 1;
            low = onWall ? side : low;
        }

        return (form & 15) switch
        {
            < 7 => Slope(0, low),
            < 11 => LowSlope(low),
            < 14 => HalfBlock,
            _ => onWall ? LowSlope(low) : 0,
        };
    }

    // ---------------------------------------------------------------- what fell

    /// <summary>A fallen block: against a wall it slopes down from the wall, in a heap from its neighbour, alone it is a smaller piece.</summary>
    private int Rubble(int i, ulong form)
    {
        if (_sides[0] != Side.Open || !(StandsFull(i, 1) || OnTheGround(i)))
        {
            return 0;
        }

        int back = -1;
        bool wall = false;
        for (int n = 0; n < 4; n++)
        {
            int side = 2 + (((int)(form >> 8 & 3) + n) % 4);
            if (_sides[side] == Side.Shut && StandsFull(i, side) && (_sides[side ^ 1] == Side.Open) && !wall)
            {
                back = side;
                wall = _field.Next(i, side, out int beside) && _field.Next(beside, 0, out int over) && _field.Grid.Blocks[over] != 0;
            }
        }

        if (back >= 0)
        {
            return (form & 7) switch { < 4 => Slope(0, back ^ 1), < 7 => LowSlope(back ^ 1), _ => HalfBlock };
        }

        int yaw = (int)(form >> 12 & 3);
        return ShapeCode.Pack((form & 7) switch { < 3 => BlockShape.QuarterCube, < 6 => BlockShape.Slab, _ => BlockShape.LowRamp }, yaw);
    }
}

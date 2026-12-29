// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4766: the trim of a giant ship (<see cref="StructureTemplate.HullTrim"/>), found by rule because nobody can place ten thousand
/// slopes by hand. The plan is made from the INTACT ship and laid over the finished ship as the very last step, so the rooms, the
/// ruin, the markers and every random draw come out exactly as without it.
/// <list type="bullet">
/// <item><b>Outside only.</b> A free cell is outside when it looks out of the ship's box in at least three of the six directions.
/// A block becomes a slope only when every side that does not look outside touches a full block, so no room, corridor or hangar
/// ever sees one, and the ways in keep a clear ring (<see cref="ClearOfDoors"/>).</item>
/// <item><b>Forms.</b> A plating block with two open sides that meet is a ramp; where edges meet it is the outer or the inner
/// corner. Block, dye and glow stay. A roof or belly edge is cut only where the cut goes on calmly (<see cref="LongRun"/>): on the
/// steps of a tight curve every single one would stand there as a tooth, so those keep a flat top and only their upright edges are
/// cut.</item>
/// <item><b>Small parts.</b> A few hundred vents, pipes and antennas on wide flat plates, the same on both sides of the ship, and
/// red running lights that only a flying ship shows (<see cref="Lay"/>).</item>
/// </list>
/// A wreck in a world from before this keeps its plain hull: the server marks the wrecks it builds with a trim (see
/// docs/developer/GIANT_SHIPS.md). Pure and deterministic.
/// </summary>
public sealed class GiantShipTrim
{
    /// <summary>A free cell this many straight ways out of the box lies outside the hull.</summary>
    private const int OutsideWays = 3;

    /// <summary>How far round an entrance or a doorway the hull stays plain.</summary>
    private const int ClearOfDoors = 3;

    /// <summary>A roof or belly edge of this many cells is cut whatever lies at its ends.</summary>
    private const int LongRun = 8;

    /// <summary>A shorter edge needs this many cells, and at both ends a corner to another such edge or a wall. The same number
    /// makes an upright edge worth cutting.</summary>
    private const int ShortRun = 3;

    /// <summary>About this many plates get a small part.</summary>
    private const int PartGoal = 200;

    /// <summary>What a slope may be made of: plating, glass and the squid's crystal. Never a lamp, a nozzle, a machine or a door.</summary>
    private static readonly string[] SlopeBlocks =
    {
        "iron_wall", "iron_block", "aluminium_block", "titanium_block", "tungsten_block", "metal_panel", "steel_wall", "steel_floor",
        "insulated_wall", "glass", "glass_clear", "crystal",
    };

    private readonly List<Form> _forms = new();
    private readonly List<Fitting> _parts = new();
    private readonly VoxelGrid _hull;
    private readonly bool[] _outside;
    private readonly byte[] _open; // the open sides of every plating block that could take a form (0 = none)
    private readonly HashSet<ushort> _slopes = new();
    private readonly HashSet<ushort> _glass = new();
    private readonly HashSet<int> _doors = new();
    private readonly int _firstRow;

    private GiantShipTrim(VoxelGrid hull, IEnumerable<SettlementMarker> markers, GameContent content, int firstRow)
    {
        _hull = hull;
        _firstRow = firstRow;
        foreach (string key in SlopeBlocks)
        {
            if (content.GetBlock(key) is { } def)
            {
                _slopes.Add(def.NumericId.Value);
                if (key.StartsWith("glass", StringComparison.Ordinal))
                {
                    _glass.Add(def.NumericId.Value);
                }
            }
        }

        _outside = OutsideCells(hull);
        _open = new byte[hull.Blocks.Length];
        KeepDoorsClear(markers);
    }

    /// <summary>A hull cell that gets a form: its intact block and the sides (bit = index in <see cref="HullEdgeForms.Sides"/>) that
    /// must still be free or, where the bit is clear, still stand.</summary>
    private readonly struct Form
    {
        public Form(int index, ushort block, int shape, int open) => (Index, Block, Shape, Open) = (index, block, shape, open);

        public int Index { get; }

        public ushort Block { get; }

        public int Shape { get; }

        public int Open { get; }
    }

    private readonly struct Fitting
    {
        public Fitting(int index, int support, ushort block, int tint, int shape, bool lamp)
            => (Index, Support, Block, Tint, Shape, Lamp) = (index, support, block, tint, shape, lamp);

        public int Index { get; }

        public int Support { get; }

        public ushort Block { get; }

        public int Tint { get; }

        public int Shape { get; }

        public bool Lamp { get; }
    }

    /// <summary>How many hull cells get a form, and how many small parts there are (lights included).</summary>
    public (int Forms, int Parts) Size => (_forms.Count, _parts.Count);

    /// <summary>The cells of the small parts (index as in <see cref="GiantSpaceLayout.Index"/>).</summary>
    internal IEnumerable<int> PartCells()
    {
        foreach (var p in _parts)
        {
            yield return p.Index;
        }
    }

    /// <summary>The trim of <paramref name="t"/>, read from its intact cells; null for a ship without
    /// <see cref="StructureTemplate.HullTrim"/>. Rows below <paramref name="firstRow"/> stay plain (a wreck's buried keel).
    /// <paramref name="turns"/>: how the ship lies in <paramref name="hull"/>, for the axis its two halves mirror on.</summary>
    internal static GiantShipTrim? Plan(StructureTemplate t, VoxelGrid hull, IEnumerable<SettlementMarker> markers, GameContent content,
        int turns = 0, int firstRow = 0)
    {
        if (!t.HullTrim)
        {
            return null;
        }

        var trim = new GiantShipTrim(hull, markers, content, firstRow);
        trim.FindForms();
        if (!GiantShipGenerator.IsAlien(t))
        {
            trim.FindParts(content, acrossZ: (turns & 1) == 1); // a crystal ship has no pipes
        }

        return trim;
    }

    /// <summary>
    /// Lays the trim over a finished ship of the same box. A form goes only where the block is still the intact one, has no form
    /// yet, and everything that stood beside it still stands; a small part only on a free cell whose plate is still there.
    /// <paramref name="lights"/>: the running lights too (a wreck has no power).
    /// </summary>
    public void Lay(ushort[] blocks, Dictionary<int, (int Tint, int Glow)> mods, Dictionary<int, int> shapes, bool lights)
    {
        foreach (var f in _forms)
        {
            if (blocks[f.Index] == f.Block && !shapes.ContainsKey(f.Index) && SidesStand(blocks, f))
            {
                shapes[f.Index] = f.Shape;
            }
        }

        foreach (var p in _parts)
        {
            if ((lights || !p.Lamp) && blocks[p.Index] == 0 && blocks[p.Support] != 0 && !shapes.ContainsKey(p.Support))
            {
                blocks[p.Index] = p.Block;
                shapes[p.Index] = p.Shape;
                if (p.Tint != 0)
                {
                    mods[p.Index] = (p.Tint, 0);
                }
            }
        }
    }

    private bool SidesStand(ushort[] blocks, Form f)
    {
        for (int side = 0; side < 6; side++)
        {
            if ((f.Open & (1 << side)) == 0 && blocks[f.Index + Step(side)] == 0)
            {
                return false;
            }
        }

        return true;
    }

    // ---------------------------------------------------------------- the outside

    /// <summary>Which free cells look out of the box in at least <see cref="OutsideWays"/> of the six directions: one sweep per
    /// direction, each line until its first block.</summary>
    private static bool[] OutsideCells(VoxelGrid g)
    {
        var ways = new byte[g.Blocks.Length];
        int stepX = g.H * g.L, stepY = g.L;
        for (int x = 0; x < g.W; x++)
            for (int z = 0; z < g.L; z++)
            {
                Sweep(g, ways, g.Index(x, 0, z), stepY, g.H);
            }

        for (int y = 0; y < g.H; y++)
        {
            for (int z = 0; z < g.L; z++)
            {
                Sweep(g, ways, g.Index(0, y, z), stepX, g.W);
            }

            for (int x = 0; x < g.W; x++)
            {
                Sweep(g, ways, g.Index(x, y, 0), 1, g.L);
            }
        }

        var outside = new bool[ways.Length];
        for (int i = 0; i < ways.Length; i++)
        {
            outside[i] = ways[i] >= OutsideWays;
        }

        return outside;
    }

    private static void Sweep(VoxelGrid g, byte[] ways, int first, int step, int count)
    {
        int last = first + (step * (count - 1));
        for (int i = first, n = 0; n < count && g.Blocks[i] == 0; n++, i += step)
        {
            ways[i]++;
        }

        for (int i = last, n = 0; n < count && g.Blocks[i] == 0; n++, i -= step)
        {
            ways[i]++;
        }
    }

    private void KeepDoorsClear(IEnumerable<SettlementMarker> markers)
    {
        foreach (var m in markers)
        {
            if (m.Type is not (GiantShipRules.EntranceMarker or GiantShipGenerator.DoorMarker))
            {
                continue;
            }

            for (int x = -ClearOfDoors; x <= ClearOfDoors; x++)
                for (int y = -ClearOfDoors; y <= ClearOfDoors; y++)
                    for (int z = -ClearOfDoors; z <= ClearOfDoors; z++)
                    {
                        if (_hull.In(m.LocalPos.X + x, m.LocalPos.Y + y, m.LocalPos.Z + z))
                        {
                            _doors.Add(_hull.Index(m.LocalPos.X + x, m.LocalPos.Y + y, m.LocalPos.Z + z));
                        }
                    }
        }
    }

    // ---------------------------------------------------------------- the forms

    private void FindForms()
    {
        for (int i = 0; i < _open.Length; i++)
        {
            if (_slopes.Contains(_hull.Blocks[i]) && !_hull.Shapes.ContainsKey(i) && !_doors.Contains(i))
            {
                _open[i] = OpenSides(i);
            }
        }

        for (int i = 0; i < _open.Length; i++)
        {
            if (_open[i] != 0 && ShapeFor(i) is var shape && shape != 0)
            {
                _forms.Add(new Form(i, _hull.Blocks[i], shape, _open[i]));
            }
        }
    }

    /// <summary>The sides of a block that look outside, or 0 when one of the others is not a full block.</summary>
    private byte OpenSides(int i)
    {
        int x = i / (_hull.H * _hull.L), y = i / _hull.L % _hull.H, z = i % _hull.L;
        if (y < _firstRow)
        {
            return 0;
        }

        int open = 0;
        for (int side = 0; side < 6; side++)
        {
            var d = HullEdgeForms.Sides[side];
            if (!_hull.In(x + d.X, y + d.Y, z + d.Z))
            {
                open |= 1 << side;
                continue;
            }

            int next = i + Step(side);
            if (_outside[next])
            {
                open |= 1 << side;
            }
            else if (_hull.Blocks[next] == 0 || (_hull.Shapes.TryGetValue(next, out int shape) && !ShapeCode.IsCube(shape)))
            {
                return 0;
            }
        }

        return (byte)open;
    }

    private int ShapeFor(int i)
    {
        var sides = SidesOf(_open[i]); // up or down comes first
        switch (sides.Count)
        {
            case 1:
                return InnerCornerFor(i, sides[0]);
            case 2 when !Opposite(sides[0], sides[1]):
                return Calm(i, sides[0], sides[1]) ? HullEdgeForms.Slope(HullEdgeForms.Sides[sides[0]], HullEdgeForms.Sides[sides[1]]) : 0;
            case 3 when !Opposite(sides[0], sides[1]) && !Opposite(sides[1], sides[2]) && !Opposite(sides[0], sides[2]):
                return OuterCornerFor(i, sides[0], sides[1], sides[2]);
            default:
                return 0;
        }
    }

    /// <summary>Three open sides: up or down (<paramref name="flat"/>), and two of the wall. Where two calm edges meet, or a calm edge
    /// steps in by one cell and goes on, they run into the outer corner. Else the upright edge goes on to the top, so the steps of
    /// a curve end flat. A block that stands alone keeps its cube.</summary>
    private int OuterCornerFor(int i, int flat, int a, int b)
    {
        bool calmA = Calm(i, flat, a), calmB = Calm(i, flat, b), upright = Calm(i, a, b);
        if ((calmA && calmB) || (calmA && (!upright || StepsIn(i, flat, a, b))) || (calmB && (!upright || StepsIn(i, flat, b, a))))
        {
            return HullEdgeForms.OuterCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);
        }

        return upright ? HullEdgeForms.Slope(HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]) : 0;
    }

    /// <summary>Whether the edge toward <paramref name="a"/> that ends here at <paramref name="b"/> goes on one cell further in.</summary>
    private bool StepsIn(int i, int flat, int a, int b)
        => _open[i + Step(Back(a))] == 1 << flat && Calm(i + Step(Back(a)) + Step(b), flat, a);

    /// <summary>One open side, and the edges of two neighbours meet here round a corner that turns inward; or a calm edge steps in
    /// here (<see cref="StepsIn"/>) and the corner fills the notch.</summary>
    private int InnerCornerFor(int i, int flat)
    {
        for (int a = 0; a < 6; a++)
            for (int b = 0; b < 6; b++)
            {
                if (a / 2 == flat / 2 || b / 2 == flat / 2 || Opposite(a, b))
                {
                    continue;
                }

                int atA = i + Step(a), atB = i + Step(b);
                bool turns = a < b && IsEdge(atA, flat, b) && IsEdge(atB, flat, a) && Calm(atA, flat, b) && Calm(atB, flat, a);
                bool steps = flat < 2 && _open[atA] == (Bits(flat, a) | (1 << b)) && Calm(atA, flat, a) && Calm(atB, flat, a);
                if (turns || steps)
                {
                    return HullEdgeForms.InnerCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);
                }
            }

        return 0;
    }

    /// <summary>Whether a block is an edge whose open sides are exactly these two.</summary>
    private bool IsEdge(int i, int openA, int openB) => _open[i] == Bits(openA, openB);

    private static int Bits(int a, int b) => (1 << a) | (1 << b);

    // ---------------------------------------------------------------- which edges are cut

    /// <summary>Whether the edge between the open sides <paramref name="p"/> and <paramref name="q"/> of a block is worth a cut.
    /// A side that is up or down comes first (<see cref="SidesOf"/>).</summary>
    private bool Calm(int i, int p, int q)
    {
        int edge = Bits(p, q);
        if ((_open[i] & edge) != edge)
        {
            return false;
        }

        if (p >= 2 && q >= 2)
        {
            return Run(i, p, q) >= ShortRun || IsStep(i, p, q, edge) || IsStep(i, q, p, edge);
        }

        var (flat, wall) = p < 2 ? (p, q) : (q, p);
        int along = AlongOf(p, q);
        var (ahead, behind) = (Reach(i, along, edge), Reach(i, Back(along), edge));
        int cells = ahead + behind + 1;
        return cells >= LongRun || (cells >= ShortRun && EndCloses(i + (ahead * Step(along)), along, flat, wall)
            && EndCloses(i + (behind * Step(Back(along))), Back(along), flat, wall));
    }

    /// <summary>Whether the upright edge of a block goes on at the next step of a curve: up to <see cref="ShortRun"/> cells in, and
    /// one cell out toward <paramref name="q"/>.</summary>
    private bool IsStep(int i, int p, int q, int edge)
    {
        for (int cells = 0; cells < ShortRun && (_open[i] & (1 << Back(p))) == 0; cells++)
        {
            i += Step(Back(p));
            if (_open[i] == 0)
            {
                return false;
            }

            if ((_open[i] & (1 << q)) == 0)
            {
                return (_open[i + Step(q)] & edge) == edge;
            }
        }

        return false;
    }

    /// <summary>A short roof or belly edge ends well at a wall, and at a corner whose other edge is long enough too.</summary>
    private bool EndCloses(int end, int along, int flat, int wall)
    {
        if ((_open[end] & (1 << along)) != 0)
        {
            return Run(end, flat, along) >= ShortRun;
        }

        int next = end + Step(along);
        if (_open[next] != 1 << flat)
        {
            return true;
        }

        int beside = next + Step(wall), edge = Bits(flat, Back(along));
        return (_open[beside] & edge) != edge || Run(beside, flat, Back(along)) >= ShortRun;
    }

    /// <summary>How many cells long the edge is that a block belongs to, counted up to <see cref="LongRun"/> each way.</summary>
    private int Run(int i, int p, int q)
    {
        int along = AlongOf(p, q);
        return Reach(i, along, Bits(p, q)) + Reach(i, Back(along), Bits(p, q)) + 1;
    }

    /// <summary>How far an edge goes on from a block. Out of the box counts as open, so no step leaves it.</summary>
    private int Reach(int i, int along, int edge)
    {
        int cells = 0, step = Step(along);
        while (cells < LongRun && (_open[i] & (1 << along)) == 0 && (_open[i + step] & edge) == edge)
        {
            i += step;
            cells++;
        }

        return cells;
    }

    /// <summary>One of the two sides an edge between <paramref name="p"/> and <paramref name="q"/> runs toward.</summary>
    private static int AlongOf(int p, int q) => (3 - (p / 2) - (q / 2)) * 2;

    private static List<int> SidesOf(byte open)
    {
        var sides = new List<int>(3);
        for (int side = 0; side < 6; side++)
        {
            if ((open & (1 << side)) != 0)
            {
                sides.Add(side);
            }
        }

        return sides;
    }

    private static bool Opposite(int a, int b) => a / 2 == b / 2;

    private static int Back(int side) => side ^ 1;

    private int Step(int side)
    {
        var d = HullEdgeForms.Sides[side];
        return (((d.X * _hull.H) + d.Y) * _hull.L) + d.Z;
    }

    // ---------------------------------------------------------------- the small parts

    private void FindParts(GameContent content, bool acrossZ)
    {
        ushort plate = content.GetBlock("iron_wall")?.NumericId.Value ?? 0, light = content.GetBlock("light_red")?.NumericId.Value ?? 0;
        var formed = new HashSet<int>();
        foreach (var f in _forms)
        {
            formed.Add(f.Index);
        }

        var spots = new SortedDictionary<int, int>(); // free cell -> the side its part looks to
        for (int i = 0; i < _outside.Length; i++)
        {
            for (int side = 0; plate != 0 && side < 6 && _outside[i] && !_doors.Contains(i); side++)
            {
                if (side != 1 && FlatPlate(i, side, formed)) // nothing hangs from a belly
                {
                    spots[i] = side;
                    break;
                }
            }
        }

        int oneIn = Math.Max(24, spots.Count / PartGoal);
        var taken = new HashSet<int>();
        foreach (var spot in spots)
        {
            uint roll = Roll(spot.Key, spot.Value, acrossZ);
            if (roll % (uint)oneIn == 0 && taken.Add(spot.Key))
            {
                AddPart(spot.Key, spot.Value, (roll / (uint)oneIn) % 8, spots, taken, acrossZ, (plate, light));
            }
        }
    }

    /// <summary>A free cell over the middle of a flat plate three by three, with nothing in front of any of the nine.</summary>
    private bool FlatPlate(int i, int side, HashSet<int> formed)
    {
        var d = HullEdgeForms.Sides[side];
        var (u, v) = d.X != 0 ? (new Vector3i(0, 1, 0), new Vector3i(0, 0, 1)) : d.Y != 0 ? (new Vector3i(1, 0, 0), new Vector3i(0, 0, 1))
            : (new Vector3i(1, 0, 0), new Vector3i(0, 1, 0));
        var p = CellOf(i);
        for (int a = -1; a <= 1; a++)
            for (int b = -1; b <= 1; b++)
            {
                var c = new Vector3i(p.X + (a * u.X) + (b * v.X), p.Y + (a * u.Y) + (b * v.Y), p.Z + (a * u.Z) + (b * v.Z));
                if (!_hull.In(c.X, c.Y, c.Z) || !_outside[_hull.Index(c.X, c.Y, c.Z)] || !_hull.In(c.X - d.X, c.Y - d.Y, c.Z - d.Z)
                    || c.Y - 1 <= _firstRow)
                {
                    return false;
                }

                int under = _hull.Index(c.X - d.X, c.Y - d.Y, c.Z - d.Z);
                ushort block = _hull.Blocks[under];
                if (!_slopes.Contains(block) || _glass.Contains(block) || _hull.Shapes.ContainsKey(under) || formed.Contains(under))
                {
                    return false;
                }
            }

        return true;
    }

    /// <summary>The same number for a cell and its mirror image, so the two halves of the ship carry the same parts.</summary>
    private uint Roll(int i, int side, bool acrossZ)
    {
        var p = CellOf(i);
        int across = acrossZ ? Math.Min(p.Z, _hull.L - 1 - p.Z) : Math.Min(p.X, _hull.W - 1 - p.X);
        int along = acrossZ ? p.X : p.Z;
        int face = Opposite(side, acrossZ ? 4 : 2) ? 2 : side;
        return (uint)(StableHashing.Mix64(((ulong)(uint)across << 40) ^ ((ulong)(uint)p.Y << 20) ^ (uint)along ^ ((ulong)(uint)face << 60)) >> 16);
    }

    private void AddPart(int i, int side, uint kind, SortedDictionary<int, int> spots, HashSet<int> taken, bool acrossZ, (ushort Plate, ushort Light) of)
    {
        int support = i + Step(Back(side)), tint = _hull.Mods.TryGetValue(support, out var m) ? m.Tint : 0;
        if (kind <= 2)
        {
            _parts.Add(new Fitting(i, support, of.Plate, tint, ShapeCode.Pack(BlockShape.HullVent, 0, side), false));
            return;
        }

        if (kind == 3 && side == 0)
        {
            _parts.Add(new Fitting(i, support, of.Plate, tint, ShapeCode.Pack(BlockShape.Antenna, 0, side), false));
            return;
        }

        if (kind == 4)
        {
            if (of.Light != 0)
            {
                _parts.Add(new Fitting(i, support, of.Light, 0, ShapeCode.Pack(BlockShape.RunningLight, 0, side), true));
            }

            return;
        }

        // A pipe of two cells along the ship. No longer: the far picture of a wreck takes three blocks for a piece of hull.
        int step = Step(acrossZ ? 2 : 4), shape = ShapeCode.Pack(BlockShape.PipeRun, PipeYaw(side, acrossZ), side);
        for (int n = 0, c = i; n < 2 && spots.TryGetValue(c, out int s) && s == side && (n == 0 || taken.Add(c)); n++, c += step)
        {
            _parts.Add(new Fitting(c, c + Step(Back(side)), of.Plate, tint, shape, false));
        }
    }

    /// <summary>The turn that lays a pipe along the ship. A pipe runs along its cell's own X; on a bow or stern plate it stays
    /// as it is.</summary>
    private static int PipeYaw(int side, bool acrossZ)
    {
        var along = HullEdgeForms.Sides[acrossZ ? 2 : 4];
        for (int yaw = 0; yaw < 2; yaw++)
        {
            var (x, y, z) = BlockShapeFacts.Turn(ShapeCode.Pack(BlockShape.PipeRun, yaw, side), 1, 0, 0);
            if ((x * along.X) + (y * along.Y) + (z * along.Z) != 0)
            {
                return yaw;
            }
        }

        return 0;
    }

    private Vector3i CellOf(int i) => new(i / (_hull.H * _hull.L), i / _hull.L % _hull.H, i % _hull.L);
}

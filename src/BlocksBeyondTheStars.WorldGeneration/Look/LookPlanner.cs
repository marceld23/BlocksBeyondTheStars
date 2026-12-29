// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Finds the look of one building of a grid (<see cref="StructureLook"/>): which cells may be touched here, the rules in the
/// other parts.</summary>
internal sealed partial class LookPlanner
{
    private const int Up = 0;
    private const int Down = 1;

    private readonly LookField _f;
    private readonly VoxelGrid _g;
    private readonly LookRegion _region;
    private readonly LookProfile _p;
    private readonly ushort[] _extra;
    private readonly ushort[] _never;
    private readonly List<int> _blocks = new(); // the region's blocks that show, in index order
    private readonly List<int> _shows = new();  // the sides each of them looks outside with
    private readonly List<int> _edges = new();  // those that may take a cut
    private readonly Dictionary<int, LookCell> _cells = new();
    private int _group;

    public LookPlanner(LookField field, LookRegion region, IReadOnlyList<SettlementMarker> markers)
    {
        _f = field;
        _g = field.Grid;
        _region = region;
        _p = region.Profile;
        _extra = Ids(_p.ExtraBlocks);
        _never = Ids(_p.NeverBlocks);
        _f.Guard(region, markers);
    }

    /// <summary>Whether a block may be cut at all, for the proof that a square corner between two slopes had to stay.</summary>
    internal bool MayCut(int i) => MayBeCut(i) && Allowed(i, _p.KeepRows) && _f.Sides(i, _p.HollowRoofs, out _, out _, porches: true);

    public IEnumerable<LookCell> Find()
    {
        if (!_p.IsEmpty)
        {
            FindBlocks();
            FindWallForms();
            FindFills();
            FindEdges();
            FindAdditions();
            Clear();
        }

        LayHandList();
        foreach (int i in _cells.Keys)
        {
            _f.State[i] |= LookField.Taken;
        }

        return _cells.Values;
    }

    private ushort[] Ids(IReadOnlyList<string> keys)
    {
        var ids = new List<ushort>();
        foreach (string key in keys)
        {
            if (_f.Content.GetBlock(key) is { } def)
            {
                ids.Add(def.NumericId.Value);
            }
        }

        return ids.ToArray();
    }

    /// <summary>A profile names two or three blocks at most, and this is asked for every block of a building.</summary>
    private static bool Has(ushort[] ids, ushort block)
    {
        foreach (ushort id in ids)
        {
            if (id == block)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------- what may be touched

    /// <summary>Whether a block's material may take a form.</summary>
    private bool Material(ushort block) => (_f.Blocks.Is(block, LookBlocks.Material) || Has(_extra, block)) && !Has(_never, block);

    /// <summary>A plain cube of a material that may take a form.</summary>
    private bool PlainCube(int i) => _f.Is(i, LookField.Full) && !_f.Is(i, LookField.Formed) && Material(_g.Blocks[i]);

    /// <summary>Whether the place allows a form at all: high enough, away from markers, not kept, not masked.</summary>
    private bool Allowed(int i, int keepRows, bool nearDoors = false)
    {
        const byte Barred = LookField.Guarded | LookField.Taken, OffDoors = Barred | LookField.DoorGuarded;
        if (_f.Is(i, nearDoors ? Barred : OffDoors) || _g.Keep[i])
        {
            return false;
        }

        var p = _f.CellOf(i);
        return (!_f.Ground.Grounded || p.Y > _f.Ground.FloorAt(p.X, p.Z) + keepRows) && !Masked(p.X, p.Y, p.Z);
    }

    private bool Masked(int x, int y, int z) => _region.Mask?.Covers(x - _region.X0, y - _region.Y0, z - _region.Z0) == true;

    /// <summary>
    /// Whether the look may add a cell: free, outside, in a column the building owns, no water or air pocket, and nothing beside it but
    /// plain walls — never beside a door, a lamp on a wall, a ladder, a pane. A plate on a wall may stand one cell out of the region.
    /// </summary>
    private bool FreeSpot(int i, int keepRows, bool nearDoors = false)
    {
        if (!_f.Is(i, LookField.Outside) || _g.Cavity[i] || _g.Air[i] || _cells.ContainsKey(i) || !Allowed(i, keepRows, nearDoors))
        {
            return false;
        }

        var p = _f.CellOf(i);
        if (!_f.Ground.Owns(p.X, p.Z) || !_region.Reaches(p.X, p.Y, p.Z))
        {
            return false;
        }

        for (int side = 0; side < 6; side++)
        {
            if (_f.Next(i, side, out int next) && _g.Blocks[next] != 0 && !_f.Is(next, LookField.Full))
            {
                return false;
            }
        }

        return true;
    }

    private void FindBlocks()
    {
        int z0 = System.Math.Max(0, _region.Z0), length = System.Math.Min(_g.L - 1, _region.Z1) - z0 + 1;
        for (int x = System.Math.Max(0, _region.X0); length > 0 && x <= System.Math.Min(_g.W - 1, _region.X1); x++)
            for (int y = System.Math.Max(0, _region.Y0); y <= System.Math.Min(_f.Top, _region.Y1); y++)
            {
                int first = _g.Index(x, y, z0);
                var line = new System.ReadOnlySpan<ushort>(_g.Blocks, first, length);
                for (int c = LookField.NextBlock(line, 0); c < length; c = LookField.NextBlock(line, c + 1))
                {
                    if (_region.Owns(x, z0 + c))
                    {
                        FindBlock(first + c);
                    }
                }
            }
    }

    private void FindBlock(int i)
    {
        int shows = _f.Shows(i);
        if (shows != 0)
        {
            _blocks.Add(i);
            _shows.Add(shows);
        }

        if (Has(_extra, _g.Blocks[i]) && !_f.Is(i, LookField.Formed)) // it is this building's wall, so it closes a side
        {
            _f.State[i] |= LookField.Full;
        }
    }

    private void Clear()
    {
        foreach (int i in _edges)
        {
            _f.Open[i] = _f.Hollow[i] = _f.Cut[i] = 0;
        }
    }

    // ---------------------------------------------------------------- the output

    private void Add(int i, LookKind kind, int group, int shape, ushort block = 0, int source = -1)
        => _cells[i] = new LookCell(i, kind, group, _g.Blocks[i], block != 0 ? block : _g.Blocks[i], shape, _f.Standing(i))
        {
            ExpectShape = _g.Shapes.TryGetValue(i, out int form) ? form : 0,
            Source = source,
        };

    private static int Bits(int a, int b) => (1 << a) | (1 << b);

    /// <summary>One of the two sides an edge between <paramref name="p"/> and <paramref name="q"/> runs toward.</summary>
    private static int AlongOf(int p, int q) => (3 - (p / 2) - (q / 2)) * 2;

    /// <summary>The cells the template's own list sets, over whatever a rule found there.</summary>
    private void LayHandList()
    {
        if (_region.Mask is not { Cells: { Count: > 0 } cells })
        {
            return;
        }

        foreach (var c in cells)
        {
            int x = _region.X0 + c.X, y = _region.Y0 + c.Y, z = _region.Z0 + c.Z;
            if (!_g.In(x, y, z) || c.Block == ushort.MaxValue)
            {
                continue;
            }

            int i = _g.Index(x, y, z);
            ushort here = _g.Blocks[i];
            if ((c.Expect is { } expected && expected != here) || (here == 0 && (c.Block is null or 0 || !_f.Ground.Owns(x, z))))
            {
                continue;
            }

            _cells[i] = new LookCell(i, LookKind.Hand, _group, here, c.Block ?? here, c.Shape, here == 0 ? _f.Standing(i) : 0)
            {
                ExpectShape = _g.Shapes.TryGetValue(i, out int form) ? form : 0,
                Dye = c.Tint,
            };
        }
    }

    /// <summary>How much of the box is left of the plain form: a slope whose low side is <paramref name="low"/>.</summary>
    private static int Slope(int flat, int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[low]);

    /// <summary>The low ramp that falls toward <paramref name="low"/>: it lies as the ramp does.</summary>
    private static int LowRamp(int low) => ShapeCode.WithShape(Slope(Up, low), (int)BlockShape.LowRamp);
}

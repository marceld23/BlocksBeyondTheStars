// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The collision faces of the forms <see cref="FormSides"/> knows, for one chunk (#4808). A roof of ramps used to give the collision
/// mesh every face of every ramp; here equal faces that run on from cell to cell become one long face. A side that fills its
/// cell side goes into the direction bits the plain cubes collect, so it merges with the wall it belongs to.
/// <para>
/// Pure data: corners in quarters of a block, every one on that grid, outward faces in the winding of the client's geometry.
/// One instance per meshing thread is used again and again. Only cells that were added are ever touched, so a chunk without such
/// forms costs nothing, and a build allocates nothing once the lists have their size.
/// </para>
/// </summary>
public sealed class FormColliderRuns
{
    private const int Size = WorldConstants.ChunkSize;

    private static readonly FormFace[][] Table = BuildTable();

    private readonly byte[] _keys = new byte[Size * Size * Size]; // key + 1; 0 = no such form here
    private readonly byte[] _open = new byte[Size * Size * Size]; // one bit per face of the form that still needs a polygon
    private readonly List<int> _cells = new List<int>();

    /// <summary>The corners of the finished polygons, three numbers each, in quarters of a block from the chunk's corner.</summary>
    public List<int> Corners { get; } = new List<int>();

    /// <summary>How many corners each finished polygon has: 3 or 4.</summary>
    public List<int> Sizes { get; } = new List<int>();

    /// <summary>One outward face of a form in its orientation.</summary>
    private sealed class FormFace
    {
        public FormFace(int[] corners, int side, bool full)
        {
            Corners = corners;
            Side = side;
            Full = full;
            if (corners.Length == 12)
            {
                First = StepOf(corners, 1);
                Second = StepOf(corners, 3);
            }
        }

        /// <summary>Three numbers per corner, quarters of a block.</summary>
        public int[] Corners { get; }

        /// <summary>The cell side the face lies in; -1 = inside the cell.</summary>
        public int Side { get; }

        /// <summary>The face fills that cell side.</summary>
        public bool Full { get; }

        /// <summary>The cells from one face to the next along the edge from corner 0 to 1, and from corner 0 to 3: the face of an equal
        /// form there runs on in the same plane. (0, 0, 0) = the edge does not reach across the cell, nothing runs on.</summary>
        public (int X, int Y, int Z) First { get; }

        public (int X, int Y, int Z) Second { get; }

        private static (int X, int Y, int Z) StepOf(int[] c, int corner)
        {
            int x = c[corner * 3] - c[0], y = c[(corner * 3) + 1] - c[1], z = c[(corner * 3) + 2] - c[2];
            return x % 4 == 0 && y % 4 == 0 && z % 4 == 0 ? (x / 4, y / 4, z / 4) : (0, 0, 0);
        }
    }

    /// <summary>Forgets the last chunk.</summary>
    public void Clear()
    {
        foreach (int cell in _cells)
        {
            _keys[cell] = 0;
            _open[cell] = 0;
        }

        _cells.Clear();
        Corners.Clear();
        Sizes.Clear();
    }

    /// <summary>
    /// Takes the form with <paramref name="key"/> (<see cref="FormSides.KeyOf"/>) at a cell of the chunk.
    /// <paramref name="hidden"/> has one bit per cell side that needs no collision face because something solid stands against it.
    /// The other sides that are full squares are set in <paramref name="cubeFaces"/>, the direction bits per cell
    /// (<see cref="WorldConstants.LocalIndex(int, int, int)"/>) the caller merges with those of its cubes.
    /// </summary>
    public void Add(int x, int y, int z, int key, int hidden, byte[] cubeFaces)
    {
        int cell = WorldConstants.LocalIndex(x, y, z);
        var faces = Table[key];
        int open = 0;
        for (int i = 0; i < faces.Length; i++)
        {
            var face = faces[i];
            if (face.Side >= 0 && (hidden & (1 << face.Side)) != 0)
            {
                continue;
            }

            if (face.Full)
            {
                cubeFaces[cell] |= (byte)(1 << face.Side);
            }
            else
            {
                open |= 1 << i;
            }
        }

        _keys[cell] = (byte)(key + 1);
        _open[cell] = (byte)open;
        _cells.Add(cell);
    }

    /// <summary>Joins the faces of all added forms into <see cref="Corners"/> and <see cref="Sizes"/>.</summary>
    public void Build()
    {
        for (int c = 0; c < _cells.Count; c++)
        {
            int cell = _cells[c];
            var faces = Table[_keys[cell] - 1];
            for (int i = 0; _open[cell] != 0; i++)
            {
                if ((_open[cell] & (1 << i)) != 0)
                {
                    Emit(cell % Size, cell / (Size * Size), cell / Size % Size, faces[i], i);
                }
            }
        }
    }

    private void Emit(int x, int y, int z, FormFace face, int index)
    {
        int key = _keys[WorldConstants.LocalIndex(x, y, z)];
        var u = face.First;
        var v = face.Second;
        int width = 1, height = 1;
        if (u != (0, 0, 0))
        {
            int back = Run(x, y, z, (-u.X, -u.Y, -u.Z), key, index);
            (x, y, z) = (x - (back * u.X), y - (back * u.Y), z - (back * u.Z));
            width = 1 + Run(x, y, z, u, key, index);
        }

        if (v != (0, 0, 0))
        {
            int up = Rows(x, y, z, u, width, v, key, index);
            int down = Rows(x, y, z, u, width, (-v.X, -v.Y, -v.Z), key, index);
            (x, y, z) = (x - (down * v.X), y - (down * v.Y), z - (down * v.Z));
            height = 1 + up + down;
        }

        for (int row = 0; row < height; row++)
        {
            for (int i = 0; i < width; i++)
            {
                _open[WorldConstants.LocalIndex(x + (i * u.X) + (row * v.X), y + (i * u.Y) + (row * v.Y), z + (i * u.Z) + (row * v.Z))]
                    &= (byte)~(1 << index);
            }
        }

        int count = face.Corners.Length / 3;
        for (int i = 0; i < count; i++)
        {
            // Corners 1 and 2 lie at the far end of the first edge, corners 2 and 3 at that of the second.
            int a = i is 1 or 2 ? 4 * (width - 1) : 0, b = i >= 2 ? 4 * (height - 1) : 0;
            Corners.Add((4 * x) + face.Corners[i * 3] + (a * u.X) + (b * v.X));
            Corners.Add((4 * y) + face.Corners[(i * 3) + 1] + (a * u.Y) + (b * v.Y));
            Corners.Add((4 * z) + face.Corners[(i * 3) + 2] + (a * u.Z) + (b * v.Z));
        }

        Sizes.Add(count);
    }

    /// <summary>How many cells beyond this one, step by step, hold the same form with the same face still open.</summary>
    private int Run(int x, int y, int z, (int X, int Y, int Z) step, int key, int index)
    {
        int n = 0;
        while (IsOpen(x + ((n + 1) * step.X), y + ((n + 1) * step.Y), z + ((n + 1) * step.Z), key, index))
        {
            n++;
        }

        return n;
    }

    private int Rows(int x, int y, int z, (int X, int Y, int Z) u, int width, (int X, int Y, int Z) step, int key, int index)
    {
        for (int row = 1; ; row++)
        {
            for (int i = 0; i < width; i++)
            {
                if (!IsOpen(x + (i * u.X) + (row * step.X), y + (i * u.Y) + (row * step.Y), z + (i * u.Z) + (row * step.Z), key, index))
                {
                    return row - 1;
                }
            }
        }
    }

    private bool IsOpen(int x, int y, int z, int key, int index)
    {
        if ((uint)x >= Size || (uint)y >= Size || (uint)z >= Size)
        {
            return false;
        }

        int cell = WorldConstants.LocalIndex(x, y, z);
        return _keys[cell] == key && (_open[cell] & (1 << index)) != 0;
    }

    /// <summary>The corners of every outward face of the form with this key, three numbers per corner in quarters of a block, before
    /// anything is left out or joined.</summary>
    public static IEnumerable<int[]> FacesOf(int key)
    {
        foreach (var face in Table[key])
        {
            yield return (int[])face.Corners.Clone();
        }
    }

    private static FormFace[][] BuildTable()
    {
        var table = new FormFace[FormSides.KeyCount][];
        for (int key = 0; key < table.Length; key++)
        {
            int descriptor = FormSides.DescriptorOf(key);
            var local = LocalFaces((BlockShape)ShapeCode.ShapeOf(descriptor));
            var faces = new FormFace[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                faces[i] = TurnFace(descriptor, local[i], key);
            }

            table[key] = faces;
        }

        return table;
    }

    private static FormFace TurnFace(int descriptor, int[] local, int key)
    {
        var turned = new int[local.Length];
        for (int i = 0; i < local.Length; i += 3)
        {
            // About the middle of the cell, in eighths, so that everything stays a whole number.
            var (x, y, z) = BlockShapeFacts.Turn(descriptor, (2 * local[i]) - 4, (2 * local[i + 1]) - 4, (2 * local[i + 2]) - 4);
            turned[i] = (x + 4) / 2;
            turned[i + 1] = (y + 4) / 2;
            turned[i + 2] = (z + 4) / 2;
        }

        for (int side = 0; side < 6; side++)
        {
            var (dx, dy, dz) = ShapeCode.FaceDirection(side);
            int axis = dx != 0 ? 0 : dy != 0 ? 1 : 2, plane = dx + dy + dz > 0 ? 4 : 0;
            bool lies = true;
            for (int i = axis; i < turned.Length; i += 3)
            {
                lies &= turned[i] == plane;
            }

            if (lies)
            {
                return new FormFace(turned, side, FormSides.MaskOf(key, side) == FormSides.FullMask);
            }
        }

        return new FormFace(turned, -1, false);
    }

    /// <summary>The faces of an unturned form as the client's <c>BlockShapeGeometry</c> builds them, in quarters of a block.</summary>
    private static int[][] LocalFaces(BlockShape shape) => shape switch
    {
        BlockShape.Slab => Box(2),
        BlockShape.Panel => Box(1),
        BlockShape.Ramp => Slope(4),
        BlockShape.LowRamp => Slope(2),
        BlockShape.CornerRamp => new[]
        {
            Floor,
            new[] { 4, 0, 0, 4, 4, 4, 4, 0, 4 },
            new[] { 0, 0, 4, 4, 0, 4, 4, 4, 4 },
            new[] { 0, 0, 0, 4, 4, 4, 4, 0, 0 },
            new[] { 0, 0, 0, 0, 0, 4, 4, 4, 4 },
        },
        _ => new[]
        {
            Floor,
            new[] { 4, 0, 4, 4, 4, 4, 0, 4, 4, 0, 0, 4 },
            new[] { 4, 0, 0, 4, 4, 0, 4, 4, 4, 4, 0, 4 },
            new[] { 0, 0, 0, 0, 0, 4, 0, 4, 4 },
            new[] { 0, 0, 0, 4, 4, 0, 4, 0, 0 },
            new[] { 0, 0, 0, 0, 4, 4, 4, 4, 4 },
            new[] { 0, 0, 0, 4, 4, 4, 4, 4, 0 },
        },
    };

    private static int[] Floor => new[] { 0, 0, 4, 0, 0, 0, 4, 0, 0, 4, 0, 4 };

    private static int[][] Box(int h) => new[]
    {
        new[] { 0, h, 0, 0, h, 4, 4, h, 4, 4, h, 0 },
        Floor,
        new[] { 4, 0, 0, 4, h, 0, 4, h, 4, 4, 0, 4 },
        new[] { 0, 0, 4, 0, h, 4, 0, h, 0, 0, 0, 0 },
        new[] { 4, 0, 4, 4, h, 4, 0, h, 4, 0, 0, 4 },
        new[] { 0, 0, 0, 0, h, 0, 4, h, 0, 4, 0, 0 },
    };

    private static int[][] Slope(int h) => new[]
    {
        Floor,
        new[] { 4, 0, 4, 4, h, 4, 0, h, 4, 0, 0, 4 },
        new[] { 0, 0, 0, 0, h, 4, 4, h, 4, 4, 0, 0 },
        new[] { 0, 0, 0, 0, 0, 4, 0, h, 4 },
        new[] { 4, 0, 0, 4, h, 4, 4, 0, 4 },
    };
}

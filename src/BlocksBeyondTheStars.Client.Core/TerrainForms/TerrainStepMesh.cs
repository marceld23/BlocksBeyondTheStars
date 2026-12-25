// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The visible surface of a cell with a terrain step (<see cref="TerrainSteps"/>): its flat faces, each pulled in along the
    /// edges that stand free, and the 45° cuts between them — the cube bevel of the chunk mesher
    /// (<c>ChunkMesher.EmitBevel</c>) carried over the whole form, at the same width, so the bright rim of the blocks beside
    /// it runs on over every step.
    /// <para>
    /// <b>Rule.</b> A face shows where matter meets a missing piece or an open side of the cell. Where two showing faces of the
    /// same matter meet, the edge is cut (a strip); where three meet, the corner is (a triangle). A strip that stops against
    /// matter which does not carry the edge on gets a triangle that closes its end, as at the cube (#4358): inside the cell
    /// this class sees it itself, at the cell's border the caller says so (<c>capMask</c>).
    /// </para>
    /// <para>
    /// <b>Closed.</b> With the neighbours drawn by the same rules the surface has no gap and no face lies in another. Works on
    /// the few planes the missing pieces span instead of on micro cells, without allocations. One instance per meshing thread.
    /// </para>
    /// </summary>
    public sealed class TerrainStepMesh
    {
        /// <summary>The width of the cut in blocks: the cube bevel's (<c>ChunkMesher.BevelAmount</c>).</summary>
        public const float Width = 0.06f;

        /// <summary>How the in-plane side of a face ends: it runs on or lies against a neighbour (0), a wall rises there
        /// (<see cref="Contact"/>), or the edge stands free (<see cref="Free"/>).</summary>
        private const int Contact = 1, Free = 2;

        /// <summary>The most cells between the planes of one axis: every missing piece adds two planes.</summary>
        private const int Max = (2 * TerrainStepForm.Max) + 1;

        // The axes that span a face (u, v) by the axis it looks along (0 = X, 1 = Y, 2 = Z), and the step of a cell index per axis.
        private static readonly int[] UAxis = { 2, 0, 0 };
        private static readonly int[] VAxis = { 1, 2, 1 };
        private static readonly int[] Stride = { 1, Max * Max, Max };

        private readonly int[][] _planes = { new int[Max + 1], new int[Max + 1], new int[Max + 1] };
        private readonly int[] _count = new int[3];
        private readonly bool[] _filled = new bool[Max * Max * Max];
        private readonly bool[] _used = new bool[Max * Max];
        private int _exposed;
        private int _capMask;

        /// <summary>A flat face looking along <see cref="Dir"/> (mesher order +Y, −Y, +X, −X, +Z, −Z), its extent in blocks
        /// with the cuts already taken off.</summary>
        public readonly struct Face
        {
            public Face(int dir, bool outer, Vector3 low, Vector3 high, int contact)
            {
                Dir = dir;
                Outer = outer;
                Low = low;
                High = high;
                Walls = contact;
            }

            public int Dir { get; }

            /// <summary>The face lies on the cell's border (else on the floor or a wall of a step).</summary>
            public bool Outer { get; }

            public Vector3 Low { get; }

            public Vector3 High { get; }

            /// <summary>The in-plane sides where a wall rises from the face: 1 = u low, 2 = u high, 4 = v low, 8 = v high.</summary>
            public int Walls { get; }

            /// <summary>Whether the corner at the low (0) or high (1) end of u and v lies in the angle of such a wall.
            /// <paramref name="corner"/> = the place in the face's unit cube (0 or 1 per axis).</summary>
            public bool InAngle(Vector3 corner)
            {
                int n = AxisOf(Dir);
                float u = At(corner, UAxis[n]), v = At(corner, VAxis[n]);
                return (Walls & ((u < 0.5f ? 1 : 2) | (v < 0.5f ? 4 : 8))) != 0;
            }
        }

        /// <summary>A strip (four corners), or a corner or end cap (three: A, B, C), in blocks. The polygon as listed looks
        /// along <see cref="Outward"/> when <see cref="Flipped"/> is false, else its reverse does.</summary>
        public readonly struct Cut
        {
            public Cut(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool isQuad, Vector3 outward, int faces)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                IsQuad = isQuad;
                Outward = outward;
                Faces = faces;
                Flipped = Vector3.Dot(Vector3.Cross(b - a, (isQuad ? d : c) - a), outward) < 0f;
            }

            public Vector3 A { get; }

            public Vector3 B { get; }

            public Vector3 C { get; }

            public Vector3 D { get; }

            public bool IsQuad { get; }

            public Vector3 Outward { get; }

            /// <summary>The directions the cut lies between (one bit each): it takes the light of the cells they look into.</summary>
            public int Faces { get; }

            public bool Flipped { get; }

            /// <summary>A strip or a corner: the slanted cut of a free edge. A cap is none — it lies flat in the plane of the
            /// ground or the wall that covers the strip's end.</summary>
            public bool IsSlanted => Outward.LengthSquared() > 1.5f;
        }

        public List<Face> Faces { get; } = new List<Face>(24);

        public List<Cut> Cuts { get; } = new List<Cut>(48);

        /// <summary>The cap bit of a cell edge between the faces (<paramref name="axisA"/>, <paramref name="sa"/>) and
        /// (<paramref name="axisB"/>, <paramref name="sb"/>), axisA &lt; axisB: this bit for the end at the low side of the third
        /// axis, the next one for its high end (<c>ChunkMesher.BevelCapMask</c>).</summary>
        public static int CapBit(int axisA, int axisB, int sa, int sb) => 2 * (((axisA + axisB - 1) * 4) + (sa > 0 ? 2 : 0) + (sb > 0 ? 1 : 0));

        /// <summary>
        /// Builds the surface of <paramref name="form"/> into <see cref="Faces"/> and <see cref="Cuts"/>. <paramref name="exposed"/>
        /// bit f = the neighbour across face f leaves a cube's face visible; <paramref name="capMask"/> = the ends of the cell's
        /// own twelve edges that need a cap (<see cref="CapBit"/>).
        /// </summary>
        public void Build(TerrainStepForm form, int exposed, int capMask)
        {
            Faces.Clear();
            Cuts.Clear();
            _exposed = exposed;
            _capMask = capMask;
            for (int axis = 0; axis < 3; axis++)
            {
                AddPlanes(form, axis);
            }

            Fill(form);
            for (int dir = 0; dir < 6; dir++)
            {
                for (int layer = 0; layer < _count[AxisOf(dir)]; layer++)
                {
                    AddFaces(dir, layer);
                }
            }

            for (int edge = 0; edge < 12; edge++)
            {
                // The edge kinds in the order of CapBit: the axis pairs (X, Y), (X, Z), (Y, Z), then the signs.
                int pair = edge >> 2;
                AddStrips(new Edge(pair == 2 ? 1 : 0, (edge & 2) != 0 ? 1 : -1, pair == 0 ? 1 : 2, (edge & 1) != 0 ? 1 : -1));
            }

            AddCorners();
        }

        // ---------------------------------------------------------------- the grid

        private void AddPlanes(TerrainStepForm form, int axis)
        {
            var planes = _planes[axis];
            planes[0] = 0;
            planes[1] = TerrainForms.G;
            int n = 2;
            for (int i = 0; i < form.Count; i++)
            {
                var box = form[i];
                n = Insert(planes, Insert(planes, n, box.Low(axis)), box.High(axis));
            }

            _count[axis] = n - 1;
        }

        /// <summary>Puts a plane into the sorted list unless it is there; returns the new length.</summary>
        private static int Insert(int[] planes, int n, int value)
        {
            int at = 0;
            while (planes[at] < value)
            {
                at++; // ends at the last plane, the cell's border, at the latest
            }

            if (planes[at] == value)
            {
                return n;
            }

            for (int i = n; i > at; i--)
            {
                planes[i] = planes[i - 1];
            }

            planes[at] = value;
            return n + 1;
        }

        private void Fill(TerrainStepForm form)
        {
            for (int y = 0; y < _count[1]; y++)
            {
                for (int z = 0; z < _count[2]; z++)
                {
                    for (int x = 0; x < _count[0]; x++)
                    {
                        _filled[(((y * Max) + z) * Max) + x] = form.Filled(_planes[0][x], _planes[1][y], _planes[2][z]);
                    }
                }
            }
        }

        private static int AxisOf(int dir) => dir < 2 ? 1 : dir < 4 ? 0 : 2;

        private static int SignOf(int dir) => (dir & 1) == 0 ? 1 : -1;

        private static int DirOf(int axis, int sign) => (axis == 1 ? 0 : axis == 0 ? 2 : 4) + (sign > 0 ? 0 : 1);

        private static float At(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

        /// <summary>The place of a plane of the grid, in blocks.</summary>
        private float Place(int axis, int plane) => _planes[axis][plane] / (float)TerrainForms.G;

        /// <summary>A point from its places along three axes given in any order.</summary>
        private static Vector3 Point(int a0, float v0, int a1, float v1, float v2)
        {
            float Of(int axis) => axis == a0 ? v0 : axis == a1 ? v1 : v2;
            return new Vector3(Of(0), Of(1), Of(2));
        }

        /// <summary>Whether the (filled) cell shows its face along <paramref name="dir"/>; <paramref name="place"/> = its place
        /// along that axis.</summary>
        private bool Shows(int cell, int place, int dir)
        {
            int axis = AxisOf(dir), next = place + SignOf(dir);
            return next < 0 || next >= _count[axis] ? (_exposed & (1 << dir)) != 0 : !_filled[cell + (SignOf(dir) * Stride[axis])];
        }

        // ---------------------------------------------------------------- faces

        private void AddFaces(int dir, int layer)
        {
            int n = AxisOf(dir), us = _count[UAxis[n]], vs = _count[VAxis[n]];
            Array.Clear(_used, 0, _used.Length);
            for (int v = 0; v < vs; v++)
            {
                for (int u = 0; u < us; u++)
                {
                    int ends = Ends(dir, layer, u, v);
                    if (ends >= 0)
                    {
                        AddFace(dir, layer, u, v, ends);
                    }
                }
            }
        }

        /// <summary>−1 where the cell shows no face along <paramref name="dir"/> (or it is taken), else how the face ends at its
        /// four sides, two bits each: u low, u high, v low, v high.</summary>
        private int Ends(int dir, int layer, int u, int v)
        {
            int n = AxisOf(dir), ua = UAxis[n], va = VAxis[n];
            if (u >= _count[ua] || v >= _count[va] || _used[(v * Max) + u])
            {
                return -1;
            }

            int cell = (layer * Stride[n]) + (u * Stride[ua]) + (v * Stride[va]);
            if (!_filled[cell] || !Shows(cell, layer, dir))
            {
                return -1;
            }

            return EndAt(cell, dir, layer, DirOf(ua, -1), u) | (EndAt(cell, dir, layer, DirOf(ua, 1), u) << 2)
                | (EndAt(cell, dir, layer, DirOf(va, -1), v) << 4) | (EndAt(cell, dir, layer, DirOf(va, 1), v) << 6);
        }

        private int EndAt(int cell, int dir, int layer, int side, int place)
        {
            if (Shows(cell, place, side))
            {
                return Free;
            }

            int axis = AxisOf(side), next = place + SignOf(side), ahead = layer + SignOf(dir), n = AxisOf(dir);
            if (next < 0 || next >= _count[axis] || ahead < 0 || ahead >= _count[n])
            {
                return 0;
            }

            return _filled[cell + (SignOf(side) * Stride[axis]) + (SignOf(dir) * Stride[n])] ? Contact : 0;
        }

        /// <summary>Grows a face from (u, v) along u, then along v, as long as its sides end the same way, and adds it.</summary>
        private void AddFace(int dir, int layer, int u0, int v0, int ends)
        {
            const int AlongV = 0xF0, UHigh = 0x0C, ULow = 0x03, VHigh = 0xC0;
            int u1 = u0 + 1, last = ends;
            for (int e = Ends(dir, layer, u1, v0); e >= 0 && (e & AlongV) == (ends & AlongV); e = Ends(dir, layer, u1, v0))
            {
                last = e;
                u1++;
            }

            int around = (ends & (ULow | 0x30)) | (last & UHigh) | (ends & VHigh), v1 = v0 + 1;
            for (int row = RowEnds(dir, layer, u0, u1, v1, around); row >= 0; row = RowEnds(dir, layer, u0, u1, v1, around))
            {
                around = (around & ~VHigh) | row;
                v1++;
            }

            for (int v = v0; v < v1; v++)
            {
                for (int u = u0; u < u1; u++)
                {
                    _used[(v * Max) + u] = true;
                }
            }

            int n = AxisOf(dir), ua = UAxis[n], va = VAxis[n], plane = layer + (SignOf(dir) > 0 ? 1 : 0);
            float Inset(int shift) => ((around >> shift) & 3) == Free ? Width : 0f;
            int Wall(int shift, int bit) => ((around >> shift) & 3) == Contact ? bit : 0;
            Faces.Add(new Face(dir, plane == 0 || plane == _count[n],
                Point(n, Place(n, plane), ua, Place(ua, u0) + Inset(0), Place(va, v0) + Inset(4)),
                Point(n, Place(n, plane), ua, Place(ua, u1) - Inset(2), Place(va, v1) - Inset(6)),
                Wall(0, 1) | Wall(2, 2) | Wall(4, 4) | Wall(6, 8)));
        }

        /// <summary>How the row at <paramref name="v"/> ends at its high v side when it may join the face above it (its ends
        /// along u are those of <paramref name="around"/> and its high side is one), else −1.</summary>
        private int RowEnds(int dir, int layer, int u0, int u1, int v, int around)
        {
            int high = -1;
            for (int u = u0; u < u1; u++)
            {
                int e = Ends(dir, layer, u, v);
                if (e < 0 || (u == u0 && (e & 0x03) != (around & 0x03)) || (u == u1 - 1 && (e & 0x0C) != (around & 0x0C))
                    || (high >= 0 && (e & 0xC0) != high))
                {
                    return -1;
                }

                high = e & 0xC0;
            }

            return high;
        }

        // ---------------------------------------------------------------- cuts

        /// <summary>A kind of free edge: between the faces (<see cref="A"/>, <see cref="Sa"/>) and (<see cref="B"/>,
        /// <see cref="Sb"/>), running along <see cref="C"/>.</summary>
        private readonly struct Edge
        {
            public Edge(int a, int sa, int b, int sb)
            {
                A = a;
                Sa = sa;
                B = b;
                Sb = sb;
                C = 3 - a - b;
            }

            public int A { get; }

            public int Sa { get; }

            public int B { get; }

            public int Sb { get; }

            public int C { get; }

            public int DirA => DirOf(A, Sa);

            public int DirB => DirOf(B, Sb);

            public int Cell(int a, int b, int c) => (a * Stride[A]) + (b * Stride[B]) + (c * Stride[C]);
        }

        private bool HasEdge(in Edge e, int a, int b, int c)
        {
            int cell = e.Cell(a, b, c);
            return _filled[cell] && Shows(cell, a, e.DirA) && Shows(cell, b, e.DirB);
        }

        private void AddStrips(in Edge e)
        {
            for (int a = 0; a < _count[e.A]; a++)
            {
                for (int b = 0; b < _count[e.B]; b++)
                {
                    for (int c = 0; c < _count[e.C]; c++)
                    {
                        if (!HasEdge(e, a, b, c))
                        {
                            continue;
                        }

                        int c0 = c;
                        while (c + 1 < _count[e.C] && HasEdge(e, a, b, c + 1))
                        {
                            c++;
                        }

                        AddStrip(e, a, b, c0, c);
                    }
                }
            }
        }

        /// <summary>The strip along the cells <paramref name="c0"/> … <paramref name="c1"/> of an edge, with the caps its ends
        /// need.</summary>
        private void AddStrip(in Edge e, int a, int b, int c0, int c1)
        {
            int planeA = a + (e.Sa > 0 ? 1 : 0), planeB = b + (e.Sb > 0 ? 1 : 0);
            float aMain = Place(e.A, planeA), aInset = aMain - (e.Sa * Width);
            float bMain = Place(e.B, planeB), bInset = bMain - (e.Sb * Width);
            bool cutLo = Shows(e.Cell(a, b, c0), c0, DirOf(e.C, -1)), cutHi = Shows(e.Cell(a, b, c1), c1, DirOf(e.C, 1));
            float lo = Place(e.C, c0) + (cutLo ? Width : 0f), hi = Place(e.C, c1 + 1) - (cutHi ? Width : 0f);
            int faces = (1 << e.DirA) | (1 << e.DirB);
            Vector3 aLo = Point(e.A, aMain, e.B, bInset, lo), aHi = Point(e.A, aMain, e.B, bInset, hi);
            Vector3 bLo = Point(e.A, aInset, e.B, bMain, lo), bHi = Point(e.A, aInset, e.B, bMain, hi);
            Cuts.Add(new Cut(aLo, aHi, bHi, bLo, true, Point(e.A, e.Sa, e.B, e.Sb, 0f), faces));

            // An edge of the cell itself (both its faces on the border) is a cube's edge: at the border the caller knows whether
            // the neighbour carries the cut on. The edge of a step reaches the border only where the neighbour has the same step.
            bool cellEdge = (planeA == 0 || planeA == _count[e.A]) && (planeB == 0 || planeB == _count[e.B]);
            int bit = CapBit(e.A, e.B, e.Sa, e.Sb);
            if (!cutLo && (c0 > 0 || (cellEdge && (_capMask & (1 << bit)) != 0)))
            {
                Cuts.Add(new Cut(Point(e.A, aMain, e.B, bMain, lo), aLo, bLo, default, false, Point(e.A, 0f, e.B, 0f, 1f), faces));
            }

            if (!cutHi && (c1 + 1 < _count[e.C] || (cellEdge && (_capMask & (2 << bit)) != 0)))
            {
                Cuts.Add(new Cut(Point(e.A, aMain, e.B, bMain, hi), aHi, bHi, default, false, Point(e.A, 0f, e.B, 0f, -1f), faces));
            }
        }

        private void AddCorners()
        {
            for (int y = 0; y < _count[1]; y++)
            {
                for (int z = 0; z < _count[2]; z++)
                {
                    for (int x = 0; x < _count[0]; x++)
                    {
                        if (_filled[(((y * Max) + z) * Max) + x])
                        {
                            AddCornersOf(x, y, z);
                        }
                    }
                }
            }
        }

        private void AddCornersOf(int x, int y, int z)
        {
            int cell = (((y * Max) + z) * Max) + x;
            for (int corner = 0; corner < 8; corner++)
            {
                int sx = (corner & 1) != 0 ? 1 : -1, sy = (corner & 2) != 0 ? 1 : -1, sz = (corner & 4) != 0 ? 1 : -1;
                int dx = DirOf(0, sx), dy = DirOf(1, sy), dz = DirOf(2, sz);
                if (!Shows(cell, x, dx) || !Shows(cell, y, dy) || !Shows(cell, z, dz))
                {
                    continue;
                }

                float xm = Place(0, sx > 0 ? x + 1 : x), ym = Place(1, sy > 0 ? y + 1 : y), zm = Place(2, sz > 0 ? z + 1 : z);
                float xi = xm - (sx * Width), yi = ym - (sy * Width), zi = zm - (sz * Width);
                Cuts.Add(new Cut(new Vector3(xm, yi, zi), new Vector3(xi, ym, zi), new Vector3(xi, yi, zm), default, false,
                    new Vector3(sx, sy, sz), (1 << dx) | (1 << dy) | (1 << dz)));
            }
        }
    }
}

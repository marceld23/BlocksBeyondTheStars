// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One polygon of a geyser's opening in cell-local blocks: a quad (A..D) or a triangle (A..C), wound like the
    /// mesher's faces.</summary>
    public readonly struct VentFace
    {
        public VentFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool isQuad, Vector3 outward, bool shaft)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            IsQuad = isQuad;
            IsShaft = shaft;
            IsSlanted = outward.LengthSquared() > 1.5f;
            float ax = Math.Abs(outward.X), ay = Math.Abs(outward.Y), az = Math.Abs(outward.Z);
            Dir = ax >= ay && ax >= az ? (outward.X > 0f ? 2 : 3) : ay >= az ? (outward.Y > 0f ? 0 : 1) : (outward.Z > 0f ? 4 : 5);
        }

        public Vector3 A { get; }

        public Vector3 B { get; }

        public Vector3 C { get; }

        public Vector3 D { get; }

        public bool IsQuad { get; }

        /// <summary>A wall or the floor of the shaft; else a part of the stone rim.</summary>
        public bool IsShaft { get; }

        /// <summary>The cut of an edge or a corner, else a flat face.</summary>
        public bool IsSlanted { get; }

        /// <summary>The direction it looks along (mesher order +Y, −Y, +X, −X, +Z, −Z); of a cut the main one, ties to X, then Y.</summary>
        public int Dir { get; }

        public int Corners => IsQuad ? 4 : 3;

        public Vector3 this[int i] => i == 0 ? A : i == 1 ? B : i == 2 ? C : D;
    }

    /// <summary>
    /// The opening of a geyser (#4709): an irregular shaft half a block wide and three quarters of a block deep inside the vent's own
    /// cell, and a low broken rim of stone around it. Everything lies on the raster of eight cells per block; the rim's free
    /// edges are cut like a small form's (<see cref="ShapeChamfer"/>).
    /// <para>
    /// The mesher cuts the square <see cref="CutLow"/> … <see cref="CutHigh"/> out of the ground's top. Every raster cell of that
    /// square is hole or rim, so nothing of it stays open; the rim reaches one cell further out, over the ground around it, and its
    /// foot there stays open because the ground closes it. No polygon lies in the ground's plane, where it would flicker.
    /// </para>
    /// Four drawn outlines in four quarter turns. Unity-free: the headless tests check the surface, <c>ChunkMesher.VentForm.cs</c>
    /// draws it.
    /// </summary>
    public static class VentForm
    {
        public const int Outlines = 4;
        public const int Variants = Outlines * 4;

        /// <summary>The raster: cells per block.</summary>
        public const int Grid = 8;

        /// <summary>The square the mesher cuts out of the ground's top, in blocks along x and z.</summary>
        public const float CutLow = 0.25f, CutHigh = 0.75f;

        /// <summary>The height of the shaft's floor. It stays above the cell's bottom: what lies under a vent may be water.</summary>
        public const float Floor = 0.25f;

        /// <summary>The height of the ground's top, where the rim stands and the shaft begins.</summary>
        public const float Ground = 1f;

        /// <summary>The width of the rim's cut edges in blocks (the cube bevel's).</summary>
        public const float Cut = 0.06f;

        /// <summary>Raster cells along one side of an outline, and how far the outline stands inside the block.</summary>
        private const int Size = 6, Inset = 1;

        // North to south (z), west to east (x): H = the hole, a digit = the rim's height in raster cells, . = bare ground.
        // Two rules keep the surface closed, VentFormTests holds them: all eight cells around a hole cell are hole or rim, and a rim
        // cell in the corner of the cut-out square has rim beside it outside the square (the cut of its free edge would open a gap).
        private static readonly string[][] Drawn =
        {
            new[] { ".111..", "11H121", "1HHHH1", "2HHHH1", "1HHH11", "11121." },
            new[] { ".11121", ".12HH1", "11HHH1", "2HHHH1", "1HH112", "1111.." },
            new[] { ".1111.", "21H11.", "1HHH21", "1HHHH1", "121HH1", "..1121" },
            new[] { ".11211", "11HHH1", "1HHHH1", "1HHHH2", "11HH11", ".1111." },
        };

        private static readonly VentFace[]?[] Built = new VentFace[Variants][];

        /// <summary>The variant the vent in a world cell shows: the same on every client and at every build.</summary>
        public static int VariantOf(int x, int y, int z)
        {
            uint h = unchecked(((uint)x * 374761393u) ^ ((uint)y * 668265263u) ^ ((uint)z * 2147483647u));
            h = unchecked((h ^ (h >> 15)) * 2246822519u);
            h = unchecked((h ^ (h >> 13)) * 3266489917u);
            return (int)((h ^ (h >> 16)) % Variants);
        }

        /// <summary>The polygons of a variant, built once and kept (two threads may build the same one, which does no harm). Not to be
        /// changed.</summary>
        public static VentFace[] Faces(int variant) => Built[variant] ??= Build(variant);

        /// <summary>What a raster cell of a variant is, in cells of the whole block (0..7): −1 = hole, 0 = bare ground, else the
        /// rim's height in cells.</summary>
        public static int CellAt(int variant, int x, int z)
        {
            x -= Inset;
            z -= Inset;
            if (x < 0 || z < 0 || x >= Size || z >= Size)
            {
                return 0;
            }

            for (int turn = variant % 4; turn > 0; turn--)
            {
                (x, z) = (z, Size - 1 - x);
            }

            char c = Drawn[variant / 4][z][x];
            return c == 'H' ? -1 : c == '.' ? 0 : c - '0';
        }

        /// <summary>A place over the hole of a variant, in blocks across the cell, for two random numbers of 0..1: the first picks the
        /// raster cell and the place along x in it, the second the place along z. What rises from the vent starts here, so nothing
        /// is born inside a stone of the rim.</summary>
        public static (float X, float Z) InHole(int variant, float pick, float along)
        {
            int holes = 0;
            for (int i = 0; i < Grid * Grid; i++)
            {
                holes += CellAt(variant, i % Grid, i / Grid) < 0 ? 1 : 0;
            }

            float at = Math.Clamp(pick, 0f, 0.9999f) * holes;
            int left = (int)at, cell = 0;
            while (CellAt(variant, cell % Grid, cell / Grid) >= 0 || left-- > 0)
            {
                cell++;
            }

            return ((cell % Grid + Within(at - (int)at)) / Grid, (cell / Grid + Within(along)) / Grid);

            static float Within(float share) => 0.05f + (0.9f * Math.Clamp(share, 0f, 1f)); // off the cell's border, where a stone may stand
        }

        /// <summary>How much of the stone's colour the shaft keeps at a height: a third right under the rim, next to nothing on the
        /// floor. The daylight alone cannot do it: with traced light the shader asks for the light that really falls in.</summary>
        public static float Tint(float y) => Mix(0.08f, 0.35f, y);

        /// <summary>The share of the daylight over the vent. Half of it at the top already keeps snow and rain off the walls and the
        /// floor (the shader lets them lie from 0.55 on).</summary>
        public static float Sky(float y) => Mix(0f, 0.5f, y);

        /// <summary>The share of the lamp light over the vent.</summary>
        public static float Lamp(float y) => Mix(0f, 0.3f, y);

        private static float Mix(float floor, float top, float y)
            => floor + ((top - floor) * Math.Clamp((y - Floor) / (Ground - Floor), 0f, 1f));

        private static VentFace[] Build(int variant)
        {
            var faces = new List<VentFace>(96);
            AddRim(variant, faces);
            for (int dir = 2; dir < 6; dir++)
            {
                AddWalls(variant, dir, faces);
            }

            AddFloor(variant, faces);
            return faces.ToArray();
        }

        /// <summary>The rim's stones as one small form, lifted onto the ground and without its underside.</summary>
        private static void AddRim(int variant, List<VentFace> faces)
        {
            var boxes = new List<SlotBox>();
            for (int z = 0; z < Grid; z++)
            {
                for (int x = 0; x < Grid; x++)
                {
                    int high = CellAt(variant, x, z);
                    if (high > 0)
                    {
                        boxes.Add(new SlotBox(new CustomShape.Box(x, 0, z, x + 1, high, z + 1, Grid), 1));
                    }
                }
            }

            var up = new Vector3(0f, Ground, 0f);
            foreach (var f in ShapeChamfer.Build(boxes, Cut))
            {
                var n = Vector3.Normalize(f.Normal);
                if (n.Y < -0.9f)
                {
                    continue;
                }

                faces.Add(new VentFace(f.A + up, f.B + up, f.C + up, f.D + up, f.IsQuad, new Vector3(Sign(n.X), Sign(n.Y), Sign(n.Z)), false));
            }

            static float Sign(float v) => v > 0.3f ? 1f : v < -0.3f ? -1f : 0f;
        }

        /// <summary>The shaft's walls that look along <paramref name="dir"/> into the hole. Where a stone's corner stands out into the
        /// hole the rim above has its edge cut, so the shaft carries the cut on down, or a gap would open at the rim's foot.</summary>
        private static void AddWalls(int variant, int dir, List<VentFace> faces)
        {
            bool alongX = dir < 4; // the wall looks along x and runs along z
            int sign = (dir & 1) == 0 ? 1 : -1;
            bool Hole(int n, int t) => (alongX ? CellAt(variant, n, t) : CellAt(variant, t, n)) < 0;
            bool Wall(int n, int t) => Hole(n, t) && !Hole(n - sign, t);
            for (int n = 0; n < Grid; n++)
            {
                for (int t = 0; t < Grid; t++)
                {
                    if (!Wall(n, t))
                    {
                        continue;
                    }

                    int first = t;
                    while (Wall(n, t + 1))
                    {
                        t++;
                    }

                    float plane = (sign > 0 ? n : n + 1) / (float)Grid;
                    float low = first / (float)Grid, high = (t + 1) / (float)Grid;
                    bool lowCut = Hole(n, first - 1), highCut = Hole(n, t + 1);
                    AddUpright(faces, At(alongX, plane, low + (lowCut ? Cut : 0f)), At(alongX, plane, high - (highCut ? Cut : 0f)),
                        At(alongX, sign, 0f));
                    if (alongX && lowCut) // every cut once, by the wall that looks along x
                    {
                        AddCorner(faces, plane, low, sign, -1);
                    }

                    if (alongX && highCut)
                    {
                        AddCorner(faces, plane, high, sign, 1);
                    }
                }
            }
        }

        private static Vector3 At(bool alongX, float n, float t) => alongX ? new Vector3(n, 0f, t) : new Vector3(t, 0f, n);

        /// <summary>The cut edge of a stone that stands at (x, z) and looks along (sx, sz), and the bit of floor it leaves.</summary>
        private static void AddCorner(List<VentFace> faces, float x, float z, int sx, int sz)
        {
            var a = new Vector3(x, 0f, z - (sz * Cut));
            var b = new Vector3(x - (sx * Cut), 0f, z);
            AddUpright(faces, a, b, new Vector3(sx, 0f, sz));
            var floor = new Vector3(0f, Floor, 0f);
            Add(faces, new Vector3(x, Floor, z), a + floor, b + floor, default, false, Vector3.UnitY);
        }

        private static void AddUpright(List<VentFace> faces, Vector3 a, Vector3 b, Vector3 outward)
        {
            Vector3 low = new Vector3(0f, Floor, 0f), high = new Vector3(0f, Ground, 0f);
            Add(faces, a + low, a + high, b + high, b + low, true, outward);
        }

        private static void Add(List<VentFace> faces, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool isQuad, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, (isQuad ? d : c) - a), outward) < 0f)
            {
                if (isQuad)
                {
                    (b, d) = (d, b);
                }
                else
                {
                    (b, c) = (c, b);
                }
            }

            faces.Add(new VentFace(a, b, c, d, isQuad, outward, true));
        }

        /// <summary>The floor under the hole: one strip per row of cells, rows of the same extent together.</summary>
        private static void AddFloor(int variant, List<VentFace> faces)
        {
            int from = 0, x0 = 0, x1 = 0; // the strip that is still open: its first row and its extent
            for (int z = 0; z <= Grid; z++)
            {
                int low = 0, high = 0; // the hole's cells of one row lie side by side in every outline
                for (int x = 0; x < Grid && z < Grid; x++)
                {
                    if (CellAt(variant, x, z) < 0)
                    {
                        low = high == 0 ? x : low;
                        high = x + 1;
                    }
                }

                if (low == x0 && high == x1)
                {
                    continue;
                }

                if (x1 > x0)
                {
                    const float g = Grid;
                    Add(faces, new Vector3(x0 / g, Floor, from / g), new Vector3(x0 / g, Floor, z / g),
                        new Vector3(x1 / g, Floor, z / g), new Vector3(x1 / g, Floor, from / g), true, Vector3.UnitY);
                }

                (from, x0, x1) = (z, low, high);
            }
        }
    }
}

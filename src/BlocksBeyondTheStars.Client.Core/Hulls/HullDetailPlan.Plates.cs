// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    public sealed partial class HullDetailPlan
    {
        /// <summary>
        /// Lays the plates. Every side of the hull is cut into fields of up to 3 blocks along the ship and 2 across, with the joints of
        /// neighbouring rows shifted against each other; a field carries the largest plate its free faces allow. The fields are counted
        /// from the middle of the hull outward, so the left side mirrors the right.
        /// </summary>
        private sealed class PlateLayout
        {
            /// <summary>Of 1000 fields, how many carry a plate. Low shows half of the very same plates.</summary>
            private const int ShareFull = 720;

            private const int FieldA = 3, FieldB = 2;

            /// <summary>The rectangles inside a field, the largest first: start and size along A, start and size along B.</summary>
            private static readonly (int A, int LenA, int B, int LenB)[] Cuts =
            {
                (0, 3, 0, 2), (0, 2, 0, 2), (1, 2, 0, 2), (0, 3, 0, 1), (0, 3, 1, 1),
                (0, 2, 0, 1), (0, 2, 1, 1), (1, 2, 0, 1), (1, 2, 1, 1), (0, 1, 0, 2), (1, 1, 0, 2), (2, 1, 0, 2),
            };

            private readonly HullCellGrid _grid;
            private readonly HullDetailOptions _options;
            private readonly HashSet<(int X, int Y, int Z)> _behindBells;
            private readonly HashSet<Vector3i> _belly;
            private readonly ushort _skin;
            private readonly Dictionary<Field, int> _fields = new Dictionary<Field, int>();

            public PlateLayout(HullCellGrid grid, HullDetailOptions options, HashSet<(int X, int Y, int Z)> behindBells,
                HashSet<Vector3i> belly, ushort skin)
            {
                _grid = grid;
                _options = options;
                _behindBells = behindBells;
                _belly = belly;
                _skin = skin;
            }

            public void Place(Action<HullPlate> add)
            {
                for (int x = _grid.X0; x < _grid.X0 + _grid.W; x++)
                {
                    for (int y = _grid.Y0; y < _grid.Y0 + _grid.H; y++)
                    {
                        for (int z = _grid.Z0; z < _grid.Z0 + _grid.L; z++)
                        {
                            if (_grid.Plate(x, y, z) || _belly.Contains(new Vector3i(x, y, z)))
                            {
                                Collect(x, y, z);
                            }
                        }
                    }
                }

                var plates = new List<(uint Roll, HullPlate Plate)>();
                foreach (var kv in _fields)
                {
                    Cut(kv.Key, kv.Value, p => plates.Add((kv.Key.Roll, p)));
                }

                int shown = plates.Count;
                if (_options.Level == HullDetailLevel.Low)
                {
                    // Half of them on every hull, big or small; the two sides of a pair have the same dice and stay together.
                    plates.Sort((p, q) => Mix((int)p.Roll, 1, 2, 3).CompareTo(Mix((int)q.Roll, 1, 2, 3)));
                    shown = (plates.Count + 1) / 2;
                    while (shown > 0 && shown < plates.Count && plates[shown].Roll == plates[shown - 1].Roll)
                    {
                        shown++;
                    }
                }

                for (int i = 0; i < shown; i++)
                {
                    add(plates[i].Plate);
                }
            }

            /// <summary>Notes the free faces of a block in their fields.</summary>
            private void Collect(int x, int y, int z)
            {
                for (int face = 0; face < HullFaces.Count; face++)
                {
                    if ((face != HullFaces.Down && !_grid.Plate(x, y, z)) || !Free(x, y, z, face))
                    {
                        continue;
                    }

                    var field = FieldOf(x, y, z, face, out int a, out int b);
                    _fields.TryGetValue(field, out int mask);
                    _fields[field] = mask | Bit(a, b);
                }
            }

            /// <summary>Whether a face may lie under a plate: it looks outside, nothing hangs on it, no bell stands behind it, and no door,
            /// hatch or hole is right beside it.</summary>
            private bool Free(int x, int y, int z, int face)
            {
                var n = HullFaces.Normal(face);
                int fx = x + n.X, fy = y + n.Y, fz = z + n.Z;
                if (!_grid.Outdoors(fx, fy, fz) || _behindBells.Contains((fx, fy, fz))
                    || (_options.FaceTaken != null && _options.FaceTaken(x, y, z, face)))
                {
                    return false;
                }

                for (int side = 0; side < HullFaces.Count; side++)
                {
                    var s = HullFaces.Normal(side);
                    if (_grid.Door(fx + s.X, fy + s.Y, fz + s.Z))
                    {
                        return false;
                    }

                    if ((side >> 1) == (face >> 1))
                    {
                        continue; // not beside the block but before or behind it
                    }

                    int bx = x + s.X, by = y + s.Y, bz = z + s.Z;
                    if (_grid.Door(bx, by, bz) || (!_grid.Occupied(bx, by, bz) && !_grid.Outdoors(bx, by, bz)))
                    {
                        return false;
                    }
                }

                return true;
            }

            private void Cut(Field field, int mask, Action<HullPlate> add)
            {
                uint roll = field.Roll;
                if (roll % 1000 >= (_options.Large ? ShareFull / 2 : ShareFull))
                {
                    return;
                }

                foreach (var cut in Cuts)
                {
                    if (Fits(mask, cut) && Alike(field, cut))
                    {
                        var p = CellOf(field, cut.A, cut.B);
                        var q = CellOf(field, cut.A, cut.B + cut.LenB - 1); // mirrored: the lower x may be the other end
                        add(new HullPlate(Math.Min(p.X, q.X), p.Y, p.Z, field.Face, cut.LenA, cut.LenB,
                            PatternOf(roll / 1000, cut.LenA), ((roll >> 20) & 1) != 0, (byte)((roll >> 22) & 7)));
                        return;
                    }
                }
            }

            private HullPlatePattern PatternOf(uint roll, int lenA)
            {
                if (lenA < 2)
                {
                    return HullPlatePattern.Slab;
                }

                switch (roll % 8)
                {
                    case 0:
                    case 1:
                    case 2:
                        return HullPlatePattern.Groove;
                    case 3:
                        return _options.Level == HullDetailLevel.Low ? HullPlatePattern.Slab : HullPlatePattern.Vent;
                    case 4:
                    case 5:
                        return _options.Level == HullDetailLevel.High ? HullPlatePattern.Step : HullPlatePattern.Slab;
                    default:
                        return HullPlatePattern.Slab;
                }
            }

            private static bool Fits(int mask, in (int A, int LenA, int B, int LenB) cut)
            {
                for (int i = 0; i < cut.LenA * cut.LenB; i++)
                {
                    if ((mask & Bit(cut.A + (i % cut.LenA), cut.B + (i / cut.LenA))) == 0)
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>One plate has one colour: the blocks under it are of one material and one colour.</summary>
            private bool Alike(in Field field, in (int A, int LenA, int B, int LenB) cut)
            {
                var first = CellOf(field, cut.A, cut.B);
                var look = LookOf(first, field.Face);
                for (int i = 1; i < cut.LenA * cut.LenB; i++)
                {
                    var c = CellOf(field, cut.A + (i % cut.LenA), cut.B + (i / cut.LenA));
                    if (LookOf(c, field.Face) != look)
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>What a face shows: the block and its colour, or bare hull metal under a room's floor.</summary>
            private (ushort Block, int Look) LookOf(Vector3i c, int face)
                => face == HullFaces.Down && _belly.Contains(c) ? (_skin, 0) : (_grid.Block(c.X, c.Y, c.Z), _grid.Look(c.X, c.Y, c.Z));

            private static int Bit(int a, int b) => 1 << ((b * FieldA) + a);

            // ---------------------------------------------------------------- the fields

            /// <summary>The field a face lies in and its place there.</summary>
            private Field FieldOf(int x, int y, int z, int face, out int a, out int b)
            {
                bool ends = face >= HullFaces.Bow, sides = face == HullFaces.Right || face == HullFaces.Left;
                int fromMiddle = FromMiddle(x, out bool left);
                int plane = sides ? Math.Abs((2 * (x - _grid.X0)) - (_grid.W - 1)) : ends ? z - _grid.Z0 : y - _grid.Y0;
                int across = sides ? y - _grid.Y0 : fromMiddle;
                int row = across / FieldB;
                b = across % FieldB;

                int along = (ends ? y - _grid.Y0 : z - _grid.Z0) + Shift(face, plane, row);
                int column = (along / 5) * 2;
                a = along % 5;
                if (a >= FieldA)
                {
                    column++;
                    a -= FieldA;
                }

                return new Field(face, left, plane, row, column);
            }

            private Vector3i CellOf(in Field field, int a, int b)
            {
                bool ends = field.Face >= HullFaces.Bow, sides = field.Face == HullFaces.Right || field.Face == HullFaces.Left;
                int across = (field.Row * FieldB) + b;
                int along = ((field.Column / 2) * 5) + ((field.Column % 2) * FieldA) + a - Shift(field.Face, field.Plane, field.Row);
                if (sides)
                {
                    int side = _grid.X0 + (((field.Left ? -field.Plane : field.Plane) + _grid.W - 1) / 2);
                    return new Vector3i(side, _grid.Y0 + across, _grid.Z0 + along);
                }

                int x = XFromMiddle(across, field.Left);
                return ends ? new Vector3i(x, _grid.Y0 + along, _grid.Z0 + field.Plane) : new Vector3i(x, _grid.Y0 + field.Plane, _grid.Z0 + along);
            }

            /// <summary>How many columns a block lies from the middle of the hull: 0 is the middle one of an odd hull (alone in its field, so
            /// a plate never sits half beside the middle), the two middle ones of an even hull start at 0 on their own sides.</summary>
            private int FromMiddle(int x, out bool left)
            {
                int twice = (2 * (x - _grid.X0)) - (_grid.W - 1);
                left = twice < 0;
                int off = Math.Abs(twice);
                return (_grid.W & 1) == 1 ? (off / 2) + 1 : off / 2;
            }

            private int XFromMiddle(int columns, bool left)
            {
                int off = (_grid.W & 1) == 1 ? 2 * (columns - 1) : (2 * columns) + 1;
                return _grid.X0 + (((left ? -off : off) + _grid.W - 1) / 2);
            }

            private static int Shift(int face, int plane, int row) => (int)(Mix(SideClass(face), plane, row, 7) % 5);

            private static int SideClass(int face) => face == HullFaces.Left ? HullFaces.Right : face;

            private static uint Mix(int a, int b, int c, int d)
            {
                uint h = unchecked(((uint)a * 92837111u) ^ ((uint)b * 689287499u) ^ ((uint)c * 283923481u) ^ ((uint)d * 49979687u));
                h ^= h >> 15;
                h = unchecked(h * 2246822519u);
                h ^= h >> 13;
                h = unchecked(h * 3266489917u);
                return h ^ (h >> 16);
            }

            private readonly struct Field : IEquatable<Field>
            {
                public Field(int face, bool left, int plane, int row, int column)
                {
                    Face = face;
                    Left = left;
                    Plane = plane;
                    Row = row;
                    Column = column;
                }

                public int Face { get; }

                public bool Left { get; }

                public int Plane { get; }

                public int Row { get; }

                public int Column { get; }

                /// <summary>The field's dice, the same on both sides of the hull.</summary>
                public uint Roll => Mix(SideClass(Face), Plane, Row, Column);

                public bool Equals(Field o) => Face == o.Face && Left == o.Left && Plane == o.Plane && Row == o.Row && Column == o.Column;

                public override bool Equals(object? obj) => obj is Field o && Equals(o);

                public override int GetHashCode() => (int)Mix((Face * 2) + (Left ? 1 : 0), Plane, Row, Column);
            }
        }
    }
}

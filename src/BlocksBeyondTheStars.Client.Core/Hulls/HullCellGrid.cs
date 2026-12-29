// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One cell of a hull as <see cref="HullDetailPlan"/> reads it.</summary>
    public readonly struct HullCell
    {
        public HullCell(int x, int y, int z, ushort block, int shape = 0, int look = 0)
        {
            X = x;
            Y = y;
            Z = z;
            Block = block;
            Shape = shape;
            Look = look;
        }

        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public ushort Block { get; }

        /// <summary>The packed form (<see cref="ShapeCode"/>), 0 = the plain cube.</summary>
        public int Shape { get; }

        /// <summary>0 = the block's own look, else any number that stands for its dye and glow (<see cref="LookOf"/>): cells with
        /// different numbers never share a plate.</summary>
        public int Look { get; }

        public static int LookOf(int tint, int glow) => tint == 0 && glow == 0 ? 0 : unchecked((tint * 31) ^ (glow * 486187739) ^ 1);
    }

    /// <summary>
    /// A hull as a dense grid: what stands in every cell, and per line of each axis where the hull begins and ends, so
    /// "does this cell look outside" is a few array reads (<see cref="Outdoors"/>).
    /// </summary>
    internal sealed class HullCellGrid
    {
        [Flags]
        private enum Mark : byte
        {
            None = 0,
            Occupied = 1,

            /// <summary>An engine block that kept its cube.</summary>
            Engine = 2,
            Door = 4,

            /// <summary>A plain cube of a material that can carry a raised plate.</summary>
            Plate = 8,

            /// <summary>A plain cube of a material the rooms' floors are laid with.</summary>
            Floor = 16,
        }

        /// <summary>The hull blocks that carry raised plates: the plain metals ships, stations and wrecks are built of. Glass, lamps,
        /// screens, machines and the tread floor keep their own faces.</summary>
        private static readonly HashSet<string> PlateKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "iron_wall", "metal_panel", "iron_block", "aluminium_block", "titanium_block",
        };

        /// <summary>The floors of the rooms: the coloured fields the server lays under the stations of a ship, and the tread floor.</summary>
        private static readonly HashSet<string> FloorKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "medbay_panel", "lab_panel", "cargo_floor", "engine_panel", "metal_panel", "steel_floor",
        };

        private readonly Mark[] _marks;
        private readonly ushort[] _blocks;
        private readonly Dictionary<int, int> _looks = new Dictionary<int, int>();
        private readonly int[] _minX, _maxX, _minY, _maxY, _minZ, _maxZ;

        private HullCellGrid(int x0, int y0, int z0, int w, int h, int l)
        {
            X0 = x0;
            Y0 = y0;
            Z0 = z0;
            W = w;
            H = h;
            L = l;
            _marks = new Mark[w * h * l];
            _blocks = new ushort[w * h * l];
            _minX = Filled(h * l, int.MaxValue);
            _maxX = Filled(h * l, int.MinValue);
            _minY = Filled(w * l, int.MaxValue);
            _maxY = Filled(w * l, int.MinValue);
            _minZ = Filled(w * h, int.MaxValue);
            _maxZ = Filled(w * h, int.MinValue);
        }

        /// <summary>The lowest cell of the box and its size.</summary>
        public int X0 { get; }

        public int Y0 { get; }

        public int Z0 { get; }

        public int W { get; }

        public int H { get; }

        public int L { get; }

        /// <summary>The cells of cube-shaped engine blocks.</summary>
        public List<(int X, int Y, int Z)> Engines { get; } = new List<(int X, int Y, int Z)>();

        /// <summary>True when a block of this key can carry a raised plate.</summary>
        public static bool CarriesPlates(string? key) => key != null && PlateKeys.Contains(key);

        /// <summary>Reads the cells into a grid; null when there are none.</summary>
        public static HullCellGrid? Read(IReadOnlyCollection<HullCell> cells, GameContent content)
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, z0 = int.MaxValue;
            int x1 = int.MinValue, y1 = int.MinValue, z1 = int.MinValue;
            foreach (var c in cells)
            {
                if (c.Block == 0)
                {
                    continue;
                }

                x0 = Math.Min(x0, c.X);
                y0 = Math.Min(y0, c.Y);
                z0 = Math.Min(z0, c.Z);
                x1 = Math.Max(x1, c.X);
                y1 = Math.Max(y1, c.Y);
                z1 = Math.Max(z1, c.Z);
            }

            if (x0 > x1)
            {
                return null;
            }

            var grid = new HullCellGrid(x0, y0, z0, x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1);
            var marks = new Dictionary<ushort, Mark>();
            foreach (var c in cells)
            {
                if (c.Block == 0)
                {
                    continue;
                }

                if (!marks.TryGetValue(c.Block, out var mark))
                {
                    marks[c.Block] = mark = MarkOf(content.BlockById(new BlockId(c.Block))?.Key);
                }

                grid.Put(c, ShapeCode.IsCube(c.Shape) ? mark : mark & ~(Mark.Engine | Mark.Plate | Mark.Floor));
            }

            return grid;
        }

        public bool Occupied(int x, int y, int z) => Has(x, y, z, Mark.Occupied);

        public bool Door(int x, int y, int z) => Has(x, y, z, Mark.Door);

        public bool Plate(int x, int y, int z) => Has(x, y, z, Mark.Plate);

        public ushort Block(int x, int y, int z) => Inside(x, y, z) ? _blocks[At(x, y, z)] : (ushort)0;

        public int Look(int x, int y, int z)
            => Inside(x, y, z) && _looks.TryGetValue(At(x, y, z), out int look) ? look : 0;

        /// <summary>
        /// Whether an empty cell lies outside the hull: at least three of the six straight ways out of it meet no block. An open hatch, a
        /// hole in a wreck or a hangar mouth leaves a room one or two of them, so the inside of a ship stays inside however open it stands,
        /// which a flood from the outside alone would not tell. Such a cell is always one a flood reaches.
        /// </summary>
        public bool Outdoors(int x, int y, int z)
        {
            if (Occupied(x, y, z))
            {
                return false;
            }

            int gx = x - X0, gy = y - Y0, gz = z - Z0, free = 0;
            bool inX = gx >= 0 && gx < W, inY = gy >= 0 && gy < H, inZ = gz >= 0 && gz < L;
            free += Free(inY && inZ, _minX, _maxX, (gy * L) + gz, gx);
            free += Free(inX && inZ, _minY, _maxY, (gx * L) + gz, gy);
            free += Free(inX && inY, _minZ, _maxZ, (gx * H) + gy, gz);
            return free >= 3;
        }

        /// <summary>Whether the block is the floor of a room and its underside the belly of the hull: bare (a dyed or glowing one is part of
        /// the hull's own design), open below, and with a room or something that stands in one above. A room's floor may run on under the
        /// wall beside it, so a block under the hull's metal counts when the same block next to it lies in the room.</summary>
        public bool Belly(int x, int y, int z)
        {
            if (!BareFloor(x, y, z))
            {
                return false;
            }

            ushort block = Block(x, y, z);
            return UnderRoom(x, y, z)
                || (Occupied(x, y + 1, z) && (FloorBeside(x - 1, z) || FloorBeside(x + 1, z) || FloorBeside(x, z - 1) || FloorBeside(x, z + 1)));

            bool FloorBeside(int nx, int nz) => Block(nx, y, nz) == block && BareFloor(nx, y, nz) && UnderRoom(nx, y, nz);
        }

        private bool BareFloor(int x, int y, int z) => Has(x, y, z, Mark.Floor) && Look(x, y, z) == 0 && Outdoors(x, y - 1, z);

        private bool UnderRoom(int x, int y, int z) => Occupied(x, y + 1, z) ? !Plate(x, y + 1, z) : !Outdoors(x, y + 1, z);

        private static int Free(bool crosses, int[] min, int[] max, int line, int at)
            => !crosses ? 2 : (at < min[line] ? 1 : 0) + (at > max[line] ? 1 : 0);

        private static Mark MarkOf(string? key)
        {
            var mark = Mark.Occupied;
            if (key == null)
            {
                return mark;
            }

            if (ShipExhausts.IsEngineBlock(key))
            {
                mark |= Mark.Engine;
            }

            if (key.StartsWith("door_", StringComparison.Ordinal) || key.StartsWith("trapdoor", StringComparison.Ordinal)
                || key.StartsWith("lift_gate", StringComparison.Ordinal) || key == "energy_gate")
            {
                mark |= Mark.Door;
            }

            if (FloorKeys.Contains(key))
            {
                mark |= Mark.Floor;
            }

            return CarriesPlates(key) ? mark | Mark.Plate : mark;
        }

        private static int[] Filled(int n, int value)
        {
            var a = new int[n];
            Array.Fill(a, value);
            return a;
        }

        private void Put(in HullCell c, Mark mark)
        {
            int gx = c.X - X0, gy = c.Y - Y0, gz = c.Z - Z0;
            int i = At(c.X, c.Y, c.Z);
            _marks[i] = mark;
            _blocks[i] = c.Block;
            if (c.Look != 0)
            {
                _looks[i] = c.Look;
            }

            Widen(_minX, _maxX, (gy * L) + gz, gx);
            Widen(_minY, _maxY, (gx * L) + gz, gy);
            Widen(_minZ, _maxZ, (gx * H) + gy, gz);
            if ((mark & Mark.Engine) != 0)
            {
                Engines.Add((c.X, c.Y, c.Z));
            }
        }

        private static void Widen(int[] min, int[] max, int line, int at)
        {
            min[line] = Math.Min(min[line], at);
            max[line] = Math.Max(max[line], at);
        }

        private bool Has(int x, int y, int z, Mark mark) => Inside(x, y, z) && (_marks[At(x, y, z)] & mark) != 0;

        private bool Inside(int x, int y, int z)
            => x >= X0 && y >= Y0 && z >= Z0 && x < X0 + W && y < Y0 + H && z < Z0 + L;

        private int At(int x, int y, int z) => ((((x - X0) * H) + (y - Y0)) * L) + (z - Z0);
    }
}

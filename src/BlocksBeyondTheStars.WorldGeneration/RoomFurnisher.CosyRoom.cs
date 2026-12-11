// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

public static partial class RoomFurnisher
{
    /// <summary>
    /// One level-2 room (#4341): the level-1 cells of a room, dressed in place — see <see cref="FurnishCosy"/>. The edge of
    /// the room is any side of a cell with no region cell beyond it (the level-1 rule); a piece turns its back (the form's
    /// local +Z) only to an edge that is a real wall (<see cref="Beside.Wall"/>; every edge when the caller knows nothing of
    /// the surroundings) and keeps the cell in front of it free, so it can be reached and sat on.
    /// </summary>
    private sealed partial class CosyRoom
    {
        private static readonly (int X, int Z)[] Sides = { (0, 1), (1, 0), (0, -1), (-1, 0) };

        private readonly IReadOnlyList<(int X, int Z)> _region;
        private readonly HashSet<(int X, int Z)> _cells;
        private readonly HashSet<(int X, int Z)> _taken = new();
        private readonly int _floorY;
        private readonly Palette _p;
        private readonly List<CosyCell> _out;
        private readonly System.Random _rng;
        private readonly BesideAt? _beside;

        /// <summary>The extras stop where furniture would stand on more than half of the floor (the carpet aside).</summary>
        private readonly int _cap;

        /// <summary>Floor cells a piece stands on (level 1's and the extras').</summary>
        private int _furniture;

        public CosyRoom(IReadOnlyList<(int X, int Z)> region, int floorY, Palette p, IEnumerable<(int X, int Z)> reserved, List<CosyCell> cells,
            BesideAt? beside, IReadOnlyCollection<(int X, int Z)>? keepAsIs)
        {
            _region = region;
            _cells = new HashSet<(int X, int Z)>(region);
            _floorY = floorY;
            _p = p;
            _out = cells;
            _beside = beside;
            _cap = region.Count / 2;
            _taken.UnionWith(reserved);
            foreach (var c in cells)
            {
                if (c.Y == floorY && _taken.Add((c.X, c.Z)))
                {
                    _furniture++;
                }
            }

            InitWays(keepAsIs);
            _rng = new System.Random(SeedOf(region, floorY, cells));
        }

        /// <summary>The extras' own stream: positions and forms of the level-1 result, never block ids (those follow the
        /// content's key order) and never the caller's random stream.</summary>
        private static int SeedOf(IReadOnlyList<(int X, int Z)> region, int floorY, List<CosyCell> cells)
        {
            ulong h = 14695981039346656037UL;
            void Add(int v) => h = unchecked((h ^ StableHashing.Mix64(unchecked((ulong)(long)v))) * 1099511628211UL);
            Add(floorY);
            Add(region.Count);
            foreach (var (x, z) in region)
            {
                Add(x);
                Add(z);
            }

            foreach (var c in cells)
            {
                Add(c.X);
                Add(c.Y);
                Add(c.Z);
                Add(c.Shape);
            }

            return StableHashing.Seed32(h);
        }

        public void Dress(CosyKind kind)
        {
            switch (kind)
            {
                case CosyKind.Home:
                    SwapLight(onTable: true);
                    PlaceAgainstWall(_p.Cushion, BlockShape.Armchair, _p.CosyTint);
                    PlaceCarpet();
                    break;
                case CosyKind.Tavern:
                    SwapLight(onTable: false);
                    PlaceSofa();
                    PlaceStools();
                    break;
                case CosyKind.Hall:
                    SwapLight(onTable: false);
                    PlaceAgainstWall(_p.Joinery, BlockShape.Bookcase, 0);
                    PlaceAgainstWall(_p.Joinery, BlockShape.Trough, 0);
                    break;
                case CosyKind.Store:
                    PlaceShelves();
                    break;
            }
        }

        /// <summary>A piece upright (up-face +Y) with its local +Z toward the step (<paramref name="d"/>).</summary>
        private static int Upright(BlockShape shape, (int X, int Z) d)
            => ShapeCode.Pack((int)shape, ShapeCode.YawToward(d.X, d.Z), ShapeCode.UpPlusY);

        private bool Room(int cells) => _furniture + cells <= _cap;

        /// <summary>The sides of a cell at the edge of the room (no region cell beyond them), walls or not.</summary>
        private int EdgeSides((int X, int Z) c)
        {
            int n = 0;
            foreach (var d in Sides)
            {
                if (!_cells.Contains((c.X + d.X, c.Z + d.Z)))
                {
                    n++;
                }
            }

            return n;
        }

        /// <summary>True when the side <paramref name="d"/> of <paramref name="c"/> is a real wall a piece may lean on: the
        /// edge of the room, and — where the caller knows the surroundings — a solid plain wall cube there.</summary>
        private bool IsWall((int X, int Z) c, (int X, int Z) d)
        {
            int x = c.X + d.X, z = c.Z + d.Z;
            return !_cells.Contains((x, z)) && (_beside is null || _beside(x, _floorY, z) == Beside.Wall);
        }

        private int WallSides((int X, int Z) c)
        {
            int n = 0;
            foreach (var d in Sides)
            {
                if (IsWall(c, d))
                {
                    n++;
                }
            }

            return n;
        }

        /// <summary>The first wall side of a cell (in <see cref="Sides"/> order), or null for a cell without one.</summary>
        private (int X, int Z)? WallSide((int X, int Z) c)
        {
            foreach (var d in Sides)
            {
                if (IsWall(c, d))
                {
                    return d;
                }
            }

            return null;
        }

        private void Put((int X, int Z) c, ushort block, int shape, int tint)
        {
            _out.Add(new CosyCell(c.X, _floorY, c.Z, block, shape, tint));
            _taken.Add(c);
            _furniture++;
            if (Blocks(block, shape))
            {
                _blocked.Add(c);
            }
        }

        /// <summary>True when the palette's light can be told from every other plain-cube piece of level 1.</summary>
        private bool LightIsDistinct()
        {
            ushort l = _p.Light;
            return l != 0 && l != _p.Storage && l != _p.PlantAlt && l != _p.Terminal && l != _p.TerminalAlt
                && l != _p.Workbench && l != _p.Forge;
        }

        /// <summary>The room's floor light becomes a lamp: on the nearest table (<paramref name="onTable"/>, the floor cell
        /// is freed), else a floor lamp on its cell. One light in, one lamp out. A light or a table on a cell kept as level 1
        /// left it stays where it is (a floor lamp in the light's place takes up the same cell).</summary>
        private void SwapLight(bool onTable)
        {
            if (!LightIsDistinct())
            {
                return;
            }

            int i = _out.FindIndex(c => c.Block == _p.Light && c.Shape == 0 && c.Y == _floorY);
            if (i < 0)
            {
                return;
            }

            var light = _out[i];
            var cell = (light.X, light.Z);
            if (onTable && _p.TableLamp != 0 && !_keepAsIs.Contains(cell) && NearestTable(light) is { } table)
            {
                _out[i] = new CosyCell(table.X, _floorY + 1, table.Z, _p.TableLamp, 0, 0); // the cell over the table top
                _taken.Remove(cell);
                _blocked.Remove(cell);
                _furniture--;
            }
            else if (_p.FloorLamp != 0)
            {
                _out[i] = new CosyCell(light.X, light.Y, light.Z, _p.FloorLamp, 0, 0);
                if (!Blocks(_p.FloorLamp, 0))
                {
                    _blocked.Remove(cell);
                }
            }
        }

        private (int X, int Z)? NearestTable(CosyCell light)
        {
            (int X, int Z)? best = null;
            int bestDistance = int.MaxValue;
            foreach (var c in _out)
            {
                if (c.Block != _p.TableMaterial || c.Y != _floorY || ShapeCode.ShapeOf(c.Shape) != (int)BlockShape.Table
                    || _keepAsIs.Contains((c.X, c.Z)))
                {
                    continue;
                }

                int distance = System.Math.Abs(c.X - light.X) + System.Math.Abs(c.Z - light.Z);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = (c.X, c.Z);
                }
            }

            return best;
        }

        /// <summary>A store room: wall shelves on free wall cells, on top of every crate level 1 placed — the crates (and the
        /// loot in them) stay exactly as they are.</summary>
        private void PlaceShelves()
        {
            for (int i = 0; i < ShelfMax; i++)
            {
                PlaceAgainstWall(_p.Joinery, BlockShape.Shelf, 0);
            }
        }

        /// <summary>The free wall cells, shuffled on the extras' stream, cells with one wall before corners.</summary>
        private List<(int X, int Z)> WallCells()
        {
            var cells = new List<(int X, int Z)>();
            foreach (var c in _region)
            {
                if (!_taken.Contains(c) && WallSides(c) > 0)
                {
                    cells.Add(c);
                }
            }

            for (int i = cells.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }

            var ordered = cells.FindAll(c => WallSides(c) == 1);
            ordered.AddRange(cells.FindAll(c => WallSides(c) > 1));
            return ordered;
        }

        /// <summary>One piece with its back to a wall and a free cell in front of it (the armchair, the bookcase, the planter)
        /// — on a cell where it cuts no way through the room (<see cref="MayBlock"/>).</summary>
        private void PlaceAgainstWall(ushort block, BlockShape shape, int tint)
        {
            if (block == 0 || !Room(1))
            {
                return;
            }

            foreach (var c in WallCells())
            {
                var d = WallSide(c)!.Value;
                var front = (c.X - d.X, c.Z - d.Z);
                if (_cells.Contains(front) && !_taken.Contains(front) && MayBlock(new[] { c }))
                {
                    Put(c, block, Upright(shape, d), tint);
                    return;
                }
            }
        }
    }
}

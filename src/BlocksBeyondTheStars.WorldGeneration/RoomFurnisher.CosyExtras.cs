// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

public static partial class RoomFurnisher
{
    /// <summary>The sofa, the stools and the carpet of a level-2 room (#4341).</summary>
    private sealed partial class CosyRoom
    {
        /// <summary>The longest sofa: an end, two benches, an end.</summary>
        private const int SofaMax = 4;

        /// <summary>The most wall shelves a store room gets.</summary>
        private const int ShelfMax = 2;

        /// <summary>The most stools a counter gets.</summary>
        private const int StoolMax = 2;

        /// <summary>The largest carpet side.</summary>
        private const int CarpetMax = 3;

        /// <summary>
        /// A cushioned sofa along one wall: a straight run of free wall cells with that wall behind every cell and a free cell
        /// in front of every cell — the left end (as seen from the front, <see cref="BlockShape.SofaLeft"/>), benches, the right
        /// end. Three or four cells where a run that long exists, else a two-seater of the two ends.
        /// </summary>
        private void PlaceSofa()
        {
            if (_p.Cushion == 0)
            {
                return;
            }

            var runs = new List<((int X, int Z) Side, List<(int X, int Z)> Run)>();
            foreach (var d in Sides)
            {
                runs.AddRange(SofaRuns(d));
            }

            int longest = 0;
            foreach (var r in runs)
            {
                longest = System.Math.Max(longest, System.Math.Min(r.Run.Count, SofaMax));
            }

            for (int length = longest; length >= 2; length--)
            {
                if (!Room(length))
                {
                    continue;
                }

                // The middle of every run long enough, where the sofa cuts no way through the room (MayBlock).
                var fitting = new List<((int X, int Z) Side, List<(int X, int Z)> Cells)>();
                foreach (var (side, run) in runs)
                {
                    var cells = run.Count >= length ? run.GetRange((run.Count - length) / 2, length) : null;
                    if (cells != null && MayBlock(cells))
                    {
                        fitting.Add((side, cells));
                    }
                }

                if (fitting.Count == 0)
                {
                    continue;
                }

                var pick = fitting[_rng.Next(fitting.Count)];
                LaySofa(pick.Side, pick.Cells);
                return;
            }
        }

        /// <summary>The straight runs of cells a sofa could stand in with its back to the wall on <paramref name="d"/>.</summary>
        private List<((int X, int Z) Side, List<(int X, int Z)> Run)> SofaRuns((int X, int Z) d)
        {
            bool Fits((int X, int Z) c)
            {
                var front = (c.X - d.X, c.Z - d.Z);
                return !_taken.Contains(c) && IsWall(c, d) && _cells.Contains(front) && !_taken.Contains(front);
            }

            // Along the wall: x for a wall on ±Z, z for a wall on ±X; the line is the other coordinate.
            bool alongX = d.X == 0;
            var fits = new List<(int X, int Z)>();
            foreach (var c in _region)
            {
                if (Fits(c))
                {
                    fits.Add(c);
                }
            }

            fits.Sort((a, b) => alongX ? (a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X)) : (a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z)));
            var runs = new List<((int X, int Z) Side, List<(int X, int Z)> Run)>();
            List<(int X, int Z)>? run = null;
            (int X, int Z)? last = null;
            foreach (var c in fits)
            {
                bool next = last is { } p && (alongX ? p.Z == c.Z && p.X + 1 == c.X : p.X == c.X && p.Z + 1 == c.Z);
                if (!next)
                {
                    run = new List<(int X, int Z)>();
                    runs.Add((d, run));
                }

                run!.Add(c);
                last = c;
            }

            return runs.FindAll(r => r.Run.Count >= 2);
        }

        /// <summary>Lays a sofa on <paramref name="cells"/> (one straight run) with its back to the wall on <paramref name="d"/>.
        /// Seen from the front, the left end is the cell furthest along the form's local −X, which after the yaw (local +Z
        /// toward <paramref name="d"/>, <see cref="ShapeCode.YawDirection"/>) points along (−d.Z, d.X); it takes the left
        /// end form, the far end the right one, so both armrests stand at the outer ends.</summary>
        private void LaySofa((int X, int Z) d, List<(int X, int Z)> cells)
        {
            (int X, int Z) left = (-d.Z, d.X);
            cells.Sort((a, b) => ((b.X * left.X) + (b.Z * left.Z)).CompareTo((a.X * left.X) + (a.Z * left.Z)));
            for (int i = 0; i < cells.Count; i++)
            {
                var form = i == 0 ? BlockShape.SofaLeft : i == cells.Count - 1 ? BlockShape.SofaRight : BlockShape.Bench;
                Put(cells[i], _p.Cushion, Upright(form, d), _p.CosyTint);
            }
        }

        /// <summary>Stools in front of the counter: a free neighbour of a counter cell (one in the open before one at the
        /// room's edge) where a stool cuts no way through the room, the stool's back away from the counter, so whoever sits
        /// faces it.</summary>
        private void PlaceStools()
        {
            if (_p.Joinery == 0 || _p.Counter == 0)
            {
                return;
            }

            var counter = _out.FindAll(c => c.Block == _p.Counter && c.Y == _floorY && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Slab);
            int stools = 0;
            foreach (var c in counter)
            {
                if (stools >= StoolMax || !Room(1))
                {
                    return;
                }

                if (FreeNeighbour((c.X, c.Z)) is { } seat)
                {
                    Put(seat, _p.Joinery, Upright(BlockShape.Stool, (seat.X - c.X, seat.Z - c.Z)), 0);
                    stools++;
                }
            }
        }

        private (int X, int Z)? FreeNeighbour((int X, int Z) c)
        {
            (int X, int Z)? atWall = null;
            foreach (var d in Sides)
            {
                var n = (c.X + d.X, c.Z + d.Z);
                if (!_cells.Contains(n) || _taken.Contains(n) || !MayBlock(new[] { n }))
                {
                    continue;
                }

                if (EdgeSides(n) == 0)
                {
                    return n;
                }

                atWall ??= n;
            }

            return atWall;
        }

        /// <summary>
        /// A dyed carpet in the middle of a home: the largest rectangle (up to 3 × 3, at least two cells) of free cells away
        /// from the walls, the one nearest the middle of the room. The reserved cells and the cells kept as level 1 left them
        /// stay bare, so a room whose middle is the resident's spot gets a runner beside it. A carpet is walked on: it never
        /// counts as furniture.
        /// </summary>
        private void PlaceCarpet()
        {
            if (_p.Carpet == 0)
            {
                return;
            }

            var free = new HashSet<(int X, int Z)>();
            int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
            foreach (var c in _region)
            {
                minX = System.Math.Min(minX, c.X);
                maxX = System.Math.Max(maxX, c.X);
                minZ = System.Math.Min(minZ, c.Z);
                maxZ = System.Math.Max(maxZ, c.Z);
                if (!_taken.Contains(c) && !_keepAsIs.Contains(c) && EdgeSides(c) == 0)
                {
                    free.Add(c);
                }
            }

            if (BestCarpet(free, minX + maxX, minZ + maxZ) is not { } best)
            {
                return;
            }

            int shape = ShapeCode.Pack(PropShapes.DefaultPlaceShape("rug"), 0, ShapeCode.UpPlusY);
            for (int x = best.X; x < best.X + best.W; x++)
            {
                for (int z = best.Z; z < best.Z + best.L; z++)
                {
                    _out.Add(new CosyCell(x, _floorY, z, _p.Carpet, shape, _p.CosyTint));
                    _taken.Add((x, z));
                }
            }
        }

        /// <summary>The carpet's rectangle: most cells first, then nearest the room's middle (<paramref name="mid2X"/>,
        /// <paramref name="mid2Z"/>, doubled so a middle between two cells stays an integer), then region order.</summary>
        private (int X, int Z, int W, int L)? BestCarpet(HashSet<(int X, int Z)> free, int mid2X, int mid2Z)
        {
            (int X, int Z, int W, int L)? best = null;
            long bestScore = long.MinValue;
            foreach (var a in _region)
            {
                if (!free.Contains(a))
                {
                    continue;
                }

                for (int w = 1; w <= CarpetMax; w++)
                {
                    for (int l = 1; l <= CarpetMax; l++)
                    {
                        if (w * l < 2 || !AllFree(free, a.X, a.Z, w, l))
                        {
                            continue;
                        }

                        long dx = (2 * a.X) + w - 1 - mid2X, dz = (2 * a.Z) + l - 1 - mid2Z;
                        long score = (w * l * 10000L) - (dx * dx) - (dz * dz);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = (a.X, a.Z, w, l);
                        }
                    }
                }
            }

            return best;
        }

        private static bool AllFree(HashSet<(int X, int Z)> free, int x0, int z0, int w, int l)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                for (int z = z0; z < z0 + l; z++)
                {
                    if (!free.Contains((x, z)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}

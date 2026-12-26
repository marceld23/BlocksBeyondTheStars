// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The two eye-catchers of terrain generation 62 that are built block by block (WorldGenerator.EyeCatchersGen62.cs says where they
/// stand): a tor of stacked, weathered rocks and a group of leaning crystal shafts. Pure functions of a hash; row 1 is the first
/// row over the ground. Every cell rests on the cell below it or touches one beside it that does, so nothing hangs in the air.
/// </summary>
internal static class EyeCatcherShapes
{
    /// <summary>The farthest any cell lies from the middle, loose stones included.</summary>
    public const int Reach = 6;

    /// <summary>The highest row either shape may fill.</summary>
    public const int MaxRise = 9;

    private const int Half = 5, Span = (2 * Half) + 1; // the grid a tor's rows are worked out on
    private const double BalancedChance = 0.25;

    private static readonly (int X, int Z)[] Sides = { (1, 0), (0, 1), (-1, 0), (0, -1) };

    /// <summary>Where loose stones may lie around a tor's foot.</summary>
    private static readonly (int X, int Z)[] FallenSpots =
    {
        (5, 1), (4, 4), (1, 5), (-2, 6), (-4, 3), (-5, -1), (-4, -4), (-1, -5), (2, -6), (4, -3),
    };

    /// <summary>One block of a tor: an outline with rounded corners and its rows.</summary>
    private struct Slab
    {
        public int Rows;
        public double X, Z, HalfX, HalfZ;

        public readonly bool Covers(int x, int z)
        {
            double u = (x - X) / HalfX, v = (z - Z) / HalfZ;
            return (u * u * u * u) + (v * v * v * v) <= 1.0;
        }
    }

    /// <summary>A tor, 5 to 9 high: two or three weathered blocks on top of each other, each smaller than the one it lies on — or
    /// now and then a slim neck under a wider cap.</summary>
    public static List<(int X, int Y, int Z)> Tor(ulong hash)
    {
        var cells = new List<(int, int, int)>(128);
        bool[] below = new bool[Span * Span], row = new bool[Span * Span];
        int y = 0;
        var slabs = TorSlabs(hash);
        for (int s = 0; s < slabs.Length; s++)
        {
            for (int r = 0; r < slabs[s].Rows; r++)
            {
                // Weather eats the corners at a block's top and along the joint under it: that is what makes them read as separate.
                bool worn = r == slabs[s].Rows - 1 || (r == 0 && s > 0);
                y++;
                LayRow(slabs[s], y, worn ? hash : 0UL, below, row, cells);
                (below, row) = (row, below);
            }
        }

        return cells;
    }

    /// <summary>The columns of two or three loose stones that came down from the tor.</summary>
    public static List<(int X, int Z)> Fallen(ulong hash)
    {
        var stones = new List<(int, int)>(3);
        int n = 2 + (int)(Unit(hash, 40) * 2.0), at = (int)(Unit(hash, 41) * FallenSpots.Length);
        for (int i = 0; i < n; i++)
        {
            stones.Add(FallenSpots[(at + (i * 3) + (i * (int)(Unit(hash, 42) * 2.0))) % FallenSpots.Length]);
        }

        return stones;
    }

    /// <summary>A crystal group, 4 to 6 high: one shaft in the middle and two or three short ones round it, all leaning outward.
    /// Few blocks on purpose, they are income.</summary>
    public static List<(int X, int Y, int Z)> CrystalGroup(ulong hash)
    {
        var cells = new List<(int, int, int)>(24);
        int lean = (int)(Unit(hash, 50) * 4.0), height = 4 + (int)(Unit(hash, 51) * 3.0);
        AddShaft(cells, 0, 0, Sides[lean], height, height / 2);
        int others = 2 + (int)(Unit(hash, 52) * 2.0);
        for (int i = 0; i < others; i++)
        {
            var side = Sides[(lean + 1 + i) & 3];
            int size = height > 4 && Unit(hash, 53 + i) < 0.4 ? 4 : 3;
            AddShaft(cells, side.X, side.Z, side, size, size - 2 + (i & 1));
        }

        return cells;
    }

    /// <summary>A number in [0, 1) from a hash, one per <paramref name="n"/>.</summary>
    public static double Unit(ulong hash, int n)
        => (StableHashing.Mix64(unchecked(hash + ((ulong)(n + 1) * 0x9E3779B97F4A7C15UL))) >> 11) * (1.0 / (1UL << 53));

    private static Slab[] TorSlabs(ulong hash)
    {
        bool balanced = Unit(hash, 0) < BalancedChance;
        int n = balanced || Unit(hash, 1) < 0.55 ? 3 : 2;
        int total = n == 3 ? 6 + (int)(Unit(hash, 2) * 4.0) : 5 + (int)(Unit(hash, 2) * 2.0);
        bool turned = Unit(hash, 3) < 0.5;
        var slabs = new Slab[n];
        double x = 0.0, z = 0.0;
        for (int s = 0; s < n; s++)
        {
            double longer = s == 0 ? 2.7 + (Unit(hash, 4) * 0.7) : s == 1 ? 2.1 + (Unit(hash, 5) * 0.6) : 1.6 + (Unit(hash, 6) * 0.6);
            double shorter = s == 0 ? 2.1 + (Unit(hash, 7) * 0.7) : s == 1 ? 1.8 + (Unit(hash, 8) * 0.5) : 1.3 + (Unit(hash, 9) * 0.5);
            if (balanced && s > 0)
            {
                (longer, shorter) = s == 1 ? (1.3, 1.3) : (2.2 + (Unit(hash, 6) * 0.4), 1.7 + (Unit(hash, 9) * 0.4));
            }

            if (s > 0)
            {
                x += ((int)(Unit(hash, 10 + s) * 3.0) - 1) * 0.5;
                z += ((int)(Unit(hash, 13 + s) * 3.0) - 1) * 0.5;
            }

            // The rows that do not divide evenly go to the lower blocks; a neck stays short.
            int rows = balanced ? (s == 1 ? 1 + (total / 8) : s == 0 ? (total + 1) / 3 : total - ((total + 1) / 3) - 1 - (total / 8))
                : (total / n) + (s < total % n ? 1 : 0);
            slabs[s] = new Slab { Rows = rows, X = x, Z = z, HalfX = turned ? shorter : longer, HalfZ = turned ? longer : shorter };
        }

        return slabs;
    }

    /// <summary>Lays one row: first the cells that rest on the row below, then those one step out that lean on them.</summary>
    private static void LayRow(in Slab slab, int y, ulong wear, bool[] below, bool[] row, List<(int, int, int)> cells)
    {
        System.Array.Clear(row, 0, row.Length);
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < row.Length; i++)
            {
                int x = (i / Span) - Half, z = (i % Span) - Half;
                if (row[i] || !slab.Covers(x, z) || (wear != 0UL && WornAway(slab, wear, x, y, z)))
                {
                    continue;
                }

                bool rests = y == 1 || below[i];
                if (pass == 0 ? rests : !rests && RestsBeside(below, row, x, z))
                {
                    row[i] = true;
                    cells.Add((x, y, z));
                }
            }
        }
    }

    private static bool RestsBeside(bool[] below, bool[] row, int x, int z)
    {
        foreach (var (dx, dz) in Sides)
        {
            int nx = x + dx + Half, nz = z + dz + Half;
            if (nx >= 0 && nx < Span && nz >= 0 && nz < Span && below[(nx * Span) + nz] && row[(nx * Span) + nz])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether weather took a cell at a block's edge. Its core stays, or the blocks above would have nothing to lie on.</summary>
    private static bool WornAway(in Slab slab, ulong wear, int x, int y, int z)
    {
        if (System.Math.Abs(x - slab.X) < 0.8 && System.Math.Abs(z - slab.Z) < 0.8)
        {
            return false;
        }

        int open = 0;
        foreach (var (dx, dz) in Sides)
        {
            open += slab.Covers(x + dx, z + dz) ? 0 : 1;
        }

        return open > 0 && Unit(wear, 100 + (y * 256) + ((x + 8) * 16) + z + 8) < (open > 1 ? 0.7 : 0.18);
    }

    /// <summary>One shaft: straight up to <paramref name="bend"/>, then a step to the side; the two halves share that row, so they
    /// touch with their faces.</summary>
    private static void AddShaft(List<(int, int, int)> cells, int x, int z, (int X, int Z) lean, int height, int bend)
    {
        for (int y = 1; y <= height; y++)
        {
            if (y <= bend)
            {
                AddOnce(cells, (x, y, z));
            }

            if (y >= bend)
            {
                AddOnce(cells, (x + lean.X, y, z + lean.Z));
            }
        }
    }

    private static void AddOnce(List<(int, int, int)> cells, (int, int, int) cell)
    {
        if (!cells.Contains(cell))
        {
            cells.Add(cell);
        }
    }
}

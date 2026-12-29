// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One engine of a hull: the touching engine cells and the opening its exhaust leaves through, a full rectangle of cells in
    /// one plane with nothing right behind it. The bell and the plume both stand on this rectangle.</summary>
    internal readonly struct EngineGroup
    {
        public EngineGroup(IReadOnlyList<(int X, int Y, int Z)> cells, int openCells, int x, int y, int z, int w, int h)
        {
            Cells = cells;
            OpenCells = openCells;
            X = x;
            Y = y;
            Z = z;
            W = w;
            H = h;
        }

        public IReadOnlyList<(int X, int Y, int Z)> Cells { get; }

        /// <summary>How many of the cells have open space behind them, in the rectangle or not.</summary>
        public int OpenCells { get; }

        /// <summary>The lowest cell of the opening.</summary>
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        /// <summary>The opening's size in cells; 0 when the engine is walled in.</summary>
        public int W { get; }

        public int H { get; }

        public bool HasOpening => W > 0;
    }

    /// <summary>Finds the engines of a hull (<see cref="EngineGroup"/>): engine cells that touch by a face are one engine.</summary>
    internal static class EngineGroups
    {
        public static List<EngineGroup> Find(IEnumerable<(int X, int Y, int Z)> engineCells, Func<int, int, int, bool> occupied)
        {
            var groups = new List<EngineGroup>();
            foreach (var cells in Split(engineCells, corners: false))
            {
                groups.Add(Open(cells, occupied));
            }

            return groups;
        }

        /// <summary>The cells in connected parts: by their faces, or (<paramref name="corners"/>) by edges and corners too.</summary>
        public static List<List<(int X, int Y, int Z)>> Split(IEnumerable<(int X, int Y, int Z)> engineCells, bool corners)
        {
            var left = new HashSet<(int X, int Y, int Z)>(engineCells);
            var order = new List<(int X, int Y, int Z)>(left);
            order.Sort();
            var stack = new Stack<(int X, int Y, int Z)>();
            var parts = new List<List<(int X, int Y, int Z)>>();
            foreach (var start in order)
            {
                if (!left.Remove(start))
                {
                    continue;
                }

                var part = new List<(int X, int Y, int Z)>();
                stack.Push(start);
                while (stack.Count > 0)
                {
                    var c = stack.Pop();
                    part.Add(c);
                    for (int i = 0; i < 27; i++)
                    {
                        int dx = (i % 3) - 1, dy = ((i / 3) % 3) - 1, dz = (i / 9) - 1;
                        if (!corners && Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz) != 1)
                        {
                            continue;
                        }

                        var n = (c.X + dx, c.Y + dy, c.Z + dz);
                        if (left.Remove(n))
                        {
                            stack.Push(n);
                        }
                    }
                }

                parts.Add(part);
            }

            return parts;
        }

        /// <summary>The largest full rectangle of cells with open space behind them. Of equal ones the squarer, then the one furthest astern,
        /// then the lowest x and y, so the same hull always gets the same answer.</summary>
        private static EngineGroup Open(List<(int X, int Y, int Z)> cells, Func<int, int, int, bool> occupied)
        {
            var open = new HashSet<(int X, int Y, int Z)>();
            foreach (var c in cells)
            {
                if (!occupied(c.X, c.Y, c.Z - 1))
                {
                    open.Add(c);
                }
            }

            var best = (Area: 0, Short: 0, Z: 0, X: 0, Y: 0, W: 0, H: 0);
            foreach (var c in open)
            {
                int height = int.MaxValue;
                for (int w = 1; open.Contains((c.X + w - 1, c.Y, c.Z)); w++)
                {
                    int column = 0;
                    while (column < height && open.Contains((c.X + w - 1, c.Y + column, c.Z)))
                    {
                        column++;
                    }

                    height = column;
                    var found = (Area: w * height, Short: Math.Min(w, height), c.Z, c.X, c.Y, W: w, H: height);
                    if (Better(found, best))
                    {
                        best = found;
                    }
                }
            }

            return new EngineGroup(cells, open.Count, best.X, best.Y, best.Z, best.W, best.H);
        }

        private static bool Better((int Area, int Short, int Z, int X, int Y, int W, int H) a, (int Area, int Short, int Z, int X, int Y, int W, int H) b)
        {
            if (a.Area != b.Area)
            {
                return a.Area > b.Area;
            }

            if (a.Short != b.Short)
            {
                return a.Short > b.Short;
            }

            return (a.Z, a.X, a.Y).CompareTo((b.Z, b.X, b.Y)) < 0;
        }
    }
}

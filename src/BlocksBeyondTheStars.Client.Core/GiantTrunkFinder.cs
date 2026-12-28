// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Finds the giant trunks around a place and tells the conifers among them (#4729). All giants share one leaf block, so
    /// only the build of the whole tree says which it is.
    /// <para>A trunk is a square of at least 3 x 3 giant logs, layer upon layer. A conifer carries two leaf cells on its axis with
    /// nothing beside the lower one, and its leaves close around the trunk on every third layer only; the hollow crowns of the
    /// other giants have neither.</para>
    /// <para>Every chunk around a tree asks on its own and has to get the same answer, or a face between two chunks goes missing. So the
    /// answer rests on the whole trunk and not on the layer where the search met it, and it holds while a player digs: a square
    /// needs its four corners and half of its logs, the widest one that a quarter of the layers show counts (a branch or a root widens
    /// a few only), and a trunk goes on over a gap of up to <see cref="Gap"/> layers. Corners a player placed do not count, so a
    /// pillar out of placed logs is no tree.</para>
    /// </summary>
    public sealed class GiantTrunkFinder
    {
        /// <summary>The widest crown, with the leaves at its branches' ends.</summary>
        public const int CrownReach = 13;

        /// <summary>The layers without a log over which a trunk goes on.</summary>
        public const int Gap = 4;

        /// <summary>How far below its lowest log a cut trunk still counts for the leaves around it.</summary>
        public const int CutReach = 24;

        private const int Step = 3;          // no trunk is thinner, so a grid of this step meets every one
        private const int Widest = 5, Tallest = 64;
        private const int Enough = 16;       // so many layers show a square for sure, however tall the trunk
        private const int ColumnSearch = 16; // how far up and down a column the search for an intact square goes

        private readonly List<GiantTrunk> _trunks = new List<GiantTrunk>();
        private readonly HashSet<(int X, int Z)> _noTrunk = new HashSet<(int X, int Z)>();
        private Func<int, int, int, BlockId> _world = null!;
        private Func<int, int, int, bool> _edited = null!;
        private ushort _log, _leaves;
        private Vector3i _origin;
        private int _looked;

        /// <summary>The trunks found since the last <see cref="Begin"/>.</summary>
        public IReadOnlyList<GiantTrunk> Trunks => _trunks;

        /// <summary>Starts over. <paramref name="edited"/> tells the cells that hold a stored edit; <paramref name="chunkOrigin"/> is the
        /// chunk <see cref="TryTree"/> and <see cref="FormOf"/> are asked for.</summary>
        public void Begin(Func<int, int, int, BlockId> world, Func<int, int, int, bool> edited, ushort log, ushort leaves, Vector3i chunkOrigin = default)
        {
            _world = world;
            _edited = edited;
            _log = log;
            _leaves = leaves;
            _origin = chunkOrigin;
            _looked = 0;
            _trunks.Clear();
        }

        /// <summary>Drops the references to the world.</summary>
        public void End()
        {
            _world = null!;
            _edited = null!;
        }

        /// <summary>What a leaf cell of the chunk, or one beside it, is drawn as, and the conifer it belongs to.</summary>
        public GiantLeafForm FormOf(int x, int y, int z, out GiantTrunk tree)
        {
            if (!TryTree(x, y, z, out tree) || !tree.Conifer || _edited(x, y, z))
            {
                return GiantLeafForm.Cube;
            }

            int dx = x - tree.X, dz = z - tree.Z;
            if (dx == 0 && dz == 0)
            {
                return y > tree.Top && _world(x, y + 1, z).IsAir ? GiantLeafForm.Spire : GiantLeafForm.Cube;
            }

            return Outermost(x, y, z, dx, dz) ? GiantLeafForm.Bough : GiantLeafForm.Cube;
        }

        /// <summary>Whether a side that faces away from the axis looks into air: only the skin of the crown wears boughs. A cell with
        /// air across its corner alone stands behind two of them.</summary>
        public bool Outermost(int x, int y, int z, float dx, float dz)
        {
            float ax = Math.Abs(dx), az = Math.Abs(dz);
            int sx = ax * 2f >= az ? Math.Sign(dx) : 0, sz = az * 2f >= ax ? Math.Sign(dz) : 0;
            return (sx != 0 && _world(x + sx, y, z).IsAir) || (sz != 0 && _world(x, y, z + sz).IsAir);
        }

        /// <summary>Whether an empty cell beside a conifer's trunk once held a leaf: a player cut it out, and no bough may stand in for it. The
        /// layers of the crown are round, so a leaf as far from the axis on another side tells the same as the measure of the cone.</summary>
        public bool LeafCut(in GiantTrunk tree, int dx, int y, int dz)
        {
            if (y > tree.Top)
            {
                return false;
            }

            bool grew = tree.CrownGrew(dx, dz, y);
            for (int i = 0; i < 8 && !grew; i++)
            {
                int a = (i & 1) == 0 ? dx : -dx, b = (i & 2) == 0 ? dz : -dz;
                grew = (i & 4) == 0 ? IsLeaf(tree.X + a, y, tree.Z + b) : IsLeaf(tree.X + b, y, tree.Z + a);
            }

            return grew;
        }

        /// <summary>The tree a leaf cell of the chunk belongs to: the nearest trunk decides, whatever tree it carries; of two pieces of one
        /// trunk the upper one.</summary>
        public bool TryTree(int x, int y, int z, out GiantTrunk tree)
        {
            const int reach = CrownReach + 2, n = WorldConstants.ChunkSize;
            if (_looked == 0)
            {
                _looked = 1;
                Look(_origin.X - reach, _origin.X + n - 1 + reach, _origin.Y - 3, _origin.Y + n - 1, _origin.Z - reach, _origin.Z + n - 1 + reach);
            }

            if (!Nearest(x, y, z, out tree) && _looked == 1)
            {
                _looked = 2; // the trunk beside the chunk was cut out: what is left of it stands above
                Look(_origin.X - reach, _origin.X + n - 1 + reach, _origin.Y + n, _origin.Y + n + CutReach, _origin.Z - reach, _origin.Z + n - 1 + reach);
                return Nearest(x, y, z, out tree);
            }

            return tree.Hi > tree.Lo;
        }

        /// <summary>Finds every trunk with a log in a box of cells and adds it to <see cref="Trunks"/>.</summary>
        public void Look(int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
        {
            _noTrunk.Clear();
            for (int y = minY; y <= maxY; y++)
            {
                int shift = ((y % Step) + Step) % Step; // the grid moves from layer to layer, or it could run down a shaft in the trunk
                for (int z = minZ - shift; z < maxZ + Step; z += Step)
                {
                    for (int x = minX - shift; x < maxX + Step; x += Step)
                    {
                        if (IsLog(x, y, z) && !Known(x, y, z) && InLogs(x, y, z) && !_noTrunk.Contains((x, z)))
                        {
                            Add(x, y, z);
                        }
                    }
                }
            }
        }

        private void Add(int x, int y, int z)
        {
            if (!TryTrunk(x, y, z, out var trunk))
            {
                _noTrunk.Add((x, z));
                return;
            }

            foreach (var known in _trunks)
            {
                if (known.X == trunk.X && known.Z == trunk.Z && known.Top == trunk.Top)
                {
                    return;
                }
            }

            _trunks.Add(trunk);
        }

        private bool Nearest(int x, int y, int z, out GiantTrunk tree)
        {
            tree = default;
            int best = (CrownReach * CrownReach) + 1;
            foreach (var t in _trunks)
            {
                int dx = x - t.X, dz = z - t.Z, d2 = (dx * dx) + (dz * dz);
                if (t.Covers(y) && (d2 < best || (d2 == best && t.Top > tree.Top && tree.Hi > tree.Lo)))
                {
                    best = d2;
                    tree = t;
                }
            }

            return tree.Hi > tree.Lo;
        }

        private bool Known(int x, int y, int z)
        {
            foreach (var t in _trunks)
            {
                if (y >= t.Low && y <= t.Top && x >= t.X + t.Lo && x <= t.X + t.Hi && z >= t.Z + t.Lo && z <= t.Z + t.Hi)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A cell of a trunk has logs beside it on both axes; most cells of a branch do not.</summary>
        private bool InLogs(int x, int y, int z)
            => (IsLog(x - 1, y, z) || IsLog(x + 1, y, z)) && (IsLog(x, y, z - 1) || IsLog(x, y, z + 1));

        /// <summary>Reads the trunk a log stands in.</summary>
        private bool TryTrunk(int x, int y, int z, out GiantTrunk trunk)
        {
            trunk = default;
            if (!FirstSquare(x, y, z, out var square, out int level))
            {
                return false;
            }

            int low = level, top = level;
            for (bool wider = true; wider;)
            {
                Walk(square, level, out low, out top, out int layers);
                wider = Grow(ref square, low, top, layers);
            }

            trunk = Read(square, low, top);
            return true;
        }

        /// <summary>The nearest layer with a 3 x 3 square of a trunk around the column, along the column while nothing else fills it.</summary>
        private bool FirstSquare(int x, int y, int z, out Square square, out int level)
        {
            bool up = true, down = true;
            for (int d = 0; d <= ColumnSearch && (up || down); d++)
            {
                up &= Open(x, y + d, z);
                down &= Open(x, y - d, z);
                if ((up && SquareAt(x, level = y + d, z, out square)) || (down && SquareAt(x, level = y - d, z, out square)))
                {
                    return true;
                }
            }

            square = default;
            level = 0;
            return false;
        }

        private bool SquareAt(int x, int y, int z, out Square square)
        {
            for (int i = 0; i < 9; i++)
            {
                square = new Square(x - (i % 3), z - (i / 3), 3);
                if (Holds(square, y))
                {
                    Walk(square, y, out int low, out int top, out int layers);
                    if (Common(square, low, top, layers))
                    {
                        return true;
                    }
                }
            }

            square = default;
            return false;
        }

        /// <summary>Follows a trunk from one layer to both its ends and counts the layers with a log.</summary>
        private void Walk(in Square square, int from, out int low, out int top, out int layers)
        {
            layers = 0;
            top = low = from;
            for (int y = from; y - top <= Gap + 1 && y - from <= Tallest; y++)
            {
                if (HasLog(square, y))
                {
                    top = y;
                    layers++;
                }
            }

            for (int y = from - 1; low - y <= Gap + 1 && from - y <= Tallest; y--)
            {
                if (HasLog(square, y))
                {
                    low = y;
                    layers++;
                }
            }
        }

        /// <summary>Whether a quarter of a trunk's layers show the square.</summary>
        private bool Common(in Square square, int low, int top, int layers)
        {
            int held = 0;
            for (int y = top; y >= low; y--)
            {
                if (Holds(square, y) && (++held >= Enough || held * 4 >= layers))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Grow(ref Square square, int low, int top, int layers)
        {
            for (int i = 0; i < 4 && square.Width < Widest; i++)
            {
                var wider = new Square(square.X - (i & 1), square.Z - (i >> 1), square.Width + 1);
                if (Common(wider, low, top, layers))
                {
                    square = wider;
                    return true;
                }
            }

            return false;
        }

        /// <summary>What the leaves around a trunk say about the tree.</summary>
        private GiantTrunk Read(in Square square, int low, int top)
        {
            int half = square.Width / 2, x = square.X + half, z = square.Z + half; // where the generator puts the axis
            int lo = -half, hi = square.Width - half - 1, foot = low;
            while (foot > low - CutReach && Open(x, foot - 1, z))
            {
                foot--;
            }

            int full = GiantTrunk.NoLayer;
            for (int y = top; y >= foot + 3 && full == GiantTrunk.NoLayer; y--)
            {
                if (Beside(x, y, z, lo, hi) >= 3 && Beside(x, y - 1, z, lo, hi) <= 1 && Beside(x, y - 2, z, lo, hi) <= 1
                    && Beside(x, y - 3, z, lo, hi) >= 3)
                {
                    full = y;
                }
            }

            int leaves = (IsLeaf(x, top + 1, z) ? 1 : 0) + (IsLeaf(x, top + 2, z) ? 1 : 0);
            bool tip = leaves >= (full != GiantTrunk.NoLayer ? 1 : 2) && !IsLeaf(x, top + 3, z)
                && !IsLeaf(x + 1, top + 1, z) && !IsLeaf(x - 1, top + 1, z) && !IsLeaf(x, top + 1, z + 1) && !IsLeaf(x, top + 1, z - 1);
            return new GiantTrunk(x, z, lo, hi, foot, low, top, tip, full);
        }

        /// <summary>On how many of its four sides leaves touch the trunk in this layer.</summary>
        private int Beside(int x, int y, int z, int lo, int hi)
            => (IsLeaf(x + lo - 1, y, z) ? 1 : 0) + (IsLeaf(x + hi + 1, y, z) ? 1 : 0)
               + (IsLeaf(x, y, z + lo - 1) ? 1 : 0) + (IsLeaf(x, y, z + hi + 1) ? 1 : 0);

        /// <summary>Whether the square is a layer of a trunk: its four corners grew there, and in between stand logs or holes.</summary>
        private bool Holds(in Square s, int y)
        {
            int far = s.Width - 1;
            if (!Grown(s.X, y, s.Z) || !Grown(s.X + far, y, s.Z) || !Grown(s.X, y, s.Z + far) || !Grown(s.X + far, y, s.Z + far))
            {
                return false;
            }

            int logs = 0;
            for (int i = 0; i < s.Width * s.Width; i++)
            {
                int x = s.X + (i % s.Width), z = s.Z + (i / s.Width);
                if (IsLog(x, y, z))
                {
                    logs++;
                }
                else if (!Open(x, y, z))
                {
                    return false;
                }
            }

            return logs * 2 >= s.Width * s.Width;
        }

        private bool HasLog(in Square s, int y)
        {
            for (int i = 0; i < s.Width * s.Width; i++)
            {
                if (Grown(s.X + (i % s.Width), y, s.Z + (i / s.Width)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A cell that can be a hole in a trunk, or a log of it: nothing that grew there on its own.</summary>
        private bool Open(int x, int y, int z)
        {
            var id = _world(x, y, z);
            return id.IsAir || id.Value == _log || _edited(x, y, z);
        }

        private bool Grown(int x, int y, int z) => IsLog(x, y, z) && !_edited(x, y, z);

        private bool IsLog(int x, int y, int z) => _world(x, y, z).Value == _log;

        private bool IsLeaf(int x, int y, int z) => _world(x, y, z).Value == _leaves;

        /// <summary>A layer of a trunk by its lowest corner.</summary>
        private readonly struct Square
        {
            public Square(int x, int z, int width)
            {
                X = x;
                Z = z;
                Width = width;
            }

            public int X { get; }

            public int Z { get; }

            public int Width { get; }
        }
    }
}

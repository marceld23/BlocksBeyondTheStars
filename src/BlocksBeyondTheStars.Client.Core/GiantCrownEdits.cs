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
    /// Which chunks have to be meshed again because something changed in or beside a giant tree (#4729). A crown spans many
    /// chunks, and each decides by the whole tree what its leaves are drawn as (<see cref="GiantTrunkFinder"/>). A chunk that kept
    /// an old answer beside one with a new answer would leave a hole in the crown. So the trunks near the change are read before and
    /// after it, and only when the crown itself reads differently all its chunks are named.
    /// </summary>
    public sealed class GiantCrownEdits
    {
        private const int Beside = 4;   // from a trunk's axis to the last cell a bough at its bare end looks at
        private const int Layers = 8;   // the layers up and down in which the trunk beside a change is looked for
        private static readonly (int X, int Y, int Z)[] Behind = { (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0) }; // whose form looks at a cell
        private static readonly GiantTrunk[] None = Array.Empty<GiantTrunk>();

        private GiantTrunkFinder? _finder; // made when a giant tree is at hand: most changes are far from one
        private readonly Func<int, int, int, BlockId> _world;
        private readonly Func<int, int, int, bool> _edited;
        private readonly ushort _log, _leaves;
        private readonly int _circumference;

        public GiantCrownEdits(Func<int, int, int, BlockId> world, Func<int, int, int, bool> edited, ushort log, ushort leaves, int circumference)
        {
            _world = world;
            _edited = edited;
            _log = log;
            _leaves = leaves;
            _circumference = circumference;
        }

        /// <summary>The conifers a change of this cell may touch, read before the change; null where no giant tree is at hand.</summary>
        public GiantTrunk[]? Before(int x, int y, int z)
        {
            bool near = OfGiant(x, y, z) || OfGiant(x + 1, y, z) || OfGiant(x - 1, y, z) || OfGiant(x, y + 1, z) || OfGiant(x, y - 1, z)
                || OfGiant(x, y, z + 1) || OfGiant(x, y, z - 1);
            return near ? Conifers(_world, x, x, y - Layers, y + Layers, z, z) : null;
        }

        /// <summary>The chunks to mesh again after the change, besides the ones of the cell and its six neighbours.</summary>
        public void After(GiantTrunk[] before, int x, int y, int z, HashSet<ChunkCoord> into)
        {
            // A leaf at the skin that goes makes the one behind it a bough, and that one's neighbours have to draw their face toward it.
            foreach (var (bx, by, bz) in Behind)
            {
                if (_world(x + bx, y + by, z + bz).Value == _leaves)
                {
                    AddChunk(x + (2 * bx), y + (2 * by), z + (2 * bz), into);
                    foreach (var (cx, cy, cz) in Behind)
                    {
                        AddChunk(x + bx + cx, y + by + cy, z + bz + cz, into);
                    }

                    AddChunk(x + bx, y + by + 1, z + bz, into);
                }
            }

            var after = Conifers(_world, x, x, y - Layers, y + Layers, z, z);
            AddChanged(before, after, into);
            AddChanged(after, before, into);
            AddCaps(after, y, y, into);
        }

        /// <summary>The chunks that were meshed without a chunk that has just streamed in and read a crown differently now. Only a conifer
        /// asks: the leaves of the other giants are cubes whatever arrives.</summary>
        public void Arrived(Vector3i origin, HashSet<ChunkCoord> into)
        {
            const int last = WorldConstants.ChunkSize - 1;
            bool Inside(int x, int y, int z) => x >= origin.X && x <= origin.X + last && y >= origin.Y && y <= origin.Y + last && z >= origin.Z && z <= origin.Z + last;
            var now = Conifers(_world, origin.X, origin.X + last, origin.Y - 3, origin.Y + last, origin.Z, origin.Z + last);
            if (now.Length == 0)
            {
                return;
            }

            var without = Conifers((x, y, z) => Inside(x, y, z) ? BlockId.Air : _world(x, y, z),
                origin.X, origin.X + last, origin.Y - 3 - GiantTrunkFinder.Gap, origin.Y + last + GiantTrunkFinder.Gap, origin.Z, origin.Z + last);
            AddChanged(now, without, into);
            AddCaps(now, origin.Y, origin.Y + last, into);
        }

        private bool OfGiant(int x, int y, int z)
        {
            var id = _world(x, y, z);
            return id.Value == _leaves || id.Value == _log;
        }

        private GiantTrunk[] Conifers(Func<int, int, int, BlockId> world, int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
        {
            _finder ??= new GiantTrunkFinder();
            _finder.Begin(world, _edited, _log, _leaves);
            _finder.Look(minX - Beside, maxX + Beside, minY, maxY, minZ - Beside, maxZ + Beside);
            _finder.End();
            List<GiantTrunk>? found = null;
            foreach (var trunk in _finder.Trunks)
            {
                if (trunk.Conifer)
                {
                    (found ??= new List<GiantTrunk>()).Add(trunk);
                }
            }

            return found?.ToArray() ?? None;
        }

        /// <summary>The chunks of every crown of <paramref name="these"/> that <paramref name="others"/> does not hold as it is.</summary>
        private void AddChanged(GiantTrunk[] these, GiantTrunk[] others, HashSet<ChunkCoord> into)
        {
            foreach (var tree in these)
            {
                if (!Array.Exists(others, other => tree.SameCrown(other)))
                {
                    AddCrown(tree, into);
                }
            }
        }

        private void AddCrown(in GiantTrunk tree, HashSet<ChunkCoord> into)
        {
            const int reach = GiantTrunkFinder.CrownReach + 1, n = WorldConstants.ChunkSize;
            for (int cy = WorldConstants.WorldToChunk(tree.Foot - 1); cy <= WorldConstants.WorldToChunk(tree.Top + 3); cy++)
            {
                for (int cx = WorldConstants.WorldToChunk(tree.X - reach); cx <= WorldConstants.WorldToChunk(tree.X + reach); cx++)
                {
                    for (int cz = WorldConstants.WorldToChunk(tree.Z - reach); cz <= WorldConstants.WorldToChunk(tree.Z + reach); cz++)
                    {
                        AddChunk(cx * n, cy * n, cz * n, into);
                    }
                }
            }
        }

        /// <summary>The boughs around the bare end of a trunk are drawn by the chunk of its axis, wherever they stand.</summary>
        private void AddCaps(GiantTrunk[] trees, int minY, int maxY, HashSet<ChunkCoord> into)
        {
            foreach (var tree in trees)
            {
                for (int y = Math.Max(minY, tree.Top - GiantTrunk.BareRows); y <= Math.Min(maxY, tree.Top + 2); y++)
                {
                    if (tree.CapRow(y))
                    {
                        AddChunk(tree.X, y, tree.Z, into);
                    }
                }
            }
        }

        private void AddChunk(int x, int y, int z, HashSet<ChunkCoord> into)
            => into.Add(WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), _circumference));
    }
}

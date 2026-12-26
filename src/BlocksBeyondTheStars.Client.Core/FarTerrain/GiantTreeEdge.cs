// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>
    /// The giant trees at the edge of what is drawn. A giant tree is wider than a chunk, so the edge cuts it chunk by chunk:
    /// where the trunk's chunk lies just outside and a crown's just inside, a ball of leaves hung in the air. A tree the edge
    /// touches is therefore drawn to its end where its chunks are loaded (<see cref="Kept"/>), and a piece of crown whose
    /// trunk is missing is not drawn (<see cref="Loose"/>). Pure bookkeeping over the loaded chunks; the client applies it.
    /// </summary>
    public sealed class GiantTreeEdge
    {
        /// <summary>How far (blocks) beyond the draw distance a tree is followed: a whole crown (33 blocks at most) and a chunk.</summary>
        public const float Reach = 48f;

        /// <summary>A piece that comes nearer than this (blocks) is always drawn: what hangs in the air there was built or
        /// cut that way, and nobody should see it go.</summary>
        public const float AlwaysDrawn = 96f;

        private const int Size = WorldConstants.ChunkSize;
        private const int FaceWords = Size * Size / 64;

        // −X, +X, −Y, +Y, −Z, +Z: the opposite face is the index with its lowest bit flipped.
        private static readonly (int X, int Y, int Z)[] Steps = { (-1, 0, 0), (1, 0, 0), (0, -1, 0), (0, 1, 0), (0, 0, -1), (0, 0, 1) };

        private readonly ushort _log;
        private readonly ushort _leaves;
        private readonly Dictionary<ChunkCoord, Part> _parts = new Dictionary<ChunkCoord, Part>();
        private readonly List<ChunkCoord> _gone = new List<ChunkCoord>();
        private readonly Queue<ChunkCoord> _open = new Queue<ChunkCoord>();
        private readonly HashSet<ChunkCoord> _seen = new HashSet<ChunkCoord>();
        private readonly List<ChunkCoord> _piece = new List<ChunkCoord>();
        private int _pass;
        private int _trees; // loaded chunks with a piece of a giant tree

        /// <summary>What one loaded chunk holds of giant trees; without faces it holds nothing of them.</summary>
        private sealed class Part
        {
            public long Version;
            public int Pass;
            public ulong[]? Faces; // six times 16 × 16 bits: the giant cells on each face
            public bool OnGround;  // wood stands on something that is no tree
            public bool FloorWood; // wood in the lowest row: what it stands on is in the chunk below
            public bool Bare;      // nothing but giant tree and air
            public float DistSq;
        }

        public GiantTreeEdge(ushort log, ushort leaves)
        {
            _log = log;
            _leaves = leaves;
        }

        /// <summary>Loaded chunks beyond the draw distance that finish a tree inside it.</summary>
        public HashSet<ChunkCoord> Kept { get; } = new HashSet<ChunkCoord>();

        /// <summary>Chunks inside the draw distance with a piece of a tree whose trunk is not drawn.</summary>
        public HashSet<ChunkCoord> Loose { get; } = new HashSet<ChunkCoord>();

        public void Clear()
        {
            Kept.Clear();
            Loose.Clear();
        }

        /// <summary>
        /// Reads the loaded chunks and works out both sets. Reads at most <paramref name="reads"/> new or changed chunks a
        /// call and returns false while some are left (the sets then stay as they were), so a freshly loaded world costs no
        /// long frame. <paramref name="distSq"/> is the squared distance the draw distance is measured with.
        /// </summary>
        public bool Evaluate(IReadOnlyDictionary<ChunkCoord, ChunkData> chunks, Func<ChunkCoord, float> distSq, float drawDistance,
            int circumference, int reads)
        {
            if (!Read(chunks, distSq, reads))
            {
                return false;
            }

            Clear();
            if (_trees == 0)
            {
                return true; // most worlds have none
            }

            float drawSq = drawDistance * drawDistance;
            float reachSq = (drawDistance + Reach) * (drawDistance + Reach);
            FollowTrees(drawSq, reachSq, circumference);
            _seen.Clear();
            foreach (var kv in _parts)
            {
                if (kv.Value.Faces != null && kv.Value.DistSq <= drawSq && _seen.Add(kv.Key))
                {
                    JudgePiece(kv.Key, chunks, drawSq, circumference);
                }
            }

            return true;
        }

        private bool Read(IReadOnlyDictionary<ChunkCoord, ChunkData> chunks, Func<ChunkCoord, float> distSq, int reads)
        {
            _pass++;
            _trees = 0;
            foreach (var kv in chunks)
            {
                if (!_parts.TryGetValue(kv.Key, out var part) || part.Version != kv.Value.Version)
                {
                    if (reads-- <= 0)
                    {
                        return false;
                    }

                    part = ReadPart(kv.Value);
                    _parts[kv.Key] = part;
                }

                part.Pass = _pass;
                if (part.Faces != null)
                {
                    part.DistSq = distSq(kv.Key);
                    _trees++;
                }
            }

            _gone.Clear();
            foreach (var kv in _parts)
            {
                if (kv.Value.Pass != _pass)
                {
                    _gone.Add(kv.Key);
                }
            }

            foreach (var coord in _gone)
            {
                _parts.Remove(coord);
            }

            return true;
        }

        private Part ReadPart(ChunkData chunk)
        {
            var part = new Part { Version = chunk.Version };
            var cells = chunk.RawBlocks;
            if (cells.IndexOf(_leaves) < 0 && cells.IndexOf(_log) < 0)
            {
                return part;
            }

            var faces = new ulong[6 * FaceWords];
            part.Faces = faces;
            part.Bare = true;
            for (int i = 0; i < cells.Length; i++)
            {
                ushort cell = cells[i];
                if (cell != _leaves && cell != _log)
                {
                    part.Bare &= cell == 0;
                    continue;
                }

                int x = i % Size, z = i / Size % Size, y = i / (Size * Size);
                Mark(faces, 0, x, y, z);
                Mark(faces, 2, y, x, z);
                Mark(faces, 4, z, x, y);

                if (cell == _log)
                {
                    part.FloorWood |= y == 0;
                    part.OnGround |= y > 0 && IsGround(cells[i - (Size * Size)]);
                }
            }

            return part;
        }

        private bool IsGround(ushort cell) => cell != 0 && cell != _log && cell != _leaves;

        /// <summary>Whether wood in the lowest row of a chunk stands on the top row of the one below. Below a chunk that is not
        /// loaded nobody knows, and then nothing is hidden.</summary>
        private bool StandsBelow(ChunkCoord at, IReadOnlyDictionary<ChunkCoord, ChunkData> chunks)
        {
            if (!chunks.TryGetValue(new ChunkCoord(at.X, at.Y - 1, at.Z), out var below))
            {
                return true;
            }

            var cells = chunks[at].RawBlocks;
            var ground = below.RawBlocks;
            int top = ground.Length - (Size * Size);
            for (int i = 0; i < Size * Size; i++)
            {
                if (cells[i] == _log && IsGround(ground[top + i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Mark(ulong[] faces, int face, int depth, int u, int v)
        {
            if (depth != 0 && depth != Size - 1)
            {
                return;
            }

            int bit = (v * Size) + u;
            faces[((depth == 0 ? face : face + 1) * FaceWords) + (bit >> 6)] |= 1UL << (bit & 63);
        }

        private static bool Touches(Part a, int face, Part b)
        {
            for (int w = 0; w < FaceWords; w++)
            {
                if ((a.Faces![(face * FaceWords) + w] & b.Faces![((face ^ 1) * FaceWords) + w]) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Any(Part part, int face)
        {
            for (int w = 0; w < FaceWords; w++)
            {
                if (part.Faces![(face * FaceWords) + w] != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static ChunkCoord Next(ChunkCoord from, int face, int circumference)
        {
            var (x, y, z) = Steps[face];
            return WorldConstants.CanonicalChunk(new ChunkCoord(from.X + x, from.Y + y, from.Z + z), circumference);
        }

        /// <summary>From every drawn chunk outward along the wood and the leaves, as far as chunks are loaded.</summary>
        private void FollowTrees(float drawSq, float reachSq, int circumference)
        {
            _open.Clear();
            foreach (var kv in _parts)
            {
                if (kv.Value.Faces != null && kv.Value.DistSq <= drawSq)
                {
                    _open.Enqueue(kv.Key);
                }
            }

            while (_open.Count > 0)
            {
                var at = _open.Dequeue();
                var part = _parts[at];
                for (int face = 0; face < Steps.Length; face++)
                {
                    var next = Next(at, face, circumference);
                    if (_parts.TryGetValue(next, out var other) && other.Faces != null && other.DistSq > drawSq && other.DistSq <= reachSq
                        && Touches(part, face, other) && Kept.Add(next))
                    {
                        _open.Enqueue(next);
                    }
                }
            }
        }

        /// <summary>Walks one connected piece of what is drawn. It is loose when it goes on in a chunk that is not drawn and no
        /// wood of it stands on the ground. Only chunks that hold nothing else are left out: ground is never hidden.</summary>
        private void JudgePiece(ChunkCoord start, IReadOnlyDictionary<ChunkCoord, ChunkData> chunks, float drawSq, int circumference)
        {
            bool stands = false, cut = false;
            _piece.Clear();
            _open.Clear();
            _open.Enqueue(start);
            while (_open.Count > 0)
            {
                var at = _open.Dequeue();
                var part = _parts[at];
                _piece.Add(at);
                stands = stands || part.OnGround || part.DistSq < AlwaysDrawn * AlwaysDrawn || (part.FloorWood && StandsBelow(at, chunks));
                for (int face = 0; face < Steps.Length; face++)
                {
                    var next = Next(at, face, circumference);
                    if (!_parts.TryGetValue(next, out var other))
                    {
                        cut |= !chunks.ContainsKey(next) && Any(part, face);
                    }
                    else if (other.Faces != null && Touches(part, face, other))
                    {
                        if (other.DistSq > drawSq && !Kept.Contains(next))
                        {
                            cut = true;
                        }
                        else if (_seen.Add(next))
                        {
                            _open.Enqueue(next);
                        }
                    }
                }
            }

            foreach (var coord in _piece)
            {
                // A chunk beyond the draw distance that leads to no trunk was followed in vain.
                if (cut && !stands && !Kept.Remove(coord) && _parts[coord].Bare)
                {
                    Loose.Add(coord);
                }
            }
        }
    }
}

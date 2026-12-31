// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4891: the chunks that are meshed again for the bell of a crashed or parked ship. The bell stands on up to 2 x 2 engine
    /// blocks and is drawn by the chunk of the lowest one. Where chunks meet in an edge or a corner, that chunk is no face neighbour of
    /// every block of the engine, and only face neighbours are asked anyway.</summary>
    public sealed partial class GameBootstrap
    {
        private static bool TouchesChunkEdge(int x, int y, int z)
        {
            int Side(int w) => (w & (WorldConstants.ChunkSize - 1)) is 0 or WorldConstants.ChunkSize - 1 ? 1 : 0;
            return Side(x) + Side(y) + Side(z) >= 2;
        }

        /// <summary>The chunk of one of the 27 cells round a cell and the cell itself.</summary>
        private ChunkCoord ChunkBeside(int x, int y, int z, int i) => new ChunkCoord(
            WorldConstants.CanonicalChunkX(WorldConstants.WorldToChunk(x + (i % 3) - 1), Circumference),
            WorldConstants.WorldToChunk(y + ((i / 3) % 3) - 1),
            WorldConstants.CanonicalChunkZ(WorldConstants.WorldToChunk(z + (i / 9) - 1), Circumference));

        /// <summary>A block has changed: at once, when it is or was an engine block or stands beside one.</summary>
        private void MarkBellReachDirty(int x, int y, int z, BlockId oldId)
        {
            if (Content == null || !TouchesChunkEdge(x, y, z))
            {
                return;
            }

            bool engine = ChunkMesher.IsEngineBlock(Content, oldId);
            for (int i = 0; i < 27 && !engine; i++)
            {
                engine = ChunkMesher.IsEngineBlock(Content, World.GetBlock(x + (i % 3) - 1, y + ((i / 3) % 3) - 1, z + (i / 9) - 1));
            }

            for (int i = 0; i < 27 && engine; i++)
            {
                _dirty.Add(ChunkBeside(x, y, z, i));
            }
        }

        /// <summary>A chunk with engine blocks has arrived: once the arrivals settle, like its face neighbours.</summary>
        private void DeferBellNeighbours(ChunkCoord coord, ushort[] blocks)
        {
            ushort engine = Content?.GetBlock("engine_nozzle")?.NumericId.Value ?? 0;
            int first = engine != 0 ? System.Array.IndexOf(blocks, engine) : -1;
            if (first < 0)
            {
                return;
            }

            var origin = WorldConstants.ChunkOrigin(coord);
            const int n = WorldConstants.ChunkSize;
            for (int c = 0; c < n * n * n; c++)
            {
                int x = c % n, y = (c / n) % n, z = c / (n * n);
                if (!TouchesChunkEdge(x, y, z) || blocks[WorldConstants.LocalIndex(x, y, z)] != engine)
                {
                    continue;
                }

                for (int i = 0; i < 27; i++)
                {
                    var beside = ChunkBeside(origin.X + x, origin.Y + y, origin.Z + z, i);
                    if (!_dirty.Contains(beside) && _meshGen.ContainsKey(beside) && !_deferredDirty.ContainsKey(beside))
                    {
                        _deferredDirty[beside] = Time.time;
                    }
                }
            }
        }
    }
}

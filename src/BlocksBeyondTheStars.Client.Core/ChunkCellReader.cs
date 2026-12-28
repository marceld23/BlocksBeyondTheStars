// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Reads many cells close to each other out of a <see cref="ClientWorld"/>: it holds on to the last chunk, so most reads
    /// find their cell without a search. For one question on the main thread; not to be kept, chunks come and go.</summary>
    public sealed class ChunkCellReader
    {
        private readonly ClientWorld _world;
        private ChunkCoord _at;
        private ChunkData? _chunk;
        private bool _any;

        public ChunkCellReader(ClientWorld world) => _world = world;

        /// <summary>The block of a cell, air where nothing is streamed.</summary>
        public BlockId Get(int x, int y, int z) => Chunk(x, y, z) is { } chunk ? chunk.Get(x & 15, y & 15, z & 15) : BlockId.Air;

        /// <summary>Whether a cell holds a stored edit (<see cref="ChunkData.IsEditedLocal"/>).</summary>
        public bool Edited(int x, int y, int z)
            => Chunk(x, y, z) is { } chunk && chunk.IsEditedLocal(WorldConstants.LocalIndex(x & 15, y & 15, z & 15));

        private ChunkData? Chunk(int x, int y, int z)
        {
            int cx = x >> 4, cy = y >> 4, cz = z >> 4;
            if (!_any || cx != _at.X || cy != _at.Y || cz != _at.Z)
            {
                _any = true;
                _at = new ChunkCoord(cx, cy, cz);
                _chunk = _world.TryGetChunk(_at, out var chunk) ? chunk : null;
            }

            return _chunk;
        }
    }
}

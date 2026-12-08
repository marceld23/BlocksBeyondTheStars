// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The ambient-occlusion probes of one chunk build (#1528, #4298): whether a cell darkens the face corners next to it.
    /// A probe asks the world once per cell and keeps the answer in a dense window around the chunk — the probes reach
    /// two cells past each side — so the thousands of corner probes of a build cost an array read each; a probe outside
    /// the window (never, by construction) is answered uncached. One instance per meshing thread, reused build after build
    /// through <see cref="Begin"/>; Unity-free, so the headless tests run it on hand-built scenes.
    /// </summary>
    public sealed class OccluderWindow
    {
        /// <summary>How far the probes reach past the chunk on each side.</summary>
        public const int Reach = 2;

        private readonly int _size;
        private readonly byte[] _state; // 0 unknown, 1 open, 2 occluder
        private Func<int, int, int, BlockId>? _block;
        private Func<BlockId, bool>? _occludes;
        private int _ox, _oy, _oz;

        /// <summary>A window for chunks of <paramref name="chunkSize"/> blocks per side.</summary>
        public OccluderWindow(int chunkSize)
        {
            _size = chunkSize + 2 * Reach;
            _state = new byte[_size * _size * _size];
        }

        /// <summary>
        /// Starts a build of the chunk whose minimum corner is (<paramref name="originX"/>, <paramref name="originY"/>,
        /// <paramref name="originZ"/>): forgets the last build's answers. <paramref name="block"/> reads the world;
        /// <paramref name="occludes"/> says whether a block darkens the corners beside it (an opaque solid: not air, glass,
        /// water, a plant or a slim prop).
        /// </summary>
        public void Begin(Func<int, int, int, BlockId> block, Func<BlockId, bool> occludes, int originX, int originY, int originZ)
        {
            _block = block ?? throw new ArgumentNullException(nameof(block));
            _occludes = occludes ?? throw new ArgumentNullException(nameof(occludes));
            _ox = originX - Reach;
            _oy = originY - Reach;
            _oz = originZ - Reach;
            Array.Clear(_state, 0, _state.Length);
        }

        /// <summary>Drops the world accessors of the last build, so the reused window does not keep its chunks alive.</summary>
        public void End()
        {
            _block = null;
            _occludes = null;
        }

        /// <summary>Whether the cell at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) darkens the
        /// face corners beside it.</summary>
        public bool IsOccluder(int x, int y, int z)
        {
            int ix = x - _ox, iy = y - _oy, iz = z - _oz;
            int key = (uint)ix < (uint)_size && (uint)iy < (uint)_size && (uint)iz < (uint)_size
                ? (((iy * _size) + iz) * _size) + ix : -1;
            if (key >= 0)
            {
                byte state = _state[key];
                if (state != 0)
                {
                    return state == 2;
                }
            }

            bool res = _occludes!(_block!(x, y, z));
            if (key >= 0)
            {
                _state[key] = res ? (byte)2 : (byte)1;
            }

            return res;
        }
    }
}

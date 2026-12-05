// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the 32×32 slots of the block texture atlas are shared out (#1952). A block's tile sits in the slot of its
    /// numeric id, so everything else needs room the ids can never grow into:
    /// <list type="bullet">
    /// <item><b>Blocks</b> 1..511 — one slot per block id (content validation caps the ids here).</item>
    /// <item><b>Official extras</b> 512..623 — tiles that are not blocks (door panels, machine parts) and the
    /// animation strips of official textures.</item>
    /// <item><b>Dynamic</b> 624..983 — animation strips of the local pack and of world textures; cleared and
    /// re-dealt whenever those layers change.</item>
    /// <item><b>Derived</b> 984..1023 — the variant and end-grain tiles, dealt from the top slot downward as before.
    /// #2851 moved its start down from 990: the 34 slots there were exactly full (16 ground + 16 flora variants + 2 log
    /// caps), and the pale bark (<c>wood_log_b</c>) needs a cap of its own. Slots are dealt from the top, so every tile
    /// already in the band keeps its slot.</item>
    /// </list>
    /// #4268 moved the block band's end from 400 to 512: 393 of the 399 block slots were taken. The extras band keeps
    /// its 112 slots and moved up behind the blocks; the room comes out of the dynamic band, which shrank from 472 to
    /// 360 slots. That is still more than it can ever be asked for — world textures may use at most
    /// <c>WorldTextureCodec.AnimSlotBudget</c> = 320 strip slots, and the band holds 45 strips of eight. No slot number
    /// is stored in a save, sent over the wire or baked into an asset, so the move needs no migration; server and
    /// client only have to ship the same block limit (<c>GameContent.AtlasTileCapacity</c>).
    /// Unity-free, so the headless suite pins it.
    /// </summary>
    public static class AtlasBands
    {
        public const int Cols = 32;
        public const int Rows = 32;

        /// <summary>First slot that is NOT a block slot (block ids must stay below it).</summary>
        public const int BlockEnd = 512;

        public const int ExtraStart = 512;
        public const int ExtraEnd = 624;

        public const int DynamicStart = 624;
        public const int DynamicEnd = 984;

        /// <summary>The derived tiles (variants, log end grain) live from here to the last slot.</summary>
        public const int DerivedStart = 984;
    }

    /// <summary>
    /// The face tiles of the extras band (#2124): the bundled textures a block face shows that are no block — a
    /// casing side, a crate lid. They are named in <c>data/blocks.json</c> (<c>faces[].tile</c>) and dealt one slot
    /// each from <see cref="AtlasBands.ExtraStart"/> upward in the ordinal order of their keys, so the atlas that
    /// paints them and the mesher that maps faces onto them derive the same slot from the same content — no shared
    /// state between the two. Keys that do not fit are returned, never silently dropped: the atlas logs them as an
    /// error and a content test fails long before a player could see a wrong face.
    /// </summary>
    public static class FaceTileBand
    {
        /// <summary>How many face tiles the extras band holds.</summary>
        public const int Capacity = AtlasBands.ExtraEnd - AtlasBands.ExtraStart;

        /// <summary>Deals one slot per key (duplicates collapse) in ordinal order. <paramref name="overflow"/> gets the
        /// keys the band had no room for.</summary>
        public static Dictionary<string, int> Deal(IEnumerable<string> keys, out List<string> overflow)
        {
            var sorted = new SortedSet<string>(StringComparer.Ordinal);
            if (keys != null)
            {
                foreach (string key in keys)
                {
                    if (!string.IsNullOrEmpty(key))
                    {
                        sorted.Add(key);
                    }
                }
            }

            var slots = new Dictionary<string, int>(StringComparer.Ordinal);
            overflow = new List<string>();
            var band = new AtlasSlotAllocator(AtlasBands.ExtraStart, AtlasBands.ExtraEnd);
            foreach (string key in sorted)
            {
                int slot = band.Allocate();
                if (slot < 0)
                {
                    overflow.Add(key);
                }
                else
                {
                    slots[key] = slot;
                }
            }

            return slots;
        }
    }

    /// <summary>
    /// Deals atlas slots inside one band. A run of several slots — the frames of an animated texture — always lies
    /// in ONE atlas row, because the shader steps from frame to frame by adding a tile width to the U coordinate
    /// and a row break would land on an unrelated tile.
    /// </summary>
    public sealed class AtlasSlotAllocator
    {
        private readonly int _start;
        private readonly int _end;
        private readonly int _cols;
        private readonly bool[] _used;

        /// <param name="start">First slot of the band (inclusive).</param>
        /// <param name="end">End of the band (exclusive).</param>
        /// <param name="cols">Slots per atlas row.</param>
        public AtlasSlotAllocator(int start, int end, int cols = AtlasBands.Cols)
        {
            if (start < 0 || end <= start || cols <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(end), "An atlas band needs a positive range and row width.");
            }

            _start = start;
            _end = end;
            _cols = cols;
            _used = new bool[end - start];
        }

        /// <summary>Slots still free (not necessarily contiguous).</summary>
        public int Free
        {
            get
            {
                int n = 0;
                foreach (bool u in _used)
                {
                    if (!u)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        /// <summary>Reserves <paramref name="count"/> consecutive slots inside one row and returns the first, or -1
        /// when the band has no such run left. First fit, so a fixed order of requests gives fixed slots.</summary>
        public int Allocate(int count = 1)
        {
            if (count <= 0 || count > _cols)
            {
                return -1;
            }

            for (int slot = _start; slot + count <= _end; slot++)
            {
                int col = slot % _cols;
                if (col + count > _cols)
                {
                    slot += _cols - col - 1; // the run would cross the row end — continue at the next row
                    continue;
                }

                bool free = true;
                for (int i = 0; i < count; i++)
                {
                    if (_used[slot - _start + i])
                    {
                        free = false;
                        slot += i; // skip past the occupied slot
                        break;
                    }
                }

                if (!free)
                {
                    continue;
                }

                for (int i = 0; i < count; i++)
                {
                    _used[slot - _start + i] = true;
                }

                return slot;
            }

            return -1;
        }

        /// <summary>Returns a run to the band.</summary>
        public void Release(int first, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                int index = first - _start + i;
                if (index >= 0 && index < _used.Length)
                {
                    _used[index] = false;
                }
            }
        }

        /// <summary>Frees the whole band.</summary>
        public void Clear() => Array.Clear(_used, 0, _used.Length);

        /// <summary>The slots of a run, for painting.</summary>
        public static IEnumerable<int> Run(int first, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return first + i;
            }
        }
    }
}

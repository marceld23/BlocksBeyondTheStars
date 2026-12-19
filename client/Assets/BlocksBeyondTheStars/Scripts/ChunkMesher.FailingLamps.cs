// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4444: the failing lamps of the ship wrecks (<c>&lt;lamp&gt;_flicker</c>, <see cref="FailingLamps"/>). Their block
    /// light is a constant dim one (the block data's <c>lightColor</c>); only their face stutters — every face of such a
    /// block carries <see cref="FailingLampMode"/> as its tint mode, and the opaque atlas shader (FailingLamp.hlsl) blinks its
    /// glow now and then, never more than three brightness changes a second and not at all under "Reduce flashes". The
    /// mode replaces any dye or soot on the cell: a failing lamp is not repainted.
    /// </summary>
    public static partial class ChunkMesher
    {
        /// <summary>The TEXCOORD1.y tint mode of a failing lamp's face in BlockAtlas.shader (0..7 are taken: 7 the torch
        /// flame).</summary>
        public const float FailingLampMode = 8f;

        private sealed partial class BlockTraits
        {
            private bool[] _failingLamp;

            /// <summary>Whether <paramref name="id"/> is a failing lamp (its key ends in <see cref="FailingLamps.Suffix"/>).
            /// Built lazily (a benign race between worker threads builds the same array twice).</summary>
            public bool IsFailingLamp(BlockId id)
            {
                var failing = _failingLamp ?? BuildFailingLamps();
                return id.Value < failing.Length && failing[id.Value];
            }

            private bool[] BuildFailingLamps()
            {
                var failing = new bool[_flags.Length];
                for (int i = 1; i < failing.Length; i++)
                {
                    failing[i] = FailingLamps.IsFailingKey(Content.BlockById(new BlockId((ushort)i))?.Key);
                }

                _failingLamp = failing;
                return failing;
            }
        }
    }
}

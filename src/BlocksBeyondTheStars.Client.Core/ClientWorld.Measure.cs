// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    public sealed partial class ClientWorld
    {
        /// <summary>Which chunks stay while the player walks or flies.</summary>
        public ChunkMeasure Measure { get; } = new ChunkMeasure();
    }
}

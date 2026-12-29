// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the far tiles know of buildings, for a ship that flies over them (#4794, <see cref="AirGroundSource"/>).</summary>
    public sealed partial class FarTerrainView
    {
        /// <summary>The highest thing built on a square of (scene) columns; false when the tiles name none.</summary>
        public bool TryBuiltTop(int minX, int minZ, int size, out float top)
        {
            bool any = _overlay.TryGetTopInArea(minX, minZ, size, out var best);
            top = any ? best.Top : 0f;
            return any;
        }

        /// <summary>Whether the server has told what is built around a (scene) column.</summary>
        public bool KnowsBuilds(int x, int z) => _overlay.Answered(x, z);
    }
}

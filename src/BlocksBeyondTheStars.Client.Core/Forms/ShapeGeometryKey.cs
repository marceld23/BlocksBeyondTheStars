// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The cache keys of the client's form geometry (<c>BlockShapeGeometry</c>'s face and collider caches, the placement
    /// ghost): one int per (form, cell, up-face, yaw, soft edges). Since #4334 the form index has 8 bits (0..255), so the
    /// fields are laid out with room for it — the old key put a 6-bit form under the cell bits and a form of 64 or more
    /// would have shared a key (and so a cached mesh) with another form in another cell.
    /// <para>Layout: bits 0..1 yaw, 2..4 up-face, 5..12 form, 13..15 cell, bit 16 soft edges. Every key is
    /// non-negative and below <see cref="KeySpace"/>.</para>
    /// </summary>
    public static class ShapeGeometryKey
    {
        private const int UpFaceShift = 2;
        private const int FormShift = 5;
        private const int CellShift = FormShift + 8;
        private const int SoftBit = 1 << (CellShift + 3);

        /// <summary>One past the largest key <see cref="Of"/> returns — callers that need keys of their own above the
        /// form keys (the placement ghost's facing and light keys) start there.</summary>
        public const int KeySpace = SoftBit << 1;

        /// <summary>The key of one cell of a form in one orientation, built with or without soft edges.</summary>
        public static int Of(int shapeIndex, int yaw, int upFace, int cell, bool soft)
            => (soft ? SoftBit : 0)
               | ((cell & ShapeCode.MaxCellIndex) << CellShift)
               | ((shapeIndex & ShapeCode.MaxShapeIndex) << FormShift)
               | ((upFace & 0x7) << UpFaceShift)
               | (yaw & 0x3);
    }
}

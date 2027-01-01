// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How much a merged held model may cost (#4912). An official model has at most <see cref="HeldModelPart.MaxParts"/> parts
    /// and never comes near a limit; a player's own look has up to <c>ToolLook.MaxParts</c> boxes, and the editor's preview up
    /// to one for every cell. A box with rounded edges has nine times the vertices of a plain one.
    /// </summary>
    public static class HeldMeshBudget
    {
        /// <summary>Most vertices of one mesh: its triangles are 16-bit numbers, the kind every device can draw.</summary>
        public const int MaxVertices = 65535;

        /// <summary>Whether parts of this many vertices fit in one mesh. Where they do not, the whole mesh takes the plain
        /// cubes, which always fit.</summary>
        public static bool Fits(IEnumerable<int> vertices)
        {
            long all = 0;
            foreach (int n in vertices)
            {
                all += n;
            }

            return all <= MaxVertices;
        }

        /// <summary>Whether a model of <paramref name="parts"/> parts is drawn with plain edges: a look of more boxes than any
        /// official model has, on a device that also draws the plain suit hand (<paramref name="fineHands"/> false — Low,
        /// Potato, the browser, phones and tablets). Its boxes are 4 cm small, so the rounding hardly shows.</summary>
        public static bool PlainEdges(int parts, bool fineHands) => parts > HeldModelPart.MaxParts && !fineHands;
    }
}

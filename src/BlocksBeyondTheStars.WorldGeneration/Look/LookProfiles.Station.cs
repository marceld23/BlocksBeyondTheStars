// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of space stations.</summary>
internal static partial class LookProfiles
{
    /// <summary>
    /// A hull in space: every long edge of roof and belly is cut. The upright edges stay square: windows reach
    /// close to most of them, so only some rows of an edge could be cut, and the corner piece over a cut one stands out like an ear. The markers need no ring, for all of them lie inside and a cut
    /// block never touches a room; the ways in are the hangar mouths, whose frame touches the field and so stays square. The small parts
    /// and the forms of domes, masts and dishes come from <see cref="StationTrim"/>, which knows the modules.
    /// </summary>
    public static LookProfile Station { get; } = new()
    {
        RoofEdges = true,
        UnderSides = true,
        MarkerRing = 0,
        EntranceRing = 0,
        ExtraBlocks = new[] { "crystal_conduit" }, // a hub's circuit runs along its roof edge: a full block, which itself keeps its cube
        NeverBlocks = new[] { "crystal_conduit" },
        MaxCells = 2400, // the largest have 16,000 cells outside; with a lower limit they would lose every edge of the belly
        MaxAdded = 60,
    };
}

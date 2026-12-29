// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of factories and SPS laboratories.</summary>
internal static partial class LookProfiles
{
    /// <summary>The dye of the lowest wall course, as on the houses of a town.</summary>
    private const int IndustryBase = 0x5A5F66;

    /// <summary>A flat roof cut all round and a dark base. What stands on a factory's roof its generator lists itself; a laboratory was
    /// given up long ago and carries nothing. The limits are those of a small site.</summary>
    public static LookProfile Industry { get; } = new() { RoofEdges = true, BaseDye = IndustryBase, MaxCells = 300, MaxAdded = 80 };
}

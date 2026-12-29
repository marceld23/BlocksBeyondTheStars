// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of rail stations, rail ruins and Guardian stations.</summary>
internal static partial class LookProfiles
{
    public static LookProfile Rail { get; } = new();

    /// <summary>The fallen hall: its broken edges, but no rubble, for the wagon and the crates that came later are no rubble.</summary>
    public static LookProfile RailRuin => Rail with { RuinEdges = Ruin.RuinEdges };
}

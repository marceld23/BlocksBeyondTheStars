// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of rail stations, rail ruins and Guardian stations. The forms of their open halls come from a list by place
/// (<see cref="RailHallLook"/>), only the dark feet of the posts and what breaks in a ruin from the rules.</summary>
internal static partial class LookProfiles
{
    /// <summary>The dye of the feet of a hall's posts: a dark, warm grey their iron keeps its pattern in.</summary>
    private const int RailBase = 0x5A5F66;

    public static LookProfile Rail { get; } = new() { BaseDye = RailBase, MaxCells = 300, MaxAdded = 80 };

    /// <summary>The fallen hall: its broken edges and smaller rubble. The generator masks the wagon and the dead line, which are neither.</summary>
    public static LookProfile RailRuin => Rail with { RuinEdges = Ruin.RuinEdges, Rubble = Ruin.Rubble };

    /// <summary>The Guardian hall is dark enough: no dye. It is as long as four stations, so it may have more.</summary>
    public static LookProfile GuardianHall { get; } = new() { MaxCells = 400, MaxAdded = 200 };
}

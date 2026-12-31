// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>#4868: the values of <c>PlayerState.PathMode</c>. Empty means the player never chose.</summary>
public static class PathModes
{
    /// <summary>One thing to build at a time, along the story.</summary>
    public const string Guided = "guided";

    /// <summary>The player looks around on their own.</summary>
    public const string Free = "free";
}

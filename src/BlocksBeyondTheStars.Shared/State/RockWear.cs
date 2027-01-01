// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.State;

/// <summary>#4922: what has been mined from one rock of an asteroid field (<see cref="WorldMetadata.AsteroidFieldRocks"/>).</summary>
public sealed class RockWear
{
    /// <summary><see cref="Gone"/> of a rock that is gone altogether.</summary>
    public const string All = "*";

    /// <summary>The recipe the rock was built from (<c>RockRecipe.ToString</c>). If the rock is built from another one today, the
    /// blocks below mean nothing and it is whole again.</summary>
    public string Recipe { get; set; } = string.Empty;

    /// <summary>The blocks that are gone (<c>RockShape.PackGone</c>).</summary>
    public string Gone { get; set; } = string.Empty;

    /// <summary>When it was last mined, in seconds since 1970 (UTC, real time).</summary>
    public long MinedAt { get; set; }

    /// <summary>Ores shot out of it that it has not paid yet.</summary>
    public System.Collections.Generic.Dictionary<string, int>? Owed { get; set; }
}

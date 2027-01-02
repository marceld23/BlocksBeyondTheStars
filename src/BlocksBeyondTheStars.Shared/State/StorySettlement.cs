// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.State;

/// <summary>#4909: the settlement VEGA's "help a settlement" points at. It stays the same through flights, scans and restarts
/// until a job is done there or the player walks into another one. The name goes along, so the line can say it while the world
/// is not loaded.</summary>
public sealed class StorySettlement
{
    /// <summary>The world (location id) it stands on.</summary>
    public string WorldId { get; set; } = string.Empty;

    /// <summary>The settlement's place key (<c>settle_&lt;n&gt;</c>).</summary>
    public string PlaceKey { get; set; } = string.Empty;

    /// <summary>Its name as the player read it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>A job from there was handed in since it was chosen: it keeps the goal on its own world only.</summary>
    public bool Done { get; set; }

    public StorySettlement Clone() => new() { WorldId = WorldId, PlaceKey = PlaceKey, Name = Name, Done = Done };
}

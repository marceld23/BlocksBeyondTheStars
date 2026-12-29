// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4759: a tool only people carry (<c>data/people_tools.json</c>): the craftsman's hammer, the gardener's hoe … It is no
/// item, so nobody can own, craft or drop it; it only has the look a player's tool has.
/// </summary>
public sealed class PeopleToolDefinition
{
    /// <summary>The hint the server sends for it (<c>NetNpc.Held</c>, "npc_hammer").</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The boxes of the tool in the hand, the same data as an item's
    /// (<see cref="ItemDefinition.HeldModel"/>).</summary>
    public List<HeldModelPart> HeldModel { get; set; } = new();
}

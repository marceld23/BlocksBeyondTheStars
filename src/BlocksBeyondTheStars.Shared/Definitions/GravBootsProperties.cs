// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The numbers of grav boots (#4917, the <c>"gravBoots"</c> block in <c>data/items.json</c>,
/// <see cref="ItemDefinition.GravBoots"/>). The boots always push equally hard, so they do the most where the pull of the
/// place is weak: <see cref="Lift"/> and <see cref="Push"/> are divided by the gravity there. The smallest jump they give is
/// the item's <see cref="ItemDefinition.JumpBoost"/>. Heights are in blocks.
/// </summary>
public sealed class GravBootsProperties
{
    /// <summary>What the boots add to a full jump at 1 g.</summary>
    public float Lift { get; set; } = 2f;

    /// <summary>No jump goes higher than this.</summary>
    public float JumpLimit { get; set; } = 8f;

    /// <summary>The share of the way fallen that a bounce goes up again, 0 (no bounce) to below 1 (every bounce is lower than
    /// the one before).</summary>
    public float BounceShare { get; set; } = 0.4f;

    /// <summary>A fall at least this deep bounces.</summary>
    public float BounceFrom { get; set; } = 4f;

    /// <summary>The highest bounce at 1 g.</summary>
    public float Push { get; set; } = 9f;

    /// <summary>No bounce goes higher than this, however weak the pull.</summary>
    public float BounceLimit { get; set; } = 10f;

    /// <summary>The highest jump, bounce or fall the data may name.</summary>
    public const float MaxHeight = 64f;

    /// <summary>Content check: the boots are worn on the feet, every height is a real one, and the bouncing ends.</summary>
    public static void Validate(ItemDefinition item, List<string> problems)
    {
        if (item.GravBoots is not { } boots)
        {
            return;
        }

        if (item.EquipSlot != State.EquipSlots.Feet)
        {
            problems.Add($"Item '{item.Key}' has gravBoots but is not worn on the feet.");
        }

        foreach (var (name, height) in new[]
        {
            ("lift", boots.Lift), ("jumpLimit", boots.JumpLimit), ("bounceFrom", boots.BounceFrom), ("push", boots.Push),
            ("bounceLimit", boots.BounceLimit),
        })
        {
            if (!(height > 0f && height <= MaxHeight))
            {
                problems.Add($"Item '{item.Key}': gravBoots {name} must be above 0 and at most {MaxHeight} blocks.");
            }
        }

        if (!(boots.BounceShare >= 0f && boots.BounceShare < 1f))
        {
            problems.Add($"Item '{item.Key}': gravBoots bounceShare must be at least 0 and below 1, or the bouncing never ends.");
        }
    }
}

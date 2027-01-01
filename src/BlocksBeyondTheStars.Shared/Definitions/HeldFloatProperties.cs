// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// An item made of stones that float in the air instead of lying in the hand (#4917, the <c>"heldFloat"</c> block in
/// <c>data/items.json</c>, <see cref="ItemDefinition.HeldFloat"/>). The pattern follows from the item alone, so every
/// client builds the same group from the held item's key and nothing of it goes over the wire. Cosmetic only.
/// </summary>
public sealed class HeldFloatProperties
{
    /// <summary>The stones stand in an upright ring and point forward.</summary>
    public const string Ring = "ring";

    /// <summary>Three stones in a triangle.</summary>
    public const string Triangle = "triangle";

    /// <summary>A cone of stones with its tip forward, like a drill's bit.</summary>
    public const string Cone = "cone";

    /// <summary>Stones that stand like an eye and its lids (the scanner eye).</summary>
    public const string Eye = "eye";

    /// <summary>Stones that circle the player (worn light stones).</summary>
    public const string Orbit = "orbit";

    /// <summary>Stones round the stream of a fluid (the pump stones).</summary>
    public const string Pump = "pump";

    /// <summary>The group floats before the player.</summary>
    public const string Front = "front";

    /// <summary>The group floats at the player's side.</summary>
    public const string Side = "side";

    /// <summary>The smallest and the largest stone, in metres.</summary>
    public const float MinSize = 0.02f;
    public const float MaxSize = 0.20f;

    /// <summary>The widest group, in metres from its middle.</summary>
    public const float MaxRadius = 1f;

    /// <summary>The most stones of one group: the same limit as the boxes of a held model.</summary>
    public const int MaxStones = HeldModelPart.MaxParts;

    /// <summary>How the stones stand: <see cref="Ring"/>, <see cref="Triangle"/>, <see cref="Cone"/>, <see cref="Eye"/>,
    /// <see cref="Orbit"/> or <see cref="Pump"/>.</summary>
    public string Pattern { get; set; } = string.Empty;

    /// <summary>Where the group floats: <see cref="Front"/> or <see cref="Side"/>.</summary>
    public string Place { get; set; } = Front;

    /// <summary>How many stones the group has.</summary>
    public int Stones { get; set; }

    /// <summary>From the middle of the group to its outer stones, in metres.</summary>
    public float Radius { get; set; }

    /// <summary>The edge of one stone, in metres.</summary>
    public float Size { get; set; }

    /// <summary>True for a pattern the client can build.</summary>
    public static bool IsKnownPattern(string? pattern) => pattern is Ring or Triangle or Cone or Eye or Orbit or Pump;

    /// <summary>True for a place the client knows.</summary>
    public static bool IsKnownPlace(string? place) => place is Front or Side;

    /// <summary>Content check: a known pattern and place, stones of a size that can be seen and does not fill the view, and for
    /// a tool the look of its effect — floating stones have no model the client could guess it from.</summary>
    public static void Validate(ItemDefinition item, List<string> problems)
    {
        if (item.HeldFloat is not { } held)
        {
            return;
        }

        if (!IsKnownPattern(held.Pattern))
        {
            problems.Add($"Item '{item.Key}': heldFloat has the unknown pattern '{held.Pattern}'.");
        }

        if (!IsKnownPlace(held.Place))
        {
            problems.Add($"Item '{item.Key}': heldFloat has the unknown place '{held.Place}'.");
        }

        if (!(held.Size >= MinSize && held.Size <= MaxSize))
        {
            problems.Add($"Item '{item.Key}': the heldFloat size must lie between {MinSize} and {MaxSize} metres.");
        }

        if (held.Stones < 1 || held.Stones > MaxStones)
        {
            problems.Add($"Item '{item.Key}': heldFloat needs 1 to {MaxStones} stones.");
        }

        if (!(held.Radius > 0f && held.Radius <= MaxRadius))
        {
            problems.Add($"Item '{item.Key}': the heldFloat radius must be above 0 and at most {MaxRadius} metre.");
        }

        if (item.Tool is { Fx: null })
        {
            problems.Add($"Item '{item.Key}': a tool with heldFloat needs an fx block.");
        }
    }
}

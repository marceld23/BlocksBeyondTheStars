// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// #4930: what the full Aquaris armour does (<see cref="SuitEquipment.AquarisSuitComplete"/>). It was made for the sea, so it
/// works in water and nowhere else: the wearer swims almost as fast as they walk, needs half the air and sees further. On land,
/// in Ressaw, in the red fluid, in oil, in a gas sea and against toxic air it is ordinary armour. The client swims and looks
/// with these numbers, the server drains the tank with them.
/// </summary>
public static class AquarisSuitRules
{
    /// <summary>The swimmer's share of the walking speed (without the armour 0.62).</summary>
    public const float SwimSpeed = 0.90f;

    /// <summary>The share of the air a diver uses. The floor of <see cref="BodyUpgrades.MinOxygenDrain"/> stays.</summary>
    public const float AirUse = 0.5f;

    /// <summary>How much further a diver sees: the 30 m of the sea worlds become 45.</summary>
    public const float ViewFactor = 1.5f;

    /// <summary>Whether a wet cell is water: the water itself, or a plant, a ladder or a form the water surrounds. Every other
    /// liquid is not.</summary>
    /// <param name="cell">The block in the cell; null for air.</param>
    /// <param name="wet">Whether a body in the cell is in a liquid at all.</param>
    public static bool IsWater(BlockDefinition? cell, bool wet)
        => wet && (cell is null || cell.Key == "water" || !(cell.Liquid || cell.Key == "lava"));
}

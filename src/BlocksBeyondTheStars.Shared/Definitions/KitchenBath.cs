// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The kitchen, bath and wardrobe blocks (#4340): stove, fridge, wardrobe, toilet, sink and bathtub. They are solid
/// furniture drawn as device forms that turn their front to the player who places them. Only the stove does anything on
/// the server: it is a cooking place, the same station as a campfire (<see cref="CraftingStation.Campfire"/>) but
/// without the fire — no warmth, no burning, no light, no animal is scared of it. Aboard a ship a stove anywhere in the
/// hull the player stands in is the cooking place (#4343), the same way a ship module is a station for the whole ship.
/// The wardrobe and the toilet are client-only conveniences (the outfit screen, a flush sound); the rest is decoration.
/// </summary>
public static class KitchenBath
{
    /// <summary>The stove's block key.</summary>
    public const string Stove = "stove";

    /// <summary>The wardrobe's block key: the use key opens the outfit screen.</summary>
    public const string Wardrobe = "wardrobe";

    /// <summary>The toilet's block key: the use key flushes it (a sound, nothing more).</summary>
    public const string Toilet = "toilet";

    /// <summary>The six block keys, in the order the content lists name them.</summary>
    public static readonly string[] Keys = { "stove", "fridge", "wardrobe", "toilet", "sink", "bathtub" };

    /// <summary>True for one of the six block keys.</summary>
    public static bool IsKey(string? key) => key is "stove" or "fridge" or "wardrobe" or "toilet" or "sink" or "bathtub";

    /// <summary>
    /// The block that lends <paramref name="station"/> besides its own station block, or null when there is none: the
    /// stove cooks what a campfire cooks. The campfire stays the block the station is named after on a world; aboard a
    /// ship the stove is the only one, because a campfire does not burn inside a hull.
    /// </summary>
    public static string? SecondStationBlock(CraftingStation station) => station == CraftingStation.Campfire ? Stove : null;
}

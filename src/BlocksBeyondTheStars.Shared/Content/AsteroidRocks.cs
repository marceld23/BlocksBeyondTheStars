// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// The rocks that drift in space (#687): their families and what one pays when a ship shoots it apart. Shared, because the
/// server pays it and "Where to find it" (<see cref="OreSources"/>, #4845) names it.
/// </summary>
public static class AsteroidRocks
{
    /// <summary>The radius (voxels) from which a rock counts as big and pays more.</summary>
    public const int BigRadius = 3;

    /// <summary>#687: the mineable space rocks roll a seeded FAMILY (which minerals they carry). Weights make
    /// stony rocks common and crystal ones rare; icy rocks are water-ice deposits. Mirrors the landable
    /// asteroid families (#515). The order is part of the seeded roll.</summary>
    public static readonly (string Family, int Weight)[] Families =
    {
        ("stony", 40),
        ("metallic", 25),
        ("icy", 20),
        ("carbonaceous", 10),
        ("crystalline", 5),
    };

    /// <summary>#687: what a shot-down asteroid bursts into, by family — bigger rocks pay out more. (EVA
    /// mining ignores this and yields per-block drops instead, #685.)</summary>
    public static List<ItemAmount> Loot(string family, int radius)
    {
        bool big = radius >= BigRadius;
        return family switch
        {
            "icy" => new() { new ItemAmount("ice", big ? 10 : 6) },
            "carbonaceous" => new() { new ItemAmount("carbon", big ? 8 : 5) },
            "crystalline" => new() { new ItemAmount("crystal", big ? 5 : 3) },
            "stony" => new() { new ItemAmount("iron_ore", big ? 7 : 4) },
            _ => new()
            {
                new ItemAmount("iron_ore", big ? 8 : 5),
                new ItemAmount("titanium_ore", big ? 4 : 2),
            },
        };
    }
}

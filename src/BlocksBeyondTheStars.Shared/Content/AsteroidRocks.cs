// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// The rocks that drift in space (#687): their families, how much they take and what one pays when a ship shoots it apart.
/// Shared, because the server pays it and "Where to find it" (<see cref="OreSources"/>, #4845) names it.
/// <para>#4921: a rock takes as much as its surface says, not its volume — with the starter laser about 13 s at radius 5,
/// 24 s at radius 7 and 46 s at radius 10 — and pays in step with what it takes, so a big rock is as good a use of a
/// minute as a small one, without the flight in between. Up to <see cref="BigRadius"/> nothing changed.</para>
/// </summary>
public static class AsteroidRocks
{
    /// <summary>The radius (voxels) from which a rock counts as big and pays more.</summary>
    public const int BigRadius = 3;

    /// <summary>The least hull a rock has (the smallest one has seven blocks).</summary>
    public const int MinHull = 8;

    /// <summary>#4921: a rock above <see cref="BigRadius"/> pays in this many parts while it is shot, a smaller one once.</summary>
    public const int BigRockParts = 4;

    /// <summary>The hull of a whole rock of <see cref="BigRadius"/> — what the loot of a bigger one is measured against.</summary>
    private const int BigRadiusHull = 123;

    public const string Stony = "stony";
    public const string Metallic = "metallic";
    public const string Icy = "icy";
    public const string Carbonaceous = "carbonaceous";
    public const string Crystalline = "crystalline";

    /// <summary>The ore only metallic rocks carry, and the one a field has a fixed amount of (#4922).</summary>
    public const string TitaniumOre = "titanium_ore";

    /// <summary>#687: the mineable space rocks roll a seeded FAMILY (which minerals they carry). Weights make
    /// stony rocks common and crystal ones rare; icy rocks are water-ice deposits. Mirrors the landable
    /// asteroid families (#515). The order is part of the seeded roll.</summary>
    public static readonly (string Family, int Weight)[] Families =
    {
        (Stony, 40),
        (Metallic, 25),
        (Icy, 20),
        (Carbonaceous, 10),
        (Crystalline, 5),
    };

    /// <summary>#4921: the hull of a whole rock of <paramref name="radius"/> made of <paramref name="cells"/> blocks: its
    /// block count up to <see cref="BigRadius"/> (as always), above that it grows with the surface.</summary>
    public static int Hull(int radius, int cells)
        => radius <= BigRadius ? Math.Max(MinHull, cells) : (9 * radius * radius) + (18 * radius);

    /// <summary>How many parts a rock of <paramref name="radius"/> pays in.</summary>
    public static int Parts(int radius) => radius > BigRadius ? BigRockParts : 1;

    /// <summary>#687: what a shot-down asteroid bursts into, by family — bigger rocks pay out more, above
    /// <see cref="BigRadius"/> in step with their hull (#4921). Up to that size EVA mining ignores this and yields per-block
    /// drops instead (#685); a bigger rock and every rock of a field holds exactly these ores in its blocks
    /// (<see cref="RockShape"/>).</summary>
    public static List<ItemAmount> Loot(string family, int radius)
    {
        bool big = radius >= BigRadius;
        int Pay(int small, int atBig) => !big ? small
            : radius == BigRadius ? atBig
            : (int)Math.Round(atBig * Hull(radius, 0) / (double)BigRadiusHull, MidpointRounding.AwayFromZero);
        return family switch
        {
            Icy => new() { new ItemAmount("ice", Pay(6, 10)) },
            Carbonaceous => new() { new ItemAmount("carbon", Pay(5, 8)) },
            Crystalline => new() { new ItemAmount("crystal", Pay(3, 5)) },
            Stony => new() { new ItemAmount("iron_ore", Pay(4, 7)) },
            _ => new()
            {
                new ItemAmount("iron_ore", Pay(5, 8)),
                new ItemAmount(TitaniumOre, Pay(2, 4)),
            },
        };
    }
}

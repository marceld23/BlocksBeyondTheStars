// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>How a world's landscape is composed (#4548, terrain generation 59): how much of it is calm and how much is wild,
/// how large its regions are and whether one biome dominates — never which landforms or biomes there are. The numbers are the
/// wire format (<c>NetBody.Landscape</c>) and the roll's order: append only.</summary>
public enum LandscapeKind
{
    /// <summary>No character: an older world, a cratered or mapped body, a sky or gas world, a ship.</summary>
    None = 0,

    /// <summary>Calm: almost everything flat, one biome dominates, some hills on the horizon.</summary>
    WidePlain = 1,

    /// <summary>Calm (the exciting pick of a flat planet type): a wide plain with one mountain range.</summary>
    LoneMountains = 2,

    /// <summary>Calm: long, low hills and few large regions.</summary>
    GentleCountry = 3,

    /// <summary>Average: the classic mix of every older generation.</summary>
    ColourfulMix = 4,

    /// <summary>Average: the classic relief in regions several times larger, with rolled biome shares.</summary>
    BroadRegions = 5,

    /// <summary>Average: one biome dominates, the others lie in it as patches.</summary>
    ScatteredPatches = 6,

    /// <summary>Exciting: one half of the world is flat, the other wild.</summary>
    TwoHalves = 7,

    /// <summary>Exciting: about half of the world is high mountains.</summary>
    GreatMountains = 8,

    /// <summary>Exciting: plains and gorges in hard alternation, many large landforms.</summary>
    TornCountry = 9,
}

/// <summary>The three levels a landscape character is rolled from (#4548).</summary>
public enum LandscapeLevel
{
    Calm = 0,
    Average = 1,
    Exciting = 2,
}

/// <summary>The data keys of the landscape kinds (#4548): <c>landscapes</c> in <c>data/planets.json</c> and the locale keys
/// <c>landscape.&lt;key&gt;.name</c>.</summary>
public static class LandscapeKinds
{
    private static readonly string[] Keys =
    {
        "none", "wide_plain", "lone_mountains", "gentle_country", "colourful_mix", "broad_regions", "scattered_patches",
        "two_halves", "great_mountains", "torn_country",
    };

    /// <summary>The number of real kinds (without <see cref="LandscapeKind.None"/>).</summary>
    public const int Count = 9;

    /// <summary>A kind's data key; an unknown number reads as "none".</summary>
    public static string KeyOf(LandscapeKind kind) => (int)kind >= 0 && (int)kind < Keys.Length ? Keys[(int)kind] : Keys[0];

    /// <summary>A kind's locale key, or null for no character (then nothing is shown).</summary>
    public static string? NameKeyOf(LandscapeKind kind)
        => (int)kind > 0 && (int)kind < Keys.Length ? $"landscape.{Keys[(int)kind]}.name" : null;

    /// <summary>The kind of a data key; false for an unknown one and for "none".</summary>
    public static bool TryParse(string? key, out LandscapeKind kind)
    {
        for (int i = 1; i < Keys.Length; i++)
        {
            if (string.Equals(Keys[i], key, System.StringComparison.Ordinal))
            {
                kind = (LandscapeKind)i;
                return true;
            }
        }

        kind = LandscapeKind.None;
        return false;
    }

    /// <summary>The level a kind belongs to. Lone mountains are calm; on a type whose list holds no exciting kind they also
    /// stand in for the exciting level (<c>LandscapeCharacter.Roll</c>).</summary>
    public static LandscapeLevel LevelOf(LandscapeKind kind) => kind switch
    {
        LandscapeKind.WidePlain or LandscapeKind.LoneMountains or LandscapeKind.GentleCountry => LandscapeLevel.Calm,
        LandscapeKind.TwoHalves or LandscapeKind.GreatMountains or LandscapeKind.TornCountry => LandscapeLevel.Exciting,
        _ => LandscapeLevel.Average,
    };
}

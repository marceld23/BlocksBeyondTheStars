// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>THE roll of a world's landscape character (#4549, terrain generation 59): a level — calm 30 %, average 50 %,
/// exciting 20 % — and one composition of it that the planet type allows (<see cref="PlanetType.Landscapes"/>). A pure function
/// of the world seed, the body and the type, so the server, the far terrain, the planet map and the star map's line agree.
/// <para>Bit-frozen from its first release: the shares, the order of the kinds and a type's <c>landscapes</c> list decide the
/// ground of every world of generation 59 and later. A list may only change together with a new terrain generation.</para></summary>
public static class LandscapeCharacter
{
    /// <summary>The share of calm worlds.</summary>
    public const double CalmShare = 0.30;

    /// <summary>The share of exciting worlds; the rest is average.</summary>
    public const double ExcitingShare = 0.20;

    private const long Salt = 0x1A2D5CA9E;

    /// <summary>The character of a body, or <see cref="LandscapeKind.None"/> for a world without one: an older generation, a type
    /// without a list, a void, gas, sky or mapped world, an airless moon.</summary>
    /// <param name="planet">The body's planet type.</param>
    /// <param name="rosterSeed"><see cref="WorldGenerator.RosterSeedFor"/>(world seed, body id).</param>
    /// <param name="generation">The save's terrain generation.</param>
    /// <param name="cratered">Whether the body is an airless moon, whose craters are its landscape.</param>
    /// <param name="startBody">Whether this is the world's start planet: it always rolls an average character.</param>
    public static LandscapeKind For(PlanetType planet, long rosterSeed, int generation, bool cratered, bool startBody)
    {
        if (generation < WorldDescription.LandscapeCharacterGeneration || planet.Landscapes.Count == 0 || cratered
            || planet.Void || planet.IsGasWorld || planet.FloatingIslands || planet.BuoyantIslands || planet.HasTerrainMap)
        {
            return LandscapeKind.None;
        }

        long seed = unchecked(rosterSeed ^ WorldGenerator.StableHash(planet.Key) ^ Salt);
        double roll = Unit(Noise.Hash(seed, 1, 5, 9));
        var level = startBody ? LandscapeLevel.Average
            : roll < CalmShare ? LandscapeLevel.Calm
            : roll < 1.0 - ExcitingShare ? LandscapeLevel.Average
            : LandscapeLevel.Exciting;
        return Pick(planet, level, Unit(Noise.Hash(seed, 2, 6, 4)));
    }

    /// <summary>One allowed kind of the level. A type without a kind of the level keeps the level's spirit as far as its identity
    /// goes: exciting falls to the lone range, then to the average; calm falls to the average.</summary>
    private static LandscapeKind Pick(PlanetType planet, LandscapeLevel level, double roll)
    {
        int allowed = 0;
        for (int k = 1; k <= LandscapeKinds.Count; k++)
        {
            allowed += Offers(planet, (LandscapeKind)k, level) ? 1 : 0;
        }

        if (allowed == 0)
        {
            return level == LandscapeLevel.Exciting && Allows(planet, LandscapeKind.LoneMountains) ? LandscapeKind.LoneMountains
                : level != LandscapeLevel.Average ? Pick(planet, LandscapeLevel.Average, roll)
                : LandscapeKind.ColourfulMix; // the classic ground is every type's own
        }

        int pick = System.Math.Min(allowed - 1, (int)(roll * allowed));
        for (int k = 1; k <= LandscapeKinds.Count; k++)
        {
            if (Offers(planet, (LandscapeKind)k, level) && pick-- == 0)
            {
                return (LandscapeKind)k;
            }
        }

        return LandscapeKind.ColourfulMix;
    }

    private static bool Offers(PlanetType planet, LandscapeKind kind, LandscapeLevel level)
        => LandscapeKinds.LevelOf(kind) == level && Allows(planet, kind);

    private static bool Allows(PlanetType planet, LandscapeKind kind) => planet.Landscapes.Contains(LandscapeKinds.KeyOf(kind));

    /// <summary>A hash as a number in [0, 1).</summary>
    internal static double Unit(ulong hash) => (hash >> 11) * (1.0 / (1UL << 53));
}

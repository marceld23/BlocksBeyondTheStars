// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The animal of the film's meadow: a shy grass eater on split hooves, about as tall as a deer. It is not acted for the film. The game's
/// own rules of behaviour move it (<see cref="CreatureIdleActor"/>, <see cref="CreatureAttention"/>), and those follow from its id and the
/// time it has been awake. The id is one with which it grazes over the cut, and after it has noticed the ship it neither eats nor looks
/// somewhere else until the shot ends; <c>IntroFilmGroundTests</c> plays that through at several frame rates.
/// </summary>
public static class FilmAnimal
{
    /// <summary>It is awake for this long when its shot begins. Until then it is held still (<c>frozen</c>), so its clock starts then.</summary>
    public const float Lead = 4.5f;

    /// <summary>The second of its shot from which on it can see the ship. Not before: an animal that has seen something lately is not
    /// surprised by it.</summary>
    public const float Notices = 1.3f;

    /// <summary>The way it stands: degrees to the right of z. To the left across the picture and a little out to sea.</summary>
    public const float Heading = -75f;

    private const string Id = "film_deer_8552";

    /// <summary>The place it stands on.</summary>
    public static Vector3 At => FilmViews.Animal;

    /// <summary>Whether it is awake at this moment of the film.</summary>
    public static bool Awake(FilmShot shot, float time)
        => shot.Id == GroundShots.MeadowShot || (shot.Id == GroundShots.ShoreShot && time >= shot.Length - Lead);

    /// <summary>Whether it sees the ship.</summary>
    public static bool Sees(FilmShot shot, float time) => shot.Id == GroundShots.MeadowShot && time >= Notices;

    /// <summary>The animal as a server would send it. The species is written down here in full, so that a change of the generator's rolls
    /// does not put another animal into the film; its traits are ones the showcase planet's kind rolls.</summary>
    public static NetCreature Net() => new NetCreature
    {
        Id = Id,
        SpeciesId = "sp7", // with the voice seed: its build (a runner), its ears, its hooves
        VoiceSeed = 1386123395,
        Temperament = "Skittish",
        Size = 1.7f,
        SpeciesSize = 1.7f,
        Legs = 4,
        BodySegments = 2,
        HasTail = true,
        ColorRgb = 0x94803F,
        BellyRgb = 0xD2A43B,
        LookPlanet = ShowcaseMotif.PlanetType,
        LookSeed = FaunaLooks.WorldLookSeed(ShowcaseMotif.WorldSeed, ShowcaseMotif.PlanetType),
        AnimalSeed = 1764191064,
        Hull = 20f,
        HullMax = 20f,
        X = At.X,
        Y = At.Y,
        Z = At.Z,
    };
}

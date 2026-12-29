// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The first-start film as data. Out in space (this file): 1 a moving light among the stars, 2 the ship flies past a turning rock,
/// 3 it crosses the star and its storms, 4 the camera rises over the ring and the star comes up at the world's rim. Then the film
/// either goes down to the ground (<see cref="Surface"/>, <c>IntroFilm.Surface.cs</c>) or, where that part is not drawn or not ready in
/// time, rests on the sunrise (<see cref="Rest"/>) and ends. The four shots are the same in both, so the choice can wait until the
/// fourth one is over.
/// <para>The star stands in the same direction in every shot: <see cref="StarWay"/>. A test projects every quarter second of every
/// shot (<c>IntroFilmTests</c>): change a number here and it says what no longer fits into the picture.</para>
/// </summary>
public static partial class IntroFilm
{
    /// <summary>The way to the star: ahead (z) and 29 degrees up.</summary>
    public static readonly Vector3 StarWay = FilmLens.Way(0f, 29f);

    /// <summary>The world's radius, and the ring's inner and outer edge as shares of it.</summary>
    public const float WorldRadius = 800f, RingInner = 1.054f, RingOuter = 1.955f;

    /// <summary>The rock fits into a ball of this radius, and the ship into a box of these halves (the thunderbolt's 11 × 6 × 14).</summary>
    public const float RockRadius = 9f;

    /// <inheritdoc cref="RockRadius"/>
    public static readonly Vector3 ShipHalf = new Vector3(5.5f, 3f, 7f);

    /// <summary>How long the first picture takes to come out of the black, and the last one to go back.</summary>
    public const float FadeIn = 0.6f, FadeOut = 1.1f;

    /// <summary>The camera of the sunrise: it rises around the world at three times its radius, then almost rests.</summary>
    private static readonly FilmPath Climb = new FilmPath((0f, Around(-17f)), (2f, Around(-13.6f)), (5.5f, Around(-3.6f)), (8.5f, Around(-0.8f)),
        (11.5f, Around(1f)));

    private static readonly FilmPath Departure = new FilmPath((0f, FromClimb(0f, -13f, 13f, 80f)), (2f, FromClimb(2f, -9f, 17.5f, 260f)),
        (5.5f, FromClimb(5.5f, -4.6f, 23.5f, 900f)), (11.5f, FromClimb(11.5f, -4f, 25f, 1900f)));

    /// <summary>Shots 1 to 4.</summary>
    public static IReadOnlyList<FilmShot> Space { get; } = new[] { Light(), FlyBy(), Star(), Sunrise() };

    /// <summary>The end of the short film: the camera of shot 4 goes on without a cut.</summary>
    public static IReadOnlyList<FilmShot> Rest { get; } = new[]
    {
        Orbit("rest", 5.5f, 6f, new FilmCaption("ui.intro.card3", 0.3f, 5f), new FilmSound("engine_thrust", 0f, 3f)
        {
            Loop = true, Volume = 0.07f, VolumeTo = 0f, Pitch = 0.8f, PitchTo = 0.75f,
        }),
    };

    /// <summary>The film for the browser, for small hardware, and for a machine whose landscape is not ready in time.</summary>
    public static FilmTimeline Short { get; } = new FilmTimeline(Space, Rest);

    /// <summary>The whole film. Without a <see cref="Surface"/> part it is only the four shots: ask <see cref="HasSurface"/> first.</summary>
    public static FilmTimeline Whole { get; } = new FilmTimeline(Space, Surface);

    public static bool HasSurface => Surface.Count > 0;

    /// <summary>When the film decides between the two endings: the end of shot 4.</summary>
    public static float Fork { get; } = new FilmTimeline(Space).Total;

    private static FilmShot Light() => new FilmShot("light", 5.5f,
        new FilmPath((0f, Vector3.Zero)), new FilmPath((0f, FilmLens.Way(176f, 4f)), (5.5f, FilmLens.Way(178.8f, 4f))), 38f)
    {
        Still = new FilmPose(Vector3.Zero, FilmLens.Way(177.4f, 4f), 40f),
        Ship = new FilmPath((0f, FilmLens.Way(167f, 9f) * 1500f), (3f, FilmLens.Way(177f, 5.5f) * 760f), (5.5f, FilmLens.Way(182f, 1f) * 110f)),
        Bank = 8f,
        Captions = new[] { new FilmCaption("ui.intro.card1", 0.4f, 5f) },
        Sounds = new[] { new FilmSound("engine_idle", 0f, 5.5f) { Loop = true, Volume = 0.12f, VolumeTo = 0.32f, Pitch = 0.80f, PitchTo = 1.02f, Fade = 0.1f } },
    };

    private static FilmShot FlyBy() => new FilmShot("flyby", 3f,
        new FilmPath((0f, new Vector3(17.8f, -9.2f, 32.4f)), (1.5f, new Vector3(-0.6f, -13f, 12.3f)), (3f, new Vector3(-11f, -5.8f, 19.7f))),
        new FilmPath((0f, FilmLens.Way(181.1f, 3f)), (1f, FilmLens.Way(180.3f, 2f)), (2f, FilmLens.Way(185.2f, 2f)), (3f, FilmLens.Way(179.6f, 1f))), 63f)
    {
        Still = new FilmPose(new Vector3(-2f, -4f, 46f), FilmLens.Way(180f, -1f), 50f),
        Ship = new FilmPath((0f, new Vector3(27f, -21.6f, -64.4f)), (1.5f, new Vector3(-1.6f, -11.2f, -5.5f)), (3f, new Vector3(-28.6f, -7.6f, -67.6f))),
        Bank = 14f,
        Rock = new Vector3(-3f, 9f, -64f),
        Sounds = new[]
        {
            new FilmSound("engine_thrust", 0f, 1.55f) { Loop = true, Volume = 0.10f, VolumeTo = 0.42f, Pitch = 1.14f, PitchTo = 1.02f, Fade = 0.1f },
            new FilmSound("engine_thrust", 1.45f, 1.9f) { Loop = true, Volume = 0.42f, VolumeTo = 0.06f, Pitch = 0.95f, PitchTo = 0.82f, Fade = 0.1f },
            new FilmSound("ship_boost", 0.95f, 1f) { Volume = 0.35f, Pitch = 0.9f },
        },
    };

    private static FilmShot Star() => new FilmShot("star", 4f,
        new FilmPath((0f, new Vector3(-6f, 0f, 0f)), (4f, new Vector3(6f, 0f, 0f))),
        new FilmPath((0f, FilmLens.Way(0f, 28.7f)), (4f, FilmLens.Way(-0.8f, 28.7f))), 44f)
    {
        Still = new FilmPose(Vector3.Zero, FilmLens.Way(-0.4f, 28.7f), 44f),
        Ship = new FilmPath((0f, FilmLens.Way(-9f, 25.5f) * 143f), (4f, FilmLens.Way(7f, 29.5f) * 158f)),
        Bank = -10f,
        StarRadius = 15.8f,
        Sounds = new[]
        {
            new FilmSound("reactor_hum", 0f, 4f) { Loop = true, Volume = 0.34f, Pitch = 0.62f, Fade = 0.5f },
            new FilmSound("engine_idle", 0f, 4f) { Loop = true, Volume = 0.12f, Pitch = 0.9f, Fade = 0.3f },
        },
    };

    private static FilmShot Sunrise() => Orbit("sunrise", 0f, 5.5f, new FilmCaption("ui.intro.card2", 0f, 4.9f), new FilmSound("engine_thrust", 0f, 5.5f)
    {
        Loop = true,
        Volume = 0.30f,
        VolumeTo = 0.07f,
        Pitch = 0.95f,
        PitchTo = 0.8f,
        Fade = 0.1f,
    });

    private static FilmShot Orbit(string id, float from, float length, FilmCaption caption, FilmSound sound) => new FilmShot(id, length,
        Climb, new FilmPath((0f, FilmLens.Way(0f, 22f))), 50f)
    {
        From = from,
        Still = new FilmPose(Around(-3.6f), FilmLens.Way(0f, 22f), 50f),
        ShipFollowsStill = true,
        Ship = Departure,
        StarRadius = 4.5f,
        Planet = true,
        Captions = new[] { caption },
        Sounds = new[] { sound },
    };

    /// <summary>A place on the night side at three times the world's radius, so many degrees above the plane the star's way leaves
    /// from.</summary>
    private static Vector3 Around(float degrees) => FilmLens.Way(180f, degrees) * (3f * WorldRadius);

    private static Vector3 FromClimb(float time, float yaw, float pitch, float distance) => Climb.At(time) + (FilmLens.Way(yaw, pitch) * distance);
}

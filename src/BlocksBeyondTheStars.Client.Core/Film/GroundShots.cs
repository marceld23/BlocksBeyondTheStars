// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The second half of the first-start film as data: 5 down out of the cloud over a lagoon, 6 a shore at sunrise with the ship as a spark
/// in the sky, 7 an animal that lifts its head and looks after it, 8 the landing against the low sun, 9 a small town at blue hour whose
/// lights go on one after another, and up to the stars. Coordinates are blocks of the set (<see cref="FilmViews"/>). The ship crosses
/// every picture from the right to the left. <c>IntroFilmGroundTests</c> looks through every camera over its whole shot; after a change
/// here bake the set again (<c>Tools filmset bake</c>): it is cut to these cameras.
/// </summary>
public static class GroundShots
{
    /// <summary>The names of the shots the stage does something of its own in.</summary>
    public const string DescentShot = "descent", ShoreShot = "shore", MeadowShot = "meadow", LandingShot = "landing";

    /// <summary>The second of the way down in which the ship drops out of the cloud.</summary>
    public const float OutOfCloud = 1f;

    /// <summary>The second of the landing in which the ship stands.</summary>
    public const float Touchdown = 3.6f;

    /// <summary>When the town's first light goes on, and the time from one step to the next.</summary>
    public const float FirstLamp = 0.5f, LampEvery = 0.45f;

    /// <summary>How far the ship sinks into its legs as it sets down, blocks, and the seconds after <see cref="Touchdown"/> in which it is
    /// lowest and up again.</summary>
    private const float Settle = 0.3f, Lowest = 0.15f, UpAgain = 0.45f;

    /// <summary>The camera at the shore: behind the bush, then above it.</summary>
    private static readonly FilmPath Rise = new FilmPath((0f, new Vector3(950.8f, 78f, 168.7f)), (1f, new Vector3(950.7f, 79.3f, 168.5f)),
        (3.5f, new Vector3(950.6f, 80.8f, 168.3f)), (6.3f, new Vector3(950.5f, 81f, 168.2f)));

    private static readonly Vector3 Grass = new Vector3(991.4f, 78.1f, 265.5f), Beach = new Vector3(961.5f, 79.6f, 193.5f);

    /// <summary>Shots 5 to 9.</summary>
    public static IReadOnlyList<FilmShot> All { get; } = new[] { Descent(), Shore(), Meadow(), Landing(), Town() };

    /// <summary>How many steps of the town's lights are on (<see cref="FilmViews.TownSteps"/>).</summary>
    public static int LampsLit(float time)
        => time < FirstLamp ? 0 : Math.Min(FilmViews.TownSteps, 1 + (int)((time - FirstLamp) / LampEvery));

    /// <summary>The strength of the engines: flying, braking as the ship comes down, and off within a moment after it stands. 0 to 1.</summary>
    /// <param name="shot">The shot.</param>
    /// <param name="time">Seconds since its cut.</param>
    public static float Engines(FilmShot shot, float time)
        => shot.Ship == null ? 0f
            : shot.Id != LandingShot ? 1f
            : time < Touchdown ? 0.55f + (0.45f * Math.Clamp(time / Touchdown, 0f, 1f))
            : Math.Clamp(1f - ((time - Touchdown) / 0.7f), 0f, 1f);

    /// <summary>How far the ship has sunk into its legs, blocks: the weight of it is seen as it sets down.</summary>
    /// <param name="shot">The shot.</param>
    /// <param name="time">Seconds since its cut.</param>
    public static float Sunk(FilmShot shot, float time)
    {
        float since = time - Touchdown;
        return shot.Id != LandingShot || since <= 0f || since >= UpAgain ? 0f
            : Settle * CinematicTimeline.EaseInOut(since < Lowest ? since / Lowest : (UpAgain - since) / (UpAgain - Lowest));
    }

    private static FilmShot Descent() => new FilmShot(DescentShot, 3.2f,
        new FilmPath((0f, new Vector3(925f, 122f, 28f)), (1.1f, new Vector3(931f, 105f, 62f)), (3.2f, new Vector3(944f, 90f, 122f))),
        new FilmPath((0f, FilmLens.Way(16f, -15f)), (3.2f, FilmLens.Way(11f, -6f))), 50f)
    {
        Place = FilmPlace.Surface,
        Daylight = FilmDaylight.Descent,
        Still = new FilmPose(new Vector3(930f, 98f, 56f), FilmLens.Way(14f, -6f), 50f),
        Ship = new FilmPath((0f, new Vector3(938f, 119f, 66f)), (1.1f, new Vector3(944f, 102f, 104f)), (3.2f, new Vector3(957f, 92f, 194f))),
        Bank = 10f,
        Sounds = new[]
        {
            new FilmSound("cloud_rush", 0f, 1.6f) { From = 3.4f, Volume = 0.36f, Fade = 0.35f },
            new FilmSound("glider_wind", 0.4f, 2.8f) { Loop = true, Volume = 0.16f, VolumeTo = 0.12f, Fade = 0.4f },
            new FilmSound("engine_thrust", 0f, 3.2f) { Loop = true, Volume = 0.24f, VolumeTo = 0.08f, Pitch = 0.98f, PitchTo = 0.84f, Fade = 0.25f },
        },
    };

    private static FilmShot Shore() => new FilmShot(ShoreShot, 6.3f, Rise,
        new FilmPath((0f, FilmLens.Way(10f, 6f)), (4f, FilmLens.Way(10f, 8f)), (6.3f, FilmLens.Way(9f, 8f))), 45f)
    {
        Place = FilmPlace.Surface,
        Daylight = FilmDaylight.Sunrise,
        Still = new FilmPose(Rise.At(6.3f), FilmLens.Way(9.5f, 8f), 45f),
        Lamp = new FilmLamp(new Vector3(950.5f, 78.5f, 177f), new Vector3(1f, 0.72f, 0.40f), 1.6f, 9f), // through the bush, whose near side has no sun
        Trail = 4f,
        Ship = new FilmPath((0f, From(Rise.At(6.3f), 34f, 27f, 230f)), (3f, From(Rise.At(6.3f), 17f, 21f, 190f)), (6.3f, From(Rise.At(6.3f), -8f, 14f, 150f))),
        Sounds = new[]
        {
            new FilmSound("water_shore", 0f, 6.7f) { Loop = true, Volume = 0.24f, Fade = 0.5f },
            new FilmSound("wind_light", 0f, 6.5f) { Loop = true, Volume = 0.12f, Fade = 0.5f },
            new FilmSound("creature_call_trill", 1.9f, 1.2f) { Volume = 0.10f, Pitch = 1.1f },
            new FilmSound("creature_call_chirp", 3.3f, 1f) { Volume = 0.08f, Pitch = 1.15f },
            new FilmSound("creature_call_trill", 4.7f, 1.2f) { Volume = 0.07f, Pitch = 0.98f },
            new FilmSound("engine_thrust", 2f, 4.3f) { Loop = true, Volume = 0.02f, VolumeTo = 0.07f, Pitch = 0.75f, Fade = 0.6f },
        },
    };

    private static FilmShot Meadow() => new FilmShot(MeadowShot, 5f,
        new FilmPath((0f, new Vector3(991.9f, 78.1f, 265.2f)), (5f, Grass)), new FilmPath((0f, FilmLens.Way(-22f, -4f))), 38f)
    {
        Place = FilmPlace.Surface,
        Daylight = FilmDaylight.Sunrise,
        Still = new FilmPose(new Vector3(991.65f, 78.1f, 265.35f), FilmLens.Way(-22f, -4f), 38f),
        Lamp = new FilmLamp(new Vector3(988.8f, 78.6f, 270.2f), new Vector3(1f, 0.86f, 0.66f), 1.1f, 8f), // on the side of the animal that is seen
        Trail = 1.5f,
        Ship = new FilmPath((0f, From(Grass, 1f, 9.6f, 175f)), (1.5f, From(Grass, -15f, 9f, 160f)), (5f, From(Grass, -40f, 8f, 165f))), // over the sun, never before it
        Sounds = new[]
        {
            new FilmSound("water_shore", 0f, 5.2f) { Loop = true, Volume = 0.11f, Fade = 0.4f },
            new FilmSound("wind_light", 0f, 5.2f) { Loop = true, Volume = 0.16f, Fade = 0.4f },
            new FilmSound("creature_call_peep", 0.4f, 0.8f) { Volume = 0.07f, Pitch = 1.1f },
            new FilmSound("engine_thrust", 0.6f, 4.6f) { Loop = true, Volume = 0.08f, VolumeTo = 0.16f, Pitch = 0.92f, PitchTo = 0.80f, Fade = 0.8f },
            new FilmSound("creature_call_warble", 3.6f, 1f) { Volume = 0.13f, Pitch = 0.9f },
        },
    };

    private static FilmShot Landing() => new FilmShot(LandingShot, 5.2f, new FilmPath((0f, Beach)),
        new FilmPath((0f, FilmLens.Way(-29f, 13f)), (1.9f, FilmLens.Way(-29f, 13f)), (3.4f, FilmLens.Way(-29f, 6f))), 42f)
    {
        Place = FilmPlace.Surface,
        Daylight = FilmDaylight.Landing,
        Still = new FilmPose(Beach, FilmLens.Way(-29f, 8.5f), 42f),
        Ship = new FilmPath((0f, new Vector3(953f, 104f, 256f)), (1.3f, new Vector3(947f, 94f, 232f)), (2.1f, new Vector3(945f, 88f, 219.8f)),
            (3f, new Vector3(944.6f, 81.8f, 219f)), (Touchdown, FilmViews.Landing)), // over the bushes behind the beach, then straight down
        Nose = new FilmPath((0f, FilmLens.Way(200f, -8f)), (3.2f, FilmLens.Way(180f, 0f))),
        Sounds = new[]
        {
            new FilmSound("water_surf", 0f, 5.4f) { Loop = true, Volume = 0.10f, Fade = 0.4f },
            new FilmSound("engine_thrust", 0f, 4.2f) { Loop = true, Volume = 0.22f, VolumeTo = 0.38f, Pitch = 1f, PitchTo = 0.78f, Fade = 0.5f },
            new FilmSound("ship_landing", 1.5f, 2.45f) { Volume = 0.30f },
            new FilmSound("ship_touchdown", Touchdown, 2.2f) { Volume = 0.42f },
            new FilmSound("vent_hiss", Touchdown + 0.25f, 1.9f) { Volume = 0.34f, VolumeTo = 0.12f, Fade = 0.3f },
        },
    };

    private static FilmShot Town() => new FilmShot(FilmViews.TownShot, 9.6f,
        new FilmPath((0f, new Vector3(952f, 76.5f, 306f)), (9.6f, new Vector3(952f, 77.5f, 307f))),
        new FilmPath((0f, FilmLens.Way(165f, 5f)), (4.2f, FilmLens.Way(165f, 5.4f)), (5f, FilmLens.Way(165f, 8f)), (7.4f, FilmLens.Way(165f, 50f)),
            (8.2f, FilmLens.Way(165f, 54f)), (9.6f, FilmLens.Way(165f, 55f))), 45f)
    {
        Place = FilmPlace.Surface,
        Daylight = FilmDaylight.BlueHour,
        Still = new FilmPose(new Vector3(952f, 77f, 306.5f), FilmLens.Way(165f, 9f), 45f),
        Captions = new[] { new FilmCaption("ui.intro.card3", 0.5f, 5f) },
        Sounds = new[]
        {
            new FilmSound("night_crickets", 0f, 9.6f) { Loop = true, Volume = 0.17f, Fade = 1f },
            new FilmSound("water_shore", 0f, 8f) { Loop = true, Volume = 0.12f, VolumeTo = 0.04f, Fade = 0.7f },
            new FilmSound("amb_place_town", 0.6f, 7f) { Loop = true, Volume = 0.05f, VolumeTo = 0.09f, Fade = 1.4f },
            new FilmSound("ship_cooling_tick", 0.3f, 0.8f) { Volume = 0.05f },
            new FilmSound("night_wind", 4.6f, 5f) { Loop = true, Volume = 0.16f, Fade = 1.2f },
        },
    };

    private static Vector3 From(Vector3 eye, float yaw, float pitch, float distance) => eye + (FilmLens.Way(yaw, pitch) * distance);
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The light of a shot on the ground: an hour of the day and the weather of that moment. The client's own sky turns it into the values
/// the shaders read, as it does for any world, so the film has the light a player finds at that hour.
/// </summary>
public sealed class FilmDaylight
{
    /// <summary>The way down: the sun is up a little further than on the shore, so the cloud is white.</summary>
    public static readonly FilmDaylight Descent = new FilmDaylight("descent", 0.285f, 0.285f) { Clouds = 0.55f, Wind = 0.35f };

    /// <summary>Sunrise at the shore and in the meadow.</summary>
    public static readonly FilmDaylight Sunrise = new FilmDaylight("sunrise", 0.268f, 0.272f) { Clouds = 0.3f, Wind = 0.22f, Mist = 0.8f };

    /// <summary>The landing against the low sun.</summary>
    public static readonly FilmDaylight Landing = new FilmDaylight("landing", 0.278f, 0.281f) { Clouds = 0.3f, Wind = 0.22f, Mist = 0.6f };

    /// <summary>Blue hour: the sun is gone, the lamps are brighter than the sky, and by the end the stars stand at full.</summary>
    public static readonly FilmDaylight BlueHour = new FilmDaylight("bluehour", 0.785f, 0.815f) { Clouds = 0.18f, Wind = 0.12f, Mist = 0.35f };

    /// <summary>A short day: what the sky eases over a share of the day (the stars, the ring) then follows a cut within a second.</summary>
    private const float DaySeconds = 240f;

    /// <param name="id">Its name, for logs.</param>
    /// <param name="from">The local hour at the shot's start, 0 to 1: 0.25 is sunrise, 0.5 noon, 0.75 sunset.</param>
    /// <param name="to">The hour at its end.</param>
    public FilmDaylight(string id, float from, float to) => (Id, From, To) = (id, from, to);

    public string Id { get; }

    public float From { get; }

    public float To { get; }

    /// <summary>The cover of the clouds, 0 to 1.</summary>
    public float Clouds { get; set; }

    /// <summary>The wind that moves leaves, grass and clouds, 0 to 1.</summary>
    public float Wind { get; set; }

    /// <summary>The share of the world's own mist this hour keeps.</summary>
    public float Mist { get; set; } = 1f;

    /// <summary>The local hour at a share of the shot, 0 to 1.</summary>
    public float Hour(float share) => From + ((To - From) * Math.Clamp(share, 0f, 1f));

    /// <summary>The height of the sun's daily curve at an hour: 0 on the horizon, 1 at noon, below 0 at night.</summary>
    public static float SunHeight(float hour) => MathF.Sin((hour - 0.25f) * MathF.PI * 2f);

    /// <summary>The environment a server would send for this light.</summary>
    /// <param name="world">The set's world: its colours and its air.</param>
    /// <param name="share">How far into the shot.</param>
    /// <param name="x">The camera's x: the local hour goes with the longitude, and the film wants it exactly.</param>
    public WorldEnvironment Environment(FilmWorld world, float share, float x)
    {
        float day = Hour(share) - (x / world.Circumference);
        return new WorldEnvironment
        {
            TimeOfDay = day - MathF.Floor(day),
            DayLengthSeconds = DaySeconds,
            WindSpeed = Wind,
            WindDirection = 0.9f, // from the shore out over the water, across the pictures
            CloudColor = world.CloudRgb,
            SkyColor = world.SkyRgb,
            FloraTint = world.FloraRgb,
            WaterTint = world.WaterRgb,
            WaterTintMode = world.WaterMode,
            Circumference = world.Circumference,
            LatitudeLimit = world.Circumference / 4,
            CloudDensity = Clouds,
            AtmosphereDensity = world.AirDensity,
            MistAmount = world.MistAmount * Mist,
            MistColor = world.MistRgb,
            MistWispiness = world.MistWispiness,
            CloudBaseY = world.CloudBaseY,
            CloudTopY = world.CloudTopY,
            Breathable = true,
            Biome = world.PlanetType,
        };
    }
}

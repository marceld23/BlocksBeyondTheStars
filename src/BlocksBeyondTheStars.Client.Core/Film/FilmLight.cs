// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>The film's light on the ship and the ship as a light.</summary>
public static class FilmLight
{
    /// <summary>Up to the first distance the ship itself is seen, from the second on its light alone.</summary>
    private const float ShipFrom = 110f, LightFrom = 330f;

    /// <summary>The soft light's width in the picture, as a share of its height: it does not get smaller with the distance.</summary>
    private const float LightWidth = 0.055f;

    /// <summary>How far the star has to stand under and over the world's rim for none and all of its light, degrees.</summary>
    private const float Under = -1f, Over = 3f;

    /// <summary>The light that stands for a ship too far away to be seen: its width in units, and its strength 0 to 1.</summary>
    public static (float Width, float Strength) Beacon(float distance, float lens)
    {
        float strength = CinematicTimeline.EaseInOut((distance - ShipFrom) / (LightFrom - ShipFrom));
        return (LightWidth * 2f * distance * FilmLens.Reach(lens), strength);
    }

    /// <summary>How much of the star's light reaches a place beside the world at the origin, 0 to 1: none in the world's shadow, all of
    /// it once the star has risen over the rim.</summary>
    public static float Daylight(Vector3 place, Vector3 toStar, float world)
    {
        float far = place.Length();
        return far <= world ? 1f : CinematicTimeline.EaseInOut((OverRim(place, toStar, world) - Under) / (Over - Under));
    }

    /// <summary>How high the star's middle stands over the rim of the world at the origin, degrees; below 0 it is hidden.</summary>
    public static float OverRim(Vector3 place, Vector3 toStar, float world)
    {
        float far = place.Length();
        float apart = MathF.Acos(Math.Clamp(Vector3.Dot(-place / far, Vector3.Normalize(toStar)), -1f, 1f));
        return (apart - MathF.Asin(Math.Min(1f, world / far))) * 180f / MathF.PI;
    }
}

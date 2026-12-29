// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>How the sky of a world turns into the black of space on the way up in a ship (#4793). One number, 0 on the ground and 1
/// at the top, moves everything: the colour of the sky, its depth overhead, the glow of the air and the stars.</summary>
public static class AirSkyRules
{
    /// <summary>The sky begins to darken this far below the ceiling of the flight (blocks) …</summary>
    public const float FadeBlocks = 50f;

    /// <summary>… and is black this far below it.</summary>
    public const float TopMargin = 5f;

    /// <summary>How far the sky has turned black for a ship at height <paramref name="y"/>. A ceiling of 0 is not known yet.</summary>
    public static float Space01(float y, float ceilingY)
        => ceilingY > 0f ? Smooth(ceilingY - FadeBlocks, ceilingY - TopMargin, y) : 0f;

    /// <summary>How black the sky is at the horizon: last of all.</summary>
    public static float Horizon(float space) => space * space;

    /// <summary>How black the colour overhead is: first of all.</summary>
    public static float Overhead(float space) => Math.Min(1f, 2f * space);

    /// <summary>How much of the colour overhead lies over the sky. It is a veil and hides the stars: it closes only as far as it is
    /// <paramref name="day"/>, so a night keeps its stars, and it is gone at the top.</summary>
    public static float ZenithStrength(float gradient, float day, float space)
        => Math.Max(gradient, Overhead(space) * day) * (1f - Smooth(0.5f, 1f, space));

    /// <summary>How much is left of the light in the air: the glow of the sky and the mountains on the horizon.</summary>
    public static float Air(float space) => 1f - Smooth(0.6f, 1f, space);

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Max(0f, Math.Min(1f, (x - from) / (to - from)));
        return t * t * (3f - (2f * t));
    }
}

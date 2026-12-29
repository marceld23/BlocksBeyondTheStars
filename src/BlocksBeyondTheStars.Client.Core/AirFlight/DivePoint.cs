// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The place on the map under a point of the planet's globe, and back (#4797).</summary>
public static class DivePoint
{
    /// <summary>The world column at map coordinates (u, v), v = 0 the south pole.</summary>
    public static (float X, float Z) FromGlobe(float u, float v, int circumference) => (0f, 0f);

    /// <summary>The map coordinates of a world column.</summary>
    public static (float U, float V) ToGlobe(float x, float z, int circumference) => (0f, 0.5f);
}

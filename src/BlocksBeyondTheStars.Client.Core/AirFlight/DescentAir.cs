// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What the air of the destination makes of the landing film in space (#4804): how long it lasts and how it shakes.</summary>
public readonly struct DescentAir
{
    /// <summary>The film's length while nothing is known about the destination.</summary>
    private const float UsualSeconds = 3.9f;

    private readonly float _seconds;

    /// <param name="thickness">The air's thickness, 0 = none.</param>
    /// <param name="storm">The storm over the body, 0..1.</param>
    public DescentAir(bool airless, float thickness, float storm)
    {
        Airless = airless;
        float air = airless ? 0f : System.Math.Max(0.05f, thickness);
        Strength = AirFeel.DiveStrength(air, storm);
        _seconds = AirFeel.FilmSeconds(air);
    }

    /// <summary>No air: no glow, and the engines brake.</summary>
    public bool Airless { get; }

    /// <summary>The strongest shaking, 0..1.</summary>
    public float Strength { get; }

    /// <summary>How long the film lasts.</summary>
    public float Seconds => _seconds > 0f ? _seconds : UsualSeconds;

    /// <summary>The shaking at <paramref name="t"/> (0..1) of the film.</summary>
    public float Shake(float t) => Strength * AirFeel.FilmCourse(t);
}

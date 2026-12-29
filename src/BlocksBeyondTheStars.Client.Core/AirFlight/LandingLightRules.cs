// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>When a ship over a planet lights the ground under it, and how (#4793).</summary>
public static class LandingLightRules
{
    /// <summary>How far it reaches (blocks).</summary>
    public const float Range = 90f;

    /// <summary>Half the angle of its cone.</summary>
    public const float ConeDegrees = 34f;

    /// <summary>It shines ahead and this far down.</summary>
    public const float DownDegrees = 60f;

    /// <summary>It comes and goes in this time: no flash.</summary>
    public const float EaseSeconds = 0.5f;

    private const float OnBelow = 60f, OffAbove = 70f;     // blocks over the ground
    private const float DarkBelow = 0.1f, LightAbove = 0.15f; // the height of the sun, -1 to 1
    private const float FogBelow = 200f, ClearAbove = 230f;   // where the haze ends (blocks)

    /// <summary>Whether it is on now, given that it was <paramref name="on"/>. Between two limits it stays as it was.</summary>
    /// <param name="hazeEnd">Where the haze of the weather ends; infinite in clear air.</param>
    public static bool Wanted(bool on, float height, float sunHeight, float hazeEnd)
        => height < (on ? OffAbove : OnBelow)
           && (sunHeight < (on ? LightAbove : DarkBelow) || hazeEnd < (on ? ClearAbove : FogBelow));

    /// <summary>Its strength relative to a suit lamp: more from higher up.</summary>
    public static float Power(float height) => 2.5f + (2f * System.Math.Max(0f, System.Math.Min(1f, height / OnBelow)));

    /// <summary>Where the haze of the weather ends, for <see cref="Wanted"/>. A haze that ends where the land does
    /// (<paramref name="sight"/>) hides land that is not ready yet and is no fog.</summary>
    public static float WeatherHaze(bool hazeOn, float hazeEnd, float sight)
        => hazeOn && (sight <= 0f || hazeEnd < sight - 1f) ? hazeEnd : float.PositiveInfinity;
}

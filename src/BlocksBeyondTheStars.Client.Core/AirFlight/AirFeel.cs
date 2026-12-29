// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The bad weather a ship flies through.</summary>
public struct AirWeather
{
    /// <summary>The weather's key (<c>WeatherCatalog</c>).</summary>
    public string? State { get; set; }

    /// <summary>0..1.</summary>
    public float Intensity { get; set; }

    /// <summary>0..1.</summary>
    public float Wind { get; set; }

    /// <summary>The air's thickness, <see cref="AirFeel.Thickness(double, double)"/>.</summary>
    public float Thickness { get; set; }

    /// <summary>Blocks per second.</summary>
    public float Speed { get; set; }

    /// <summary>Blocks between the ground and the hull.</summary>
    public float Height { get; set; }

    /// <summary>The ship's own height in the world.</summary>
    public float Y { get; set; }

    /// <summary>Where the clouds begin.</summary>
    public float CloudBase { get; set; }

    /// <summary>Where the clouds end; not above <see cref="CloudBase"/> = the world has no band of clouds.</summary>
    public float CloudTop { get; set; }
}

/// <summary>Where the hull hangs beside its true place: degrees and blocks. It never moves the ship itself.</summary>
public readonly struct HullSway
{
    public HullSway(float pitch, float yaw, float roll, float lift)
    {
        Pitch = pitch;
        Yaw = yaw;
        Roll = roll;
        Lift = lift;
    }

    public float Pitch { get; }

    public float Yaw { get; }

    public float Roll { get; }

    public float Lift { get; }
}

/// <summary>
/// How the air of a world feels in a ship (#4804): the thicker it is, the longer and the stronger a dive, and a storm throws the ship
/// about in gusts. Pure rules of time, seed and strength, so the same second looks the same at any frame rate.
/// </summary>
public static class AirFeel
{
    /// <summary>The thickness of a world nobody knows anything about.</summary>
    public const float UsualThickness = 0.5f;

    /// <summary>A dive at a body without air: only the engines brake.</summary>
    public const float AirlessStrength = 0.12f;

    /// <summary>The atmosphere's height at which the density alone decides.</summary>
    private const double UsualHeight = 230;

    private const float GasThickness = 0.75f;

    /// <summary>A bump starts at most once in this many seconds.</summary>
    private const double BumpCell = 5;

    private const double BumpRise = 0.1;
    private const double BumpFall = 0.8;

    /// <summary>0..1: 0 without air, about 0.2 on a thin Mars, 0.5 on a usual world, 1 on Venus.</summary>
    public static float Thickness(double density, double atmosphereHeight)
        => (float)Math.Clamp(density * Math.Clamp(atmosphereHeight / UsualHeight, 0.7, 1.4), 0.0, 1.0);

    /// <summary>The thickness of a body's air. A type nobody knows counts as a usual world.</summary>
    public static float Thickness(PlanetType? planet, string bodyId, long worldSeed)
    {
        if (planet is null)
        {
            return UsualThickness;
        }

        return Thickness(AirDensity.Of(planet, planet.IsAirless || planet.SpaceSky, bodyId, worldSeed), planet);
    }

    /// <summary>The thickness of the air around the player, from the density the server says.</summary>
    public static float Thickness(double density, PlanetType? planet)
    {
        float air = Thickness(density, planet?.AtmosphereHeight ?? UsualHeight);
        return air > 0f && planet is { IsGasWorld: true } ? Math.Max(GasThickness, air) : air;
    }

    /// <summary>How long the hull glows before the clouds close: 2 to 7 seconds.</summary>
    public static float GlowSeconds(float thickness) => 2f + (5f * Unit(thickness));

    /// <summary>How long the landing film in space lasts: 3.2 to 5.5 seconds.</summary>
    public static float FilmSeconds(float thickness) => 3.2f + (2.3f * Unit(thickness));

    /// <summary>The strongest shaking of a dive, 0..1. A <paramref name="storm"/> (0..1) over the place adds to it.</summary>
    public static float DiveStrength(float thickness, float storm)
        => thickness <= 0f ? AirlessStrength : Math.Min(1f, 0.3f + (0.7f * Unit(thickness)) + (0.25f * Unit(storm)));

    /// <summary>The share of <see cref="DiveStrength"/> at a moment of a dive: it swells with the heat over the first half of the glow,
    /// is strongest while the clouds close, calms down to a quarter within four seconds of closed clouds, because a long wait must not
    /// rattle on, and fades away while they open.</summary>
    /// <param name="inStage">Seconds since the stage began.</param>
    public static float DiveCourse(AirStage stage, float inStage, float glowSeconds) => stage switch
    {
        AirStage.Glow => 0.85f * Smooth(inStage / Math.Max(0.1f, 0.5f * glowSeconds)),
        AirStage.Closing => 0.85f + (0.15f * Smooth(inStage / 0.8f)),
        AirStage.Waiting => 1f - (0.75f * Smooth(inStage / 4f)),
        AirStage.Thinning => 0.25f * (1f - Smooth(inStage / 1.5f)),
        _ => 0f,
    };

    /// <summary>The course of the landing film in space over its own time (0..1): strongest where the clouds start to close, a quarter
    /// at its end, where the film may have to wait for the server.</summary>
    public static float FilmCourse(float t) => Smooth((t - 0.14f) / 0.5f) * (1f - (0.75f * Smooth((t - 0.76f) / 0.24f)));

    /// <summary>How much a kind of weather throws a ship about, 0..1.</summary>
    public static float WeatherShare(string? state) => state switch
    {
        "storm" or "blizzard" or "gale" or "toxic_storm" => 1f,
        "ion_storm" => 0.7f,
        "acid_rain" or "ember_fall" => 0.35f,
        "rain" => 0.2f,
        _ => 0f,
    };

    /// <summary>The storm over a place dived at, 0..1.</summary>
    public static float Storm(string? state, float intensity) => WeatherShare(state) * Unit(intensity);

    /// <summary>The strength of the bad weather around a ship, 0..1, before the gusts. Above the clouds, close to the ground and
    /// without air it is calm.</summary>
    public static float WeatherStrength(in AirWeather w)
    {
        if (w.Thickness <= 0f)
        {
            return 0f;
        }

        float clouds = w.CloudTop <= w.CloudBase ? 1f : 1f - Smooth((w.Y - w.CloudBase) / (w.CloudTop - w.CloudBase));
        return Storm(w.State, w.Intensity) * clouds * Smooth((w.Height - 2f) / 10f)
               * (0.55f + (0.45f * Unit(w.Wind))) * (0.45f + (0.55f * Unit(w.Thickness))) * (0.6f + (0.4f * Unit(w.Speed / 60f)));
    }

    /// <summary>The gusts: 0.3 to 1, rising and falling over seconds.</summary>
    public static float Gust(double time, long seed)
    {
        float wave = (0.65f * Noise(time, 2.3, seed, 1)) + (0.35f * Noise(time, 1.1, seed, 2));
        return 0.3f + (0.7f * Smooth(0.5f + (0.8f * wave)));
    }

    /// <summary>The bumps: 0 most of the time, now and then a quick push to 0.6..1 that dies away within a second.</summary>
    public static float Bump(double time, long seed)
    {
        double cell = Math.Floor(time / BumpCell);
        if (!BumpIn(cell, seed, out double start, out float size))
        {
            return 0f;
        }

        double since = time - start;
        return since < 0 ? 0f
            : since < BumpRise ? size * Smooth((float)(since / BumpRise))
            : size * (1f - Smooth((float)((since - BumpRise) / BumpFall)));
    }

    /// <summary>The size of a bump that starts after <paramref name="from"/> and not after <paramref name="to"/>, else 0: the moment for
    /// its sound.</summary>
    public static float BumpBetween(double from, double to, long seed)
        => to > from && BumpIn(Math.Floor(to / BumpCell), seed, out double start, out float size) && start > from && start <= to ? size : 0f;

    /// <summary>How the hull hangs at a moment: at most 3 degrees of roll, 1.5 of pitch, 0.8 of yaw and a quarter of a block, and in a
    /// bump a short dip. In proportion to <paramref name="strength"/> (0..1), and nothing at 0.</summary>
    public static HullSway Sway(double time, long seed, float strength)
    {
        float s = Unit(strength);
        if (s <= 0f)
        {
            return default;
        }

        return new HullSway(1.5f * s * Shiver(time, seed, 10), 0.8f * s * Shiver(time, seed, 20), 3f * s * Shiver(time, seed, 30),
            s * ((0.25f * Shiver(time, seed, 40)) - (0.35f * Bump(time, seed))));
    }

    /// <summary>The level to hold a camera at whose shake is the square of its level: so the angle follows the strength itself.
    /// <paramref name="most"/> is the share of the camera's widest shake at full strength.</summary>
    public static float CameraLevel(float strength, float most) => (float)Math.Sqrt(Unit(strength) * most);

    /// <summary>0 to 1 with soft ends.</summary>
    internal static float Smooth(float x)
    {
        x = Unit(x);
        return x * x * (3f - (2f * x));
    }

    private static float Unit(float x) => x > 0f ? Math.Min(1f, x) : 0f; // a number that is none counts as 0

    private static float Shiver(double time, long seed, int salt)
        => (0.75f * Noise(time, 0.45, seed, salt)) + (0.25f * Noise(time, 0.12, seed, salt + 1));

    private static bool BumpIn(double cell, long seed, out double start, out float size)
    {
        ulong dice = Dice((long)cell, seed, 3);
        start = (cell * BumpCell) + 0.3 + (3.0 * StableHashing.Unit(StableHashing.Mix64(dice + 1)));
        size = 0.6f + (0.4f * (float)StableHashing.Unit(StableHashing.Mix64(dice + 2)));
        return StableHashing.Unit(dice) < 0.7;
    }

    /// <summary>A smooth noise between -1 and 1 with a new value every <paramref name="period"/> seconds.</summary>
    private static float Noise(double time, double period, long seed, int salt)
    {
        double at = time / period;
        double knot = Math.Floor(at);
        float a = Value((long)knot, seed, salt);
        return a + ((Value((long)knot + 1, seed, salt) - a) * Smooth((float)(at - knot)));
    }

    private static float Value(long knot, long seed, int salt) => ((float)StableHashing.Unit(Dice(knot, seed, salt)) * 2f) - 1f;

    private static ulong Dice(long knot, long seed, int salt)
        => StableHashing.Mix64(unchecked((ulong)knot) ^ StableHashing.Mix64(unchecked((ulong)seed + ((ulong)salt * 0x9E3779B97F4A7C15UL))));
}

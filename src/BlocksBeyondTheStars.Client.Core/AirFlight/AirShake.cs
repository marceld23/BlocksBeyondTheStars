// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What shakes a ship in one frame.</summary>
public readonly struct AirShakeInput
{
    public AirShakeInput(AirRoute route, AirStage stage, float diveStrength, float glowSeconds, float weatherStrength, bool still)
    {
        Route = route;
        Stage = stage;
        DiveStrength = diveStrength;
        GlowSeconds = glowSeconds;
        WeatherStrength = weatherStrength;
        Still = still;
    }

    public AirRoute Route { get; }

    public AirStage Stage { get; }

    /// <summary>The strongest shaking of the running dive, <see cref="AirFeel.DiveStrength"/>.</summary>
    public float DiveStrength { get; }

    public float GlowSeconds { get; }

    /// <summary>The weather around the ship, <see cref="AirFeel.WeatherStrength"/>.</summary>
    public float WeatherStrength { get; }

    /// <summary>The ship must hang still: a landing or its film has it.</summary>
    public bool Still { get; }
}

/// <summary>
/// The shaking of a ship over time (#4804): the dive and the bad weather, each swelling and calming at a bounded rate, whatever jumps
/// the stages of a dive or the weather make. Its clock is the world's: while the world stands still, so does the shaking.
/// </summary>
public sealed class AirShake
{
    /// <summary>Below this strength a bump is not worth a sound.</summary>
    public const float BumpFrom = 0.2f;

    private const float DiveRise = 1.2f;
    private const float DiveFall = 1.5f;
    private const float WeatherRise = 0.5f;
    private const float WeatherFall = 0.6f;
    private const float StillFall = 1.5f;

    private AirStage _stage;
    private float _inStage;
    private float _weather;

    /// <summary>Seconds of the shaking's own clock.</summary>
    public double Time { get; private set; }

    /// <summary>The shaking of the dive, 0..1.</summary>
    public float Dive { get; private set; }

    /// <summary>The shaking of the bad weather with its gusts, 0..1.</summary>
    public float Weather { get; private set; }

    /// <summary>What throws the hull about, 0..1.</summary>
    public float Strength => Math.Max(Dive, Weather);

    /// <summary>The size (0..1) of a bump that began in the last step, else 0.</summary>
    public float NewBump { get; private set; }

    /// <summary>Nothing shakes.</summary>
    public bool Quiet => Dive <= 0f && Weather <= 0f;

    /// <summary>One step of the world's time.</summary>
    public void Step(float dt, in AirShakeInput now, long seed)
    {
        NewBump = 0f;
        if (!(dt > 0f) || float.IsInfinity(dt))
        {
            return;
        }

        bool dives = now.Route == AirRoute.SpaceToAir;
        var stage = dives ? now.Stage : AirStage.None;
        _inStage = stage == _stage ? _inStage + dt : 0f;
        _stage = stage;

        float dive = dives ? now.DiveStrength * AirFeel.DiveCourse(stage, _inStage, now.GlowSeconds) : 0f;
        Dive = Toward(Dive, dive, DiveRise * dt, DiveFall * dt);
        _weather = Toward(_weather, now.Still ? 0f : now.WeatherStrength, WeatherRise * dt, (now.Still ? StillFall : WeatherFall) * dt);

        double before = Time;
        Time += dt;
        Weather = _weather * AirFeel.Gust(Time, seed);
        if (Math.Max(Dive, _weather) >= BumpFrom)
        {
            NewBump = AirFeel.BumpBetween(before, Time, seed);
        }
    }

    /// <summary>Forgets everything but the clock (another world).</summary>
    public void Clear()
    {
        _stage = AirStage.None;
        _inStage = 0f;
        _weather = Dive = Weather = NewBump = 0f;
    }

    private static float Toward(float value, float target, float up, float down)
        => value < target ? Math.Min(target, value + up) : Math.Max(target, value - down);
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// The pilot's own lift-off (#4798): the first seconds of the lift-off everybody knows (<see cref="TransitionFlightPath.Liftoff"/>),
/// then straight up to a good height over the place it stood on. From <see cref="TakeOverAt"/> on the pilot has the ship as soon as
/// he steers; if he does not, he gets it at the top. Either way the flight model carries on with <see cref="Climb"/>, so nothing
/// jumps.
/// </summary>
public sealed class LiftOffRun
{
    /// <summary>From here on steering ends the lift-off (seconds).</summary>
    public const float TakeOverAt = TransitionFlightPath.ClimbAt;

    /// <summary>The whole lift-off (seconds).</summary>
    public const float Seconds = 4.5f;

    /// <summary>How high it goes over the place the ship stood on (blocks).</summary>
    public const float Height = 40f;

    private const float HoverHeight = 5f;     // where the known part ends, standing in the air
    private const float UnderCeiling = 2f;
    private const float StickMoves = 0.15f;   // of 1
    private const float LookMoves = 4f;       // degrees, all in all
    private const float RestlessSeconds = 0.3f;
    private const float RiseSeconds = Seconds - TakeOverAt;

    private readonly AirPose _rest;
    private readonly bool _calm;
    private readonly float _top;
    private readonly float _topSpeed;
    private (float X, float Z) _place;
    private (float X, float Z) _shift;
    private float _looked;

    /// <param name="rest">Where the ship stands.</param>
    /// <param name="ceiling">The height no ship passes here; 0 = none.</param>
    /// <param name="calm">"Camera movement off": the hull does not tremble, because the camera goes with it.</param>
    public LiftOffRun(in AirPose rest, float ceiling, bool calm)
    {
        _rest = rest;
        _calm = calm;
        _place = (rest.X, rest.Z);
        _top = ceiling > 0f ? Math.Clamp(ceiling - UnderCeiling - rest.Y, HoverHeight, Height) : Height;
        _topSpeed = AtmosphereFlightModel.RiseSpeed * (_top - HoverHeight) / (Height - HoverHeight);
    }

    /// <summary>Seconds since the start.</summary>
    public float Time { get; private set; }

    /// <summary>The flight model has the ship from here on.</summary>
    public bool Over { get; private set; }

    /// <summary>How fast the ship rises now (blocks per second).</summary>
    public float Climb { get; private set; }

    /// <summary>How hard the engines work, 0 to 1.</summary>
    public float Power => Time < TransitionFlightPath.IgniteAt ? 0f
        : Time >= TransitionFlightPath.LiftAt ? 1f
        : 0.2f + (0.55f * (Time - TransitionFlightPath.IgniteAt) / (TransitionFlightPath.LiftAt - TransitionFlightPath.IgniteAt));

    /// <summary>One frame. When it ends the lift-off (<see cref="Over"/>), the pose is still the last one: the model flies this
    /// frame.</summary>
    /// <param name="now">Where the ship is, on whatever lap round the world the scene is by now.</param>
    /// <param name="input">What the pilot asks for.</param>
    /// <param name="dt">The time of the world; 0 = it stands still.</param>
    public AirPose Step(in AirPose now, in AirInput input, float dt)
    {
        _place = (now.X - _shift.X, now.Z - _shift.Z);
        if (Over || !(dt > 0f))
        {
            return now;
        }

        if (Time >= Seconds || Steers(input))
        {
            Over = true;
            return now;
        }

        Time = Math.Min(Seconds, Time + dt);
        var film = TransitionFlightPath.Liftoff(Math.Min(Time, TakeOverAt));
        float restless = _calm ? 0f : 1f - Math.Clamp((Time - TakeOverAt) / RestlessSeconds, 0f, 1f);
        float level = 1f - TransitionFlightPath.SmoothStep(0f, 1f, (Time - TakeOverAt) / RiseSeconds);
        _shift = (film.X * restless, film.Z * restless);
        float height = film.Y;
        if (Time > TakeOverAt)
        {
            (height, Climb) = Rise((Time - TakeOverAt) / RiseSeconds);
        }

        return new AirPose(_place.X + _shift.X, _rest.Y + height, _place.Z + _shift.Z, _rest.Yaw, film.RotX * level, -film.RotZ * restless, 0f);
    }

    /// <summary>The curve from standing in the air to rising through the top, without a kink at either end; it never sinks.</summary>
    private (float Height, float Speed) Rise(float u)
    {
        float way = _top - HoverHeight, end = _topSpeed * RiseSeconds;
        float height = HoverHeight + (way * u * u * (3f - (2f * u))) + (end * u * u * (u - 1f));
        float speed = ((way * 6f * u * (1f - u)) + (end * u * ((3f * u) - 2f))) / RiseSeconds;
        return (height, Math.Max(0f, speed));
    }

    private bool Steers(in AirInput input)
    {
        if (Time < TakeOverAt)
        {
            return false;
        }

        _looked += Math.Abs(input.YawDelta) + Math.Abs(input.PitchDelta);
        return Math.Abs(input.Throttle) > StickMoves || Math.Abs(input.Strafe) > StickMoves || Math.Abs(input.Rise) > StickMoves || _looked >= LookMoves;
    }
}

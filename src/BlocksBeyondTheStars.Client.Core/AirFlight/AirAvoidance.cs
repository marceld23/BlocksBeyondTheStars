// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Flight;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// Why a ship never touches a mountain (#4794). It knows the ground along the course (<see cref="Take"/>) and answers three
/// questions while the ship moves over it: how fast it has to climb now (<see cref="Climb"/>), how fast it may go so that the
/// climb is done in time (<see cref="SpeedLimit"/>), and how far it may move at all (<see cref="Move"/>). The last one is the
/// guarantee: no ship moves over ground it is not high enough for. It waits in front of it, climbing, and goes on.
/// </summary>
public sealed class AirAvoidance
{
    /// <summary>The ship wants to stay this far above the ground (blocks); it never comes nearer than
    /// <see cref="AtmosphereFlightRules.MinOverGround"/>.</summary>
    public const float WishedClearance = 8f;

    /// <summary>The fastest climb over a mountain (blocks per second).</summary>
    public const float MaxClimb = 40f;

    /// <summary>How fast the climb over a mountain builds up (blocks per second, per second).</summary>
    public const float ClimbGain = 60f;

    private const float ShortestClimbSeconds = 0.6f; // how softly the ship settles at its height
    private const float Tolerance = 0.01f;
    private const float Spare = 0.5f; // aimed for above the lowest height

    private readonly AirCorridor _made = new AirCorridor();
    private AirCorridor? _corridor;
    private AirGround _taken;
    private int _stamp;
    private float _along;  // moved along the course since the ground was measured
    private float _beside; // and to the side of it

    /// <summary>No ground is known: before the first measurement and after the ship was put somewhere else.</summary>
    public void Reset()
    {
        _corridor = null;
        _taken = default;
        _along = 0f;
        _beside = 0f;
    }

    /// <summary>The ground the next moves are held to. The same answer may be given again and again until there is a new one.</summary>
    /// <param name="ground">What was measured where the ship is now.</param>
    /// <param name="courseX">The course, if the ground does not bring its own corridor (length 1).</param>
    /// <param name="courseZ">See <paramref name="courseX"/>.</param>
    /// <param name="speed">The speed the seconds of the ground were counted with.</param>
    public void Take(in AirGround ground, float courseX, float courseZ, float speed)
    {
        var corridor = ground.Corridor;
        bool same = corridor != null
            ? ReferenceEquals(corridor, _corridor) && corridor.Stamp == _stamp
            : ReferenceEquals(_corridor, _made) && ground.Here == _taken.Here && ground.Ahead == _taken.Ahead
              && ground.AheadSeconds == _taken.AheadSeconds;
        _taken = ground;
        if (same)
        {
            return;
        }

        if (corridor == null)
        {
            corridor = _made;
            float ahead = Math.Max(0f, ground.AheadSeconds) * Math.Max(speed, FlightHeights.SlowestLook);
            corridor.Begin(courseX, courseZ, (int)Math.Min(ahead / AirCorridor.Step, AirCorridor.MaxCount) + 1);
            corridor.Raise(0f, float.MaxValue, ground.Here);
            corridor.Raise(ahead, float.MaxValue, ground.Ahead);
        }

        _corridor = corridor;
        _stamp = corridor.Stamp;
        _along = 0f;
        _beside = 0f;
    }

    /// <summary>The lowest the ship may be where it is now; minus infinity while nothing is known.</summary>
    public float Floor
    {
        get
        {
            var c = _corridor;
            return c == null ? float.NegativeInfinity : c.Top(Piece(c)) + AtmosphereFlightRules.MinOverGround;
        }
    }

    /// <summary>The climb (blocks per second, negative = the fastest it may sink) that keeps the ship <paramref name="clearance"/>
    /// above all ground on its way at this speed.</summary>
    public float Climb(float y, float speed, float clearance, float most)
    {
        var c = _corridor;
        if (c == null)
        {
            return float.NegativeInfinity;
        }

        int here = Piece(c);
        float climb = float.NegativeInfinity;
        for (int k = here; k < c.Count; k++)
        {
            if (k > here && speed <= 0.01f)
            {
                break; // it does not get there
            }

            float seconds = k == here ? 0f : Math.Max(0f, k * AirCorridor.Step - _along) / speed;
            climb = Math.Max(climb, (c.Top(k) + clearance - y) / Math.Max(ShortestClimbSeconds, seconds));

            // The last blocks to the lowest height do not get softer: the speed limit counts with the full climb.
            float need = c.Top(k) + AtmosphereFlightRules.MinOverGround + Spare - y;
            if (need > 0f)
            {
                climb = Math.Max(climb, need / (k == here ? 0.25f : Math.Max(0.05f, seconds)));
            }
        }

        return Math.Min(climb, most);
    }

    /// <summary>The fastest the ship may go along its course so that it is high enough over every piece of ground when it gets
    /// there, climbing at <paramref name="climb"/> now and as fast as it can from now on.</summary>
    public float SpeedLimit(float y, float climb)
    {
        var c = _corridor;
        if (c == null)
        {
            return float.MaxValue;
        }

        int here = Piece(c);
        float limit = float.MaxValue;
        for (int k = here; k < c.Count; k++)
        {
            float need = c.Top(k) + AtmosphereFlightRules.MinOverGround + Spare - y;
            if (need <= Spare * 0.5f)
            {
                continue;
            }

            if (k == here)
            {
                // Too low already: a little (new ground under the ship) is flown out of, a lot is climbed out of first.
                limit = Math.Min(limit, need <= AtmosphereFlightRules.MinOverGround + Spare ? FlightHeights.SlowestLook : 0f);
                continue;
            }

            float distance = Math.Max(0f, k * AirCorridor.Step - _along);
            limit = Math.Min(limit, distance / ClimbSeconds(need, climb));
        }

        if (!ReferenceEquals(c, _made))
        {
            // Never faster than the ground is measured: the ship could stop within a second.
            limit = Math.Min(limit, Math.Max(0f, c.Measured * AirCorridor.Step - _along - 1f));
        }

        return limit;
    }

    /// <summary>Takes from a step what would bring the ship over ground it is not high enough for, or out of the measured way,
    /// and counts the rest.</summary>
    public void Move(ref float dx, ref float dz, float y)
    {
        var c = _corridor;
        if (c == null)
        {
            return;
        }

        // Two heights without a corridor say "in so many seconds", whatever the direction.
        bool made = ReferenceEquals(c, _made);
        float along = made ? MathF.Sqrt(dx * dx + dz * dz) : dx * c.CourseX + dz * c.CourseZ;
        float beside = made ? 0f : dx * c.CourseZ - dz * c.CourseX;
        float share = 1f;
        if (Math.Abs(_beside + beside) > AirCorridor.Pad && Math.Abs(_beside + beside) > Math.Abs(_beside))
        {
            share = Math.Min(share, Math.Max(0f, AirCorridor.Pad - Math.Abs(_beside)) / Math.Abs(beside));
        }

        if (along < 0f && _along + along < -AirCorridor.Pad)
        {
            share = Math.Min(share, Math.Max(0f, _along + AirCorridor.Pad) / -along);
        }
        else if (along > 0f)
        {
            share = Math.Min(share, Free(c, along, y) / along);
        }

        dx *= share;
        dz *= share;
        _along += along * share;
        _beside += beside * share;
    }

    // How much of a step along the course is over ground the ship is high enough for.
    private float Free(AirCorridor c, float along, float y)
    {
        int last = (int)(Math.Max(0f, _along + along) / AirCorridor.Step);
        bool made = ReferenceEquals(c, _made);
        for (int k = Piece(c) + 1; k <= last; k++)
        {
            bool open = made
                ? k >= c.Count || y >= c.Top(k) + AtmosphereFlightRules.MinOverGround - Tolerance
                : k < c.Measured && y >= c.Top(k) + AtmosphereFlightRules.MinOverGround - Tolerance;
            if (!open)
            {
                return Math.Max(0f, k * AirCorridor.Step - _along - Tolerance);
            }
        }

        return along;
    }

    private int Piece(AirCorridor c) => Math.Clamp((int)(_along / AirCorridor.Step), 0, c.Count - 1);

    private static float ClimbSeconds(float need, float climb)
    {
        climb = Math.Clamp(climb, -MaxClimb, MaxClimb);
        float gainSeconds = (MaxClimb - climb) / ClimbGain;
        float gained = (climb + MaxClimb) * 0.5f * gainSeconds;
        return gained < need
            ? gainSeconds + (need - gained) / MaxClimb
            : (MathF.Sqrt(climb * climb + 2f * ClimbGain * need) - climb) / ClimbGain;
    }
}

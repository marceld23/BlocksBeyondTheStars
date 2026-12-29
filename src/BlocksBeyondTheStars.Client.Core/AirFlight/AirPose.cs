// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// The pose of a ship over a planet (#4794), as every message carries it: X and Z are the middle of the ship's design box, Y is
/// the underside of the hull, yaw is in degrees with 0 = +Z, a positive pitch = nose down. On the client X and Z may lie on any
/// lap round the world.
/// </summary>
public readonly struct AirPose
{
    public AirPose(float x, float y, float z, float yaw, float pitch = 0f, float bank = 0f, float speed = 0f)
    {
        X = x;
        Y = y;
        Z = z;
        Yaw = yaw;
        Pitch = pitch;
        Bank = bank;
        Speed = speed;
    }

    public float X { get; }
    public float Y { get; }
    public float Z { get; }
    public float Yaw { get; }
    public float Pitch { get; }

    /// <summary>The lean into a curve (degrees); the messages call it roll.</summary>
    public float Bank { get; }

    /// <summary>Blocks per second.</summary>
    public float Speed { get; }
}

/// <summary>What the pilot asks for in one frame; the default is "hands off".</summary>
public readonly struct AirInput
{
    public AirInput(float throttle = 0f, float strafe = 0f, float rise = 0f, float yawDelta = 0f, float pitchDelta = 0f, bool boost = false)
    {
        Throttle = throttle;
        Strafe = strafe;
        Rise = rise;
        YawDelta = yawDelta;
        PitchDelta = pitchDelta;
        Boost = boost;
    }

    /// <summary>-1 (back) to 1 (ahead).</summary>
    public float Throttle { get; }

    /// <summary>-1 (left) to 1 (right).</summary>
    public float Strafe { get; }

    /// <summary>-1 (down) to 1 (up).</summary>
    public float Rise { get; }

    /// <summary>Degrees this frame.</summary>
    public float YawDelta { get; }

    /// <summary>Degrees this frame.</summary>
    public float PitchDelta { get; }

    public bool Boost { get; }
}

/// <summary>The ground a flying ship has to clear (world heights).</summary>
public readonly struct AirGround
{
    public AirGround(float here, float ahead, float aheadSeconds, bool known, AirCorridor? corridor = null)
    {
        Here = here;
        Ahead = ahead;
        AheadSeconds = aheadSeconds;
        Known = known;
        Corridor = corridor;
    }

    /// <summary>The ground under the ship.</summary>
    public float Here { get; }

    /// <summary>The highest ground on the way ahead.</summary>
    public float Ahead { get; }

    /// <summary>In how many seconds the ship is over <see cref="Ahead"/>.</summary>
    public float AheadSeconds { get; }

    /// <summary>False while the heights on the way are not there yet.</summary>
    public bool Known { get; }

    /// <summary>The ground piece by piece along the course (<see cref="FlightHeights"/> fills it); null = only the two heights
    /// above are known.</summary>
    public AirCorridor? Corridor { get; }
}

/// <summary>A place and heading in the space scene.</summary>
public readonly struct OrbitPose
{
    public OrbitPose(float x, float y, float z, float yaw)
    {
        X = x;
        Y = y;
        Z = z;
        Yaw = yaw;
    }

    public float X { get; }
    public float Y { get; }
    public float Z { get; }
    public float Yaw { get; }
}

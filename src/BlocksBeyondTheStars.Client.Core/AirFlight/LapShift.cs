// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// When a long flight in one direction goes back to the first lap round the world (#4794). The scene never wraps by itself: x
/// and z just go on. Far from zero the positions become coarse, so now and then the ship and everything around it move by whole
/// laps, which nobody sees because the world repeats there.
/// </summary>
public static class LapShift
{
    /// <summary>No shift nearer to zero than this many blocks, however small the world is.</summary>
    public const float MinDistance = 8192f;

    /// <summary>No shift before this many laps.</summary>
    public const int Laps = 2;

    /// <summary>Whether everything should move by (<paramref name="dx"/>, <paramref name="dz"/>): whole laps in x and whole
    /// latitude periods in z, which bring (x, z) back to the first lap.</summary>
    public static bool Wanted(float x, float z, int circumference, out float dx, out float dz)
    {
        dx = 0f;
        dz = 0f;
        if (circumference <= 0)
        {
            return false;
        }

        dx = Shift(x, circumference);
        dz = Shift(z, WorldConstants.LatitudePeriodFor(circumference));
        return dx != 0f || dz != 0f;
    }

    private static float Shift(float at, int lap)
    {
        if (lap <= 0 || !(Math.Abs(at) > Math.Max((float)Laps * lap, MinDistance)) || float.IsInfinity(at))
        {
            return 0f;
        }

        return (float)(-Math.Floor((double)at / lap) * lap);
    }
}

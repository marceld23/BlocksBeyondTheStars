// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The place on the map under a point of the planet's globe, and back (#4793).</summary>
public static class DivePoint
{
    private const float MaxV = AtmosphereFlightRules.MaxEntryLatitudeDegrees / 180f;

    /// <summary>The world column at map coordinates (u, v), v = 0 the south pole: X in 0 to the circumference, Z on the canonical
    /// band and never nearer to a pole than a dive may arrive (<see cref="AtmosphereFlightRules.MaxEntryLatitudeDegrees"/>).</summary>
    public static (float X, float Z) FromGlobe(float u, float v, int circumference)
    {
        if (circumference <= 0)
        {
            return (0f, 0f);
        }

        float x = (float)WorldConstants.WrapX(u * (double)circumference, circumference);
        if (x >= circumference)
        {
            x = 0f; // the double just below the seam rounds up to it
        }

        float north = System.Math.Clamp(v - 0.5f, -MaxV, MaxV);
        return (x, north * WorldConstants.LatitudePeriodFor(circumference));
    }

    /// <summary>The map coordinates of a world column on any lap round the world.</summary>
    public static (float U, float V) ToGlobe(float x, float z, int circumference)
    {
        int period = circumference > 0 ? WorldConstants.LatitudePeriodFor(circumference) : 0;
        if (period <= 0)
        {
            return (0f, 0.5f);
        }

        return ((float)(WorldConstants.WrapX((double)x, circumference) / circumference),
            (float)(0.5 + (WorldConstants.WrapZ((double)z, circumference) / period)));
    }

    /// <summary>The direction from a globe's middle to the point the nose points at; a nose that misses the globe gives the point
    /// it passes nearest to. <paramref name="offset"/> is the ship seen from the middle, <paramref name="nose"/> its direction.</summary>
    public static Vector3 UnderNose(Vector3 offset, Vector3 nose, float radius)
    {
        if (!(offset.LengthSquared() > 1e-6f))
        {
            return Vector3.UnitX;
        }

        if (!(nose.LengthSquared() > 1e-6f))
        {
            return Vector3.Normalize(offset);
        }

        nose = Vector3.Normalize(nose);
        float along = -Vector3.Dot(offset, nose);
        if (along <= 0f)
        {
            return Vector3.Normalize(offset); // the globe lies behind: straight below the ship
        }

        float miss2 = offset.LengthSquared() - (along * along);
        float reach2 = (radius * radius) - miss2;
        var at = offset + (nose * (reach2 > 0f ? System.Math.Max(0f, along - (float)System.Math.Sqrt(reach2)) : along));
        return at.LengthSquared() > 1e-6f ? Vector3.Normalize(at) : Vector3.Normalize(offset);
    }

    /// <summary>The degrees between the nose and the way to the globe's middle.</summary>
    public static float NoseAngle(Vector3 offset, Vector3 nose)
    {
        float lengths = offset.Length() * nose.Length();
        return lengths > 1e-6f
            ? (float)(System.Math.Acos(System.Math.Clamp(-Vector3.Dot(offset, nose) / lengths, -1f, 1f)) * 180.0 / System.Math.PI)
            : 180f;
    }
}

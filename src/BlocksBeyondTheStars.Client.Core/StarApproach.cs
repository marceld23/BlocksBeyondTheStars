// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// Flying near the star (#4725). Its limit (<see cref="StarPlace.Limit"/>) is a shell like a planet's (<see cref="SpaceKeepOut"/>);
/// here is what comes before it: the last stretch toward the star is slower, and the autopilot flies round it. At a planet the
/// autopilot only slides along the shell, which is enough for a body it rarely meets; the star hangs in the middle of every system.
/// </summary>
public static class StarApproach
{
    /// <summary>The brake works over this many units before the limit and leaves this share of the top speed at the limit itself.</summary>
    public const float Band = 20f, SlowestShare = 0.25f;

    /// <summary>The brake comes in over this many units outside a planet's landing zone; inside it there is none.</summary>
    private const float ZoneEdge = 10f;

    /// <summary>The autopilot passes the limit at this distance, and goes straight again once the way clears it by the smaller one.</summary>
    public const float Berth = 6f;
    internal const float ClearBy = 2f;

    /// <summary>
    /// <paramref name="move"/> with its part toward the star held to what the distance allows. What goes sideways or away is left
    /// alone, so a ship that slides around the star keeps its pace. The bound follows the ship's top speed and not the speed it has:
    /// the flown step becomes the next frame's speed, and a share of that would brake the ship to a stop.
    /// </summary>
    /// <param name="from">Where the ship is.</param>
    /// <param name="move">The step it is about to fly.</param>
    /// <param name="star">The star's middle.</param>
    /// <param name="limit">Its limit; 0 = none, and no brake.</param>
    /// <param name="topStep">The step at full speed in the same time.</param>
    /// <param name="landingZone">How far the ship is outside the nearest landing zone (negative inside).</param>
    public static Vector3 Brake(Vector3 from, Vector3 move, Vector3 star, float limit, float topStep, float landingZone)
    {
        var off = from - star;
        float dist = off.Length();
        float gap = dist - limit;
        if (limit <= 0f || gap >= Band || dist < SpaceKeepOut.MinDistance || landingZone <= 0f)
        {
            return move;
        }

        var outward = off / dist;
        float toward = -Vector3.Dot(move, outward);
        float near = 1f - Math.Clamp(gap / Band, 0f, 1f);
        float share = 1f - ((1f - SlowestShare) * near * near * (3f - (2f * near)));
        share += (1f - share) * (1f - Math.Clamp(landingZone / ZoneEdge, 0f, 1f));
        float over = toward - (topStep * share);
        return over > 0f ? move + (outward * over) : move;
    }

    /// <summary>A goal inside the limit (a point set on the chart, right on the star) cannot be reached: the nearest one outside.</summary>
    public static Vector3 Reachable(Vector3 from, Vector3 target, Vector3 star, float limit)
    {
        var off = target - star;
        if (limit <= 0f || off.Length() >= limit + ClearBy)
        {
            return target;
        }

        if (off.Length() < 1f)
        {
            off = from - star; // the star itself: the side the ship is on
        }

        return off.Length() < 1e-3f ? target : star + (Vector3.Normalize(off) * (limit + ClearBy));
    }

    /// <summary>The point the autopilot steers at: <paramref name="target"/>, or, while the star is in the way, a point beside it on
    /// the side that is nearer. A course through its very middle goes round it in the flight plane.</summary>
    public static Vector3 Course(Vector3 from, Vector3 target, Vector3 star, float limit)
    {
        var way = target - from;
        var toStar = star - from;
        float length = way.Length(), dist = toStar.Length();
        if (limit <= 0f || length < 1e-3f || dist < 1e-3f)
        {
            return target;
        }

        way /= length;
        float along = Vector3.Dot(toStar, way);
        var miss = (way * along) - toStar;
        if (along <= 0f || along >= length || miss.Length() >= limit + ClearBy)
        {
            return target;
        }

        toStar /= dist;
        var beside = miss.Length() > 0.05f ? miss : Vector3.Cross(Vector3.UnitY, way);
        beside -= toStar * Vector3.Dot(beside, toStar);
        beside = beside.Length() > 1e-3f ? Vector3.Normalize(beside) : Vector3.UnitX;
        float sine = (limit + Berth) / dist;
        if (sine >= 1f)
        {
            return from + ((beside - (toStar * Math.Min(sine - 1f, 0.5f))) * limit); // already beside it: along the limit, a little outward
        }

        float ahead = MathF.Sqrt(1f - (sine * sine));
        return from + (((toStar * ahead) + (beside * sine)) * (dist * ahead));
    }
}

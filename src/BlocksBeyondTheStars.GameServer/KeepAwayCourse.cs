// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Something a ship stays away from while it flies: a pilot, with the way it moves right now.</summary>
/// <param name="From">Where the pilot was at the last tick.</param>
/// <param name="To">Where the pilot is now.</param>
/// <param name="Velocity">The pilot's smoothed velocity (units per second).</param>
/// <param name="Distance">The keep-away distance between the two centres.</param>
internal readonly record struct KeepAwayPilot(Vector3 From, Vector3 To, Vector3 Velocity, float Distance);

/// <summary>A body a ship never flies into: a sphere (a planet, a moon) or, with <paramref name="HalfSize"/>, a box
/// (a station's hull). The clearance is part of the size already.</summary>
internal readonly record struct KeepAwaySolid(Vector3 Centre, float Radius, Vector3 HalfSize)
{
    /// <summary>The way out of the body from <paramref name="p"/>, or zero when it is outside.</summary>
    public Vector3 WayOut(Vector3 p)
    {
        var d = p - Centre;
        if (Radius > 0f)
        {
            float len = d.Length();
            return len >= Radius ? Vector3.Zero : (len > 0.01f ? d / len : Vector3.UnitY) * (Radius - len);
        }

        float x = HalfSize.X - Math.Abs(d.X), y = HalfSize.Y - Math.Abs(d.Y), z = HalfSize.Z - Math.Abs(d.Z);
        if (x <= 0f || y <= 0f || z <= 0f)
        {
            return Vector3.Zero;
        }

        return x <= y && x <= z ? new Vector3(d.X < 0f ? -x : x, 0f, 0f)
            : y <= z ? new Vector3(0f, d.Y < 0f ? -y : y, 0f)
            : new Vector3(0f, 0f, d.Z < 0f ? -z : z);
    }
}

/// <summary>
/// The course of a ship that passes by at a distance (#4675): it flies where it wants to go, looks a few seconds ahead and
/// moves aside in time when a pilot would come closer than the keep-away distance. Its speed changes gently, so the course is
/// a curve; a pilot who flies straight at it pushes it along at the pilot's own speed. Pure math, no server.
/// </summary>
internal static class KeepAwayCourse
{
    /// <summary>The longest step of the course; a longer tick is flown in several of them.</summary>
    internal const float MaxStep = 0.1f;

    /// <summary>The fastest a ship moves aside (units per second) — above the fastest player ship with its boost on.</summary>
    internal const float EvadeSpeed = 60f;

    /// <summary>The fastest a ship leaves when it is already too close and nobody pushes it.</summary>
    internal const float LeaveSpeed = 20f;

    /// <summary>It aims to pass this much further out than the keep-away distance.</summary>
    internal const float Margin = 1.1f;

    private const float LookAhead = 4f;      // seconds
    private const float Acceleration = 45f;  // units per second squared
    private const float HeadOn = 2f;         // a nearer miss than this has no side of its own: the ship's fixed side decides

    /// <summary>One tick: moves <paramref name="position"/> and <paramref name="velocity"/>.
    /// <paramref name="goal"/> is where the ship wants to be, <paramref name="cruise"/> how fast it goes there,
    /// <paramref name="side"/> (+1 or -1) the side it takes when a pilot comes straight at it.</summary>
    internal static void Step(ref Vector3 position, ref Vector3 velocity, Vector3 goal, float cruise, int side,
        IReadOnlyList<KeepAwayPilot> pilots, IReadOnlyList<KeepAwaySolid> solids, float dt)
    {
        int steps = Math.Clamp((int)Math.Ceiling(dt / MaxStep), 1, 50);
        float h = dt / steps;
        for (int i = 0; i < steps && h > 0f; i++)
        {
            SubStep(ref position, ref velocity, goal, cruise, side, pilots, solids, h, i / (float)steps, (i + 1) / (float)steps);
        }
    }

    private static void SubStep(ref Vector3 position, ref Vector3 velocity, Vector3 goal, float cruise, int side,
        IReadOnlyList<KeepAwayPilot> pilots, IReadOnlyList<KeepAwaySolid> solids, float h, float t0, float t1)
    {
        var start = position;
        var wanted = Cruise(position, goal, cruise, h);
        var aside = Vector3.Zero;
        foreach (var p in pilots)
        {
            aside += Aside(position, wanted, p, Vector3.Lerp(p.From, p.To, t1), side);
        }

        wanted = Limit(wanted + aside, EvadeSpeed);
        velocity += Limit(wanted - velocity, Acceleration * h);
        var next = position + (velocity * h);
        bool pushed = false;
        for (int round = 0; round < 3; round++)
        {
            foreach (var p in pilots)
            {
                pushed |= KeepClear(start, ref next, p, t0, t1, h);
            }

            foreach (var s in solids)
            {
                pushed |= KeepOut(start, ref next, s, h);
            }
        }

        next = start + Limit(next - start, EvadeSpeed * h);
        foreach (var s in solids)
        {
            pushed |= KeepOut(start, ref next, s, h); // a planet or a station wins over a pilot
        }

        if (pushed)
        {
            velocity = Limit((next - start) / h, EvadeSpeed);
        }

        position = next;
    }

    /// <summary>Toward the goal, easing out over the last few units so a ship on its ring never stops and starts.</summary>
    private static Vector3 Cruise(Vector3 position, Vector3 goal, float cruise, float h)
    {
        var way = goal - position;
        float len = way.Length();
        return len < 0.05f ? Vector3.Zero : way / len * Math.Min(cruise * Math.Clamp(len / 3f, 0.15f, 1f), len / h);
    }

    /// <summary>The sideways speed that turns the closest approach of the next seconds into one outside the distance.</summary>
    private static Vector3 Aside(Vector3 position, Vector3 wanted, KeepAwayPilot p, Vector3 pilotAt, int side)
    {
        var rel = position - pilotAt;
        var closing = p.Velocity - wanted;
        float speedSq = closing.LengthSquared();
        float when = speedSq < 0.01f ? 0f : Math.Clamp(Vector3.Dot(rel, closing) / speedSq, 0f, LookAhead);
        var miss = rel - (closing * when);
        float len = miss.Length();
        float need = (p.Distance * Margin) - len;
        if (need <= 0f)
        {
            return Vector3.Zero;
        }

        var dir = len > HeadOn ? miss / len : SideOf(closing, rel, side);
        return dir * Math.Min(need / Math.Max(when - 0.3f, 0.4f), when > 0f ? EvadeSpeed : LeaveSpeed);
    }

    /// <summary>The level direction across the pilot's course — or straight away from a pilot who is not moving.</summary>
    private static Vector3 SideOf(Vector3 course, Vector3 rel, int side)
    {
        var across = Vector3.Cross(course, Vector3.UnitY);
        return across.LengthSquared() > 0.01f ? Vector3.Normalize(across) * side
            : rel.LengthSquared() > 0.01f ? Vector3.Normalize(rel)
            : Vector3.UnitX * side;
    }

    /// <summary>Never closer than the distance: whoever was outside stays outside, whoever was inside comes no closer and
    /// leaves at an easy pace.</summary>
    private static bool KeepClear(Vector3 start, ref Vector3 next, KeepAwayPilot p, float t0, float t1, float h)
    {
        float before = Vector3.Distance(start, Vector3.Lerp(p.From, p.To, t0));
        float least = before >= p.Distance - 0.01f
            ? p.Distance
            : Math.Min(p.Distance, before + (Math.Min(LeaveSpeed, (p.Distance - before) * 1.5f) * h));
        var pilotAt = Vector3.Lerp(p.From, p.To, t1);
        var rel = next - pilotAt;
        float len = rel.Length();
        if (len >= least)
        {
            return false;
        }

        next = pilotAt + ((len > 0.01f ? rel / len : Vector3.UnitY) * least);
        return true;
    }

    /// <summary>Never into a body; a ship that is inside one already leaves it at an easy pace.</summary>
    private static bool KeepOut(Vector3 start, ref Vector3 next, KeepAwaySolid s, float h)
    {
        var way = s.WayOut(next);
        float len = way.Length();
        if (len <= 0f)
        {
            return false;
        }

        float stillInside = Math.Max(0f, s.WayOut(start).Length() - (LeaveSpeed * h));
        next += way * (Math.Max(0f, len - stillInside) / len);
        return true;
    }

    private static Vector3 Limit(Vector3 v, float most)
    {
        float len = v.Length();
        return len > most ? v * (most / len) : v;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// The flight scene's sphere shells: a planet's or moon's keep-out shell, a station still drawn as its placeholder model,
/// and the own ship seen from a spacewalk without voxel structures. Whatever moves (the flown ship, the suit) never ends
/// inside one — it is put back on the surface, straight out from the centre, so it slides around the sphere instead of
/// flying in. Unity-free; the flight view and the spacewalk share it. Rocks and voxel hulls have their own rules
/// (<see cref="Core.RockKeepOut"/>, <see cref="Core.HullApproach"/>).
/// </summary>
public static class SpaceKeepOut
{
    /// <summary>A point this close to the centre has no direction to be pushed out along: it stays where it is.</summary>
    public const float MinDistance = 0.0001f;

    /// <summary>
    /// <paramref name="point"/> pushed out of the sphere around <paramref name="centre"/>: on the surface when it was
    /// inside (and not on the very centre), else unchanged. The arithmetic is written out per component in the order the
    /// flight view used, so the result is the same float for float.
    /// </summary>
    public static Vector3 PushOutOfSphere(Vector3 point, Vector3 centre, float radius)
    {
        float dx = point.X - centre.X;
        float dy = point.Y - centre.Y;
        float dz = point.Z - centre.Z;
        float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (dist < radius && dist > MinDistance)
        {
            return new Vector3(centre.X + dx / dist * radius, centre.Y + dy / dist * radius, centre.Z + dz / dist * radius);
        }

        return point;
    }
}

/// <summary>
/// The nearest of a run of candidates within a range — the flight view's and the spacewalk's "which station is in board
/// range" search. A candidate wins only when it is strictly nearer than the range and every earlier one, so of two at
/// the same distance the first stays. A struct, so a per-frame search allocates nothing.
/// </summary>
public struct NearestInRange
{
    private float _best;

    /// <summary>Starts a search: only candidates nearer than <paramref name="range"/> can win.</summary>
    public NearestInRange(float range)
    {
        _best = range;
        Found = false;
    }

    /// <summary>A candidate has won so far.</summary>
    public bool Found { get; private set; }

    /// <summary>The winner's distance so far (the range while none has won).</summary>
    public readonly float Best => _best;

    /// <summary>Offers a candidate <paramref name="distance"/> away; true when it is the new nearest.</summary>
    public bool Offer(float distance)
    {
        if (distance < _best)
        {
            _best = distance;
            Found = true;
            return true;
        }

        return false;
    }
}

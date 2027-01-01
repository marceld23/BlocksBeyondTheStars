// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The autopilot among rocks (#4922): of the rocks it is shown it goes round the next one on its course, the way it goes round
/// the star (<see cref="StarApproach"/>). One rock at a time is enough, because it is asked again every frame and the rocks of a
/// field keep a gap. A struct, so a frame allocates nothing; a rock costs a few multiplications.
/// </summary>
public struct RockCourse
{
    /// <summary>A rock whose near side is farther ahead than this does not matter yet.</summary>
    public const float Ahead = 60f;

    /// <summary>The room between a rock's box and the middle of the ship.</summary>
    private const float Room = RockKeepOut.ShipRadius + 2f;

    private readonly Vector3 _from, _target, _way;
    private readonly float _length;
    private Vector3 _rock;
    private float _limit, _next;

    /// <summary>Starts a look ahead from the ship to the point it steers at.</summary>
    public RockCourse(Vector3 from, Vector3 target)
    {
        _from = from;
        _target = target;
        _length = (target - from).Length();
        _way = _length > 1e-3f ? (target - from) / _length : Vector3.Zero;
        _rock = default;
        _limit = 0f;
        _next = Ahead;
    }

    /// <summary>The point to steer at: the target, or a point beside the next rock on the way to it.</summary>
    public readonly Vector3 Point => _limit > 0f ? StarApproach.Course(_from, _target, _rock, _limit) : _target;

    /// <summary>Shows it a rock: its middle and half the diagonal of its box.</summary>
    public void Look(Vector3 middle, float halfDiagonal)
    {
        float limit = halfDiagonal + Room, clear = limit + StarApproach.ClearBy;
        var to = middle - _from;
        float along = Vector3.Dot(to, _way);
        if (along > 0f && along < _length && along - limit < _next && (to - (_way * along)).LengthSquared() < clear * clear)
        {
            _next = along - limit;
            _rock = middle;
            _limit = limit;
        }
    }

    /// <summary>A target in or right beside a rock becomes the point in front of the rock, on the side the ship comes from. Not the
    /// point nearest to the target: behind so small a body a fast ship would need a tighter turn than it can fly, and circle.</summary>
    public static Vector3 Reachable(Vector3 from, Vector3 target, Vector3 middle, float halfDiagonal)
    {
        float clear = halfDiagonal + Room + StarApproach.ClearBy;
        var off = from - middle;
        return (target - middle).LengthSquared() >= clear * clear || off.LengthSquared() < 1e-3f ? target : middle + (Vector3.Normalize(off) * clear);
    }
}

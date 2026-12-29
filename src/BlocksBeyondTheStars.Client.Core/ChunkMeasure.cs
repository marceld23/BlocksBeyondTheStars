// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// How the client measures which chunks stay (#4791): on foot by the distance in space, in the air on the map, and around the
/// place a ship is about to land on. It keeps at least what the server's own rule (<see cref="ChunkKeepRules"/>) keeps, so no
/// chunk is missing that the server believes to be here. For that it widens its measure BEFORE it asks the server for a flight or
/// a landing, and narrows it only <see cref="ChunkKeepRules.MeasureGraceSeconds"/> after the end, whenever the answers come.
/// </summary>
public sealed class ChunkMeasure
{
    /// <summary>The landing targets given up a short while ago, each with the time until which it still counts.</summary>
    private readonly List<(double X, double Z, double Until)> _former = new List<(double X, double Z, double Until)>();
    private (double X, double Z)? _target;
    private double _mapOnlyUntil = double.NegativeInfinity;

    public bool Flying { get; private set; }

    /// <summary>Another world: nothing of the old one counts on.</summary>
    public void Reset(bool flying)
    {
        Flying = flying;
        _mapOnlyUntil = double.NegativeInfinity;
        _target = null;
        _former.Clear();
    }

    /// <summary>Called before the server is asked for a dive or a lift-off, and with every word it sends about the flight.</summary>
    public void SetFlying(bool flying, double now)
    {
        if (Flying && !flying)
        {
            _mapOnlyUntil = now + ChunkKeepRules.MeasureGraceSeconds;
            SetTarget(null, null, now); // nobody on foot has one, the server neither
        }

        Flying = flying;
    }

    /// <summary>The place a ship is about to land on (world blocks), null without one. The one before still counts for a while.</summary>
    public void SetTarget(double? x, double? z, double now)
    {
        (double X, double Z)? target = x is { } tx && z is { } tz ? (tx, tz) : ((double, double)?)null;
        if (target == _target)
        {
            return;
        }

        _former.RemoveAll(f => now >= f.Until);
        if (_target is { } old)
        {
            _former.Add((old.X, old.Z, now + ChunkKeepRules.MeasureGraceSeconds));
        }

        _target = target;
    }

    /// <summary>Whether heights do not count now: in the air, and a while after.</summary>
    public bool MapOnly(double now) => Flying || now < _mapOnlyUntil;

    /// <summary>The squared distance that decides whether a chunk stays (blocks).</summary>
    public float KeepDistanceSquared(float dx, float dy, float dz, double now)
        => MapOnly(now) ? (dx * dx) + (dz * dz) : (dx * dx) + (dy * dy) + (dz * dz);

    /// <summary>Whether a chunk stays because a ship is about to land there.</summary>
    public bool TargetKeeps(ChunkCoord chunk, int circumference, double now)
    {
        if (_target is { } target && Around(chunk, target.X, target.Z, circumference))
        {
            return true;
        }

        foreach (var (x, z, until) in _former)
        {
            if (now < until && Around(chunk, x, z, circumference))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Around(ChunkCoord chunk, double x, double z, int circumference)
    {
        const int radius = ChunkKeepRules.TargetKeepRadius + ChunkKeepRules.ClientSlack;
        var column = WorldConstants.WorldToChunk(new Vector3i((int)Math.Floor(x), 0, (int)Math.Floor(z)));
        return ChunkKeepRules.MapDistanceSquared(chunk, column, circumference) <= radius * radius;
    }
}

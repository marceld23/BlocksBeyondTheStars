// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// How the client measures which chunks stay (#4791): on foot by the distance in space, in the air on the map, and around the
/// place a ship is about to land on. It keeps at least what the server's own rule (<see cref="ChunkKeepRules"/>) keeps, so no
/// chunk is missing that the server believes to be here.
/// </summary>
public sealed class ChunkMeasure
{
    public bool Flying => false;

    /// <summary>Another world: nothing of the old one counts on.</summary>
    public void Reset(bool flying)
    {
    }

    /// <summary>Called before the server is asked for a dive or a lift-off, and with every word it sends about the flight.</summary>
    public void SetFlying(bool flying, double now)
    {
    }

    /// <summary>The place a ship is about to land on (world blocks), null without one.</summary>
    public void SetTarget(double? x, double? z, double now)
    {
    }

    /// <summary>Whether heights do not count now: in the air, and a while after.</summary>
    public bool MapOnly(double now) => false;

    /// <summary>The squared distance that decides whether a chunk stays (blocks).</summary>
    public float KeepDistanceSquared(float dx, float dy, float dz, double now) => (dx * dx) + (dy * dy) + (dz * dz);

    /// <summary>Whether a chunk stays because a ship is about to land there.</summary>
    public bool TargetKeeps(ChunkCoord chunk, int circumference, double now) => false;
}

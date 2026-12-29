// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.FarTerrain;

/// <summary>How the land far away sinks behind the horizon for one place of the camera; the default is flat land.</summary>
public readonly struct FarBendState
{
    public FarBendState(float start, float curve, float dipSine, float dipSlope, float horizon)
    {
        Start = start;
        Curve = curve;
        DipSine = dipSine;
        DipSlope = dipSlope;
        Horizon = horizon;
    }

    /// <summary>The distance from the camera where the land begins to sink (blocks).</summary>
    public float Start { get; }

    /// <summary>k in drop = k * (distance - <see cref="Start"/>)².</summary>
    public float Curve { get; }

    /// <summary>The sine of the angle by which the horizon lies below the level line.</summary>
    public float DipSine { get; }

    /// <summary>The tangent of that angle.</summary>
    public float DipSlope { get; }

    /// <summary>The distance of the visible edge (blocks).</summary>
    public float Horizon { get; }
}

/// <summary>The one rule by which everything far away sinks behind the horizon when seen from a flying ship (#4792). On foot the
/// land is flat.</summary>
public static class FarBend
{
    /// <summary>No point sinks deeper than this (blocks).</summary>
    public const float MaxDrop = 400f;

    /// <summary>The steepest slope of the dip.</summary>
    public const float MaxDipSlope = 0.5f;

    /// <summary>The bend begins at this height of the camera over the ground …</summary>
    public const float FadeFrom = 30f;

    /// <summary>… and is complete at this one.</summary>
    public const float FadeTo = 90f;

    /// <summary>The horizon lies at this share of the finished land, so its edge is never seen.</summary>
    public const float EdgeShare = 0.9f;

    /// <summary>The finished land counts as at least this wide: a nearer horizon would bend inside the drawn chunks.</summary>
    public const float LeastRadius = 512f;

    // The chunk that holds the surface, one above it and one below it.
    private const int GroundChunkReach = 24;

    /// <summary>The bend for a camera <paramref name="height"/> over the ground, with chunks drawn up to
    /// <paramref name="drawEdge"/> and land finished up to <paramref name="readyRadius"/>.</summary>
    public static FarBendState For(float height, float drawEdge, float readyRadius, float strength)
        => new FarBendState(0f, 0f, 0f, 0f, Math.Max(readyRadius, LeastRadius));

    /// <summary>How far a point at this distance from the camera sinks.</summary>
    public static float Drop(in FarBendState s, float distance) => 0f;

    /// <summary>How much of the bend counts at this height, 0 to 1.</summary>
    public static float Strength(float height) => 0f;

    /// <summary>Whether a loaded chunk near the player hides the far land of its column: on foot always, in the air only when the
    /// ground is in it.</summary>
    public static bool NearChunkCovers(bool airborne, int chunkY, int surfaceY)
        => !airborne || Math.Abs(chunkY + 8 - surfaceY) <= GroundChunkReach;
}

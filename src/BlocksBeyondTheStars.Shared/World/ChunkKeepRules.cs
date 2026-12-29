// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>Where somebody looks from, for the question which chunks stay: on foot measured in space, in the air on the map.</summary>
public readonly struct ChunkViewer
{
    public ChunkViewer(ChunkCoord chunk, int viewRadius, bool flying = false, ChunkCoord? target = null)
    {
        Chunk = chunk;
        ViewRadius = viewRadius;
        Flying = flying;
        Target = target;
    }

    public ChunkCoord Chunk { get; }

    /// <summary>The radius the server streams to this viewer, in chunks.</summary>
    public int ViewRadius { get; }

    public bool Flying { get; }

    /// <summary>The column a ship is about to land on; its Y is not read.</summary>
    public ChunkCoord? Target { get; }
}

/// <summary>
/// The one rule for keeping chunks (#4791): the server's list of what it sent, the server's memory and the client's world all ask
/// it, so none of them drops what another still believes to be there.
/// </summary>
public static class ChunkKeepRules
{
    /// <summary>Chunks stay this many chunks beyond the view.</summary>
    public const int KeepMargin = 4;

    public const int MaxKeepRadius = 20;

    /// <summary>The client keeps this many chunks more than the server believes.</summary>
    public const int ClientSlack = 1;

    /// <summary>The ground around a landing target is sent this far …</summary>
    public const int TargetSendRadius = 3;

    /// <summary>… and kept this far, in chunks.</summary>
    public const int TargetKeepRadius = 5;

    /// <summary>A flyer up to this height over ground sees the ground as on foot.</summary>
    public const float LowFlightBlocks = 48f;

    /// <summary>A flyer above this height over ground gets no ground chunks, only what is at the ship's level and the landing target.</summary>
    public const float HighFlightBlocks = 160f;

    /// <summary>Faster than this (blocks per second) half the view is streamed.</summary>
    public const float FastFlightSpeed = 60f;

    /// <summary>The client keeps the wider measure this long after a change between ground and air: longer than the server's sweep.</summary>
    public const double MeasureGraceSeconds = 15.0;

    /// <summary>How far chunks stay around a viewer with this view, in chunks.</summary>
    public static int KeepRadius(int viewRadius) => Math.Min(viewRadius + KeepMargin, MaxKeepRadius);

    /// <summary>The squared distance of two chunk columns on the map, the short way round both seams.</summary>
    public static int MapDistanceSquared(ChunkCoord a, ChunkCoord b, int circumference)
        => WorldConstants.WrappedChunkDistanceSquared(a, new ChunkCoord(b.X, a.Y, b.Z), circumference);

    /// <summary>Whether <paramref name="chunk"/> stays for this viewer: the server's answer. The client keeps at least everything this
    /// says yes to.</summary>
    public static bool Keeps(ChunkCoord chunk, in ChunkViewer viewer, int circumference)
        => Within(chunk, viewer, KeepRadius(viewer.ViewRadius), circumference);

    /// <summary>The same question for the server's memory. It is not held down to <see cref="MaxKeepRadius"/>: a host whose own view
    /// is wider than the slider goes keeps all of that view.</summary>
    public static bool KeepsInMemory(ChunkCoord chunk, in ChunkViewer viewer, int circumference)
        => Within(chunk, viewer, viewer.ViewRadius + KeepMargin, circumference);

    /// <summary>In the air heights do not count, so a flyer keeps everything a walker at the same place keeps: a lift-off drops
    /// nothing.</summary>
    private static bool Within(ChunkCoord chunk, in ChunkViewer viewer, int keepRadius, int circumference)
    {
        int distance = viewer.Flying
            ? MapDistanceSquared(chunk, viewer.Chunk, circumference)
            : WorldConstants.WrappedChunkDistanceSquared(chunk, viewer.Chunk, circumference);
        return distance <= keepRadius * keepRadius
               || (viewer.Target is { } target && MapDistanceSquared(chunk, target, circumference) <= TargetKeepRadius * TargetKeepRadius);
    }
}

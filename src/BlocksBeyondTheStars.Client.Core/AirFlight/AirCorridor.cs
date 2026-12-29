// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// The ground along the course of a flying ship (#4794), in pieces of <see cref="Step"/> blocks: piece k holds the highest
/// ground under the ship while its middle is between k and k + 1 steps from where the ground was measured. The ship may leave
/// the straight course by <see cref="Pad"/> blocks to either side before the numbers no longer hold.
/// </summary>
public sealed class AirCorridor
{
    /// <summary>The length of a piece (blocks).</summary>
    public const float Step = 6f;

    /// <summary>How far (blocks) the ship may be beside the course, or behind its beginning.</summary>
    public const float Pad = 4f;

    /// <summary>The most pieces: a fast ship looks 420 blocks ahead.</summary>
    public const int MaxCount = 96;

    private readonly float[] _tops = new float[MaxCount];

    /// <summary>The pieces the course has.</summary>
    public int Count { get; private set; }

    /// <summary>The pieces from the beginning whose ground was measured completely; no ship flies past them.</summary>
    public int Measured { get; internal set; }

    /// <summary>The course the ground was measured on (length 1).</summary>
    public float CourseX { get; private set; }

    /// <inheritdoc cref="CourseX"/>
    public float CourseZ { get; private set; }

    /// <summary>Another number with every measurement: the same object is filled again and again.</summary>
    public int Stamp { get; private set; }

    /// <summary>The highest ground of a piece.</summary>
    public float Top(int piece) => _tops[Math.Clamp(piece, 0, MaxCount - 1)];

    internal void Begin(float courseX, float courseZ, int count)
    {
        Count = Math.Clamp(count, 1, MaxCount);
        Measured = Count;
        CourseX = courseX;
        CourseZ = courseZ;
        Stamp++;
        Array.Fill(_tops, float.NegativeInfinity, 0, Count);
    }

    /// <summary>Ground of this height is under the ship from <paramref name="from"/> to <paramref name="to"/> blocks along the
    /// course.</summary>
    internal void Raise(float from, float to, float top)
    {
        if (to < 0f)
        {
            return;
        }

        int last = Math.Min(Count - 1, (int)(to / Step));
        for (int k = from <= 0f ? 0 : (int)(from / Step); k <= last; k++)
        {
            _tops[k] = Math.Max(_tops[k], top);
        }
    }

    /// <summary>Ground that nobody could measure yet begins to be under the ship <paramref name="from"/> blocks along the course.</summary>
    internal void Unmeasured(float from) => Measured = Math.Min(Measured, from <= 0f ? 0 : (int)(from / Step));
}

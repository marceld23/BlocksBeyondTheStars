// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>A turned box for the fit tests of figures made of loose stones: how far two are apart, and whether a ray meets one.</summary>
internal readonly record struct OrientedBox(Vector3 Centre, Vector3 Half, Quaternion Turn)
{
    private Vector3 Axis(int i) => Vector3.Transform(i == 0 ? Vector3.UnitX : i == 1 ? Vector3.UnitY : Vector3.UnitZ, Turn);

    /// <summary>The widest gap any separating axis shows: above 0 the boxes are apart by at least that much, below 0 they reach into each
    /// other by that much.</summary>
    public float Gap(OrientedBox other)
    {
        float best = float.MinValue;
        var self = this;
        var between = other.Centre - Centre;
        void Try(Vector3 axis)
        {
            if (axis.LengthSquared() > 1e-6f)
            {
                axis = Vector3.Normalize(axis);
                best = Math.Max(best, Math.Abs(Vector3.Dot(between, axis)) - self.Reach(axis) - other.Reach(axis));
            }
        }

        for (int i = 0; i < 3; i++)
        {
            Try(Axis(i));
            Try(other.Axis(i));
            for (int j = 0; j < 3; j++)
            {
                Try(Vector3.Cross(Axis(i), other.Axis(j)));
            }
        }

        return best;
    }

    /// <summary>How far the box reaches from its middle along a direction.</summary>
    public float Reach(Vector3 axis)
        => (Half.X * Math.Abs(Vector3.Dot(Axis(0), axis))) + (Half.Y * Math.Abs(Vector3.Dot(Axis(1), axis))) + (Half.Z * Math.Abs(Vector3.Dot(Axis(2), axis)));

    /// <summary>Whether the line from <paramref name="from"/> to <paramref name="to"/> passes through the box before its end.</summary>
    public bool Blocks(Vector3 from, Vector3 to)
    {
        float enter = 0f, leave = 0.999f;
        for (int i = 0; i < 3; i++)
        {
            var axis = Axis(i);
            float half = i == 0 ? Half.X : i == 1 ? Half.Y : Half.Z;
            float start = Vector3.Dot(from - Centre, axis), way = Vector3.Dot(to - from, axis);
            if (Math.Abs(way) < 1e-9f)
            {
                if (Math.Abs(start) > half)
                {
                    return false;
                }

                continue;
            }

            float a = (-half - start) / way, b = (half - start) / way;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
        }

        return enter < leave;
    }
}

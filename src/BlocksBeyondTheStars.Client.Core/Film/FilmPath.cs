// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// A smooth way through a few points in time: a camera's track, the direction it looks in, a ship's course. It goes through every
/// point and never stops at one (cubic Hermite with slopes from the neighbours), so a shot is written down as three or four points.
/// Before the first and after the last point it stands still.
/// </summary>
public sealed class FilmPath
{
    private readonly float[] _times;
    private readonly Vector3[] _points, _slopes;

    public FilmPath(params (float Time, Vector3 At)[] keys)
    {
        if (keys == null || keys.Length == 0)
        {
            throw new ArgumentException("A path needs at least one point.", nameof(keys));
        }

        _times = new float[keys.Length];
        _points = new Vector3[keys.Length];
        _slopes = new Vector3[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            if (i > 0 && keys[i].Time <= keys[i - 1].Time)
            {
                throw new ArgumentException("The points of a path must follow each other in time.", nameof(keys));
            }

            (_times[i], _points[i]) = keys[i];
        }

        Lay();
    }

    /// <summary>The time of the last point.</summary>
    public float End => _times[_times.Length - 1];

    public Vector3 At(float time)
    {
        int last = _times.Length - 1;
        if (time <= _times[0])
        {
            return _points[0];
        }

        if (time >= _times[last])
        {
            return _points[last];
        }

        int i = last - 1;
        while (_times[i] > time)
        {
            i--;
        }

        float span = _times[i + 1] - _times[i], u = (time - _times[i]) / span, uu = u * u, uuu = uu * u;
        return (_points[i] * ((2f * uuu) - (3f * uu) + 1f)) + (_slopes[i] * (span * (uuu - (2f * uu) + u)))
            + (_points[i + 1] * ((3f * uu) - (2f * uuu))) + (_slopes[i + 1] * (span * (uuu - uu)));
    }

    /// <summary>As <see cref="At"/>, but what comes to its first point did not start there: before it the way goes back in a straight line,
    /// at the speed it has there.</summary>
    public Vector3 Before(float time)
        => time >= _times[0] ? At(time) : _points[0] + (_slopes[0] * (time - _times[0]));

    /// <summary>The direction of travel (length 1), also at both ends; forward (z) for a path that goes nowhere.</summary>
    public Vector3 Way(float time)
    {
        const float step = 0.02f;
        float t = Math.Clamp(time, _times[0], End);
        var way = At(t + step) - At(t - step);
        return way.LengthSquared() > 1e-9f ? Vector3.Normalize(way) : Vector3.UnitZ;
    }

    private void Lay()
    {
        int n = _points.Length;
        if (n == 1)
        {
            return;
        }

        Vector3 Chord(int i) => (_points[i + 1] - _points[i]) / (_times[i + 1] - _times[i]);
        for (int i = 1; i < n - 1; i++)
        {
            float before = _times[i] - _times[i - 1], after = _times[i + 1] - _times[i];
            _slopes[i] = ((Chord(i - 1) * after) + (Chord(i) * before)) / (before + after);
        }

        _slopes[0] = n == 2 ? Chord(0) : (Chord(0) * 1.5f) - (_slopes[1] * 0.5f);
        _slopes[n - 1] = n == 2 ? Chord(0) : (Chord(n - 2) * 1.5f) - (_slopes[n - 2] * 0.5f);
    }
}

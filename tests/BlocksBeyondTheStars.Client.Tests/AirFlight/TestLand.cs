// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>A landscape for the flight tests (#4794): a height for every column of the canonical map, and what is loaded of it.</summary>
internal sealed class TestLand : IAirGround
{
    private readonly int _circumference;
    private readonly Func<int, int, float> _height;
    private readonly Dictionary<(int, int), float> _squares = new();

    public TestLand(int circumference, Func<int, int, float> height)
    {
        _circumference = circumference;
        _height = height;
    }

    /// <summary>What the seed knows; the columns themselves unless a test says something else.</summary>
    public Func<int, int, float>? Seed { get; init; }

    public Func<int, int, bool> IsFinished { get; init; } = (_, _) => true;

    public int Questions { get; private set; }

    public float Height(float x, float z)
        => _height(WorldConstants.WrapX((int)MathF.Floor(x), _circumference), WorldConstants.WrapZ((int)MathF.Floor(z), _circumference));

    public float SeedTop(int x, int z)
    {
        Questions++;
        return Seed?.Invoke(x, z) ?? _height(x, z);
    }

    public bool TryBuiltTop(int x, int z, out float top)
    {
        top = 0f;
        if (!IsFinished(x, z))
        {
            return false;
        }

        var key = (x >> 3, z >> 3);
        if (!_squares.TryGetValue(key, out top))
        {
            top = float.NegativeInfinity;
            for (int i = 0; i < 64; i++)
            {
                top = Math.Max(top, _height((key.Item1 << 3) + (i & 7), (key.Item2 << 3) + (i >> 3)));
            }

            _squares[key] = top;
        }

        return true;
    }

    public bool Finished(int x, int z) => IsFinished(x, z);

    /// <summary>The highest column that really is under the hull.</summary>
    public float UnderHull(in AirPose pose, float halfWidth, float halfLength)
    {
        float sin = MathF.Sin(pose.Yaw * MathF.PI / 180f);
        float cos = MathF.Cos(pose.Yaw * MathF.PI / 180f);
        float highest = float.NegativeInfinity;
        for (float a = -halfLength; a <= halfLength; a += 1f)
        {
            for (float b = -halfWidth; b <= halfWidth; b += 1f)
            {
                highest = Math.Max(highest, Height(pose.X + a * sin + b * cos, pose.Z + a * cos - b * sin));
            }
        }

        return highest;
    }
}

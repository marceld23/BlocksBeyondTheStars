// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>Where <see cref="FlightHeights"/> gets the ground from. Every question is about the middle of a square of
/// <see cref="FlightHeights.CellSize"/> blocks, on the canonical map.</summary>
public interface IAirGround
{
    /// <summary>The height of the natural ground (world height of its upper face).</summary>
    float SeedTop(int x, int z);

    /// <summary>The highest thing that really stands in the square: loaded chunks, or what the far tiles tell of changes.</summary>
    bool TryBuiltTop(int x, int z, out float top);

    /// <summary>False while something built could stand in the square that nobody has told us about yet.</summary>
    bool Finished(int x, int z);
}

/// <summary>
/// The ground a flying ship has to clear (#4794): under its hull, and along its course as far as it comes in
/// <see cref="LookAheadSeconds"/>. It remembers the ground in squares of <see cref="CellSize"/> blocks, so that it can look at
/// every square under the way instead of at some points of it (a tower between two points would be missed) and still ask
/// little: at most <see cref="MaxQuestions"/> squares a call, the nearest first.
/// </summary>
public sealed class FlightHeights
{
    /// <summary>So far ahead a ship sees the ground.</summary>
    public const float LookAheadSeconds = 3.5f;

    /// <summary>The ground has to be finished this far ahead, or it counts as unknown.</summary>
    public const float KnownSeconds = 2f;

    /// <summary>A ship slower than this looks ahead as if it flew this fast (blocks per second).</summary>
    public const float SlowestLook = 12f;

    /// <summary>The side of a square of ground (blocks). Both map seams fall on its border.</summary>
    public const int CellSize = 8;

    /// <summary>The most squares one call asks about.</summary>
    public const int MaxQuestions = 45;

    /// <summary>The time between two calls the short form of <see cref="Sample(float, float, float, float, float, float, float)"/>
    /// counts with.</summary>
    public const float CallSeconds = 0.1f;

    private const float CellReach = CellSize * 0.7072f; // middle to corner
    private const double RetrySeconds = 0.5;            // unfinished ground is asked again
    private const double RefreshSeconds = 6;            // finished ground too: somebody may build a tower
    private const double ForgetSeconds = 8;
    private const int Remembered = 6000;

    private readonly IAirGround _ground;
    private readonly int _around;  // squares round the world, 0 = the map has no seam
    private readonly int _toPole;  // squares from seam to seam in z
    private readonly AirCorridor _corridor = new AirCorridor();
    private readonly Dictionary<long, Cell> _cells = new Dictionary<long, Cell>();
    private readonly List<Question> _questions = new List<Question>();
    private readonly List<long> _old = new List<long>();
    private double _clock;
    private float _here;       // the highest ground under the hull in this call
    private float _finishedTo; // how far along the course the ground is finished

    public FlightHeights(IAirGround ground, int circumference)
    {
        _ground = ground;
        _around = Math.Max(0, circumference) / CellSize;
        _toPole = circumference <= 0 ? 0 : WorldConstants.LatitudePeriodFor(circumference) / CellSize;
    }

    private struct Cell
    {
        public float Top;
        public bool Finished;
        public byte Nearness; // how close the ship was when it was asked
        public double Asked;
        public double Used;
    }

    private struct Question
    {
        public long Key;
        public int X;
        public int Z;
        public byte Nearness;
        public float Order;
    }

    /// <summary>How far along the course (blocks) every square was measured in the last call; 0 = not even beside the hull. A
    /// fast start and a big ship need some calls.</summary>
    public float MeasuredReach => _corridor.Measured * AirCorridor.Step;

    /// <summary>How many squares of ground are in memory.</summary>
    public int RememberedSquares => _cells.Count;

    /// <summary>Forgets all ground: another world, or everything changed.</summary>
    public void Reset()
    {
        _cells.Clear();
        _clock = 0;
    }

    /// <summary>The ground for a ship at (x, z) whose nose points along its course. Meant to be called every
    /// <see cref="CallSeconds"/> or so.</summary>
    public AirGround Sample(float x, float z, float dirX, float dirZ, float speed, float halfWidth, float halfLength)
        => Sample(x, z, MathF.Atan2(dirX, dirZ) * (180f / MathF.PI), dirX, dirZ, speed, halfWidth, halfLength, CallSeconds);

    /// <summary>The ground for a ship at (x, z) with its nose at <paramref name="yaw"/> degrees that moves along
    /// (<paramref name="courseX"/>, <paramref name="courseZ"/>), <paramref name="elapsed"/> seconds after the last call. The
    /// corridor in the answer is filled again by the next call.</summary>
    public AirGround Sample(float x, float z, float yaw, float courseX, float courseZ, float speed, float halfWidth, float halfLength,
        float elapsed, int questions = MaxQuestions)
    {
        _clock += Math.Max(0f, elapsed);
        float length = MathF.Sqrt(courseX * courseX + courseZ * courseZ);
        if (!(length > 0.0001f))
        {
            (courseX, courseZ, length) = (MathF.Sin(yaw * (MathF.PI / 180f)), MathF.Cos(yaw * (MathF.PI / 180f)), 1f);
        }

        var way = new Way(x, z, courseX / length, courseZ / length, yaw, Math.Max(speed, SlowestLook), halfWidth, halfLength);
        Gather(way, ask: true);
        if (Ask(questions))
        {
            Gather(way, ask: false);
        }

        Forget();
        return Answer(way);
    }

    // What one call looks at: the ship may turn at any time, so its reach to every side is the half diagonal of its hull.
    private readonly struct Way
    {
        public Way(float x, float z, float courseX, float courseZ, float yaw, float speed, float halfWidth, float halfLength)
        {
            X = x;
            Z = z;
            CourseX = courseX;
            CourseZ = courseZ;
            NoseX = MathF.Sin(yaw * (MathF.PI / 180f));
            NoseZ = MathF.Cos(yaw * (MathF.PI / 180f));
            Speed = speed;
            HalfWidth = halfWidth;
            HalfLength = halfLength;
            Reach = MathF.Sqrt(halfWidth * halfWidth + halfLength * halfLength) + AirCorridor.Pad + CellReach;
            Ahead = Math.Min(speed * LookAheadSeconds, (AirCorridor.MaxCount - 1) * AirCorridor.Step);
        }

        public readonly float X, Z, CourseX, CourseZ, NoseX, NoseZ, Speed, HalfWidth, HalfLength, Reach, Ahead;
    }

    private void Gather(in Way way, bool ask)
    {
        _corridor.Begin(way.CourseX, way.CourseZ, (int)(way.Ahead / AirCorridor.Step) + 1);
        _questions.Clear();
        _here = float.NegativeInfinity;
        _finishedTo = float.PositiveInfinity;
        float endX = way.X + way.CourseX * way.Ahead;
        float endZ = way.Z + way.CourseZ * way.Ahead;
        int x0 = CellOf(Math.Min(way.X, endX) - way.Reach);
        int x1 = CellOf(Math.Max(way.X, endX) + way.Reach);
        int z0 = CellOf(Math.Min(way.Z, endZ) - way.Reach);
        int z1 = CellOf(Math.Max(way.Z, endZ) + way.Reach);
        for (int cz = z0; cz <= z1; cz++)
        {
            for (int cx = x0; cx <= x1; cx++)
            {
                float dx = cx * CellSize + CellSize / 2 - way.X;
                float dz = cz * CellSize + CellSize / 2 - way.Z;
                float beside = dx * way.CourseZ - dz * way.CourseX;
                float along = dx * way.CourseX + dz * way.CourseZ;
                if (Math.Abs(beside) <= way.Reach && along >= -way.Reach && along <= way.Ahead + way.Reach)
                {
                    Take(way, cx, cz, along, dx * dx + dz * dz, UnderHull(way, dx, dz), ask);
                }
            }
        }
    }

    private static bool UnderHull(in Way way, float dx, float dz)
        => Math.Abs(dx * way.NoseX + dz * way.NoseZ) <= way.HalfLength + CellSize / 2
           && Math.Abs(dx * way.NoseZ - dz * way.NoseX) <= way.HalfWidth + CellSize / 2;

    private void Take(in Way way, int cx, int cz, float along, float distanceSq, bool underHull, bool ask)
    {
        (cx, cz) = Canonical(cx, cz);
        long key = ((long)cx << 32) | (uint)cz;
        byte nearness = NearnessAt(along);
        if (!_cells.TryGetValue(key, out var cell))
        {
            _corridor.Unmeasured(along - way.Reach);
            _finishedTo = Math.Min(_finishedTo, along - way.Reach);
            if (ask)
            {
                _questions.Add(new Question { Key = key, X = cx, Z = cz, Nearness = nearness, Order = MathF.Sqrt(distanceSq) });
            }

            return;
        }

        cell.Used = _clock;
        _cells[key] = cell;
        _corridor.Raise(along - way.Reach, along + way.Reach, cell.Top);
        if (underHull)
        {
            _here = Math.Max(_here, cell.Top);
        }

        if (!cell.Finished)
        {
            _finishedTo = Math.Min(_finishedTo, along - way.Reach);
        }

        double age = _clock - cell.Asked;
        bool closer = nearness > cell.Nearness;
        if (ask && (closer || age >= (cell.Finished ? RefreshSeconds : RetrySeconds)))
        {
            // Unknown ground goes first, then what lies close, then the rest.
            float order = MathF.Sqrt(distanceSq) + (closer ? 60f : 1000f);
            _questions.Add(new Question { Key = key, X = cx, Z = cz, Nearness = nearness, Order = order });
        }
    }

    // From afar the seed and the far tiles answer; the blocks themselves (the trees too) come with the chunks, on a small
    // machine only shortly before the ship is there. So a square is asked again whenever the ship has come much closer.
    private static byte NearnessAt(float along) => along <= 24f ? (byte)3 : along <= 56f ? (byte)2 : along <= 112f ? (byte)1 : (byte)0;

    private bool Ask(int most)
    {
        most = Math.Clamp(most, 1, MaxQuestions);
        if (_questions.Count > most)
        {
            _questions.Sort(static (a, b) => a.Order.CompareTo(b.Order));
        }

        int count = Math.Min(most, _questions.Count);
        for (int i = 0; i < count; i++)
        {
            var q = _questions[i];
            int x = q.X * CellSize + CellSize / 2;
            int z = q.Z * CellSize + CellSize / 2;
            float top = _ground.SeedTop(x, z);
            if (_ground.TryBuiltTop(x, z, out float built))
            {
                top = Math.Max(top, built);
            }

            _cells[q.Key] = new Cell { Top = top, Finished = _ground.Finished(x, z), Nearness = q.Nearness, Asked = _clock, Used = _clock };
        }

        return count > 0;
    }

    private AirGround Answer(in Way way)
    {
        int highest = 0;
        for (int k = 1; k < _corridor.Count; k++)
        {
            if (_corridor.Top(k) > _corridor.Top(highest))
            {
                highest = k;
            }
        }

        float ahead = _corridor.Top(highest);
        float here = float.IsNegativeInfinity(_here) ? _corridor.Top(0) : _here;
        bool known = _finishedTo >= Math.Min(way.Ahead, way.Speed * KnownSeconds);
        return new AirGround(Finite(here), Finite(ahead), highest * AirCorridor.Step / way.Speed, known, _corridor);
    }

    // Nothing measured at all: the caller sees Known = false and a corridor without a measured piece.
    private static float Finite(float top) => float.IsNegativeInfinity(top) ? 0f : top;

    private void Forget()
    {
        if (_cells.Count <= Remembered)
        {
            return;
        }

        _old.Clear();
        foreach (var pair in _cells)
        {
            if (_clock - pair.Value.Used > ForgetSeconds)
            {
                _old.Add(pair.Key);
            }
        }

        foreach (long key in _old)
        {
            _cells.Remove(key);
        }
    }

    private static int CellOf(float at) => (int)MathF.Floor(at / CellSize);

    private (int X, int Z) Canonical(int cx, int cz)
    {
        if (_around <= 0 || _toPole <= 0)
        {
            return (cx, cz);
        }

        int half = _toPole / 2;
        return (((cx % _around) + _around) % _around, (((cz + half) % _toPole) + _toPole) % _toPole - half);
    }
}

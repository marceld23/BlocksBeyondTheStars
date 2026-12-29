// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>What one ray of a picture meets first.</summary>
public readonly struct FilmHit
{
    public FilmHit(FilmCellKind kind, float distance, bool far) => (Kind, Distance, Far) = (kind, distance, far);

    /// <summary><see cref="FilmCellKind.Air"/> = the open sky.</summary>
    public FilmCellKind Kind { get; }

    /// <summary>In blocks; infinite for the sky.</summary>
    public float Distance { get; }

    /// <summary>The thing is not part of the set: it is the far land or the open sea behind it.</summary>
    public bool Far { get; }
}

/// <summary>What a camera sees of a film set. The shares are parts of the picture, 0 to 1, and add up to 1.</summary>
public sealed class FilmReport
{
    internal FilmReport(FilmHit[] hits, int columns, FilmCellKind inside)
    {
        (Hits, Columns, Inside) = (hits, columns, inside);
        Nearest = NearestFar = float.PositiveInfinity;
        foreach (var hit in hits)
        {
            _shares[(int)hit.Kind] += 1f / hits.Length;
            if (hit.Far)
            {
                FarShare += 1f / hits.Length;
                NearestFar = Math.Min(NearestFar, hit.Distance);
            }

            if (hit.Distance < Nearest)
            {
                (Nearest, NearestKind) = (hit.Distance, hit.Kind);
            }
        }
    }

    private readonly float[] _shares = new float[(int)FilmCellKind.Outside + 1];

    /// <summary>Row by row, the upper left corner first.</summary>
    public IReadOnlyList<FilmHit> Hits { get; }

    public int Columns { get; }

    public float Sky => _shares[(int)FilmCellKind.Air];

    public float Sea => _shares[(int)FilmCellKind.Water];

    public float Land => _shares[(int)FilmCellKind.Ground];

    public float Leaves => _shares[(int)FilmCellKind.Leaves];

    public float Plants => _shares[(int)FilmCellKind.Plant];

    public float Town => _shares[(int)FilmCellKind.Town];

    /// <summary>The share of the picture that shows ground or water behind the set's edge.</summary>
    public float FarShare { get; }

    /// <summary>The nearest thing in the picture, blocks from the camera.</summary>
    public float Nearest { get; }

    public FilmCellKind NearestKind { get; }

    /// <summary>The nearest place at which the picture shows ground or water that is not part of the set. The set's edge is seen if
    /// this is nearer than the far land may begin.</summary>
    public float NearestFar { get; }

    /// <summary>What the camera itself stands in: anything but air is wrong.</summary>
    public FilmCellKind Inside { get; }

    /// <summary>Whether the picture shows the edge of the set nearer than <paramref name="blocks"/>.</summary>
    public bool EdgeSeen(float blocks) => NearestFar < blocks;

    public override string ToString() => FormattableString.Invariant(
        $"sky {Sky:P0} sea {Sea:P0} land {Land:P0} leaves {Leaves:P0} plants {Plants:P0} town {Town:P0} far {FarShare:P0} from {NearestFar:0} nearest {Nearest:0.0} {NearestKind} inside {Inside}");

    /// <summary>The picture in letters: blank sky, ~ water, # ground, % crowns, " growth, H town; - and = are far water and land.</summary>
    public string Picture()
    {
        var text = new StringBuilder();
        for (int i = 0; i < Hits.Count; i++)
        {
            var hit = Hits[i];
            text.Append(hit.Far ? (hit.Kind == FilmCellKind.Water ? '-' : '=') : " ~\"%#H?"[(int)hit.Kind]);
            if ((i + 1) % Columns == 0)
            {
                text.Append('\n');
            }
        }

        return text.ToString();
    }
}

/// <summary>
/// Looks through a film camera without drawing anything: a grid of rays through the blocks of a <see cref="FilmSet"/>. It says how
/// much of the picture is sky, sea, land, crowns or town, what is nearest, whether the set's edge shows and whether the camera stands
/// in a block. The mesher's rounded ground, bent crowns and grass blades are not in it, so keep a camera about a block away from things.
/// </summary>
public sealed class FilmFraming
{
    /// <summary>How far a ray is followed, blocks.</summary>
    public const float Sight = 3000f;

    private readonly FilmSetBlocks _blocks;
    private readonly Func<int, int, int>? _farHeight;
    private readonly int _sea;

    /// <param name="blocks">The set, full or small.</param>
    /// <param name="farHeight">The height of the ground outside the set (the generator's); null = open sea on all sides.</param>
    public FilmFraming(FilmSetBlocks blocks, Func<int, int, int>? farHeight = null)
    {
        _blocks = blocks;
        _farHeight = farHeight;
        _sea = blocks.Set.World.SeaLevel;
    }

    /// <summary>What the camera of a frame sees on a screen of this shape.</summary>
    /// <param name="frame">The camera (<see cref="FilmShot.Frame"/>).</param>
    /// <param name="aspect">Width through height.</param>
    /// <param name="town">With the town standing.</param>
    /// <param name="columns">Rays across the picture.</param>
    public FilmReport Look(in FilmFrame frame, float aspect = 16f / 9f, bool town = false, int columns = 96)
    {
        int rows = Math.Max(2, (int)MathF.Round(columns / aspect * 0.5f)) * 2; // even, so no row lies exactly on the horizon
        var (right, up) = FilmLens.Sides(frame.Aim);
        float reach = FilmLens.Reach(FilmLens.Vertical(frame.Lens, aspect));
        var hits = new FilmHit[columns * rows];
        for (int row = 0; row < rows; row++)
        {
            float y = (1f - ((row + 0.5f) * 2f / rows)) * reach;
            for (int column = 0; column < columns; column++)
            {
                float x = (((column + 0.5f) * 2f / columns) - 1f) * reach * aspect;
                hits[(row * columns) + column] = Cast(frame.Eye, Vector3.Normalize(frame.Aim + (right * x) + (up * y)), town);
            }
        }

        return new FilmReport(hits, columns, KindAt(frame.Eye, town));
    }

    /// <summary>The kind of the cell a point lies in.</summary>
    public FilmCellKind KindAt(Vector3 at, bool town = false)
        => _blocks.KindAt((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z), town);

    /// <summary>What stands between two points; <see cref="FilmCellKind.Air"/> = nothing. For a ship that must be in the picture.</summary>
    public FilmHit Between(Vector3 from, Vector3 to, bool town = false)
    {
        float way = Vector3.Distance(from, to);
        var hit = Cast(from, (to - from) / way, town, way);
        return hit.Distance < way ? hit : new FilmHit(FilmCellKind.Air, float.PositiveInfinity, false);
    }

    /// <summary>The first thing on a ray.</summary>
    public FilmHit Cast(Vector3 from, Vector3 way, bool town = false, float sight = Sight)
    {
        var walk = new Walk(from, way);
        while (walk.Distance < sight)
        {
            var kind = _blocks.KindAt(walk.X, walk.Y, walk.Z, town);
            if (kind == FilmCellKind.Outside)
            {
                if (FarAt(walk.X, walk.Y, walk.Z) is { } far)
                {
                    return new FilmHit(far, walk.Distance, true);
                }
            }
            else if (kind != FilmCellKind.Air)
            {
                return new FilmHit(kind, walk.Distance, false);
            }

            if (way.Y > 0f && walk.Y > _sea + 400)
            {
                break; // nothing is that high
            }

            walk.Step();
        }

        return new FilmHit(FilmCellKind.Air, float.PositiveInfinity, false);
    }

    private FilmCellKind? FarAt(int x, int y, int z)
    {
        if (y > _sea + 120)
        {
            return null;
        }

        int ground = _farHeight?.Invoke(x, z) ?? int.MinValue;
        return y <= ground ? FilmCellKind.Ground : y <= _sea ? FilmCellKind.Water : null;
    }

    /// <summary>A walk along a ray from cell to cell.</summary>
    private struct Walk
    {
        private readonly int _sx, _sy, _sz;
        private readonly float _dx, _dy, _dz;
        private float _tx, _ty, _tz;

        public Walk(Vector3 from, Vector3 way)
        {
            (X, Y, Z, Distance) = ((int)MathF.Floor(from.X), (int)MathF.Floor(from.Y), (int)MathF.Floor(from.Z), 0f);
            (_sx, _dx, _tx) = Axis(from.X, way.X);
            (_sy, _dy, _ty) = Axis(from.Y, way.Y);
            (_sz, _dz, _tz) = Axis(from.Z, way.Z);
        }

        public int X { get; private set; }

        public int Y { get; private set; }

        public int Z { get; private set; }

        public float Distance { get; private set; }

        public void Step()
        {
            if (_tx <= _ty && _tx <= _tz)
            {
                (X, Distance, _tx) = (X + _sx, _tx, _tx + _dx);
            }
            else if (_ty <= _tz)
            {
                (Y, Distance, _ty) = (Y + _sy, _ty, _ty + _dy);
            }
            else
            {
                (Z, Distance, _tz) = (Z + _sz, _tz, _tz + _dz);
            }
        }

        private static (int Sign, float Per, float First) Axis(float from, float way)
        {
            if (MathF.Abs(way) < 1e-7f)
            {
                return (0, float.PositiveInfinity, float.PositiveInfinity);
            }

            float per = 1f / MathF.Abs(way), part = from - MathF.Floor(from);
            return (way > 0f ? 1 : -1, per, (way > 0f ? 1f - part : part) * per);
        }
    }
}

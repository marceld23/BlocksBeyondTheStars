// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The film's picture: which part of it every screen shows, and where a thing stands in it. A film is framed for the middle 4:3 of the
/// picture; a wider screen sees more at the sides, a narrower one takes a wider lens and sees more above and below.
/// </summary>
public static class FilmLens
{
    /// <summary>The narrowest screen that sees the picture as it was framed.</summary>
    public const float Safe = 4f / 3f;

    /// <summary>The black bars above and below take this share of the picture's height each, at most (<c>CinematicFrame</c>).</summary>
    public const float Bars = 130f / 1080f;

    /// <summary>The vertical angle of view for a screen of this shape, degrees.</summary>
    public static float Vertical(float lens, float aspect)
        => aspect >= Safe || aspect <= 0f ? lens : Angle(Reach(lens) * Safe / aspect);

    /// <summary>Half the picture's height at a distance of 1.</summary>
    public static float Reach(float lens) => MathF.Tan(lens * MathF.PI / 360f);

    /// <summary>
    /// Where a point stands in the picture: 0,0 is the middle, y = 1 the upper edge, x = 4/3 the right edge of a 4:3 screen, and how far
    /// ahead of the camera it is. Behind the camera <c>Ahead</c> is 0 or less and the rest means nothing.
    /// </summary>
    public static (float X, float Y, float Ahead) Project(in FilmFrame frame, Vector3 point)
    {
        var (right, up) = Sides(frame.Aim);
        Vector3 to = point - frame.Eye;
        float ahead = Vector3.Dot(to, frame.Aim), reach = MathF.Max(ahead, 1e-4f) * Reach(frame.Lens);
        return (Vector3.Dot(to, right) / reach, Vector3.Dot(to, up) / reach, ahead);
    }

    /// <summary>The ways right and up of something that points along <paramref name="way"/> and stands upright.</summary>
    public static (Vector3 Right, Vector3 Up) Sides(Vector3 way)
    {
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way));
        return (right, Vector3.Cross(way, right));
    }

    /// <summary>The way that lies <paramref name="yaw"/> degrees to the right of z and <paramref name="pitch"/> degrees up.</summary>
    public static Vector3 Way(float yaw, float pitch)
    {
        float y = yaw * MathF.PI / 180f, p = pitch * MathF.PI / 180f;
        return new Vector3(MathF.Sin(y) * MathF.Cos(p), MathF.Sin(p), MathF.Cos(y) * MathF.Cos(p));
    }

    private static float Angle(float reach) => MathF.Atan(reach) * 360f / MathF.PI;
}

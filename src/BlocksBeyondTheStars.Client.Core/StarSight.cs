// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// The star's ball as the eye sees it (#4725): where its outline stands, when it takes over from the picture in the sky, and how much
/// of its gas shows. All of it follows the angle the ball fills, so a small ball and a big one look alike at the same size.
/// </summary>
public readonly struct StarSight
{
    /// <summary>The picture of the star hangs this far from the eye, and its disc has this radius there.</summary>
    public const float PictureDistance = 1500f, PictureDisc = 33f;

    /// <summary>The ball comes in while it would fill this radius at the picture's distance: never smaller than the picture's disc.</summary>
    private const float ShownFrom = 36f, ShownFull = 52f;

    /// <summary>The widest the glow gets, radians from the star's middle.</summary>
    private const float WidestGlow = 1.4f;

    public StarSight(float distance, float ball)
    {
        this = default;
        if (ball <= 0f)
        {
            return;
        }

        Inside = distance <= ball * 1.01f;
        if (Inside)
        {
            return; // the chase camera reaches into the ball when the ship flies straight away from it at the limit
        }

        Sine = ball / distance;
        float cosine = MathF.Sqrt(1f - (Sine * Sine));
        Plane = distance - (ball * Sine);
        Outline = ball * cosine;
        Shown = Smooth(ShownFrom, ShownFull, PictureDistance * Sine / cosine);
        Gas = Smooth(0.03f, 0.16f, Sine);
        Storms = Smooth(0.06f, 0.28f, Sine);
        Near = Smooth(0.10f, 0.70f, Sine);
    }

    /// <summary>The eye is in the ball: nothing of the star is drawn.</summary>
    public bool Inside { get; }

    /// <summary>Sine of the angle the ball fills, from its middle to its edge; 1 = the eye touches it.</summary>
    public float Sine { get; }

    /// <summary>How far off the plane lies in which the ball's outline is a circle, and the circle's radius.</summary>
    public float Plane { get; }

    /// <inheritdoc cref="Plane"/>
    public float Outline { get; }

    /// <summary>0 = only the picture, 1 = only the ball.</summary>
    public float Shown { get; }

    /// <summary>How much of the cells and bands shows, of storms and eruptions, and how near the star is over all: 0 to 1.</summary>
    public float Gas { get; }

    /// <inheritdoc cref="Gas"/>
    public float Storms { get; }

    /// <inheritdoc cref="Gas"/>
    public float Near { get; }

    /// <summary>The edge of the glow in radii of the outline. <paramref name="reach"/> = how far it goes beyond the disc at the
    /// picture's distance; as an angle it grows by <paramref name="growth"/> at most, and never fills the view.</summary>
    public float GlowEdge(float reach, float growth)
    {
        if (Sine <= 0f)
        {
            return 1f;
        }

        float limb = MathF.Asin(Sine);
        float edge = Math.Min(WidestGlow, limb + (MathF.Atan(reach / PictureDistance) * (1f + (growth * Near))));
        return Math.Max(1.05f, MathF.Tan(edge) / MathF.Tan(limb));
    }

    /// <summary>
    /// Lays an arc that stands on the ball (<see cref="StarWeather.ArcNow"/>) into the outline's plane, in radii of the outline:
    /// where its foot is and the way from there back to the arc's own frame, in which it is half a circle of radius 1. So the shader
    /// draws it flat and it still leans and shortens like the solid thing.
    /// </summary>
    /// <param name="foot">The foot's direction from the middle.</param>
    /// <param name="along">The way it stretches along the surface.</param>
    /// <param name="height">Its height, and <paramref name="width"/> half its width, as a share of the ball's radius.</param>
    /// <param name="width"><inheritdoc cref="ArcOnOutline" path="/param[@name='height']"/></param>
    /// <param name="ahead">From the eye to the ball's middle.</param>
    /// <param name="right">The plane's own axes.</param>
    /// <param name="up"><inheritdoc cref="ArcOnOutline" path="/param[@name='right']"/></param>
    /// <returns>The foot, the two rows of the way back, and how much of the arc is to be seen: only near the edge, not end-on.</returns>
    public (Vector2 Foot, Vector2 ToHeight, Vector2 ToWidth, float Seen) ArcOnOutline(Vector3 foot, Vector3 along, float height, float width,
        Vector3 ahead, Vector3 right, Vector3 up)
    {
        float sine = Sine, scale = Outline > 0f ? Plane / Outline : 0f;
        Vector2 On(Vector3 p) => new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) * (scale * sine / (1f + (sine * Vector3.Dot(p, ahead))));

        var at = On(foot);
        var h = On(foot * (1f + height)) - at;
        var w = On(foot + (along * width)) - at;
        float area = (h.X * w.Y) - (h.Y * w.X);
        float open = Math.Abs(area) / Math.Max(h.Length() * w.Length(), 1e-9f);
        float beside = Math.Abs(Vector3.Dot(foot, -ahead) - sine);
        float seen = Smooth(0.28f, 0.55f, open) * (1f - Smooth(0.18f, 0.40f, beside));
        return seen <= 0f ? default : (at, new Vector2(w.Y, -w.X) / area, new Vector2(-h.Y, h.X) / area, seen);
    }

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}

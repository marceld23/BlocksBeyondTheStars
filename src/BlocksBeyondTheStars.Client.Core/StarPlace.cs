// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// How much of a place the system's star is in one flight scene (#4725): the radius of its ball and the limit no ship and no suit
/// gets behind. The star is as big as there is room for, and no bigger than <see cref="LaunchShare"/> allows. The launch column and
/// the stations never give way to it, a planet hardly does (<see cref="PlanetGive"/>); moons and asteroids do. Where even a small ball has no room (a moon right beside the star, the
/// Guardian finale on it) there is neither ball nor limit, and the star stays the picture in the sky.
/// </summary>
public readonly struct StarPlace
{
    /// <summary>The largest and the smallest ball. Planets are drawn with a radius of 23 to 31; a sun should not look smaller.</summary>
    public const float MaxBall = 48f, MinBall = 12f;

    /// <summary>The ball's radius is at most this share of the star's distance from the launch point (#4757): from there the star fills
    /// 29 degrees of the view at most, also from the first orbit and from a moon on the star's side of its planet.</summary>
    public const float LaunchShare = 0.25f;

    /// <summary>The limit lies this far outside the ball, as a planet's shell does.</summary>
    public const float LimitMargin = SystemBodyLayout.KeepOutMargin;

    /// <summary>What lies under a generated station: its lowest block floats 44 units over the plane the star is in.</summary>
    private const float StationFloor = 44f, StationAir = 6f;

    /// <summary>How far a planet may stand from its place without the star: the server sends landing traders to its own estimate.</summary>
    private const float PlanetGive = 15f;

    private StarPlace(float ball) => Ball = ball;

    /// <summary>The ball's radius in flight units; 0 = no ball.</summary>
    public float Ball { get; }

    /// <summary>How near the star's middle a ship may come; 0 = no limit.</summary>
    public float Limit => Stands ? Ball + LimitMargin : 0f;

    public bool Stands => Ball > 0f;

    /// <summary>The largest place whose limit stays within <paramref name="room"/>.</summary>
    public static StarPlace Within(float room)
    {
        float ball = Math.Min(MaxBall, room - LimitMargin);
        return ball >= MinBall ? new StarPlace(ball) : default;
    }

    /// <summary>The room a station leaves whose middle hangs <paramref name="dx"/>, <paramref name="y"/>, <paramref name="dz"/> from
    /// the star. The scene is built before every hull has arrived, so its size is read off the server's layout: a generated hull stays
    /// above the floor. Ahead of the launch point (scene depth <paramref name="sceneZ"/> above 0) hangs a station, from 50 on; behind it a
    /// derelict or a giant wreck of up to 250 blocks, from 110 on. One that a player built (<paramref name="built"/>) may be anywhere
    /// and is taken as a ball, and so is the story's derelict down in the plane.</summary>
    public static float RoomBesideStation(float dx, float y, float dz, float sceneZ, bool built)
    {
        float flat = MathF.Sqrt((dx * dx) + (dz * dz));
        if (built || y < 40f)
        {
            return MathF.Sqrt((flat * flat) + (y * y)) - 24f;
        }

        // How far the hull reaches from its middle, corners included; the cruiser's wreck, 47, hangs where it fell.
        float reach = sceneZ >= 0f ? Math.Clamp(sceneZ - 50f, 47f, 120f) : Math.Clamp(-sceneZ - 100f, 47f, 135f);
        float beside = Math.Max(0f, flat - reach);
        return MathF.Sqrt((beside * beside) + (StationFloor * StationFloor)) - StationAir;
    }

    /// <summary>
    /// Runs the scene's separation pass (<see cref="SystemBodyLayout.SeparateXZ"/>) with the star in it and returns the star's place.
    /// The size comes from what does not give way; the pass then holds moons and asteroids out of the limit; what still does not fit
    /// makes the star smaller. A scene without room for a ball is laid out as if there were no star.
    /// </summary>
    /// <param name="starX">The star in the scene; it lies in the flight plane.</param>
    /// <param name="starZ"><inheritdoc cref="Settle" path="/param[@name='starX']"/></param>
    /// <param name="x">The bodies' places, moved in place.</param>
    /// <param name="z"><inheritdoc cref="Settle" path="/param[@name='x']"/></param>
    /// <param name="radius">Their drawn radii.</param>
    /// <param name="planet">Which of them are planets.</param>
    /// <param name="homeRadius">The launch body's drawn radius.</param>
    /// <param name="homeMoons">The launch body's own moons, which hang in its plane far below.</param>
    /// <param name="otherRoom">The room stations and the like leave (<see cref="float.MaxValue"/> = all).</param>
    public static StarPlace Settle(float starX, float starZ, Span<float> x, Span<float> z, ReadOnlySpan<float> radius,
        ReadOnlySpan<bool> planet, float homeRadius, ReadOnlySpan<int> homeMoons, float otherRoom = float.MaxValue)
    {
        float launch = MathF.Sqrt((starX * starX) + (starZ * starZ));
        float firm = Math.Min(Math.Min(otherRoom, (launch * LaunchShare) + LimitMargin), RoomBesideHome(starX, starZ, homeRadius));
        var place = Within(Math.Min(firm, RoomBesideBodies(starX, starZ, x, z, radius, homeMoons, planet)));
        float[] fromX = x.ToArray(), fromZ = z.ToArray();
        Separate(x, z, radius, homeRadius, homeMoons, 0f, 0f, 0f);
        while (place.Stands)
        {
            float[] sx = (float[])fromX.Clone(), sz = (float[])fromZ.Clone();
            Separate(sx, sz, radius, homeRadius, homeMoons, starX, starZ, place.Limit);
            if (Kept(planet, x, z, sx, sz))
            {
                var settled = Within(Math.Min(Math.Min(firm, place.Limit), RoomBesideBodies(starX, starZ, sx, sz, radius, homeMoons, default)));
                if (settled.Stands)
                {
                    sx.CopyTo(x);
                    sz.CopyTo(z);
                }

                return settled;
            }

            place = Within(place.Limit * 0.85f); // the moons it pushes push a planet in turn
        }

        return default;
    }

    /// <summary>Whether the planets are where they are without the star, all but <see cref="PlanetGive"/>.</summary>
    private static bool Kept(ReadOnlySpan<bool> planet, ReadOnlySpan<float> x, ReadOnlySpan<float> z, float[] movedX, float[] movedZ)
    {
        for (int i = 0; i < planet.Length; i++)
        {
            float dx = movedX[i] - x[i], dz = movedZ[i] - z[i];
            if (planet[i] && (dx * dx) + (dz * dz) > PlanetGive * PlanetGive)
            {
                return false;
            }
        }

        return true;
    }

    private static void Separate(Span<float> x, Span<float> z, ReadOnlySpan<float> radius, float homeRadius, ReadOnlySpan<int> homeMoons,
        float starX, float starZ, float starLimit)
        => SystemBodyLayout.SeparateXZ(x, z, radius, SystemBodyLayout.HomeX, SystemBodyLayout.HomeZ, homeRadius, homeMoons,
            starX: starX, starZ: starZ, starLimit: starLimit);

    /// <summary>The launch column and, far below its top, the shell of the launch body.</summary>
    private static float RoomBesideHome(float starX, float starZ, float homeRadius)
    {
        float column = MathF.Sqrt((starX * starX) + (starZ * starZ)) - SystemBodyLayout.LaunchColumnClearance;
        float dx = starX - SystemBodyLayout.HomeX, dz = starZ - SystemBodyLayout.HomeZ;
        float home = MathF.Sqrt((dx * dx) + (dz * dz) + (SystemBodyLayout.HomeY * SystemBodyLayout.HomeY));
        return Math.Min(column, home - homeRadius - SystemBodyLayout.KeepOutMargin);
    }

    /// <summary>The room up to the nearest body's shell; with <paramref name="only"/> up to the nearest of those.</summary>
    private static float RoomBesideBodies(float starX, float starZ, ReadOnlySpan<float> x, ReadOnlySpan<float> z, ReadOnlySpan<float> radius,
        ReadOnlySpan<int> homeMoons, ReadOnlySpan<bool> only)
    {
        float room = float.MaxValue;
        for (int i = 0; i < radius.Length; i++)
        {
            if (!only.IsEmpty && !only[i])
            {
                continue;
            }

            float dx = x[i] - starX, dy = homeMoons.IndexOf(i) >= 0 ? SystemBodyLayout.HomeY : 0f, dz = z[i] - starZ;
            room = Math.Min(room, MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) - radius[i] - SystemBodyLayout.KeepOutMargin);
        }

        return room;
    }
}

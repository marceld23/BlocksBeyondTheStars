// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The light on a big hull in the flight view. A hull often hangs between the ship and its star and shows only sides that turn
/// away from it: under one even light those were a single grey area. So a hull of that size takes more light from around, and that
/// light has directions: cool and strongest from across the star, in the colour of the world where one lies below, a warm haze
/// on the star's side, and next to nothing from anywhere else. <see cref="Around"/> is that light. The blocks near by get it from the
/// shader (<c>BbtsHullLight</c> in FxCommon.hlsl, the same sum), the far skin has it worked out in its colours (<see cref="On"/>),
/// so that nothing jumps where the one takes over from the other. Every value is a factor on the colour of the block.
/// </summary>
public readonly struct HullLight
{
    /// <summary>What a hull's blocks take of the star's direct and of the even light in the flight view.</summary>
    public const float Sun = 2.00f, Even = 0.38f;

    /// <summary>How much of a point's direction is the way out of the whole body and not the wall's own: enough to round the body,
    /// too little to hide the steps it is built of.</summary>
    public const float Round = 0.30f;

    /// <summary>How wide the shining edge of a wall is, in blocks.</summary>
    public const float RimWidth = 1f;

    private const float Rim = 4.5f;

    /// <summary>How far the star's light reaches round a bend of the far skin.</summary>
    private const float Wrap = 0.15f;

    /// <summary>The gas clouds' part, by their soft light on the ship; the haze, by the star's own light; and the world's part, which
    /// goes by the root of its light: a planet some radii away gives a hull a few percent only, and its colour would be lost.</summary>
    private const float GasShare = 3.2f, HazeShare = 1.1f, WorldShare = 2.0f;

    /// <summary>The light from around at the end of the hull that points away from the star, and at the one toward it.</summary>
    public static readonly Vector3 FarEnd = new Vector3(0.83f, 0.90f, 0.97f), NearEnd = new Vector3(1.25f, 1.18f, 1.10f);

    /// <summary>What is left where neither the star, nor the gas, nor a world is.</summary>
    public static readonly Vector3 Rest = new Vector3(0.14f, 0.15f, 0.165f);

    private static readonly Vector3 EvenHue = new Vector3(0.97f, 0.985f, 1.10f);

    private readonly Vector3 _key, _softGas, _toSoftGas, _softWorld;

    /// <param name="toStar">The way to the star as hulls are lit from it.</param>
    /// <param name="key">The star's light.</param>
    /// <param name="toSoftGas">The way to the soft light the gas clouds give the ship and everything around it.</param>
    /// <param name="softGas">That light as it arrives at the hull.</param>
    /// <param name="toWorld">The way to the worlds around; zero where there is none.</param>
    /// <param name="softWorld">Their soft light as it arrives at the hull.</param>
    public HullLight(Vector3 toStar, Vector3 key, Vector3 toSoftGas, Vector3 softGas, Vector3 toWorld, Vector3 softWorld)
    {
        ToStar = Unit(toStar);
        _key = Vector3.Max(key, new Vector3(0.2f));
        _toSoftGas = Unit(toSoftGas);
        _softGas = softGas;
        ToWorld = Unit(toWorld);
        _softWorld = ToWorld == Vector3.Zero ? Vector3.Zero : softWorld;

        // Nearly right across the star: halfway between two walls it would light both alike, and they are one area again.
        ToGas = Unit((ToStar * -0.9f) + (Unit(Vector3.Cross(Vector3.UnitY, ToStar)) * 0.15f) + (Vector3.UnitY * 0.65f));
        Gas = softGas * GasShare;
        Haze = _key * HazeShare;
        World = _softWorld * (WorldShare / MathF.Sqrt(Math.Max(Math.Max(_softWorld.X, Math.Max(_softWorld.Y, _softWorld.Z)), 1e-4f)));
    }

    public Vector3 ToStar { get; }

    public Vector3 ToGas { get; }

    public Vector3 ToWorld { get; }

    /// <summary>The colours of the light from around: the gas clouds', the haze on the star's side and the world's.</summary>
    public Vector3 Gas { get; }

    public Vector3 Haze { get; }

    public Vector3 World { get; }

    /// <summary>The light from around on a wall that looks toward <paramref name="face"/>, at a place <paramref name="fromMiddle"/> away
    /// from the middle of a hull of the half size <paramref name="half"/>. The shader has the same sum.</summary>
    public Vector3 Around(Vector3 face, Vector3 fromMiddle, Vector3 half)
        => Toward(Unit((face * (1f - Round)) + (Unit(fromMiddle / half) * Round)), fromMiddle, half);

    /// <summary>The two soft lights of the flight view on a wall: what every ship and rock has, and what the shader adds to the skin.</summary>
    public Vector3 Soft(Vector3 face)
        => (_softGas * Wrapped(face, _toSoftGas)) + (_softWorld * Wrapped(face, ToWorld));

    /// <summary>The colour of the far skin on a wall that looks toward <paramref name="face"/>, at a place where the hull bulges toward
    /// <paramref name="bulge"/> and is <paramref name="open"/> (<see cref="HullForm"/>): together with the lights that the skin's shader
    /// adds, the star's hue and the soft ones, it is what the blocks have near by.</summary>
    public Vector3 On(Vector3 face, Vector3 bulge, float open, Vector3 fromMiddle, Vector3 half)
    {
        Vector3 way = Unit((face * (1f - Round)) + (Unit(Unit(fromMiddle / half) + bulge) * Round));
        float day = Math.Max(0f, (Vector3.Dot(way, ToStar) + Wrap) / (1f + Wrap));
        float share = 0.55f + (0.9f * Math.Min(open, 0.75f)); // a wall's middle has 1, a recess less
        share *= 0.915f + (0.085f * face.Y);                   // as the blocks' own shade weakens it on walls and undersides
        Vector3 soft = Soft(face);
        Vector3 all = (EvenHue * (0.24f + (0.07f * (1f + face.Y)))) + (_key * (Sun * day)) + soft + (Toward(way, fromMiddle, half) * share);
        return all / (_key + soft);
    }

    /// <summary>What a wall that looks toward <paramref name="face"/> gets on top right at its free edge, when the open side
    /// <paramref name="over"/> the edge looks to the star and the wall itself does not. Only the body's own edges shine: the steps
    /// of a slope, where <paramref name="open"/> is little more than on a wall, keep their shade.</summary>
    public Vector3 AtEdge(Vector3 face, Vector3 over, float open)
        => Vector3.Dot(face, ToStar) > 0.05f ? Vector3.Zero : new Vector3(Rim * Smooth(0f, 0.35f, Vector3.Dot(over, ToStar)) * Smooth(0.60f, 0.72f, open));

    /// <summary>How far a hull reaches from its middle along the star's light.</summary>
    public float Reach(Vector3 half) => Math.Max(Vector3.Dot(Vector3.Abs(ToStar), half), 1e-3f);

    private Vector3 Toward(Vector3 way, Vector3 fromMiddle, Vector3 half)
    {
        Vector3 light = (Gas * Facing(way, ToGas)) + (World * Facing(way, ToWorld)) + (Haze * Math.Max(0f, Vector3.Dot(way, ToStar))) + Rest;
        float along = Vector3.Dot(fromMiddle, ToStar) / Reach(half);
        return light * Vector3.Lerp(FarEnd, NearEnd, Math.Clamp(0.5f + (0.9f * along), 0f, 1f));
    }

    /// <summary>1 where a wall looks right at a wide light, 0 where it looks away from it.</summary>
    private static float Facing(Vector3 way, Vector3 light)
    {
        float half = 0.5f + (0.5f * Vector3.Dot(way, light));
        return half * half;
    }

    /// <summary>How the effect lights fall on a wall (<c>BbtsFxLights</c>).</summary>
    private static float Wrapped(Vector3 face, Vector3 light) => Math.Clamp((0.7f * Vector3.Dot(face, light)) + 0.3f, 0f, 1f);

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static Vector3 Unit(Vector3 v) => v.LengthSquared() > 1e-8f ? Vector3.Normalize(v) : Vector3.Zero;
}

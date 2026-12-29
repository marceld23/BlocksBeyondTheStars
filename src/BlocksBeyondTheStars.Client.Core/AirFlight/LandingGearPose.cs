// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>How far one leg is out: heights below its top edge (0 = the hull's underside, negative = below it).</summary>
public readonly struct GearLegShape
{
    public GearLegShape(float sleeve, float ankle, float sole)
    {
        Sleeve = sleeve;
        Ankle = ankle;
        Sole = sole;
    }

    /// <summary>Where the thick upper part ends.</summary>
    public float Sleeve { get; }

    /// <summary>Where the thin lower part ends and the foot begins.</summary>
    public float Ankle { get; }

    /// <summary>The underside of the foot.</summary>
    public float Sole { get; }
}

/// <summary>
/// The movement of a parked ship's struts and ramp over time (#4796): the legs come out in the last second of the landing, give a
/// little when the ship stands, then the ramp slides out and turns down. Leaving, everything draws in within a second.
/// </summary>
public static class LandingGearPose
{
    /// <summary>The legs start this long before the ship touches the ground …</summary>
    public const float OutBefore = 1f;

    /// <summary>… and are out after this.</summary>
    public const float LegSeconds = 0.8f;

    public const float SpringSeconds = 0.4f;

    /// <summary>How deep the legs give, in blocks.</summary>
    public const float SpringDepth = 0.15f;

    public const float RampSeconds = 0.9f;

    /// <summary>From the touchdown until everything stands still.</summary>
    public const float SettleSeconds = SpringSeconds + RampSeconds;

    /// <summary>How long the gear of a leaving ship draws in.</summary>
    public const float DrawInSeconds = 1f;

    /// <summary>The height of a foot.</summary>
    public const float FootHeight = 0.16f;

    /// <summary>A ramp goes down one block per block.</summary>
    public const float RampDegrees = 45f;

    /// <summary>The thickness of a ramp's plate.</summary>
    public const float PlateThickness = 0.12f;

    /// <summary>So far under the doorstep the two rods of a ramp come out of the hull.</summary>
    public const float RodTop = 0.85f;

    private const float RampBackSeconds = 0.6f;
    private const float LegBackDelay = 0.2f;

    /// <summary>The legs' share (0 in the hull, 1 out) at a moment of the landing film.</summary>
    public static float LegsOut(float stageTime, float descendSeconds) => Ease((stageTime - (descendSeconds - OutBefore)) / LegSeconds);

    /// <summary>How deep the legs give, this long after the touchdown. <paramref name="calm"/> = "camera movement off": not at all.</summary>
    public static float Spring(float since, bool calm)
        => calm || since <= 0f || since >= SpringSeconds ? 0f : SpringDepth * MathF.Sin(MathF.PI * since / SpringSeconds);

    /// <summary>The ramp's share (0 in the hull, 1 on the ground), this long after the touchdown.</summary>
    public static float RampOut(float since) => Clamp01((since - SpringSeconds) / RampSeconds);

    /// <summary>What is left of the legs, this long after the ship left.</summary>
    public static float LegsLeft(float since) => 1f - Ease((since - LegBackDelay) / (DrawInSeconds - LegBackDelay));

    /// <summary>What is left of the ramp, this long after the ship left: it goes before the legs.</summary>
    public static float RampLeft(float since) => 1f - Clamp01(since / RampBackSeconds);

    /// <summary>How much of its length a ramp shows at a share.</summary>
    public static float RampReach(float share) => Ease(share / 0.6f);

    /// <summary>How far down a ramp points at a share: 0 = level, <see cref="RampDegrees"/> = on the ground.</summary>
    public static float RampTilt(float share) => RampDegrees * Ease((share - 0.3f) / 0.7f);

    /// <summary>Where a layer of a ramp <paramref name="below"/> its walking surface ends, along a ramp of <paramref name="length"/>:
    /// shorter than the surface, so that the plate ends level with the ground and not in it.</summary>
    public static float RampEnd(float length, float below) => Math.Max(0f, length - below / MathF.Tan(RampDegrees * MathF.PI / 180f));

    /// <summary>How far along a ramp the rods hold it.</summary>
    public static float RodHold(float length) => Math.Min(1.1f, length * 0.75f);

    /// <summary>One leg of <paramref name="length"/> blocks at a share, given by <paramref name="press"/> blocks. The foot stays where
    /// it is; the upper part sinks over the lower one, never past the foot.</summary>
    public static GearLegShape Leg(int length, float share, float press)
    {
        float sole = -Math.Max(0, length) * Clamp01(share);
        float ankle = Math.Min(0f, sole + FootHeight);
        float sleeve = Math.Clamp(length * 0.55f, 0.3f, 2.2f) + Math.Max(0f, press);
        return new GearLegShape(Math.Max(-sleeve, ankle), ankle, sole);
    }

    private static float Ease(float t)
    {
        t = Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float Clamp01(float v) => v > 0f ? Math.Min(v, 1f) : 0f; // a NaN counts as 0
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The rules of the crystal biped body plan (#4275, <see cref="CreatureBodyPlan.CrystalBiped"/>) — the Dignarkdinner, a blue
/// crystal being designed by Ben from the school club: an upright two-legger whose one faceted body is also its head, with a
/// stepped crown of crystal spikes on top, a hexagonal crystal plate on each shoulder and two hanging shard arms. Pure and
/// Unity-free, so the server's body height and footprint and the client's build read the same shares of the size.
/// <para>The drawn size <c>s</c> is the wire's size clamped to <see cref="MinDrawnSize"/>..<see cref="MaxDrawnSize"/>; the
/// standing height (feet to the tip of the middle spike) is <c>s × (LegShare + BodyShare + CrownShare)</c> = <c>s</c> blocks.</para>
/// </summary>
public static class CrystalBipedRules
{
    /// <summary>The drawn size band (the standing height in blocks).</summary>
    public const float MinDrawnSize = 0.6f;
    public const float MaxDrawnSize = 3f;

    /// <summary>Hip height (= leg length) as a share of the size.</summary>
    public const float LegShare = 0.26f;

    /// <summary>The faceted body's height as a share of the size — it is the head too: the eyes sit on its front.</summary>
    public const float BodyShare = 0.52f;

    /// <summary>How far the tallest (middle) crown spike rises above the body, as a share of the size.</summary>
    public const float CrownShare = 0.22f;

    /// <summary>The body's width and depth as shares of the size.</summary>
    public const float BodyWidthShare = 0.40f;
    public const float BodyDepthShare = 0.30f;

    /// <summary>Where the shoulders sit, as a share of the body's height above the hips.</summary>
    public const float ShoulderShare = 0.82f;

    /// <summary>How far out from the middle each shoulder plate's centre sits, as a share of the size.</summary>
    public const float PlateOffsetShare = 0.33f;

    /// <summary>The shoulder plate's corner radius (centre to a corner of the hexagon), as a share of the size.</summary>
    public const float PlateRadiusShare = 0.13f;

    /// <summary>The arm's length (shoulder to the tip of the last shard), as a share of the size.</summary>
    public const float ArmShare = 0.40f;

    /// <summary>The ground radius as a share of the size: the outer edge of the shoulder plates — the widest part of the body
    /// (each plate's centre 0.33 s out, its hexagon about 0.11 s wide on either side, tilted a little outward).</summary>
    public const float FootprintShare = 0.46f;

    /// <summary>A Dignarkdinner lives alone or in a pair: at most this many wild ones of a species about at a time, so a child
    /// never meets a crowd of them.</summary>
    public const int MaxWildAtOnce = 2;

    /// <summary>Whether the species wears the crystal biped body.</summary>
    public static bool IsCrystalBiped(CreatureSpecies sp) => sp.BodyPlan == CreatureBodyPlan.CrystalBiped;

    /// <summary>The drawn size of a body of wire size <paramref name="size"/>.</summary>
    public static float DrawnSize(float size) => Math.Max(MinDrawnSize, Math.Min(MaxDrawnSize, size));

    /// <summary>The standing height in blocks, feet to the tip of the middle crown spike.</summary>
    public static float HeightFor(float size) => DrawnSize(size) * (LegShare + BodyShare + CrownShare);

    /// <summary>How many cells tall the collision body is — the real standing height, crown included.</summary>
    public static int BodyHeightCells(float size, int min, int max)
        => Math.Max(min, Math.Min(max, (int)Math.Ceiling(HeightFor(size) - 0.05f)));

    /// <summary>The ground radius in blocks: the outer edge of the shoulder plates.</summary>
    public static float FootprintRadius(float size) => FootprintShare * DrawnSize(size);
}

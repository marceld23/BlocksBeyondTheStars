// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// How high a jump goes and how high grav boots bounce (#4918) — pure heights in blocks, no state and no engine. The boots
/// push equally hard everywhere, so they do the most where the pull of the place is weak. What a body is doing right now
/// (a jump, a bounce, a fall) is kept by <c>GravBootState</c> in Client.Core.
/// <para><c>pull</c> is a world's gravity as a multiple of 1 g (<c>WorldEnvironment.GravityFactor</c>), clamped to the
/// <see cref="LeastPull"/>–<see cref="MostPull"/> the movement uses as well.</para>
/// </summary>
public static class GravBootRules
{
    /// <summary>Gravity of 1 g in blocks/s², and the plain jump's height at 1 g: the numbers the movement is built on
    /// (<c>PlayerController.Gravity</c>, <c>JumpSpeed</c> 7).</summary>
    public const float Gravity = 20f;

    /// <summary>See <see cref="Gravity"/>.</summary>
    public const float PlainHeight = 7f * 7f / (2f * Gravity);

    public const float LeastPull = 0.2f;
    public const float MostPull = 2.5f;

    /// <summary>No jump goes higher than this, whatever gear and preparations are worn together.</summary>
    public const float HighestJump = 12f;

    /// <summary>A bounce lower than this does not happen: the bouncing has ended and the boots stand.</summary>
    public const float LeastBounce = 1f;

    /// <summary>A landing this little below where the jump or the bounce started never hurts, at any speed.</summary>
    public const float FlatDepth = 1f;

    /// <summary>A body's feet rest a little above the block they stand on, so "four blocks deep" is measured with this much
    /// patience.</summary>
    public const float DepthSlack = 0.1f;

    /// <summary>How much further than the landing speed says a fall may count for a bounce. A clean fall measures a little
    /// slower than its depth (a frame is a step, most of all at 6 frames a second); a fall that was braked on the way is
    /// much slower, and bounces only as its speed says.</summary>
    private const float SpeedPatience = 1.5f;

    /// <summary>The height of a plain jump: about 1.2 blocks from 1 g up, more where the pull is weaker.</summary>
    public static float PlainJump(float pull) => PlainHeight * Math.Max(1f, 1f / Clamp(pull));

    /// <summary>The height of a full jump. <paramref name="plain"/>: the jump without the gear (<see cref="PlainJump"/> times
    /// what a preparation does to it); <paramref name="jumpBoost"/>: the worn <see cref="ItemDefinition.JumpBoost"/>;
    /// <paramref name="boots"/>: the worn grav boots, or null. Never above <see cref="HighestJump"/>.</summary>
    public static float FullJump(float plain, float jumpBoost, GravBootsProperties? boots, float pull)
    {
        float height = plain * (1f + Math.Max(0f, jumpBoost));
        if (boots != null)
        {
            height = Math.Max(height, Math.Min(boots.JumpLimit, plain + (boots.Lift / Clamp(pull))));
        }

        return Math.Min(HighestJump, height);
    }

    /// <summary>The height of a bounce after a fall of <paramref name="fallen"/> blocks that ended at
    /// <paramref name="speed"/> blocks/s, or 0 when the boots stand. A share of the way fallen, held by the boots' push
    /// (heavy worlds), by their limit (light ones) and by what the landing speed gives.</summary>
    public static float BounceHeight(GravBootsProperties boots, float fallen, float speed, float pull)
    {
        float g = Clamp(pull);
        float way = Math.Min(fallen, SpeedPatience * HeightOf(speed, g));
        float height = Math.Min(boots.BounceShare * way, Math.Min(boots.BounceLimit, boots.Push / g));
        return height >= LeastBounce ? height : 0f;
    }

    /// <summary>The speed that carries a body <paramref name="height"/> blocks up.</summary>
    public static float SpeedFor(float height, float pull)
        => (float)Math.Sqrt(2f * Gravity * Clamp(pull) * Math.Max(0f, height));

    /// <summary>How high a body at <paramref name="speed"/> rises — and how deep it fell to get there.</summary>
    public static float HeightOf(float speed, float pull) => speed * speed / (2f * Gravity * Clamp(pull));

    private static float Clamp(float pull)
        => float.IsNaN(pull) ? 1f : Math.Min(MostPull, Math.Max(LeastPull, pull));
}

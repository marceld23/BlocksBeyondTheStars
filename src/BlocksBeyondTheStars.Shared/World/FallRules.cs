// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// How fast a player may land unharmed (#2276, #4903) — one rule for the client, which reports a hard landing, and the server,
/// which takes the health for it.
/// <list type="bullet">
/// <item><b>On every body</b> (0.35 g and up) the limit grows with √g: a heavier world accelerates you faster, so the same few
/// blocks of drop (about five) are harmless everywhere.</item>
/// <item><b>Under a faint pull</b> — the wrecks' 0.2 g — the landing speed itself counts, as at 1 g. With √g the limit there
/// was 6.3 m/s, below the 7 m/s every plain jump lands at on a light world: a jump on flat ground hurt, and so did gliding
/// slowly from one deck to the next. Now about 24 blocks are harmless.</item>
/// </list>
/// </summary>
public static class FallRules
{
    /// <summary>The harmless landing speed at 1 g, in blocks per second.</summary>
    public const float SafeSpeed = 14f;

    /// <summary>A pull below this is a faint one. Lighter than any body (<see cref="BodyGravity.BandFor"/> starts at 0.35 g).</summary>
    public const float FaintPull = 0.3f;

    /// <summary>The upper rail both sides clamp a world's gravity to.</summary>
    private const float MostGravity = 2.5f;

    /// <summary>The share of <see cref="SafeSpeed"/> a world's gravity leaves a landing. A missing value counts as 1 g.</summary>
    public static float SafeSpeedShare(float gravityFactor)
    {
        if (float.IsNaN(gravityFactor) || gravityFactor < FaintPull)
        {
            return 1f;
        }

        return (float)Math.Sqrt(Math.Min(MostGravity, gravityFactor));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel;

/// <summary>The light tremble of the picture while a ship's engines work close to the ground (#4804): a lift-off and a touchdown.
/// The same on every body, because it is the engines and not the air.</summary>
public static class EngineTremble
{
    /// <summary>The strongest the picture is held at; the shake is its square, so this is far weaker than a dive.</summary>
    public const float Most = 0.25f;

    /// <summary>The level for <c>FxCamera.Hold</c>: it follows the power of the engines and fades up to <paramref name="reach"/>
    /// blocks over the ground. Both ends are soft, and engines that are off shake nothing.</summary>
    public static float Level(float power, float height, float reach)
        => Most * Soft(power) * Soft(1f - (height / Math.Max(0.001f, reach)));

    private static float Soft(float x)
    {
        if (!(x > 0f))
        {
            return 0f;
        }

        x = Math.Min(1f, x);
        return x * x * (3f - (2f * x));
    }
}

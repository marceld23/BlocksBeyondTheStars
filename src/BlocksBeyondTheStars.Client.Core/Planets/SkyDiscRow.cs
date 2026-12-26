// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The small discs of a planet's sky, one before the other. They are blended over the finished sky, so where two of them meet
    /// the nearer one has to be drawn first and its depth has to keep the farther one out — and that only works when they
    /// stand at different distances. Each is as wide as before: the sphere shrinks with its distance.
    /// </summary>
    public static class SkyDiscRow
    {
        /// <summary>No disc comes nearer than this share of the sky's distance: under a third the depth gap of a body (SkyDepth.hlsl) grows
        /// past that of the planet's own ring, which circles in front of every other body.</summary>
        public const float Nearest = 0.36f;

        /// <summary>The share of the sky's distance for the next disc in front of one at <paramref name="share"/> that is
        /// <paramref name="width"/> degrees wide: just before the foremost point of its globe.</summary>
        public static float Before(float share, float width)
            => Math.Max(Nearest, share * (1f - (float)Math.Sin(width * 0.5 * Math.PI / 180.0)));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which surface the water of Medium and High has (LOOK.md §11): the crisp ripples with the clouds in their mirror, the
    /// glittering path of the sun and the hue of the depths (WaterSurface.hlsl), or the one before it. The near water
    /// (BlockAtlasTransparent.shader) and the far sea (FarTerrain.shader) read the same global, so they always show the same one.
    /// </summary>
    public static class WaterLook
    {
        /// <summary>The surface as before: <c>water=off</c> (<see cref="LookProbe"/>).</summary>
        public static bool SurfaceOff;

        /// <summary>What <c>_Sc_LookWater.x</c> carries: 2 = the open surface, 1 = the one before it. Everything that asks only
        /// whether the water's look is on takes both for yes. The browser and the phones do not know the 2: the shader leaves the
        /// surface out there, and Low and Potato, which have neither the depth nor the scene's copy, never come to ask.</summary>
        public static float Surface => HighDetails.DesktopClass && !SurfaceOff ? 2f : 1f;

        /// <summary>How much of the sun's glitter the weather leaves on the open surface: a tenth in a full storm, for a closed deck
        /// lets no sun through that could flash on a ripple. The surface before it keeps all of it.</summary>
        public static float GlitterLeft(float weatherIntensity)
            => Surface > 1.5f ? 1f - (0.9f * Mathf.Clamp01(weatherIntensity)) : 1f;
    }
}

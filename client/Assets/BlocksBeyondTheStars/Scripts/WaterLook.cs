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
    /// And how its ice looks, with the frost on it (BlockAtlas.shader).
    /// </summary>
    public static class WaterLook
    {
        /// <summary>The surface as before: <c>water=off</c> (<see cref="LookProbe"/>).</summary>
        public static bool SurfaceOff;

        /// <summary>The ice of a lake as before, under thin veils of snow: <c>lakeice=off</c>.</summary>
        public static bool LakeIceOff;

        /// <summary>Frost and snow sparkle in squares again: <c>frostpoints=off</c>.</summary>
        public static bool FrostPointsOff;

        /// <summary>What <c>_Sc_LookWater.x</c> carries: 2 = the open surface, 1 = the one before it. Everything that asks only
        /// whether the water's look is on takes both for yes. The browser and the phones do not know the 2: the shader leaves the
        /// surface out there, and Low and Potato, which have neither the depth nor the scene's copy, never come to ask.</summary>
        public static float Surface => HighDetails.DesktopClass && !SurfaceOff ? 2f : 1f;

        /// <summary>How much of the sun's glitter the weather leaves on the open surface: a tenth in a full storm, for a closed deck
        /// lets no sun through that could flash on a ripple. The surface before it keeps all of it.</summary>
        public static float GlitterLeft(float weatherIntensity)
            => Surface > 1.5f ? 1f - (0.9f * Mathf.Clamp01(weatherIntensity)) : 1f;

        /// <summary>What <c>_Sc_LookIce</c> carries: x = the sheet of a frozen lake with its drifts and cracks (2 on High, which draws a
        /// finer lattice of cracks as well, 1 on Medium), y = frost that sparkles in points. All 0 on every other tier, whose shaders have
        /// the zeros built in.</summary>
        internal static Vector4 Ice => GameLook.FineLight
            ? new Vector4(LakeIceOff ? 0f : FxKit.Preset == QualityPreset.High ? 2f : 1f, FrostPointsOff ? 0f : 1f, 0f, 0f)
            : Vector4.zero;
    }
}

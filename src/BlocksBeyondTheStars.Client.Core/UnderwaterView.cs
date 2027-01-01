// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How far a diver sees (#2401, #3335, #3699): the reach at which the underwater murk closes in fully (<c>Sky.Mist</c>
    /// lerps the haze's far edge to it). Unity-free so the headless suite pins it.
    /// <list type="bullet">
    /// <item>The still, glowing liquids (Ressaw, the Grand Technicians' red fluid) reach <see cref="GlowingFar"/>: milky, you
    /// make out shapes, not detail.</item>
    /// <item>A planet type that names its water's view (<c>waterView</c> in data/planets.json — the sea worlds) keeps it.</item>
    /// <item>Everywhere else the world's air stands in for the water's clarity: about 12 m in the soupiest air … 23 m in the
    /// clearest.</item>
    /// </list>
    /// And how much of the open sky that murk hides (#4089, <see cref="SkyCover"/>).
    /// </summary>
    public static class UnderwaterView
    {
        /// <summary>The reach in Ressaw and the red fluid (m).</summary>
        public const float GlowingFar = 7f;

        /// <summary>The reach of a planet's own water view is clamped to this range (m) — a typo in the data must neither
        /// blind the diver nor lift the murk past the streamed terrain.</summary>
        public const float MinFar = 4f;
        public const float MaxFar = 64f;

        /// <summary>The murk's far edge (m) for the liquid <paramref name="look"/> the camera is in, the planet type's
        /// <paramref name="planetWaterView"/> (0 = none) and the world's air density (0..1). <paramref name="suit"/> is how
        /// much further the worn suit sees (#4930: <c>AquarisSuitRules.ViewFactor</c>), never past <see cref="MaxFar"/> and never
        /// in a glowing liquid.</summary>
        public static float FarFor(LiquidLookKind look, double planetWaterView, float airDensity, float suit = 1f)
        {
            if (LiquidLook.GlowsStill(look))
            {
                return GlowingFar;
            }

            if (planetWaterView > 0.0)
            {
                return (float)Math.Max(MinFar, Math.Min(MaxFar, planetWaterView * suit));
            }

            float clarity = 1f - (Math.Max(0f, Math.Min(1f, airDensity)) * 0.6f);
            return Math.Min(MaxFar, (5f + (18f * clarity)) * suit);
        }

        /// <summary>#4089: the smallest upward share of a view direction (its world-space y) that still heads for the water
        /// surface; flatter or downward rays never reach it.</summary>
        public const float MinUpward = 1e-4f;

        /// <summary>#4089: how much of the murk lies over the open sky (0..1) — the sky veil's strength. Only a planet with a
        /// sky gets it: in the flight view, inside a station, on an airless body and on foot in space the camera is never
        /// "under water" in this sense, and the stars there stay exactly as they are (a station where you dig "down" keeps
        /// its starry sky). <paramref name="submerged"/> is the eased 0..1 share of the underwater haze.</summary>
        public static float SkyVeilAmount(float submerged, bool spaceView, bool inStation, bool spaceSky, bool onFootInSpace)
            => spaceView || inStation || spaceSky || onFootInSpace ? 0f : Clamp01(submerged);

        /// <summary>#4089: how much the underwater murk hides of the open sky in a view direction (0..1). The empty sky
        /// behind a diver — where no chunk was ever streamed, e.g. the floor of a deep trench, or the water surface right
        /// above a diver deeper than the near column — would otherwise show the sky colour and the stars, because the haze
        /// only covers geometry. A ray that heads up (<paramref name="dirY"/> above <see cref="MinUpward"/>) crosses
        /// <paramref name="depthBelowSurface"/> / dirY metres of water before it leaves through the surface, so it is hidden
        /// by the same linear distance haze a surface at that distance gets (from <paramref name="hazeStart"/> to
        /// <paramref name="hazeEnd"/>, at most <paramref name="maxHaze"/>): from shallow water the sky still shows through
        /// the surface overhead. A flat or downward ray never reaches the surface and is fully hidden. The atmosphere dome's
        /// shader evaluates the same formula per pixel (<c>Atmosphere.shader</c>).</summary>
        public static float SkyCover(float amount, float depthBelowSurface, float hazeStart, float hazeEnd, float maxHaze, float dirY)
        {
            if (amount <= 0f)
            {
                return 0f;
            }

            float haze = 1f;
            if (dirY > MinUpward)
            {
                float toSurface = Math.Max(0f, depthBelowSurface) / dirY;
                haze = Clamp01((toSurface - hazeStart) / Math.Max(1f, hazeEnd - hazeStart));
            }

            return Clamp01(amount) * Clamp01(maxHaze) * haze;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}

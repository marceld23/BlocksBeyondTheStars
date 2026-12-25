// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How bright a star lights its worlds (#1610, #3124). The star colour should TINT the world, not dim it: the ramp's
    /// cool and red anchors carry less luma than the sun-like one, so a fifth of all systems once lit every face darker all
    /// day long. The block light is lifted until its sRGB luma reaches 93 % of the sun-like anchor (≈ 85 % once the value
    /// goes linear) — the hue is untouched, and the sun disc / god-rays / grade keep the raw star colour.
    /// </summary>
    public sealed partial class Sky
    {
        /// <summary>sRGB luma of the star ramp's sun-like anchor (FFF1CE, <c>StarColors.SunLikeRgb</c>) — the reference the
        /// block light is normalised against.</summary>
        private const float SunLikeLuma = 0.947f;

        /// <summary>#3124: the most the lift may raise the block light. The red dwarf (FF7444) would need ×1.48, which pushes
        /// its red channel far above full brightness; capped, its world sits at ~88 % of the sun-like luma — a dim red sun.
        /// Every other anchor of the ramp needs less than this.</summary>
        private const float MaxStarLift = 1.3f;

        /// <summary>The factor the block light is multiplied by under <paramref name="star"/> (1 for the sun-like star).</summary>
        private static float StarLift(Color star)
        {
            float luma = 0.299f * star.r + 0.587f * star.g + 0.114f * star.b;
            return luma > 0.001f ? Mathf.Clamp(SunLikeLuma * 0.93f / luma, 1f, MaxStarLift) : 1f;
        }

        /// <summary>How far the light on the ground may be evened out under <paramref name="star"/> (sRGB), 0..1: 1 for a white to
        /// yellow star high in the sky, so snow, sand and metal keep their own colours; 0 for an orange, red or blue star and for
        /// every star at the horizon, whose colour the whole landscape carries. By the star's hue and saturation, without a jump.</summary>
        private static float EvenedShare(Color star, float sunHeight) => PlainStar(star) * Ramp(0f, 0.45f, sunHeight);

        /// <summary>1 for a white to yellow star, 0 for an orange, red or blue one, without a jump between them.</summary>
        private static float PlainStar(Color star)
        {
            Color.RGBToHSV(star, out float hue, out float sat, out _);
            float degrees = hue * 360f;
            float white = 1f - Ramp(0.10f, 0.25f, sat);
            float yellow = Ramp(33f, 41f, degrees) * (1f - Ramp(60f, 80f, degrees)) * (1f - Ramp(0.42f, 0.55f, sat));
            return Mathf.Max(white, yellow);
        }

        /// <summary>What the air leaves of a low star's light on its way down (linear): gold.</summary>
        private static readonly Color Golden = new Color(1f, 0.57f, 0.26f);

        /// <summary>The sunlight on the ground: warm at every height of the star, so the lit side of every block stands against its cool
        /// shade; it ends with the star under the horizon. A low star's light is gold (what deepens it in the evening is already in
        /// <paramref name="tint"/>); in the clean air under a high one it is a pale peach (<see cref="AirLook.SunWarmth"/>), for gold at
        /// midday made one yellow of grass, sand and stone. The loss of green and blue is mostly made up for, so the ground does not
        /// darken with it. Clouds and storms wash it out, a cold world has little of it, and an orange, red or blue star keeps more of
        /// its own light.</summary>
        private static Color GoldenLight(Color tint, Color star, float sunHeight, float weatherIntensity, float cold)
        {
            (Color warmth, float share) = AirLook.SunWarmth(Golden, Mathf.Lerp(0.90f, 0.92f, Ramp(0.10f, 0.70f, sunHeight)));
            share *= Ramp(-0.12f, 0.06f, sunHeight) * (1f - (0.6f * weatherIntensity)) * Mathf.Lerp(0.4f, 1f, PlainStar(star));
            share *= 1f - cold;
            Color light = ShaderColor.Srgb(tint);
            Color gold = light * Color.Lerp(Color.white, warmth, share);
            gold *= Mathf.Lerp(1f, Luminance(light) / Mathf.Max(Luminance(gold), 1e-4f), 0.8f);
            float frost = cold * 0.85f * Ramp(-0.12f, 0.06f, sunHeight);
            gold = Color.Lerp(gold, FrostHue * (Luminance(gold) * 0.52f), frost);
            gold.a = 1f;
            return gold.gamma;
        }

        /// <summary>The light over snow and ice (linear, luminance 1): a cold world gives its white ground a blue cast and about two fifths
        /// less light, so the steps of a snowfield show and do not burn into one white sheet.</summary>
        private static readonly Color FrostHue = new Color(0.78f, 1.00f, 1.42f);

        /// <summary>How far this world is one of snow and ice, 0..1, by its type's own temperature: none for a cool forest world, all
        /// for the glaciers. A world whose sky is painted in the data keeps the light it was painted for.</summary>
        private float ColdWorld()
        {
            var planet = Game?.Content?.GetPlanet(Game.Environment?.Biome ?? string.Empty);
            return planet == null || planet.SkyColor > 0 ? 0f : Ramp(-10f, -30f, (float)planet.BaseTemperature);
        }

        /// <summary>The hue of the night's light (linear, luminance 1): what the sky and the moons send down once the star is gone.</summary>
        private static readonly Color NightHue = new Color(0.60f, 1.00f, 1.95f);

        /// <summary>The world's light at night: as bright as it was, but cooler than the hue of a star that has set, so snow lies blue
        /// in the dark and every lamp, crystal and glowing plant stands out against it. A cooler light gives less back from red and
        /// yellow ground; half of the most any ground would lose is added, which keeps all of them within a few percent of their old
        /// brightness. It sets in after the last of the dusk; a player with night sight keeps the day's light, and the worlds of
        /// orange, red and blue stars keep a quarter of their star's hue: the star has set there too.</summary>
        private static Color MoonLight(Color tint, Color star, float seenDay)
        {
            float night = Mathf.Lerp(0.75f, 1f, PlainStar(star)) * (1f - Ramp(0.16f, 0.40f, seenDay));
            if (night <= 0f)
            {
                return tint;
            }

            Color light = ShaderColor.Srgb(tint);
            Color cool = Color.Lerp(light, NightHue * Luminance(light), 0.42f * night);
            float need = 1f;
            foreach (Color ground in ShadeGrounds)
            {
                need = Mathf.Max(need, Luminance(light * ground) / Mathf.Max(Luminance(cool * ground), 1e-4f));
            }

            cool *= 0.5f * (1f + need);
            cool.a = 1f;
            return cool.gamma;
        }

        private static float Ramp(float from, float to, float x) => Smooth01(Mathf.InverseLerp(from, to, x));
    }
}

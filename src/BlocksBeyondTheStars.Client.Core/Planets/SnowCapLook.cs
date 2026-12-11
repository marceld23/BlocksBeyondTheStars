// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The snow cap the weather paints on upward, open faces, as Unity-free rules: when it lies (<see cref="Target"/>,
    /// #4349) and how it looks (#4348). The colour math runs in the shaders — <c>BbtsWeatherSurface</c> and
    /// <c>BbtsSnowLight</c> in <c>AtmosphereCommon.hlsl</c> — with the same numbers; the functions here repeat it so that
    /// tests can hold the promises: the block stays readable under the snow, sun and shade stay apart, and no sun or lamp
    /// makes the snow brighter than a plain block.
    /// <para>The cap is no second texture: the whole sky, a bright star and the bloom all worked on one flat, nearly white
    /// colour, so a snowed roof glared and concrete, stone and mud looked the same. Now part of the block shows through, its
    /// light and dark shades the snow, and the light that falls on snow is limited.</para>
    /// Every preset and the browser use it; it is a few instructions per snowed pixel.
    /// </summary>
    public static class SnowCapLook
    {
        /// <summary>The most of a face the snow covers: the rest is the block's own colour.</summary>
        public const float Cover = 0.7f;

        /// <summary>The snow's brightness on a black block; on a white one it is 1.</summary>
        public const float ShadeFloor = 0.55f;

        /// <summary>How much of a light's colour the snow loses: a deep orange star tints it only half.</summary>
        public const float Pale = 0.5f;

        /// <summary>Light on snow up to this strength is taken as it is.</summary>
        public const float LightKnee = 0.9f;

        /// <summary>Light on snow never reaches this strength, whatever shines on it.</summary>
        public const float LightMax = 1.8f;

        /// <summary>The snow cap a winter festival asks for.</summary>
        public const float FestivalAmount = 0.55f;

        /// <summary>The air (°C) below which snow stays: a cap thaws from here on, and a festival lays none.</summary>
        public const float StaysBelowC = 0.5f;

        /// <summary>The snow itself (linear colour).</summary>
        public static readonly (float R, float G, float B) Snow = (0.90f, 0.93f, 0.98f);

        /// <summary>The snow cover (0..1) the open ground eases toward: snowfall builds it up, frost keeps what lies, warmer
        /// air thaws it. A winter festival adds its own cap only in frost (#4349: on a warm world it stayed white at 22 °C),
        /// and a winter season its light frost.</summary>
        /// <param name="current">The cover now.</param>
        /// <param name="snowing">Snow, sleet or hail is falling.</param>
        /// <param name="strength">How hard it falls (0..1).</param>
        /// <param name="temperatureC">The air in °C.</param>
        /// <param name="festivalSnow">The festival of the day asks for snow caps.</param>
        /// <param name="seasonFrost">The season's frost lies (<see cref="SeasonLook.FrostFor"/>).</param>
        public static float Target(float current, bool snowing, float strength, float temperatureC, bool festivalSnow, bool seasonFrost)
        {
            bool stays = temperatureC < StaysBelowC;
            float target = snowing ? Clamp01(0.4f + strength) : stays ? current : 0f;
            if (festivalSnow && stays)
            {
                target = Math.Max(target, FestivalAmount);
            }

            return seasonFrost ? Math.Max(target, SeasonLook.FrostAmount) : target;
        }

        /// <summary>A face's colour under <paramref name="cap"/> (0 bare … 1 snowed) — <c>BbtsWeatherSurface</c>.</summary>
        public static (float R, float G, float B) Albedo((float R, float G, float B) block, float cap)
        {
            float luminance = (block.R * 0.299f) + (block.G * 0.587f) + (block.B * 0.114f);
            float shade = Lerp(ShadeFloor, 1f, (float)Math.Sqrt(Clamp01(luminance)));
            float share = Clamp01(cap) * Cover;
            return (Lerp(block.R, Snow.R * shade, share), Lerp(block.G, Snow.G * shade, share), Lerp(block.B, Snow.B * shade, share));
        }

        /// <summary>The lit colour of a snowed face from its albedo and the light on it — <c>BbtsSnowLight</c>: the light is
        /// limited and paled, not the colour, so a dark block stays darker than a bright one under the same sun.</summary>
        public static (float R, float G, float B) Lit((float R, float G, float B) albedo, (float R, float G, float B) light, float cap)
        {
            float top = Math.Max(light.R, Math.Max(light.G, light.B));
            float k = top > 1e-4f ? LimitLight(top) / top : 1f;
            float share = Clamp01(cap);
            float Channel(float a, float l) => a * Lerp(l, Lerp(l, top, Pale) * k, share);
            return (Channel(albedo.R, light.R), Channel(albedo.G, light.G), Channel(albedo.B, light.B));
        }

        /// <summary>The strength a light keeps on snow: unchanged up to <see cref="LightKnee"/>, then flattening out below
        /// <see cref="LightMax"/>.</summary>
        public static float LimitLight(float strength)
        {
            float over = Math.Max(0f, strength - LightKnee);
            return Math.Min(strength, LightKnee) + (over / (1f + (over / (LightMax - LightKnee))));
        }

        private static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);
    }
}

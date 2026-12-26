// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Every world keeps its own colour in the whole sky, not only in a strip along the horizon. A day's sky is clear and bright, but
    /// what it is clear IN is this world's hue: a green sky gets a clearer green, a rose one a clearer rose. Only a sky without any
    /// hue takes the blue of clear air. The colour overhead is the horizon's own family again, deeper and stronger, and never so dark
    /// that a yellow or an orange turns to olive or brown. A blue world is blue overhead by the rules it always had
    /// (<c>Sky.SkyBlue</c>, <c>AirLook.CleanZenith</c>), and <see cref="BlueShare"/> is the only thing that decides who takes them.
    /// <para>Unity-free, so a test can work out the shown sky of many worlds and hold that they differ: two rules that each looked
    /// right on the few worlds of the test pictures had once turned nearly every sky of the galaxy into the same blue.</para>
    /// Hues are degrees (0 red, 60 yellow, 120 green, 210 blue, 270 violet), colours sRGB unless a name says linear.
    /// </summary>
    public static class OwnSky
    {
        /// <summary>The hue of clear air, for a sky that has none of its own.</summary>
        private const float ClearAir = 200f;

        /// <summary>The hue overhead for the hue at the horizon: the same family, a step deeper. Yellow goes to apricot and yellow-green
        /// to green, for between the two lies olive; orange goes to coral, green a little to jade. Blue and violet stay.</summary>
        private static readonly (float From, float To)[] Deeper =
        {
            (0f, -5f), (15f, 10f), (30f, 24f), (45f, 35f), (57f, 42f), (72f, 84f), (90f, 112f), (125f, 138f), (150f, 160f),
            (175f, 180f), (200f, 205f), (225f, 226f), (250f, 252f), (275f, 270f), (300f, 294f), (330f, 324f), (360f, 355f),
        };

        /// <summary>How bright the sky is overhead as a share of the horizon's light, by the horizon's hue: a dark blue is a deep sky, a
        /// dark yellow is mud.</summary>
        private static readonly (float From, float To)[] Level =
        {
            (0f, 0.57f), (20f, 0.60f), (45f, 0.66f), (60f, 0.66f), (90f, 0.58f), (130f, 0.52f), (180f, 0.52f), (210f, 0.50f),
            (250f, 0.44f), (280f, 0.42f), (320f, 0.52f), (360f, 0.57f),
        };

        /// <summary>The most colour a clear sky takes at the horizon, by its hue: most for blue and far less for every other, since it lies in
        /// the haze over the whole landscape and more of it would look like paint.</summary>
        private static readonly (float From, float To)[] Fullest =
        {
            (0f, 0.28f), (25f, 0.33f), (45f, 0.33f), (65f, 0.31f), (95f, 0.28f), (150f, 0.30f), (185f, 0.42f), (210f, 0.50f),
            (250f, 0.36f), (285f, 0.30f), (330f, 0.26f), (360f, 0.28f),
        };

        /// <summary>The same overhead. A blue carries far more colour than a green or a rose before it looks like paint.</summary>
        private static readonly (float From, float To)[] Richest =
        {
            (0f, 0.38f), (25f, 0.46f), (45f, 0.47f), (65f, 0.42f), (95f, 0.34f), (150f, 0.38f), (180f, 0.50f), (210f, 0.58f),
            (250f, 0.46f), (285f, 0.38f), (330f, 0.31f), (360f, 0.38f),
        };

        /// <summary>The share of its star in a sky: under a white to yellow one, and under an orange, red or blue one.</summary>
        private const float PlainStar = 0.06f, StrongStar = 0.40f;

        /// <summary>The hue at which the way round the wheel to a star changes sides: turquoise for a warm star, yellow-green for a blue one.
        /// From there a sky goes over the hues that lie on its own side, and never through grey.</summary>
        private const float WarmTurns = 176f, BlueTurns = 85f;

        /// <summary>A day's sky (sRGB) in the light of its star, a high one. A white to yellow star is mixed in, hardly to be seen. An orange,
        /// red or blue one (<paramref name="plain"/> = 0) turns the hue of every sky around it toward its own, the stronger its colour the
        /// further, and leaves the sky as clear as it was: multiplied or mixed, a blue sky and an orange star give a murky green, and
        /// opposite colours give grey. So a blue sky goes to lilac under a warm star, the way it does at sunset.</summary>
        public static MistRgb UnderStar(MistRgb sky, MistRgb star, float plain)
        {
            (float hue, float sat, float value) = ToHsv(sky);
            (float starHue, float starSat, _) = ToHsv(star);
            MistRgb mixed = MistRgb.Lerp(sky, FromHsv(starHue, starSat, value), PlainStar);
            if (plain >= 1f)
            {
                return mixed;
            }

            float turned = Toward(hue, starHue, 10f + (100f * starSat));
            MistRgb own = FromHsv(turned, Mix(sat, Math.Min(starSat, 0.45f), 0.25f), value); // a deep red one is no reason for a neon green
            MistRgb grey = FromHsv(starHue, Mix(sat, starSat, StrongStar), value); // a sky without a hue takes the star's
            return MistRgb.Lerp(MistRgb.Lerp(grey, own, Ramp(0.01f, 0.10f, sat)), mixed, plain);
        }

        /// <summary>A hue turned toward a star's by up to <paramref name="most"/> degrees, on the side of the wheel it lies on. Close to the
        /// star's hue and close to the place where the sides change it turns less, so neighbouring skies stay neighbours.</summary>
        private static float Toward(float hue, float starHue, float most)
        {
            float cut = starHue > 120f && starHue < 300f ? BlueTurns : WarmTurns;
            float down = (hue - starHue + 720f) % 360f, side = (cut - starHue + 720f) % 360f; // degrees above the star, and where the sides change
            float way = down < side ? down : 360f - down, whole = down < side ? side : 360f - side;
            float turn = Math.Min(way * 0.6f, most * Ramp(0f, 48f, whole - way));
            return (hue + (down < side ? -turn : turn) + 360f) % 360f;
        }

        /// <summary>1 for a sky that is blue by its own hue, 0 for every other one, without a jump: how far the blue overhead counts.
        /// A turquoise sky is half a blue one.</summary>
        public static float BlueShare(MistRgb sky)
        {
            (float hue, float sat, _) = ToHsv(sky);
            float blue = Ramp(168f, 194f, hue) * (1f - Ramp(226f, 252f, hue));
            return Mix(1f, blue, Ramp(0.02f, 0.18f, sat)); // no hue of its own: the blue of clear air
        }

        /// <summary>A sky (sRGB) in clear air: this world's hue without the grey. The paler it is the more it gains, up to
        /// <see cref="Fullest"/>; a sky with more colour than that keeps it. Only one that is truly grey takes a hue it had not.</summary>
        public static MistRgb Clear(MistRgb sky)
        {
            (float hue, float sat, float value) = ToHsv(sky);
            float up = Math.Min(1f, value + (0.40f * Math.Max(0f, 0.86f - value)));
            float full = Curve(Fullest, hue);
            float rich = Math.Max(sat, Math.Min(full, sat * (1f + (1f - Ramp(0.10f, 0.45f, sat))) + (0.08f * Ramp(0f, 0.08f, sat))));
            return MistRgb.Lerp(FromHsv(hue, rich, up), FromHsv(ClearAir, 0.34f, up), 1f - Ramp(0.01f, 0.07f, sat));
        }

        /// <summary>The colour overhead (LINEAR) of a day's sky whose horizon is <paramref name="horizon"/> (sRGB). <paramref name="blue"/> =
        /// what the rules for a blue sky give (linear); a blue world keeps it.</summary>
        public static MistRgb Overhead(MistRgb horizon, MistRgb blue)
        {
            float share = BlueShare(horizon);
            if (share >= 1f)
            {
                return blue;
            }

            (float hue, float sat, _) = ToHsv(horizon);
            float rich = Math.Max(sat, Math.Min(Curve(Richest, hue), (0.08f * Ramp(0f, 0.10f, sat)) + (sat * 1.35f)));
            MistRgb own = Linear(FromHsv(Curve(Deeper, hue), rich, 1f));
            own = own.Scale(Curve(Level, hue) * Luminance(Linear(horizon)) / Math.Max(Luminance(own), 1e-4f));
            return MistRgb.Lerp(own, blue, share);
        }

        public static float Luminance(MistRgb linear) => (0.2126f * linear.R) + (0.7152f * linear.G) + (0.0722f * linear.B);

        public static MistRgb Linear(MistRgb srgb) => new MistRgb(Linear(srgb.R), Linear(srgb.G), Linear(srgb.B));

        private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Hue in degrees, saturation and value 0..1.</summary>
        public static (float Hue, float Sat, float Value) ToHsv(MistRgb c)
        {
            float max = Math.Max(c.R, Math.Max(c.G, c.B)), span = max - Math.Min(c.R, Math.Min(c.G, c.B));
            if (span <= 1e-6f)
            {
                return (0f, 0f, max);
            }

            float sixth = max == c.R ? (c.G - c.B) / span : max == c.G ? 2f + ((c.B - c.R) / span) : 4f + ((c.R - c.G) / span);
            return (((sixth * 60f) + 360f) % 360f, span / max, max);
        }

        private static MistRgb FromHsv(float hue, float sat, float value)
        {
            float Channel(float shift)
            {
                float at = ((hue / 60f) + shift + 12f) % 6f;
                return value * (1f - (sat * (1f - MistLook.Clamp01(Math.Abs(at - 3f) - 1f))));
            }

            return new MistRgb(Channel(0f), Channel(4f), Channel(2f));
        }

        /// <summary>The value of a curve over the hue, straight between its points.</summary>
        private static float Curve((float From, float To)[] points, float hue)
        {
            for (int i = 1; i < points.Length; i++)
            {
                if (hue <= points[i].From)
                {
                    return Mix(points[i - 1].To, points[i].To, (hue - points[i - 1].From) / (points[i].From - points[i - 1].From));
                }
            }

            return points[points.Length - 1].To;
        }

        private static float Mix(float a, float b, float t) => a + ((b - a) * t);

        private static float Ramp(float from, float to, float x)
        {
            float t = MistLook.Clamp01((x - from) / (to - from));
            return t * t * (3f - (2f * t));
        }
    }
}

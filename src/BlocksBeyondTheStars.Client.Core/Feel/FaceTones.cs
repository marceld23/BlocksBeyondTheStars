// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>
    /// The tones of a stock face that has to be readable on every skin (#4778). A mouth as dark as the skin, or blond brows on a pale
    /// forehead, hide every mood; a person of this world then gets a mouth or brows in a tone that stands out, as near to its own as
    /// it goes. <b>A player never does</b>: the caller asks for villagers, robbers and machines only. Colours are the chosen ones
    /// (sRGB, 0 to 1); the skin is drawn with a texture that darkens it (<see cref="SkinTexture"/>), a face part is plain.
    /// </summary>
    public static class FaceTones
    {
        /// <summary>The least contrast of brows and mouth to the skin around them.</summary>
        public const float Least = 1.6f;

        /// <summary>What the skin's texture leaves of its light: the figure textures are scaled to a mean of 200 of 255.</summary>
        public const float SkinTexture = 0.5776f;

        /// <summary>The stock mouth, the lips and the lightest brows of a dark skin, the dark inside of an open mouth and the teeth.</summary>
        public static readonly (float R, float G, float B) StockMouth = (0.32f, 0.16f, 0.14f), WarmLips = (0.86f, 0.52f, 0.46f),
            LightBrow = (0.86f, 0.72f, 0.58f), Inside = (0.17f, 0.07f, 0.07f), Teeth = (0.94f, 0.93f, 0.89f);

        private static readonly (float R, float G, float B) RedInside = (0.58f, 0.27f, 0.24f);

        // What has to change on a dark skin goes a little further than the least: a mouth and a brow are thin lines. The inside of a
        // mouth is a large patch between two lips: less will do.
        private const float Clear = 2.0f, LidContrast = 1.5f, InsideContrast = 1.35f;

        /// <summary>The mouth on <paramref name="skin"/>: the stock one where it can be seen, else warm lighter lips.</summary>
        public static (float R, float G, float B) Mouth((float R, float G, float B) skin)
        {
            float around = SkinLight(skin);
            return Contrast(Light(StockMouth), around) >= Least ? StockMouth : Towards(StockMouth, WarmLips, around, Clear);
        }

        /// <summary>The inside of an open mouth on <paramref name="skin"/>: dark, and on a skin as dark as that a warm red, so an open mouth
        /// is seen from afar and not only its lips.</summary>
        public static (float R, float G, float B) MouthInside((float R, float G, float B) skin)
        {
            float around = SkinLight(skin);
            return Contrast(Light(Inside), around) >= InsideContrast ? Inside : Towards(Inside, RedInside, around, LidContrast);
        }

        /// <summary>Brows of the tone <paramref name="own"/> on <paramref name="skin"/>: the own tone where it can be seen, else a
        /// lighter one on a dark skin, a darker one on a light skin.</summary>
        public static (float R, float G, float B) Brow((float R, float G, float B) skin, (float R, float G, float B) own)
        {
            float around = SkinLight(skin);
            if (Contrast(Light(own), around) >= Least)
            {
                return own;
            }

            return around < 0.1f ? Towards(own, LightBrow, around, Clear) : Towards(own, (own.R * 0.2f, own.G * 0.2f, own.B * 0.2f), around, Least);
        }

        /// <summary>The eyelids: a clear shade darker than the skin around them, on a dark skin a lighter one.</summary>
        public static (float R, float G, float B) Lid((float R, float G, float B) skin)
        {
            // The texture leaves 0.78 of a colour's number; a lid is plain.
            float around = SkinLight(skin), k = 0.78f * 0.70f;
            if (around < 0.05f)
            {
                for (k = 0.78f; k < 3f && Contrast(Light(Times(skin, k)), around) < LidContrast; k += 0.04f)
                {
                }
            }

            return Times(skin, k);
        }

        private static (float R, float G, float B) Times((float R, float G, float B) c, float k)
            => (Math.Min(1f, c.R * k), Math.Min(1f, c.G * k), Math.Min(1f, c.B * k));

        /// <summary>The light a textured skin gives back.</summary>
        public static float SkinLight((float R, float G, float B) skin) => Light(skin) * SkinTexture;

        public static float Light((float R, float G, float B) c) => (0.2126f * Linear(c.R)) + (0.7152f * Linear(c.G)) + (0.0722f * Linear(c.B));

        public static float Contrast(float a, float b) => (Math.Max(a, b) + 0.05f) / (Math.Min(a, b) + 0.05f);

        /// <summary>The first tone on the way from <paramref name="from"/> to <paramref name="to"/> that stands out enough on its far
        /// side; the end of the way when none does.</summary>
        private static (float R, float G, float B) Towards((float R, float G, float B) from, (float R, float G, float B) to, float around, float contrast)
        {
            bool lighter = Light(to) > around;
            for (int i = 1; i < 40; i++)
            {
                float k = i / 40f;
                var tone = (from.R + ((to.R - from.R) * k), from.G + ((to.G - from.G) * k), from.B + ((to.B - from.B) * k));
                float light = Light(tone);
                if (light > around == lighter && Contrast(light, around) >= contrast)
                {
                    return tone;
                }
            }

            return to;
        }

        private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4);
    }
}

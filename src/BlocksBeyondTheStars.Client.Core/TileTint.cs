// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Textures;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A tile as a tinted surface shows it (#4902): the renderer multiplies tile and tint as LIGHT, so the product of the stored
    /// bytes would be too bright. The texture editor opens a machine's plate with the very pixels the player sees on it; painted
    /// over and drawn untinted they look the same. Unity-free, so the headless suite pins it.
    /// </summary>
    public static class TileTint
    {
        /// <summary>The tile (RGBA32; null = plain white) times a tint given in linear light, opaque.</summary>
        public static byte[] Multiply(byte[]? tile, float r, float g, float b)
        {
            var outp = new byte[TextureTiles.BytesPerFrame];
            bool tiled = tile != null && tile.Length == outp.Length;
            var tint = new[] { r, g, b };
            for (int i = 0; i < outp.Length; i += 4)
            {
                for (int c = 0; c < 3; c++)
                {
                    float light = tiled ? ToLinear(tile![i + c] / 255f) : 1f;
                    outp[i + c] = (byte)Math.Round(ToSrgb(Math.Max(0f, Math.Min(1f, light * tint[c]))) * 255f);
                }

                outp[i + 3] = 255;
            }

            return outp;
        }

        /// <summary>sRGB → linear light (the exact curve).</summary>
        public static float ToLinear(float s) => s <= 0.04045f ? s / 12.92f : (float)Math.Pow((s + 0.055) / 1.055, 2.4);

        /// <summary>Linear light → sRGB.</summary>
        public static float ToSrgb(float l) => l <= 0.0031308f ? l * 12.92f : (float)((1.055 * Math.Pow(l, 1.0 / 2.4)) - 0.055);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The inverse of <see cref="PosterEncoder"/> (#4140): palette + pixels back to RGBA32 bytes. The picker's preview and
    /// the poster on the wall both draw these bytes, so the player sees exactly the pixels the server stores — never the
    /// smooth photo they came from.
    /// </summary>
    public static class PosterDecoder
    {
        /// <summary>Reads the 32 palette colours as packed <c>0xRRGGBB</c>; false when the text is not a palette.</summary>
        public static bool TryParsePalette(string palette, out int[] colours)
        {
            colours = new int[PosterFormat.PaletteColours];
            if (!PosterFormat.IsValidPalette(palette))
            {
                return false;
            }

            for (int i = 0; i < PosterFormat.PaletteColours; i++)
            {
                int c = 0;
                for (int k = 0; k < 6; k++)
                {
                    c = (c << 4) | HexValue(palette[(i * 6) + k]);
                }

                colours[i] = c;
            }

            return true;
        }

        /// <summary>The picture as RGBA32 bytes (alpha 255), <c>w·64 × h·64</c> pixels; rows bottom-up when
        /// <paramref name="bottomUp"/> (what <c>Texture2D.LoadRawTextureData</c> expects), else top-down. Null when the
        /// strings are not a valid poster of that size.</summary>
        public static byte[]? ToRgba32(string palette, string pixels, int w, int h, bool bottomUp = true)
        {
            if (!PosterFormat.IsValid(w, h, palette, pixels) || !TryParsePalette(palette, out int[] colours))
            {
                return null;
            }

            int tw = w * PosterFormat.CellPixels;
            int th = h * PosterFormat.CellPixels;
            var bytes = new byte[tw * th * 4];
            for (int row = 0; row < th; row++)
            {
                int outRow = bottomUp ? th - 1 - row : row;
                int src = row * tw;
                int dst = outRow * tw * 4;
                for (int x = 0; x < tw; x++, dst += 4)
                {
                    int c = colours[PosterPalette.SymbolValue(pixels[src + x]) & 31];
                    bytes[dst] = (byte)(c >> 16);
                    bytes[dst + 1] = (byte)(c >> 8);
                    bytes[dst + 2] = (byte)c;
                    bytes[dst + 3] = 255;
                }
            }

            return bytes;
        }

        /// <summary>Overload for a picture the encoder made.</summary>
        public static byte[]? ToRgba32(PosterPicture picture, bool bottomUp = true)
            => picture == null ? null : ToRgba32(picture.Palette, picture.Pixels, picture.W, picture.H, bottomUp);

        private static int HexValue(char c) => c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            _ => c - 'A' + 10,
        };
    }
}

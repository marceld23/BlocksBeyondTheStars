// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Text;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Turns a camera photo into a poster picture (#4140): centre crop to the poster's aspect, area-average downsample to
    /// <c>w·64 × h·64</c>, a median-cut palette of exactly 32 colours and nearest-colour mapping — no dithering, because a
    /// dithered picture is noise on a 64-pixel block face and costs the same bytes. Unity-free and deterministic (the same
    /// photo always gives the same text), so it runs in tests and its output is what the preview shows.
    /// <para>
    /// The input is raw bytes, 3 (RGB) or 4 (RGBA, alpha ignored) per pixel, tightly packed — Unity's
    /// <c>Texture2D.GetRawTextureData</c> of an RGB24 photo is exactly that, with the BOTTOM row first.
    /// </para>
    /// </summary>
    public static class PosterEncoder
    {
        /// <summary>Encodes <paramref name="source"/> (<paramref name="width"/> × <paramref name="height"/> pixels,
        /// <paramref name="bytesPerPixel"/> 3 or 4, rows bottom-up when <paramref name="bottomUp"/>) as a poster of
        /// <paramref name="w"/> × <paramref name="h"/> block faces (one of <see cref="PosterFormat.Sizes"/>).</summary>
        public static PosterPicture Encode(byte[] source, int width, int height, int bytesPerPixel, bool bottomUp, int w, int h)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (width <= 0 || height <= 0 || (long)width * height * bytesPerPixel > source.Length)
            {
                throw new ArgumentException("The source is smaller than its stated size.", nameof(source));
            }

            if (bytesPerPixel != 3 && bytesPerPixel != 4)
            {
                throw new ArgumentOutOfRangeException(nameof(bytesPerPixel), "Only 3 or 4 bytes per pixel.");
            }

            if (!PosterFormat.IsValidSize(w, h))
            {
                throw new ArgumentOutOfRangeException(nameof(w), "Not a poster size.");
            }

            int tw = w * PosterFormat.CellPixels;
            int th = h * PosterFormat.CellPixels;
            int[] rgb = Downsample(source, width, height, bytesPerPixel, bottomUp, tw, th);
            int[] palette = PosterPalette.MedianCut(rgb, PosterFormat.PaletteColours);
            return new PosterPicture(w, h, PaletteText(palette), MapToPalette(rgb, palette));
        }

        /// <summary>The largest rectangle of the target's aspect centred in the source: (x, y from the TOP, width, height).</summary>
        public static (int X, int Y, int W, int H) CentreCrop(int width, int height, int targetW, int targetH)
        {
            long cw = width;
            long ch = height;
            if ((long)width * targetH > (long)height * targetW)
            {
                cw = Math.Max(1L, (long)height * targetW / targetH); // wider than the poster: trim the sides
            }
            else
            {
                ch = Math.Max(1L, (long)width * targetH / targetW); // taller: trim top and bottom
            }

            return ((int)((width - cw) / 2), (int)((height - ch) / 2), (int)cw, (int)ch);
        }

        /// <summary>Area-average of the centre crop onto <paramref name="tw"/> × <paramref name="th"/> packed
        /// <c>0xRRGGBB</c> values, row 0 at the top. Each target pixel averages the source pixels whose integer box it
        /// covers; a source smaller than the target repeats pixels (the box is at least one pixel).</summary>
        private static int[] Downsample(byte[] src, int width, int height, int bpp, bool bottomUp, int tw, int th)
        {
            var crop = CentreCrop(width, height, tw, th);
            int[] colStart = Spans(crop.X, crop.W, tw, width, out int[] colEnd);
            int[] rowStart = Spans(crop.Y, crop.H, th, height, out int[] rowEnd);
            var sumR = new int[tw];
            var sumG = new int[tw];
            var sumB = new int[tw];
            var result = new int[tw * th];
            int stride = width * bpp;
            for (int ty = 0; ty < th; ty++)
            {
                Array.Clear(sumR, 0, tw);
                Array.Clear(sumG, 0, tw);
                Array.Clear(sumB, 0, tw);
                for (int sy = rowStart[ty]; sy < rowEnd[ty]; sy++)
                {
                    int row = (bottomUp ? height - 1 - sy : sy) * stride;
                    for (int tx = 0; tx < tw; tx++)
                    {
                        int r = 0, g = 0, b = 0;
                        for (int sx = colStart[tx], p = row + (sx * bpp); sx < colEnd[tx]; sx++, p += bpp)
                        {
                            r += src[p];
                            g += src[p + 1];
                            b += src[p + 2];
                        }

                        sumR[tx] += r;
                        sumG[tx] += g;
                        sumB[tx] += b;
                    }
                }

                int rows = rowEnd[ty] - rowStart[ty];
                for (int tx = 0; tx < tw; tx++)
                {
                    int n = rows * (colEnd[tx] - colStart[tx]);
                    int half = n / 2;
                    result[(ty * tw) + tx] = (((sumR[tx] + half) / n) << 16) | (((sumG[tx] + half) / n) << 8) | ((sumB[tx] + half) / n);
                }
            }

            return result;
        }

        /// <summary>The source span [start, end) each of <paramref name="count"/> target cells covers within
        /// [<paramref name="origin"/>, origin + <paramref name="length"/>) — never empty, never past <paramref name="limit"/>.</summary>
        private static int[] Spans(int origin, int length, int count, int limit, out int[] end)
        {
            var start = new int[count];
            end = new int[count];
            for (int i = 0; i < count; i++)
            {
                int s = origin + (int)((long)i * length / count);
                int e = origin + (int)((long)(i + 1) * length / count);
                s = Math.Min(s, limit - 1);
                start[i] = s;
                end[i] = Math.Min(Math.Max(e, s + 1), limit);
            }

            return start;
        }

        /// <summary>Each pixel's nearest palette colour (squared RGB distance; the first of equals), as its symbol.</summary>
        private static string MapToPalette(int[] rgb, int[] palette)
        {
            var symbols = new char[rgb.Length];
            int lastColour = -1;
            char lastSymbol = '0';
            for (int i = 0; i < rgb.Length; i++)
            {
                int c = rgb[i];
                if (c != lastColour)
                {
                    lastColour = c;
                    lastSymbol = PosterPalette.Symbol(PosterPalette.Nearest(palette, c));
                }

                symbols[i] = lastSymbol;
            }

            return new string(symbols);
        }

        /// <summary>The palette as the wire text: six lower-case hex digits per colour.</summary>
        public static string PaletteText(int[] palette)
        {
            var sb = new StringBuilder(PosterFormat.PaletteChars);
            for (int i = 0; i < PosterFormat.PaletteColours; i++)
            {
                int c = palette != null && i < palette.Length ? palette[i] & 0xFFFFFF : 0;
                sb.Append(c.ToString("x6", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }
    }
}

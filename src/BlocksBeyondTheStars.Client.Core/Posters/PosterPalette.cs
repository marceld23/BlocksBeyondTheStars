// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The colour half of the poster encoder (#4140): a median-cut palette and the symbol alphabet. Median cut rather than
    /// a fixed palette because a photo of a red sunset and one of a blue cave need their 32 colours in very different
    /// places; deterministic (sorted colours, a total order in every tie) so the same photo always gives the same palette.
    /// </summary>
    public static class PosterPalette
    {
        private const string Alphabet = "0123456789abcdefghijklmnopqrstuv";
        private static readonly int[] ChannelShifts = { 16, 8, 0 };

        /// <summary>A median-cut palette of exactly <paramref name="size"/> packed <c>0xRRGGBB</c> colours for
        /// <paramref name="rgb"/>: the colour box with the widest channel range is split at its pixel median along that
        /// channel until there are <paramref name="size"/> boxes or no box holds two colours; each box gives its
        /// pixel-weighted mean. An image with fewer colours keeps them exactly and is padded with black.</summary>
        public static int[] MedianCut(int[] rgb, int size)
        {
            if (rgb == null)
            {
                throw new ArgumentNullException(nameof(rgb));
            }

            Histogram(rgb, out int[] colours, out int[] counts);
            var keys = new long[colours.Length];
            var boxes = new List<(int Start, int End)> { (0, colours.Length) };
            while (boxes.Count < size)
            {
                int pick = WidestBox(boxes, colours, counts, out int channel);
                if (pick < 0)
                {
                    break; // every box is a single colour
                }

                var (start, end) = boxes[pick];
                SortByChannel(colours, counts, keys, start, end, channel);
                int mid = MedianIndex(counts, start, end);
                boxes[pick] = (start, mid);
                boxes.Add((mid, end));
            }

            var palette = new int[size]; // the unused tail stays black
            for (int i = 0; i < boxes.Count && i < size; i++)
            {
                palette[i] = Mean(colours, counts, boxes[i].Start, boxes[i].End);
            }

            return palette;
        }

        /// <summary>Index of the palette colour nearest to <paramref name="colour"/> (squared RGB distance; the first of
        /// equals, so a black pad never steals a real black).</summary>
        public static int Nearest(int[] palette, int colour)
        {
            int r = (colour >> 16) & 0xFF, g = (colour >> 8) & 0xFF, b = colour & 0xFF;
            int best = 0;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < palette.Length; i++)
            {
                int p = palette[i];
                int dr = ((p >> 16) & 0xFF) - r, dg = ((p >> 8) & 0xFF) - g, db = (p & 0xFF) - b;
                int d = (dr * dr) + (dg * dg) + (db * db);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                    if (d == 0)
                    {
                        break;
                    }
                }
            }

            return best;
        }

        /// <summary>The pixel symbol of palette index <paramref name="index"/> (0..31).</summary>
        public static char Symbol(int index) => Alphabet[index & 31];

        /// <summary>The palette index a symbol stands for, or -1 for a character outside the alphabet (upper case is
        /// accepted, as <c>PaintPayload</c> does).</summary>
        public static int SymbolValue(char c) => c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'v' => c - 'a' + 10,
            >= 'A' and <= 'V' => c - 'A' + 10,
            _ => -1,
        };

        /// <summary>The distinct colours, sorted ascending (a total order: the result does not depend on hashing), and how
        /// many pixels each has.</summary>
        private static void Histogram(int[] rgb, out int[] colours, out int[] counts)
        {
            var sorted = (int[])rgb.Clone();
            Array.Sort(sorted);
            int distinct = 0;
            for (int i = 0; i < sorted.Length; i++)
            {
                if (i == 0 || sorted[i] != sorted[i - 1])
                {
                    distinct++;
                }
            }

            colours = new int[distinct];
            counts = new int[distinct];
            int k = -1;
            for (int i = 0; i < sorted.Length; i++)
            {
                if (i == 0 || sorted[i] != sorted[i - 1])
                {
                    colours[++k] = sorted[i];
                }

                counts[k]++;
            }
        }

        /// <summary>The box to split next — the widest channel range, then the most pixels, then the first — or -1 when
        /// every box holds one colour. <paramref name="channel"/> is that box's widest channel (16 red, 8 green, 0 blue).</summary>
        private static int WidestBox(List<(int Start, int End)> boxes, int[] colours, int[] counts, out int channel)
        {
            int pick = -1, pickRange = 0;
            long pickPixels = 0;
            channel = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                var (start, end) = boxes[i];
                if (end - start < 2)
                {
                    continue;
                }

                int range = WidestChannel(colours, start, end, out int shift);
                long pixels = 0;
                for (int k = start; k < end; k++)
                {
                    pixels += counts[k];
                }

                if (range > pickRange || (range == pickRange && range > 0 && pixels > pickPixels))
                {
                    pick = i;
                    pickRange = range;
                    pickPixels = pixels;
                    channel = shift;
                }
            }

            return pick;
        }

        /// <summary>The largest channel range in the box and that channel's bit shift (red wins ties, then green).</summary>
        private static int WidestChannel(int[] colours, int start, int end, out int shift)
        {
            int best = -1;
            shift = 16;
            foreach (int s in ChannelShifts)
            {
                int min = 255, max = 0;
                for (int k = start; k < end; k++)
                {
                    int v = (colours[k] >> s) & 0xFF;
                    min = Math.Min(min, v);
                    max = Math.Max(max, v);
                }

                if (max - min > best)
                {
                    best = max - min;
                    shift = s;
                }
            }

            return best;
        }

        /// <summary>Sorts the box by one channel, the whole colour breaking ties (a total order, so the unstable array sort
        /// is still deterministic).</summary>
        private static void SortByChannel(int[] colours, int[] counts, long[] keys, int start, int end, int shift)
        {
            for (int k = start; k < end; k++)
            {
                keys[k] = ((long)((colours[k] >> shift) & 0xFF) << 24) | (uint)colours[k];
            }

            Array.Sort(keys, counts, start, end - start);
            for (int k = start; k < end; k++)
            {
                colours[k] = (int)(keys[k] & 0xFFFFFF);
            }
        }

        /// <summary>Where the sorted box splits: after the colour at which half its pixels are reached, so both halves keep
        /// at least one colour.</summary>
        private static int MedianIndex(int[] counts, int start, int end)
        {
            long total = 0;
            for (int k = start; k < end; k++)
            {
                total += counts[k];
            }

            long acc = 0;
            int mid = end - 1;
            for (int k = start; k < end; k++)
            {
                acc += counts[k];
                if (acc * 2 >= total)
                {
                    mid = k + 1;
                    break;
                }
            }

            return Math.Max(start + 1, Math.Min(end - 1, mid));
        }

        /// <summary>The pixel-weighted mean colour of a box, rounded.</summary>
        private static int Mean(int[] colours, int[] counts, int start, int end)
        {
            long r = 0, g = 0, b = 0, n = 0;
            for (int k = start; k < end; k++)
            {
                int c = colours[k];
                long w = counts[k];
                r += ((c >> 16) & 0xFF) * w;
                g += ((c >> 8) & 0xFF) * w;
                b += (c & 0xFF) * w;
                n += w;
            }

            if (n == 0)
            {
                return 0;
            }

            long half = n / 2;
            return (int)((((r + half) / n) << 16) | (((g + half) / n) << 8) | ((b + half) / n));
        }
    }
}

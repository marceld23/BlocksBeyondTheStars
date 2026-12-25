// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The surface of a hide on a desktop from Medium up. A hide tile is a greyscale picture of scales, plates or folds; laid over
    /// the coat's colour it was a faint pattern that no light touched, the same dull skin for slime and for leather. Here its
    /// brightness is read as a height: <see cref="Relief"/> turns it into slopes the sun can catch, and <see cref="Of"/> says how deep
    /// they are, how large the pattern lies on the animal and how the hide shines. The tile itself goes nearly flat
    /// (<see cref="Flatten"/>), for its pattern now comes from the light. Fur and feathers have no entry: they are geometry
    /// (<c>CoatForms</c>).
    /// </summary>
    public static class CreatureHideSurface
    {
        /// <summary>How a hide takes the light.</summary>
        public sealed class Finish
        {
            public Finish(float relief, float shade, float gloss, float metres = 1f, float wet = 0f, float glitter = 0f, float metal = 0f)
            {
                Relief = relief;
                Shade = shade;
                Gloss = gloss;
                Metres = metres;
                Wet = wet;
                Glitter = glitter;
                Metal = metal;
            }

            /// <summary>How far the steepest slopes of the pattern lean the light (the tangent of the angle).</summary>
            public float Relief { get; }

            /// <summary>How much darker the gaps and lighter the tops are in any light, so the hide also reads in the shade.</summary>
            public float Shade { get; }

            /// <summary>0 = matt … 1 = polished.</summary>
            public float Gloss { get; }

            /// <summary>Metres one repeat of the 64 px tile covers: 1 = the grain of the blocks.</summary>
            public float Metres { get; }

            /// <summary>A wet film that lies smooth over the pattern.</summary>
            public float Wet { get; }

            /// <summary>Crystal grains that flash up as the animal moves.</summary>
            public float Glitter { get; }

            public float Metal { get; }
        }

        /// <summary>How much of a tile's own contrast goes when the light draws its pattern.</summary>
        public const float FlattenShare = 0.85f;

        /// <summary>The slope map's typical slope as a share of its full range, and the height map's typical distance from its middle.</summary>
        public const float SlopeSpread = 0.36f, HeightSpread = 0.18f;

        // Fine scales lie larger, or they would be a noise from five metres on.
        private static readonly Dictionary<string, Finish> Finishes = new Dictionary<string, Finish>(StringComparer.Ordinal)
        {
            // Wet: smooth, dark, with the sky in it.
            ["slime"] = new Finish(0.80f, 0.22f, 0.80f, wet: 0.75f),
            ["slick"] = new Finish(0.60f, 0.24f, 0.80f, wet: 0.70f),
            ["tentacled"] = new Finish(0.95f, 0.30f, 0.62f, wet: 0.45f),
            ["finned"] = new Finish(0.70f, 0.32f, 0.54f, 1.7f, wet: 0.30f),

            // Scales: a clear edge, a soft shine on each.
            ["scales"] = new Finish(1.10f, 0.42f, 0.46f),
            ["snake"] = new Finish(1.00f, 0.40f, 0.52f, 1.2f),
            ["coarsescales"] = new Finish(1.05f, 0.38f, 0.44f),
            ["finescales"] = new Finish(0.90f, 0.38f, 0.48f, 1.7f),
            ["lizard"] = new Finish(0.85f, 0.38f, 0.30f, 1.8f),
            ["featherscales"] = new Finish(0.85f, 0.38f, 0.20f),
            ["iridescent"] = new Finish(1.00f, 0.36f, 0.68f),

            // Armour: polished tops, dull joints.
            ["chitin"] = new Finish(1.00f, 0.36f, 0.64f),
            ["plated"] = new Finish(0.95f, 0.40f, 0.54f, 1.3f),
            ["honeycomb"] = new Finish(0.95f, 0.42f, 0.44f),
            ["metallic"] = new Finish(0.90f, 0.30f, 0.62f, metal: 0.6f),
            ["ridged"] = new Finish(0.80f, 0.34f, 0.28f, 1.2f),
            ["spined"] = new Finish(0.80f, 0.32f, 0.28f, 1.3f),

            // Crystal: hard, bright, glittering.
            ["crystalline"] = new Finish(1.00f, 0.32f, 0.74f, 1.2f, glitter: 1.0f),
            ["crystalveins"] = new Finish(0.90f, 0.34f, 0.66f, 1.2f, glitter: 0.7f),

            // Leather and skin: dull, soft folds.
            ["leather"] = new Finish(0.60f, 0.28f, 0.18f, 1.2f),
            ["hide"] = new Finish(0.65f, 0.30f, 0.14f, 1.4f),
            ["skin"] = new Finish(0.50f, 0.28f, 0.18f),
            ["wrinkled"] = new Finish(0.75f, 0.32f, 0.16f, 1.3f),
            ["quilted"] = new Finish(0.85f, 0.32f, 0.20f, 1.2f),
            ["pebbled"] = new Finish(0.80f, 0.32f, 0.22f, 1.5f),
            ["warty"] = new Finish(0.85f, 0.32f, 0.22f, 1.2f),
            ["knobbly"] = new Finish(0.85f, 0.32f, 0.24f, 1.2f),
            ["coralskin"] = new Finish(0.60f, 0.32f, 0.12f, 1.6f),
            ["cracked"] = new Finish(0.85f, 0.46f, 0.08f, 1.2f),
            ["petal"] = new Finish(0.80f, 0.30f, 0.16f),
            ["fungal"] = new Finish(0.70f, 0.32f, 0.10f, 1.2f),

            // Bark, moss and lichen: rough, no shine at all.
            ["barkskin"] = new Finish(0.95f, 0.44f, 0f, 1.2f),
            ["roughbark"] = new Finish(0.90f, 0.42f, 0f, 1.3f),
            ["barkmoss"] = new Finish(0.85f, 0.38f, 0f, 1.2f),
            ["mossy"] = new Finish(0.65f, 0.30f, 0f, 1.3f),
            ["lichen"] = new Finish(0.70f, 0.36f, 0f),

            // A drawing in the skin more than a shape of it.
            ["banded"] = new Finish(0.55f, 0.32f, 0.24f, 1.2f),
            ["mottled"] = new Finish(0.40f, 0.36f, 0.12f, 1.4f),
            ["spots"] = new Finish(0.45f, 0.36f, 0.14f, 1.3f),
            ["stripes"] = new Finish(0.45f, 0.36f, 0.14f, 1.3f),
            ["veined"] = new Finish(0.50f, 0.36f, 0.24f),
        };

        /// <summary>The finish of a hide; null for fur, feathers and an unknown name.</summary>
        public static Finish? Of(string? hide) => hide != null && Finishes.TryGetValue(hide, out var finish) ? finish : null;

        /// <summary>How large the pattern lies on a species of <paramref name="size"/>: a giant's plates are bigger than a lizard's,
        /// but by far less than the giant itself, so near and far animals keep about the grain of the blocks.</summary>
        public static float GrainOf(float size) => (float)Math.Pow(Math.Max(0.5f, Math.Min(10f, size)), 0.4);

        /// <summary>The relief of a hide tile (64 × 64 RGBA32, repeating): r and g = the slope along u and v (128 = level), b = the
        /// height with its mean at one half, so the shade it draws leaves the coat as bright as it was.</summary>
        public static byte[] Relief(byte[] tile)
        {
            const int N = CoatMasks.Size, Texels = N * N;
            var height = Soften(Lumas(tile));
            var su = new float[Texels];
            var sv = new float[Texels];
            double mean = 0, steep = 0, spread = 0;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    int i = (y * N) + x;
                    su[i] = height[(y * N) + Wrap(x + 1)] - height[(y * N) + Wrap(x - 1)];
                    sv[i] = height[(Wrap(y + 1) * N) + x] - height[(Wrap(y - 1) * N) + x];
                    steep += (su[i] * su[i]) + (sv[i] * sv[i]);
                    mean += height[i];
                }
            }

            mean /= Texels;
            foreach (float h in height)
            {
                spread += (h - mean) * (h - mean);
            }

            // A flat tile stays flat instead of turning its noise into a relief.
            float slope = SlopeSpread / Math.Max((float)Math.Sqrt(steep / Texels), 0.01f);
            float rise = HeightSpread / Math.Max((float)Math.Sqrt(spread / Texels), 0.01f);
            var map = new byte[Texels * 4];
            for (int i = 0; i < Texels; i++)
            {
                map[i * 4] = Signed(su[i] * slope);
                map[(i * 4) + 1] = Signed(sv[i] * slope);
                map[(i * 4) + 2] = (byte)Math.Round(255f * Clamp01(0.5f + ((height[i] - (float)mean) * rise)));
                map[(i * 4) + 3] = 255;
            }

            return map;
        }

        /// <summary>The tile with <see cref="FlattenShare"/> of its light and dark taken out. A coloured tile (mother-of-pearl, moss)
        /// keeps its colours as soft clouds: sharp ones would not meet the scales of the relief, which lies larger.</summary>
        public static byte[] Flatten(byte[] tile)
        {
            var lumas = Lumas(tile);
            float mean = CoatBake.Mean(tile);
            var flat = new byte[tile.Length];
            for (int c = 0; c < 3; c++)
            {
                var hue = new float[lumas.Length];
                for (int i = 0; i < hue.Length; i++)
                {
                    hue[i] = (tile[(i * 4) + c] / 255f) - lumas[i];
                }

                hue = Blur(Blur(hue));
                for (int i = 0; i < hue.Length; i++)
                {
                    float luma = lumas[i] + ((mean - lumas[i]) * FlattenShare);
                    flat[(i * 4) + c] = (byte)Math.Round(255f * Clamp01(luma + hue[i]));
                    flat[(i * 4) + 3] = tile[(i * 4) + 3];
                }
            }

            return flat;
        }

        /// <summary>A wide mean both ways, round the tile's edges.</summary>
        private static float[] Blur(float[] v)
        {
            const int N = CoatMasks.Size, Reach = 4;
            var across = new float[v.Length];
            var both = new float[v.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                var (from, to) = pass == 0 ? (v, across) : (across, both);
                for (int i = 0; i < v.Length; i++)
                {
                    int x = i % N, y = i / N;
                    float sum = 0f;
                    for (int k = -Reach; k <= Reach; k++)
                    {
                        sum += pass == 0 ? from[(y * N) + Wrap(x + k)] : from[(Wrap(y + k) * N) + x];
                    }

                    to[i] = sum / ((2 * Reach) + 1);
                }
            }

            return both;
        }

        private static float[] Lumas(byte[] tile)
        {
            if (tile.Length != CoatBake.TileBytes)
            {
                throw new ArgumentException("A hide tile has 64 × 64 RGBA texels.", nameof(tile));
            }

            var lumas = new float[tile.Length / 4];
            for (int i = 0; i < lumas.Length; i++)
            {
                lumas[i] = CreatureCoat.Luma(tile[i * 4] / 255f, tile[(i * 4) + 1] / 255f, tile[(i * 4) + 2] / 255f);
            }

            return lumas;
        }

        /// <summary>One soft pass over the heights (1-2-1 both ways, round the tile's edges): the picture's single dark pixels would
        /// be needle holes in the light.</summary>
        private static float[] Soften(float[] h)
        {
            const int N = CoatMasks.Size;
            var across = new float[h.Length];
            var soft = new float[h.Length];
            for (int i = 0; i < h.Length; i++)
            {
                int row = i / N * N, x = i % N;
                across[i] = (0.25f * h[row + Wrap(x - 1)]) + (0.5f * h[i]) + (0.25f * h[row + Wrap(x + 1)]);
            }

            for (int i = 0; i < h.Length; i++)
            {
                int y = i / N, x = i % N;
                soft[i] = (0.25f * across[(Wrap(y - 1) * N) + x]) + (0.5f * across[i]) + (0.25f * across[(Wrap(y + 1) * N) + x]);
            }

            return soft;
        }

        private static int Wrap(int i) => i & (CoatMasks.Size - 1);

        private static byte Signed(float v) => (byte)(128 + (int)Math.Round(127f * Math.Max(-1f, Math.Min(1f, v))));

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}

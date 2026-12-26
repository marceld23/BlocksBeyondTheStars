// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The forms of the natural materials: ten pictures of raw height (<c>client/SurfaceForms</c>), and what the block shader reads
    /// from them. A texel holds the slope on both axes, the height about the picture's mean and the roughness as a whole; the
    /// smaller mips are the mean of the slopes, so a form levels out with distance by itself. Unity-free and safe on any thread.
    /// </summary>
    public static class SurfaceFormMaps
    {
        /// <summary>Texels along one side of a picture, and the bytes of one: a byte of height a texel, bottom row first.</summary>
        public const int Size = 512, SourceBytes = Size * Size;

        /// <summary>One picture covers this many metres on both axes and wraps (<c>BbtsFormRead</c>).</summary>
        public const float Metres = 2f;

        /// <summary>The mips from <see cref="Size"/> down to one texel.</summary>
        public const int MipCount = 10;

        /// <summary>The bytes of a texel: slope along u, slope along v, height, roughness.</summary>
        public const int TexelBytes = 4;

        /// <summary>The code that means "level" and "at the mean height", and how much of the height's code a whole picture spans.</summary>
        public const int Level = 128;

        /// <summary>The share of the code range the full height takes: a picture's mean may lie off its middle.</summary>
        public const float HeightShare = 0.75f;

        /// <summary>The layers' names (<c>form_….bytes</c>), in the order <c>BbtsFormOf</c> counts them.</summary>
        public static readonly string[] Names =
        {
            "sand", "earth", "rock", "layered_rock", "coarse_rock", "snow", "ice", "crystal", "bark", "wood",
        };

        /// <summary>The slope the whole code stands for, per layer, in full heights a metre: about the steepest three thousandths of
        /// the picture. A scale for each layer, or the flat facets of a crystal would have a dozen steps.</summary>
        public static readonly float[] Steepest = { 44f, 43f, 56f, 52f, 30f, 28f, 30f, 7.8f, 40f, 46f };

        /// <summary>The bytes of the mip <paramref name="mip"/>.</summary>
        public static int MipBytes(int mip) => (Size >> mip) * (Size >> mip) * TexelBytes;

        /// <summary>Room for one layer: every mip's bytes.</summary>
        public static byte[][] NewLayer()
        {
            var mips = new byte[MipCount][];
            for (int m = 0; m < MipCount; m++)
            {
                mips[m] = new byte[MipBytes(m)];
            }

            return mips;
        }

        /// <summary>The numbers <see cref="Fill"/> works in, four a texel. One room serves all layers of a run: a new one for each was
        /// 60 MB of garbage in a second.</summary>
        public static float[] NewRoom() => new float[SourceBytes * 4];

        /// <summary>Turns a picture of raw height into a layer. The slope is a Sobel's: the plain difference of two bytes would show their
        /// steps on the calm forms. Slopes and heights are averaged as numbers and rounded for each mip alone.</summary>
        public static void Fill(byte[] height, float steepest, byte[][] mips, float[] room)
        {
            if (height.Length != SourceBytes)
            {
                throw new ArgumentException("a form is " + SourceBytes + " bytes, not " + height.Length, nameof(height));
            }

            // Four numbers a texel: slope u, slope v (both as a share of the steepest), height about the mean, square of the slope.
            Slopes(height, steepest, room);
            for (int m = 0; m < MipCount; m++)
            {
                Encode(room, mips[m]);
                if (m + 1 < MipCount)
                {
                    Halve(room, Size >> m);
                }
            }
        }

        private static void Slopes(byte[] h, float steepest, float[] o)
        {
            double sum = 0;
            foreach (byte b in h)
            {
                sum += b;
            }

            float mean = (float)(sum / SourceBytes), scale = Size / Metres / (255f * 8f * steepest);
            const int wrap = Size - 1;
            for (int y = 0, at = 0; y < Size; y++)
            {
                int under = ((y - 1) & wrap) * Size, row = y * Size, over = ((y + 1) & wrap) * Size;
                for (int x = 0; x < Size; x++, at += 4)
                {
                    int l = (x - 1) & wrap, r = (x + 1) & wrap;
                    float u = ((h[under + r] - h[under + l]) + (2 * (h[row + r] - h[row + l])) + (h[over + r] - h[over + l])) * scale;
                    float v = ((h[over + l] - h[under + l]) + (2 * (h[over + x] - h[under + x])) + (h[over + r] - h[under + r])) * scale;
                    float steep = MathF.Sqrt((u * u) + (v * v));
                    float cut = steep > 1f ? 1f / steep : 1f; // the direction stays: cut on each axis alone it would turn to the diagonal
                    o[at] = u * cut;
                    o[at + 1] = v * cut;
                    o[at + 2] = (h[row + x] - mean) / 255f;
                    o[at + 3] = steep * cut * steep * cut;
                }
            }
        }

        /// <summary>The next smaller mip, in place: a texel is written after the four it is made of were read.</summary>
        private static void Halve(float[] room, int size)
        {
            int half = size / 2;
            for (int y = 0, at = 0; y < half; y++)
            {
                for (int x = 0; x < half; x++)
                {
                    int a = ((y * 2 * size) + (x * 2)) * 4, b = a + (size * 4);
                    for (int c = 0; c < 4; c++, at++)
                    {
                        room[at] = 0.25f * (room[a + c] + room[a + 4 + c] + room[b + c] + room[b + 4 + c]);
                    }
                }
            }
        }

        private static void Encode(float[] from, byte[] to)
        {
            for (int at = 0; at < to.Length; at += 4)
            {
                to[at] = Code(Level + (127f * from[at]));
                to[at + 1] = Code(Level + (127f * from[at + 1]));
                to[at + 2] = Code(Level + (255f * HeightShare * from[at + 2]));
                to[at + 3] = Code(255f * MathF.Sqrt(from[at + 3]));
            }
        }

        private static byte Code(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
    }
}

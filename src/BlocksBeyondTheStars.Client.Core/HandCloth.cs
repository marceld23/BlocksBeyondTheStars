// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's arm painting as cloth, for the sleeve and the glove right before the eye. One painted dot is as wide as a finger
    /// there: the flecks of a fur trim stood as thick grey bars beside a finely built tool. Here every dot becomes
    /// <see cref="Scale"/> × <see cref="Scale"/> finer ones with a fine twill, its steps turn into soft edges, and single flecks of
    /// nearly the same colour sink into the ground they lie on. Stripes, trims and signs keep their colours: they are the player's
    /// own. Unity-free, so the headless suite pins it.
    /// </summary>
    public static class HandCloth
    {
        /// <summary>How many times finer than the painting the cloth is.</summary>
        public const int Scale = 4;

        /// <summary>A patch of one colour of up to this many dots is a fleck, a larger one is part of the picture.</summary>
        private const int Fleck = 4;

        /// <summary>What is left of a fleck that differs from its ground only in lightness, and of one in another hue.</summary>
        private const float PaleShare = 0.22f, HuedShare = 0.85f;

        /// <summary>How much lighter and darker the threads are, and how wide the soft edge between two dots is (a share of a dot).</summary>
        private const float Thread = 0.022f, Edge = 0.6f;

        /// <summary>Turns <paramref name="rgba"/> (four bytes a dot, <paramref name="width"/> × <paramref name="height"/>) into the
        /// cloth, <see cref="Scale"/> times as wide and high. The picture consists of square sides of <paramref name="face"/> dots
        /// (the last column may be narrower); none takes colour from its neighbour, which is another side of the arm.</summary>
        public static byte[] Weave(byte[] rgba, int width, int height, int face)
        {
            var cloth = new byte[rgba.Length * Scale * Scale];
            for (int y = 0; y < height; y += face)
            {
                for (int x = 0; x < width; x += face)
                {
                    int w = Math.Min(face, width - x), h = Math.Min(face, height - y);
                    WeaveSide(CalmSide(rgba, width, x, y, w, h), w, h, cloth, width * Scale, x * Scale, y * Scale);
                }
            }

            return cloth;
        }

        /// <summary>One side's colours (three numbers a dot), its flecks sunk into the ground round them.</summary>
        private static float[] CalmSide(byte[] rgba, int width, int x0, int y0, int w, int h)
        {
            var own = new int[w * h];
            for (int i = 0; i < own.Length; i++)
            {
                int at = ((((y0 + (i / w)) * width) + x0) + (i % w)) * 4;
                own[i] = (rgba[at] << 16) | (rgba[at + 1] << 8) | rgba[at + 2];
            }

            var calm = new float[own.Length * 3];
            for (int i = 0; i < own.Length; i++)
            {
                Put(calm, i, own[i], own[i], 1f);
            }

            var seen = new bool[own.Length];
            var patch = new List<int>();
            for (int i = 0; i < own.Length; i++)
            {
                if (seen[i])
                {
                    continue;
                }

                Patch(own, w, h, i, seen, patch);
                if (patch.Count <= Fleck)
                {
                    int ground = GroundOf(own, w, h, patch);
                    foreach (int dot in patch)
                    {
                        Put(calm, dot, own[i], ground, ShareOf(own[i], ground));
                    }
                }
            }

            return calm;
        }

        /// <summary>The dots of one colour that hang together with <paramref name="start"/>, corners included.</summary>
        private static void Patch(int[] own, int w, int h, int start, bool[] seen, List<int> patch)
        {
            patch.Clear();
            patch.Add(start);
            seen[start] = true;
            for (int k = 0; k < patch.Count; k++)
            {
                foreach (int next in Around(patch[k], w, h))
                {
                    if (!seen[next] && own[next] == own[start])
                    {
                        seen[next] = true;
                        patch.Add(next);
                    }
                }
            }
        }

        /// <summary>The colour most dots round <paramref name="patch"/> have.</summary>
        private static int GroundOf(int[] own, int w, int h, List<int> patch)
        {
            var votes = new Dictionary<int, int>();
            int best = own[patch[0]], most = 0;
            foreach (int dot in patch)
            {
                foreach (int next in Around(dot, w, h))
                {
                    if (own[next] == own[patch[0]])
                    {
                        continue;
                    }

                    votes.TryGetValue(own[next], out int n);
                    votes[own[next]] = ++n;
                    if (n > most)
                    {
                        most = n;
                        best = own[next];
                    }
                }
            }

            return best;
        }

        private static IEnumerable<int> Around(int dot, int w, int h)
        {
            int x = dot % w, y = dot / w;
            for (int v = Math.Max(0, y - 1); v <= Math.Min(h - 1, y + 1); v++)
            {
                for (int u = Math.Max(0, x - 1); u <= Math.Min(w - 1, x + 1); u++)
                {
                    if (u != x || v != y)
                    {
                        yield return (v * w) + u;
                    }
                }
            }
        }

        /// <summary>How much of a fleck stays: a grey one on white hardly, a red one on green nearly whole.</summary>
        private static float ShareOf(int colour, int ground)
        {
            float mean = 0f, sum = 0f;
            for (int k = 0; k < 3; k++)
            {
                mean += (Channel(colour, k) - Channel(ground, k)) / 3f;
            }

            for (int k = 0; k < 3; k++)
            {
                float hue = Channel(colour, k) - Channel(ground, k) - mean;
                sum += hue * hue;
            }

            float differs = (float)Math.Sqrt(sum) / 255f;
            return PaleShare + ((HuedShare - PaleShare) * Clamp01((differs - 0.12f) / 0.2f));
        }

        private static void Put(float[] into, int dot, int colour, int ground, float share)
        {
            for (int k = 0; k < 3; k++)
            {
                into[(dot * 3) + k] = Channel(ground, k) + ((Channel(colour, k) - Channel(ground, k)) * share);
            }
        }

        private static void WeaveSide(float[] side, int w, int h, byte[] cloth, int clothWidth, int x0, int y0)
        {
            for (int y = 0; y < h * Scale; y++)
            {
                var (low, high, up) = Between(y, h);
                for (int x = 0; x < w * Scale; x++)
                {
                    var (left, right, across) = Between(x, w);
                    float thread = 1f + ((x + y) % 4 < 2 ? Thread : -Thread);
                    int at = (((y0 + y) * clothWidth) + x0 + x) * 4;
                    for (int k = 0; k < 3; k++)
                    {
                        float below = Mix(side[(((low * w) + left) * 3) + k], side[(((low * w) + right) * 3) + k], across);
                        float above = Mix(side[(((high * w) + left) * 3) + k], side[(((high * w) + right) * 3) + k], across);
                        cloth[at + k] = (byte)Math.Min(255f, (Mix(below, above, up) * thread) + 0.5f);
                    }

                    cloth[at + 3] = 255;
                }
            }
        }

        /// <summary>Between which two dots a fine one lies, and how far it has gone over to the second: a soft step in the middle.</summary>
        private static (int From, int To, float Share) Between(int fine, int count)
        {
            float at = ((fine + 0.5f) / Scale) - 0.5f;
            int from = (int)Math.Floor(at);
            float t = Clamp01(((at - from - 0.5f) / Edge) + 0.5f);
            return (Math.Max(from, 0), Math.Min(from + 1, count - 1), t * t * (3f - (2f * t)));
        }

        private static int Channel(int colour, int k) => (colour >> (16 - (8 * k))) & 0xFF;

        private static float Mix(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}

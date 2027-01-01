// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>
    /// The picture of the Aquaris stones (#4924, #4929, #4930): the ruins' own <c>glyph_stone</c> tile with every carved sign painted
    /// in the red of the fluid and its alpha set to 0. On a white <c>LitColor</c> material with <c>_Glow</c> above 0 exactly those
    /// texels shine, and the stone around them keeps its colour (a red material colour would tint the whole stone).
    /// <para>
    /// A sign is a small dark island. The joints between the stones of the tile are just as dark, but they all hang together, so the
    /// size of an island tells the two apart. What counts as dark goes by the tile's own mean, so a texture pack's tile works too; one
    /// without any small dark island simply does not shine.
    /// </para>
    /// The windows (<see cref="Window"/>) say which piece of the tile a stone's face shows: one sign, or two to three on a long face.
    /// </summary>
    public static class GlyphStoneTile
    {
        /// <summary>The texture key the picture is made from.</summary>
        public const string SourceKey = "glyph_stone";

        /// <summary>Texels along one side of a tile.</summary>
        public const int Size = 64;

        /// <summary>Darker than this share of the tile's mean brightness is carved.</summary>
        public const float CarvedShare = 0.85f;

        /// <summary>A carved island wider or higher than this is a joint between two stones, not a sign.</summary>
        public const int LargestSign = 10;

        /// <summary>A carved island of fewer texels is grain in the stone.</summary>
        public const int SmallestSign = 6;

        /// <summary>The width of a window across its column, in texels: a sign is six wide, its neighbours start behind it.</summary>
        public const float WindowTexels = 9f;

        /// <summary>The red of a sign (sRGB).</summary>
        public static readonly (byte R, byte G, byte B) SignRed = (255, 74, 46);

        // The middles of the signs in the shipped tile, by the three whole columns of stones (texels from the lower left corner).
        private static readonly (float X, float Y)[] Single =
        {
            (15.5f, 11f), (31.5f, 8f), (47.5f, 9.5f), (15.5f, 18.5f), (31.5f, 33.5f), (47.5f, 36.5f), (15.5f, 37.5f), (31.5f, 41f),
            (47.5f, 52.5f), (15.5f, 45.5f), (31.5f, 59.5f), (47.5f, 17.5f), (15.5f, 53f), (31.5f, 15f),
        };

        private static readonly (float X, float Y)[] Double =
        {
            (15.5f, 41.5f), (31.5f, 11.5f), (47.5f, 13.5f), (31.5f, 37.25f), (15.5f, 49.25f), (15.5f, 14.75f),
        };

        private static readonly (float X, float Y)[] Triple = { (15.5f, 45.5f), (31.5f, 33.2f), (47.5f, 17.2f) };

        /// <summary>The stones' tile made from the raw RGBA32 pixels of <see cref="SourceKey"/>, or null when they are no whole tile.
        /// The source is not changed.</summary>
        public static byte[]? Paint(byte[]? source)
        {
            if (source == null || source.Length != Size * Size * 4)
            {
                return null;
            }

            var carved = Carved(source);
            var painted = (byte[])source.Clone();
            for (int i = 0; i < carved.Length; i++)
            {
                painted[(i * 4) + 3] = 255;
            }

            var seen = new bool[carved.Length];
            var island = new List<int>();
            for (int i = 0; i < carved.Length; i++)
            {
                if (!carved[i] || seen[i] || !IsSign(carved, seen, i, island))
                {
                    continue;
                }

                foreach (int at in island)
                {
                    painted[at * 4] = SignRed.R;
                    painted[(at * 4) + 1] = SignRed.G;
                    painted[(at * 4) + 2] = SignRed.B;
                    painted[(at * 4) + 3] = 0;
                }
            }

            return painted;
        }

        /// <summary>The piece of the tile a face of <paramref name="across"/> × <paramref name="along"/> metres shows, as its middle and
        /// its half extents in texture coordinates; the column of signs runs along the face's longer side. <paramref name="pick"/>
        /// chooses among the signs.</summary>
        public static StoneWindow Window(float across, float along, int pick)
        {
            bool turned = across > along;
            float shape = Math.Max(across, along) / Math.Max(1e-4f, Math.Min(across, along));
            var from = shape < 1.35f ? Single : shape < 2.3f ? Double : Triple;
            var middle = from[(int)((uint)pick % (uint)from.Length)];
            float half = WindowTexels * 0.5f / Size;
            return new StoneWindow(middle.X / Size, middle.Y / Size, half, half * Math.Min(shape, 3f), turned);
        }

        private static bool[] Carved(byte[] source)
        {
            var light = new float[Size * Size];
            double sum = 0;
            for (int i = 0; i < light.Length; i++)
            {
                light[i] = (0.2126f * source[i * 4]) + (0.7152f * source[(i * 4) + 1]) + (0.0722f * source[(i * 4) + 2]);
                sum += light[i];
            }

            float limit = (float)(sum / light.Length) * CarvedShare;
            var carved = new bool[light.Length];
            for (int i = 0; i < light.Length; i++)
            {
                carved[i] = light[i] < limit;
            }

            return carved;
        }

        /// <summary>Collects the island that <paramref name="start"/> belongs to (the tile repeats, so it goes on over the edge) and
        /// says whether it is a sign.</summary>
        private static bool IsSign(bool[] carved, bool[] seen, int start, List<int> island)
        {
            island.Clear();
            var open = new Stack<(int X, int Y)>();
            open.Push((start % Size, start / Size));
            seen[start] = true;
            int left = Size * 2, right = -Size, low = Size * 2, high = -Size;
            while (open.Count > 0)
            {
                var (x, y) = open.Pop();
                island.Add(Index(x, y));
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                low = Math.Min(low, y);
                high = Math.Max(high, y);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int at = Index(x + dx, y + dy);
                        if (carved[at] && !seen[at])
                        {
                            seen[at] = true;
                            open.Push((x + dx, y + dy));
                        }
                    }
                }
            }

            return island.Count >= SmallestSign && right - left < LargestSign && high - low < LargestSign;
        }

        private static int Index(int x, int y)
            => ((((y % Size) + Size) % Size) * Size) + (((x % Size) + Size) % Size);
    }

    /// <summary>A piece of the stones' tile (<see cref="GlyphStoneTile.Window"/>): its middle and half extents in texture
    /// coordinates. <see cref="Turned"/>: the column of signs runs across the face instead of up.</summary>
    public readonly struct StoneWindow
    {
        public StoneWindow(float u, float v, float halfU, float halfV, bool turned)
        {
            U = u;
            V = v;
            HalfU = halfU;
            HalfV = halfV;
            Turned = turned;
        }

        public float U { get; }

        public float V { get; }

        public float HalfU { get; }

        public float HalfV { get; }

        public bool Turned { get; }

        /// <summary>The texture coordinate at (<paramref name="a"/>, <paramref name="b"/>) of the face, −1..1 across and up.</summary>
        public (float U, float V) At(float a, float b)
            => Turned ? (U + (b * HalfU), V + (a * HalfV)) : (U + (a * HalfU), V + (b * HalfV));
    }
}

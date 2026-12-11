// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a screen's channel draws from (#4337): the world's clock and weather and the system the player is in. Filled by
    /// the client from what it already knows; a channel whose data is missing shows the "no signal" card.
    /// </summary>
    public sealed class ScreenChannelInput
    {
        /// <summary>Time of day 0..1 (0 = midnight, 0.5 = noon); below 0 = unknown.</summary>
        public float TimeOfDay { get; set; } = -1f;

        /// <summary>Whether the weather fields below are known (the server sent its environment).</summary>
        public bool HasWeather { get; set; }

        /// <summary>The weather family: calm, cloudy, wet, violent, obscuring, windy, exotic.</summary>
        public string WeatherFamily { get; set; } = "calm";

        /// <summary>The precipitation form (none, rain, snow, …).</summary>
        public string Precipitation { get; set; } = "none";

        /// <summary>Wind strength 0..1.</summary>
        public float WindSpeed { get; set; }

        /// <summary>Wind direction in radians on the world XZ plane.</summary>
        public float WindDirection { get; set; }

        /// <summary>The season key (spring, summer, autumn, winter; empty = none).</summary>
        public string Season { get; set; } = string.Empty;

        /// <summary>Air temperature in °C.</summary>
        public float Temperature { get; set; } = 15f;

        /// <summary>The system the player is in, or null while the star map does not know it.</summary>
        public HoloSystemMap? System { get; set; }

        /// <summary>The colour (0xRRGGBB) of each body of <see cref="System"/>, by its index in the map's bodies.</summary>
        public int[] BodyColours { get; set; } = Array.Empty<int>();

        /// <summary>The star's colour, 0xRRGGBB.</summary>
        public int StarColour { get; set; } = 0xFFE9A8;
    }

    /// <summary>
    /// The pictures of the screens' built-in channels (#4337), drawn on the CPU into a small RGBA32 buffer: Unity-free,
    /// deterministic (the same channel, frame and data give the same pixels) and cheap — one picture per channel and aspect
    /// ratio is shared by every screen showing it, re-drawn a few times a second. No image files and no render textures, so
    /// it costs the same on a tablet browser as on a desktop. Rows are stored bottom-up, as a Unity texture reads them.
    /// <para><paramref name="bucket"/> is the animation frame: <see cref="FramesPerSecond"/> of them per second, so a still
    /// screen ("fewer effects") passes a fixed frame and a slow tier simply skips frames.</para>
    /// </summary>
    public static partial class ScreenChannelArt
    {
        /// <summary>The longer side of a channel picture, in pixels.</summary>
        public const int LongSide = 96;

        /// <summary>Animation frames per second of the frame counter the drawers take.</summary>
        public const int FramesPerSecond = 4;

        /// <summary>The picture size for a screen of <paramref name="cellsW"/> × <paramref name="cellsH"/> blocks: the longer
        /// side <see cref="LongSide"/>, the shorter in proportion.</summary>
        public static (int W, int H) PixelSize(int cellsW, int cellsH)
        {
            cellsW = Math.Max(1, cellsW);
            cellsH = Math.Max(1, cellsH);
            return cellsW >= cellsH
                ? (LongSide, Math.Max(8, (LongSide * cellsH) / cellsW))
                : (Math.Max(8, (LongSide * cellsW) / cellsH), LongSide);
        }

        /// <summary>Whether the channel's picture moves from frame to frame (an unknown channel's "no signal" flickers too).</summary>
        public static bool IsAnimated(string? channel) => channel != ScreenChannels.Clock;

        /// <summary>Draws <paramref name="channel"/> at frame <paramref name="bucket"/> into <paramref name="rgba"/>
        /// (<paramref name="width"/> × <paramref name="height"/> × 4 bytes). An unknown channel, or one without its data, draws
        /// the "no signal" card.</summary>
        public static void Draw(string? channel, int bucket, ScreenChannelInput? input, byte[] rgba, int width, int height)
        {
            if (rgba == null || width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            {
                return;
            }

            var c = new Canvas(rgba, width, height);
            input ??= new ScreenChannelInput();
            bool drawn = channel switch
            {
                ScreenChannels.Clock => DrawClock(c, input),
                ScreenChannels.Weather => DrawWeather(c, bucket, input),
                ScreenChannels.SystemMap => DrawSystemMap(c, bucket, input),
                ScreenChannels.Fireplace => DrawFireplace(c, bucket),
                ScreenChannels.Aquarium => DrawAquarium(c, bucket),
                _ => false,
            };
            if (!drawn)
            {
                DrawNoSignal(c, bucket);
            }
        }

        /// <summary>Grey snow and a red "crossed-out" ring in the middle: the channel has nothing to show.</summary>
        private static void DrawNoSignal(Canvas c, int bucket)
        {
            for (int y = 0; y < c.H; y++)
            {
                for (int x = 0; x < c.W; x++)
                {
                    int g = 40 + (int)(Hash(x, y, bucket) % 90);
                    c.Set(x, y, (g << 16) | (g << 8) | g);
                }
            }

            int cx = c.W / 2, cy = c.H / 2, r = Math.Min(c.W, c.H) / 4;
            c.Disc(cx, cy, r + 3, 0x1A1A1E);
            c.Ring(cx, cy, r, 2, 0xE04848);
            c.Line(cx - (r * 7 / 10), cy - (r * 7 / 10), cx + (r * 7 / 10), cy + (r * 7 / 10), 2, 0xE04848);
        }

        /// <summary>A cheap, well-mixed integer hash (deterministic on every platform).</summary>
        internal static uint Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x8DA6B343u;
                h ^= (uint)b * 0xD8163841u;
                h ^= (uint)c * 0xCB1AB31Fu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        /// <summary>Mixes two 0xRRGGBB colours, <paramref name="t"/> 0..1 toward <paramref name="b"/>.</summary>
        internal static int Mix(int a, int b, float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            int r = (int)(((a >> 16) & 0xFF) + ((((b >> 16) & 0xFF) - ((a >> 16) & 0xFF)) * t));
            int g = (int)(((a >> 8) & 0xFF) + ((((b >> 8) & 0xFF) - ((a >> 8) & 0xFF)) * t));
            int bl = (int)((a & 0xFF) + (((b & 0xFF) - (a & 0xFF)) * t));
            return (r << 16) | (g << 8) | bl;
        }

        /// <summary>A pixel buffer with y counted from the top (stored bottom-up) and a few drawing helpers.</summary>
        internal readonly struct Canvas
        {
            private readonly byte[] _rgba;

            public Canvas(byte[] rgba, int w, int h)
            {
                _rgba = rgba;
                W = w;
                H = h;
            }

            public int W { get; }

            public int H { get; }

            public void Set(int x, int y, int rgb)
            {
                if (x < 0 || y < 0 || x >= W || y >= H)
                {
                    return;
                }

                int i = (((H - 1 - y) * W) + x) * 4;
                _rgba[i] = (byte)((rgb >> 16) & 0xFF);
                _rgba[i + 1] = (byte)((rgb >> 8) & 0xFF);
                _rgba[i + 2] = (byte)(rgb & 0xFF);
                _rgba[i + 3] = 255;
            }

            public void Fill(int rgb) => Rect(0, 0, W, H, rgb);

            public void Rect(int x0, int y0, int w, int h, int rgb)
            {
                for (int y = Math.Max(0, y0); y < Math.Min(H, y0 + h); y++)
                {
                    for (int x = Math.Max(0, x0); x < Math.Min(W, x0 + w); x++)
                    {
                        Set(x, y, rgb);
                    }
                }
            }

            /// <summary>A vertical gradient from <paramref name="top"/> to <paramref name="bottom"/> over the whole picture.</summary>
            public void Gradient(int top, int bottom)
            {
                for (int y = 0; y < H; y++)
                {
                    int rgb = Mix(top, bottom, H > 1 ? (float)y / (H - 1) : 0f);
                    for (int x = 0; x < W; x++)
                    {
                        Set(x, y, rgb);
                    }
                }
            }

            public void Disc(int cx, int cy, int r, int rgb)
            {
                for (int y = -r; y <= r; y++)
                {
                    for (int x = -r; x <= r; x++)
                    {
                        if ((x * x) + (y * y) <= (r * r) + r)
                        {
                            Set(cx + x, cy + y, rgb);
                        }
                    }
                }
            }

            public void Ring(int cx, int cy, int r, int thickness, int rgb)
            {
                int outer = (r * r) + r, inner = Math.Max(0, ((r - thickness) * (r - thickness)) + (r - thickness));
                for (int y = -r; y <= r; y++)
                {
                    for (int x = -r; x <= r; x++)
                    {
                        int d = (x * x) + (y * y);
                        if (d <= outer && d > inner)
                        {
                            Set(cx + x, cy + y, rgb);
                        }
                    }
                }
            }

            public void Line(int x0, int y0, int x1, int y1, int thickness, int rgb)
            {
                int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
                for (int s = 0; s <= steps; s++)
                {
                    int x = steps == 0 ? x0 : x0 + (((x1 - x0) * s) / steps);
                    int y = steps == 0 ? y0 : y0 + (((y1 - y0) * s) / steps);
                    Rect(x - (thickness / 2), y - (thickness / 2), thickness, thickness, rgb);
                }
            }
        }
    }
}

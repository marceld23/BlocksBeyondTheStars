// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>
    /// The cockpit's colours (sRGB, 0xRRGGBB): the frame takes the ship's hull paint, toned down so a white hull does not
    /// glare round the view; a ship in the plain factory grey gets dark steel. The lights take the paint's hue too, and the
    /// HUD's cyan without one.
    /// </summary>
    public sealed class CockpitPalette
    {
        /// <summary>The hull colour of a ship nobody painted (the client setting's default).</summary>
        public const int FactoryGrey = 0xD1D6E0;

        public const int Steel = 0x3A434F, Cyan = 0x35C4EA, Amber = 0xE8A23A, Green = 0x4FCB74, Red = 0xFF3B30;

        /// <summary>The brightest the frame gets, and the darkest the accent lights get (0…1).</summary>
        private const float FrameCeiling = 0.36f, AccentFloor = 0.62f;

        private CockpitPalette(int frame, int accent)
        {
            Frame = frame;
            FrameDark = Scale(frame, 0.45f);
            Accent = accent;
        }

        public int Frame { get; }

        /// <summary>The frame's inner edge and the rims of the displays.</summary>
        public int FrameDark { get; }

        public int Accent { get; }

        public int Panel => 0x262D37;

        public int PanelDark => 0x12161C;

        public int Button => 0x4A5461;

        public static CockpitPalette For(int hullRgb)
        {
            if (Distance(hullRgb, FactoryGrey) < 12)
            {
                return new CockpitPalette(Steel, Cyan);
            }

            float top = Math.Max(Channel(hullRgb, 16), Math.Max(Channel(hullRgb, 8), Channel(hullRgb, 0)));
            float low = Math.Min(Channel(hullRgb, 16), Math.Min(Channel(hullRgb, 8), Channel(hullRgb, 0)));
            float luma = Luma(hullRgb);
            int frame = luma > FrameCeiling ? Scale(hullRgb, FrameCeiling / luma) : hullRgb;
            if (luma < 0.08f)
            {
                frame = Mix(hullRgb, Steel, 0.5f); // a black hull still shows its edges
            }

            bool hue = top - low > 0.12f;
            return new CockpitPalette(frame, hue ? Scale(hullRgb, Math.Max(1f, AccentFloor / top) * 1.1f) : Cyan);
        }

        /// <summary>How bright a face stands in the light: a floor that keeps the cockpit readable in the dark, and more on the
        /// side of the system's star. <paramref name="toSun"/> is the way to it in eye space, zero without a star.</summary>
        public static float Shade(Vector3 normal, Vector3 toSun)
        {
            float above = 0.06f * normal.Y;
            return toSun.LengthSquared() < 1e-6f
                ? 0.80f + above
                : 0.62f + above + (0.46f * Math.Max(0f, Vector3.Dot(normal, Vector3.Normalize(toSun))));
        }

        /// <summary><paramref name="rgb"/> times <paramref name="factor"/>, each channel kept in range.</summary>
        public static int Scale(int rgb, float factor)
            => (Clamp(((rgb >> 16) & 255) * factor) << 16) | (Clamp(((rgb >> 8) & 255) * factor) << 8) | Clamp((rgb & 255) * factor);

        /// <summary>The eye's brightness of a colour, 0…1.</summary>
        public static float Luma(int rgb) => (0.299f * Channel(rgb, 16)) + (0.587f * Channel(rgb, 8)) + (0.114f * Channel(rgb, 0));

        private static int Mix(int a, int b, float t)
            => (Clamp(Lerp(a >> 16, b >> 16, t)) << 16) | (Clamp(Lerp(a >> 8, b >> 8, t)) << 8) | Clamp(Lerp(a, b, t));

        private static float Lerp(int a, int b, float t) => (a & 255) + (((b & 255) - (a & 255)) * t);

        private static float Channel(int rgb, int shift) => ((rgb >> shift) & 255) / 255f;

        private static int Clamp(float value) => value <= 0f ? 0 : value >= 255f ? 255 : (int)Math.Round(value);

        private static int Distance(int a, int b)
            => Math.Max(Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255)), Math.Max(Math.Abs(((a >> 8) & 255) - ((b >> 8) & 255)), Math.Abs((a & 255) - (b & 255))));
    }
}

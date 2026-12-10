// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The five channels (#4337). Each draws from the frame counter and its data only, so two screens on one channel
    /// always agree and a test can pin what a frame shows.</summary>
    public static partial class ScreenChannelArt
    {
        private const float TwoPi = 6.2831853f;

        // ------------------------------------------------------------------------------------------------------
        // Clock: the day as a dial — the sun on its way over the top, the moon under the horizon opposite
        // ------------------------------------------------------------------------------------------------------

        private static bool DrawClock(Canvas c, ScreenChannelInput input)
        {
            float t = input.TimeOfDay;
            if (t < 0f || float.IsNaN(t))
            {
                return false;
            }

            t -= (float)Math.Floor(t);
            float daylight = Math.Max(0f, -(float)Math.Cos(t * TwoPi)); // 1 at noon, 0 from dusk to dawn
            c.Fill(0x0A0E18);
            int cx = c.W / 2, cy = c.H / 2, r = (Math.Min(c.W, c.H) / 2) - 4;

            // The dial: the sky above the horizon in the hour's colour, the ground below.
            int sky = Mix(0x101A3C, 0x5AA8E8, daylight);
            for (int y = -r; y <= r; y++)
            {
                for (int x = -r; x <= r; x++)
                {
                    if ((x * x) + (y * y) <= (r * r) + r)
                    {
                        c.Set(cx + x, cy + y, y < 0 ? sky : 0x2A3A22);
                    }
                }
            }

            c.Ring(cx, cy, r, 2, 0xC8D2E0);
            for (int hour = 0; hour < 24; hour++)
            {
                float a = hour / 24f * TwoPi;
                int len = hour % 6 == 0 ? 5 : 2;
                int x0 = cx - (int)Math.Round(Math.Sin(a) * (r - 2)), y0 = cy + (int)Math.Round(Math.Cos(a) * (r - 2));
                int x1 = cx - (int)Math.Round(Math.Sin(a) * (r - 2 - len)), y1 = cy + (int)Math.Round(Math.Cos(a) * (r - 2 - len));
                c.Line(x0, y0, x1, y1, 1, 0xC8D2E0);
            }

            // Midnight at the bottom, noon at the top, morning on the left (the sun rises in the east of a map).
            float angle = t * TwoPi;
            int sunX = cx - (int)Math.Round(Math.Sin(angle) * r * 0.62), sunY = cy + (int)Math.Round(Math.Cos(angle) * r * 0.62);
            int moonX = (2 * cx) - sunX, moonY = (2 * cy) - sunY;
            c.Line(cx, cy, sunX, sunY, 2, 0xF0E0A0);
            c.Disc(moonX, moonY, Math.Max(3, r / 7), 0xDDE3EE);
            c.Disc(moonX + Math.Max(1, r / 14), moonY - 1, Math.Max(2, r / 8), moonY < cy ? sky : 0x2A3A22); // the crescent's shadow
            c.Disc(sunX, sunY, Math.Max(4, r / 6), 0xFFD23C);
            c.Disc(cx, cy, 2, 0xF0E0A0);
            return true;
        }

        // ------------------------------------------------------------------------------------------------------
        // Weather: the symbol of the weather family, the wind as an arrow, the season and the warmth
        // ------------------------------------------------------------------------------------------------------

        private static bool DrawWeather(Canvas c, int bucket, ScreenChannelInput input)
        {
            if (!input.HasWeather)
            {
                return false;
            }

            bool night = input.TimeOfDay >= 0f && Math.Cos(input.TimeOfDay * TwoPi) > 0.2;
            string family = input.WeatherFamily ?? "calm";
            c.Gradient(family is "violent" or "wet" ? 0x1C2433 : night ? 0x0C1430 : 0x3C7CC8, family is "violent" or "wet" ? 0x3A4658 : night ? 0x1C2850 : 0x9CCAF0);
            int cx = c.W / 2, cy = (c.H * 2) / 5, s = Math.Min(c.W, c.H) / 5;
            switch (family)
            {
                case "calm":
                    if (night)
                    {
                        c.Disc(cx, cy, s, 0xDDE3EE);
                        c.Disc(cx + (s / 2), cy - (s / 3), s, 0x0C1430);
                    }
                    else
                    {
                        DrawSun(c, cx, cy, s, bucket);
                    }

                    break;
                case "windy":
                    DrawStreaks(c, cy, s, bucket);
                    break;
                case "obscuring":
                    DrawFog(c, bucket);
                    break;
                case "exotic":
                    DrawSparkles(c, bucket);
                    DrawCloud(c, cx, cy, s, 0x8C6CC8);
                    break;
                default: // cloudy, wet, violent
                    DrawCloud(c, cx, cy, s, family == "cloudy" ? 0xE8ECF2 : 0x9AA2B0);
                    if (family == "violent" && bucket % 8 < 2)
                    {
                        DrawBolt(c, cx, cy + (s / 2), s);
                    }

                    break;
            }

            if (family is "wet" or "violent" || (input.Precipitation != null && input.Precipitation != "none"))
            {
                DrawFalling(c, cy + s, bucket, input.Precipitation == "snow" || input.Precipitation == "sleet");
            }

            DrawWind(c, input.WindSpeed, input.WindDirection);
            DrawSeasonAndWarmth(c, input.Season ?? string.Empty, input.Temperature);
            return true;
        }

        private static void DrawSun(Canvas c, int cx, int cy, int s, int bucket)
        {
            float turn = (bucket % 16) / 16f * (TwoPi / 8f);
            for (int i = 0; i < 8; i++)
            {
                float a = turn + (i * TwoPi / 8f);
                c.Line(cx + (int)(Math.Cos(a) * s * 1.2), cy + (int)(Math.Sin(a) * s * 1.2),
                    cx + (int)(Math.Cos(a) * s * 1.7), cy + (int)(Math.Sin(a) * s * 1.7), 2, 0xFFD23C);
            }

            c.Disc(cx, cy, s, 0xFFD23C);
        }

        private static void DrawCloud(Canvas c, int cx, int cy, int s, int rgb)
        {
            c.Disc(cx - s, cy + (s / 3), (s * 2) / 3, rgb);
            c.Disc(cx, cy, s, rgb);
            c.Disc(cx + s, cy + (s / 3), (s * 3) / 4, rgb);
            c.Rect(cx - s, cy + (s / 3), 2 * s, (s * 2) / 3, rgb);
        }

        private static void DrawBolt(Canvas c, int x, int y, int s)
        {
            c.Line(x + (s / 3), y, x - (s / 4), y + (s / 2), 2, 0xFFF080);
            c.Line(x - (s / 4), y + (s / 2), x + (s / 4), y + (s / 2), 2, 0xFFF080);
            c.Line(x + (s / 4), y + (s / 2), x - (s / 3), y + s + (s / 3), 2, 0xFFF080);
        }

        private static void DrawFalling(Canvas c, int top, int bucket, bool snow)
        {
            int span = Math.Max(4, c.H - top);
            for (int i = 0; i < 14; i++)
            {
                int x = (int)(Hash(i, 7, 3) % (uint)c.W);
                int y = top + (int)((Hash(i, 9, 5) % (uint)span) + (bucket * (snow ? 1 : 3))) % span;
                if (snow)
                {
                    c.Rect(x, y, 2, 2, 0xF4F8FF);
                }
                else
                {
                    c.Line(x, y, x - 1, y + 3, 1, 0x7CB8F0);
                }
            }
        }

        private static void DrawStreaks(Canvas c, int cy, int s, int bucket)
        {
            for (int i = 0; i < 4; i++)
            {
                int len = (c.W / 3) + (int)(Hash(i, 1, 2) % (uint)(c.W / 4));
                int x = (((bucket * 4) + (int)(Hash(i, 3, 4) % (uint)c.W)) % (c.W + len)) - len;
                int y = cy - s + (i * s * 2 / 3);
                c.Line(x, y, x + len, y, 2, 0xF0F4FA);
            }
        }

        private static void DrawFog(Canvas c, int bucket)
        {
            for (int band = 0; band < 5; band++)
            {
                int y = (c.H / 8) + (band * c.H / 9);
                int shift = (bucket + (band * 5)) % c.W;
                for (int x = 0; x < c.W; x++)
                {
                    if (((x + shift) / 6) % 3 != 0)
                    {
                        c.Rect(x, y, 1, 3, 0xC8CED6);
                    }
                }
            }
        }

        private static void DrawSparkles(Canvas c, int bucket)
        {
            for (int i = 0; i < 12; i++)
            {
                if (Hash(i, bucket / 2, 11) % 3 == 0)
                {
                    continue;
                }

                int x = (int)(Hash(i, 1, 13) % (uint)c.W), y = (int)(Hash(i, 2, 17) % (uint)c.H);
                c.Set(x, y, 0xF0C8FF);
                c.Set(x + 1, y, 0xB070F0);
                c.Set(x, y + 1, 0xB070F0);
            }
        }

        /// <summary>The wind: an arrow bottom left, pointing where the wind blows (north up), longer the stronger it is.</summary>
        private static void DrawWind(Canvas c, float speed, float direction)
        {
            int cx = c.W / 6, cy = c.H - (c.H / 6), r = Math.Max(4, Math.Min(c.W, c.H) / 8);
            c.Disc(cx, cy, r + 2, 0x10161F);
            float len = r * (0.35f + (0.65f * Math.Max(0f, Math.Min(1f, speed))));
            int x1 = cx + (int)Math.Round(Math.Cos(direction) * len), y1 = cy - (int)Math.Round(Math.Sin(direction) * len);
            c.Line(cx, cy, x1, y1, 2, 0xE8F0F8);
            c.Disc(x1, y1, 2, 0x5CE0E8);
        }

        /// <summary>The season as a coloured leaf-dot and a thermometer bottom right (−30 °C to +50 °C).</summary>
        private static void DrawSeasonAndWarmth(Canvas c, string season, float temperature)
        {
            int seasonColour = season switch
            {
                "spring" => 0x6CD25A,
                "summer" => 0xF2C832,
                "autumn" => 0xE07A2C,
                "winter" => 0xEAF2FF,
                _ => 0x8894A4,
            };
            int x = c.W - (c.W / 6), y = c.H - (c.H / 6), r = Math.Max(3, Math.Min(c.W, c.H) / 14);
            c.Disc(x - (r * 3), y, r, seasonColour);
            int barH = Math.Max(8, c.H / 4), barX = x, barTop = y - barH + r;
            c.Rect(barX - 2, barTop, 5, barH, 0x10161F);
            float warm = Math.Max(0f, Math.Min(1f, (temperature + 30f) / 80f));
            int fill = (int)Math.Round(warm * (barH - 2));
            c.Rect(barX - 1, barTop + barH - 1 - fill, 3, fill, Mix(0x4C9CF0, 0xF04C3C, warm));
            c.Disc(barX, barTop + barH, 3, Mix(0x4C9CF0, 0xF04C3C, warm));
        }

        // ------------------------------------------------------------------------------------------------------
        // System map: the system the player is in, its bodies on their orbits (the station hologram's own layout)
        // ------------------------------------------------------------------------------------------------------

        private static bool DrawSystemMap(Canvas c, int bucket, ScreenChannelInput input)
        {
            var map = input.System;
            if (map == null)
            {
                return false;
            }

            c.Fill(0x04060C);
            for (int i = 0; i < 24; i++)
            {
                int sx = (int)(Hash(i, 21, 0) % (uint)c.W), sy = (int)(Hash(i, 22, 0) % (uint)c.H);
                c.Set(sx, sy, Hash(i, bucket / 6, 23) % 4 == 0 ? 0x5A6070 : 0xA8B0C0);
            }

            int cx = c.W / 2, cy = c.H / 2;
            float scale = (Math.Min(c.W, c.H) / 2f - 3f) / Core.HoloSystemMap.ChartHalf;
            float seconds = bucket / (float)FramesPerSecond;
            var bodies = map.Bodies;
            for (int k = 0; k < bodies.Count; k++)
            {
                if (bodies[k].Host < 0 && bodies[k].Radius > 0f)
                {
                    c.Ring(cx, cy, (int)Math.Round(bodies[k].Radius * scale), 1, 0x1C3448);
                }
            }

            c.Disc(cx, cy, Math.Max(2, (int)Math.Round(Core.HoloSystemMap.StarRadius * scale)), input.StarColour);
            for (int k = 0; k < bodies.Count; k++)
            {
                map.PositionAt(k, seconds, out float x, out float y);
                int px = cx + (int)Math.Round(x * scale), py = cy - (int)Math.Round(y * scale);
                int colour = k < input.BodyColours.Length ? input.BodyColours[k] : 0x9AB0C8;
                int r = Math.Max(1, (int)Math.Round(bodies[k].DotRadius * scale * 0.6f));
                c.Disc(px, py, r, colour);
                if (bodies[k].Active && bucket % 4 < 3)
                {
                    c.Ring(px, py, r + 3, 1, 0x5CE0E8);
                }
            }

            return true;
        }

        // ------------------------------------------------------------------------------------------------------
        // Fireplace and aquarium: two calm pictures that only move
        // ------------------------------------------------------------------------------------------------------

        private static bool DrawFireplace(Canvas c, int bucket)
        {
            c.Fill(0x2A1610);
            for (int y = 0; y < c.H; y += 6)
            {
                int offset = (y / 6) % 2 == 0 ? 0 : 6;
                for (int x = -offset; x < c.W; x += 12)
                {
                    c.Rect(x + 1, y + 1, 10, 4, 0x5A2C1C); // the bricks around the hearth
                }
            }

            int hx = c.W / 6, hw = c.W - (2 * hx), hy = c.H / 4, hh = c.H - hy - (c.H / 10);
            c.Rect(hx, hy, hw, hh, 0x0C0604);
            int floor = hy + hh;
            for (int x = hx; x < hx + hw; x++)
            {
                int col = x - hx;
                float centre = 1f - (Math.Abs(col - (hw / 2f)) / (hw / 2f));
                int flame = (int)((hh * 0.75f * centre) + (Hash(col / 2, bucket, 31) % (uint)Math.Max(1, hh / 4)));
                for (int k = 0; k < flame; k++)
                {
                    float heat = 1f - ((float)k / Math.Max(1, flame));
                    int rgb = heat > 0.7f ? 0xFFE89A : heat > 0.4f ? 0xFFA030 : 0xD8401C;
                    c.Set(x, floor - 4 - k, rgb);
                }
            }

            c.Rect(hx + (hw / 6), floor - 5, (hw * 2) / 3, 4, 0x6A3A1E); // the logs
            c.Rect(hx + (hw / 4), floor - 8, hw / 2, 3, 0x7A4626);
            return true;
        }

        private static bool DrawAquarium(Canvas c, int bucket)
        {
            c.Gradient(0x2C8CD0, 0x0C3A6C);
            int sand = c.H - Math.Max(4, c.H / 8);
            c.Rect(0, sand, c.W, c.H - sand, 0xD8C080);
            for (int w = 0; w < 4; w++)
            {
                int baseX = ((w * 2) + 1) * c.W / 8;
                int tall = c.H / 3 + (int)(Hash(w, 41, 0) % (uint)Math.Max(1, c.H / 5));
                for (int k = 0; k < tall; k++)
                {
                    int sway = (int)Math.Round(Math.Sin(((bucket + (w * 3)) * 0.35) + (k * 0.15)) * (k / (float)tall) * 3);
                    c.Rect(baseX + sway, sand - k, 2, 1, 0x2CA048);
                }
            }

            for (int f = 0; f < 3; f++)
            {
                int dirSign = f % 2 == 0 ? 1 : -1;
                int span = c.W + 20;
                int pos = (((bucket * (2 + f)) + (int)(Hash(f, 51, 0) % (uint)span)) % span) - 10;
                int x = dirSign > 0 ? pos : c.W - pos;
                int y = (c.H / 5) + (f * c.H / 5) + (int)Math.Round(Math.Sin((bucket + (f * 7)) * 0.3) * 2);
                int colour = f == 0 ? 0xF0902C : f == 1 ? 0xF0E040 : 0xE85C8C;
                c.Disc(x, y, 3, colour);
                c.Line(x - (dirSign * 4), y - 2, x - (dirSign * 4), y + 2, 2, colour);
                c.Set(x + (dirSign * 2), y - 1, 0x101010);
            }

            for (int b = 0; b < 6; b++)
            {
                int x = (int)(Hash(b, 61, 0) % (uint)c.W);
                int y = sand - 2 - ((bucket * 2 + (int)(Hash(b, 62, 0) % (uint)sand)) % Math.Max(1, sand));
                c.Ring(x, y, 1, 1, 0xC8ECFF);
            }

            return true;
        }
    }
}

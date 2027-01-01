// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>
    /// The picture of the technician's eye (#4924): a white ball with a dark pupil and a point of light, as on the mural. Asleep the iris is as white
    /// as the eye stone in the ruins; it warms from white over pink to red. The iris has alpha 0, so it is what shines
    /// (<c>_Glow</c> of <c>LitColor</c>). Painted anew while the eye warms up and never after that.
    /// </summary>
    public static class TechnicianEye
    {
        /// <summary>Texels along one side.</summary>
        public const int Size = 32;

        /// <summary>The radii of the iris and the pupil, as shares of the eye's half width.</summary>
        public const float Iris = 0.74f;

        public const float Pupil = 0.30f;

        private static readonly (float R, float G, float B) White = (232f, 230f, 222f);
        private static readonly (float R, float G, float B) Pink = (255f, 150f, 142f);
        private static readonly (float R, float G, float B) Red = (255f, 70f, 40f);

        /// <summary>The iris' colour for <paramref name="warmth"/> 0 (white) over ½ (pink) to 1 (warm red).</summary>
        public static (byte R, byte G, byte B) Colour(float warmth)
        {
            float w = Math.Max(0f, Math.Min(1f, warmth)) * 2f;
            var (a, b, t) = w < 1f ? (White, Pink, w) : (Pink, Red, w - 1f);
            return ((byte)MathF.Round(a.R + ((b.R - a.R) * t)), (byte)MathF.Round(a.G + ((b.G - a.G) * t)), (byte)MathF.Round(a.B + ((b.B - a.B) * t)));
        }

        /// <summary>The picture as raw RGBA32, bottom row first.</summary>
        public static byte[] Paint(float warmth)
        {
            var pixels = new byte[Size * Size * 4];
            var iris = Colour(warmth);
            // The pupil takes a shade of the iris, so a red eye looks warm and not pierced.
            (byte R, byte G, byte B) pupil = ((byte)(70f + (30f * warmth)), (byte)(74f - (54f * warmth)), (byte)(70f - (52f * warmth)));
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = ((x + 0.5f) / Size * 2f) - 1f, py = ((y + 0.5f) / Size * 2f) - 1f;
                    float r = MathF.Sqrt((px * px) + (py * py));
                    bool glint = Math.Abs(px - 0.17f) < 0.10f && Math.Abs(py - 0.20f) < 0.10f;
                    var (c, alpha) = glint ? (((byte)255, (byte)255, (byte)255), (byte)255)
                        : r < Pupil ? (pupil, (byte)255)
                        : r < Iris ? (iris, (byte)0)
                        : r < Iris + 0.08f ? (((byte)120, (byte)112, (byte)104), (byte)255) // the dark line around the iris of the eye stone
                        : (((byte)White.R, (byte)White.G, (byte)White.B), (byte)255);
                    int at = ((y * Size) + x) * 4;
                    pixels[at] = c.Item1;
                    pixels[at + 1] = c.Item2;
                    pixels[at + 2] = c.Item3;
                    pixels[at + 3] = alpha;
                }
            }

            return pixels;
        }
    }
}

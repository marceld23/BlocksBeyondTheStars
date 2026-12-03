// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Tumblis' look (#4153): an NPC whose <c>NetNpc.Look</c> is <see cref="LookKey"/> is one of the small friendly
    /// travellers — the server sends the mint skin, the patchwork colours and the size (about two thirds of a human); the
    /// client builds the figure without hair and with a bare lower face, gives it the big head of a child's proportions and
    /// paints its face: two very big round eyes with a highlight, a small smile and a few pale freckles, on transparent
    /// pixels so the mint skin shows through. Three variants, picked by the NPC's face seed, differ in eye colour, freckles
    /// and smile. The face is a 32 × 32 painting in the pixel-face format (<c>FacePalette</c>: one base32 palette symbol per
    /// pixel, row by row from the top, 0 = transparent). Nothing rides on the wire beyond the look id; an older client shows
    /// a plain small NPC.
    /// </summary>
    public static class TumbliLook
    {
        /// <summary>The look id the server sends.</summary>
        public const string LookKey = IncidentWire.TumbliLook;

        /// <summary>The face's edge in pixels.</summary>
        public const int FaceSize = 32;

        /// <summary>How many face variants there are.</summary>
        public const int Variants = 3;

        // Palette indices (FacePalette.Colors): near-black, charcoal, white, pink, blue, orange, purple, light grey, light yellow.
        private const int Black = 1, Charcoal = 16, White = 4, Pink = 14, Blue = 12, Amber = 9, Purple = 13, PaleGrey = 18, PaleYellow = 25;

        private static readonly int[] Irises = { Blue, Amber, Purple };
        private static readonly int[] FreckleColours = { PaleYellow, PaleGrey, PaleYellow };

        private static readonly string[] Faces = Build();

        /// <summary>True for a Tumbli's look.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>Which variant the NPC with this face seed wears (0 … <see cref="Variants"/> − 1).</summary>
        public static int VariantFor(int seed) => (int)(PixelSkins.Mix((uint)seed, 41u) % Variants);

        /// <summary>The painted face of the NPC with this face seed.</summary>
        public static string FaceFor(int seed) => Faces[VariantFor(seed)];

        /// <summary>The painted face of variant <paramref name="variant"/> (wrapped into range).</summary>
        public static string Face(int variant) => Faces[((variant % Variants) + Variants) % Variants];

        private static string[] Build()
        {
            var faces = new string[Variants];
            for (int v = 0; v < Variants; v++)
            {
                var grid = new int[FaceSize * FaceSize];
                Eye(grid, 10f, Irises[v]);
                Eye(grid, 22f, Irises[v]);
                Freckles(grid, FreckleColours[v], v == 1 ? 4 : 3);
                Smile(grid, v);
                faces[v] = Encode(grid);
            }

            return faces;
        }

        /// <summary>A big round eye centred at (<paramref name="cx"/>, 14.5): a charcoal rim, the iris, a near-black pupil a
        /// little low, a 2 × 2 highlight up left and a spark down right (the same side on both eyes — one light).</summary>
        private static void Eye(int[] grid, float cx, int iris)
        {
            const float cy = 14.5f, outer = 5.6f, rim = 4.6f, pupil = 2.4f;
            for (int y = 0; y < FaceSize; y++)
            {
                for (int x = 0; x < FaceSize; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = (float)Math.Sqrt((dx * dx) + (dy * dy));
                    if (d > outer)
                    {
                        continue;
                    }

                    float dp = (float)Math.Sqrt((dx * dx) + ((dy - 0.5f) * (dy - 0.5f)));
                    grid[(y * FaceSize) + x] = d > rim ? Charcoal : dp <= pupil ? Black : iris;
                }
            }

            int ex = (int)cx, ey = (int)cy;
            Set(grid, ex - 3, ey - 3, White);
            Set(grid, ex - 2, ey - 3, White);
            Set(grid, ex - 3, ey - 2, White);
            Set(grid, ex - 2, ey - 2, White);
            Set(grid, ex + 1, ey + 1, White);
        }

        /// <summary>Pale freckles on both cheeks under the eyes, mirrored.</summary>
        private static void Freckles(int[] grid, int colour, int count)
        {
            (int X, int Y)[] spots = { (4, 21), (6, 22), (8, 21), (5, 23) };
            for (int i = 0; i < count && i < spots.Length; i++)
            {
                Set(grid, spots[i].X, spots[i].Y, colour);
                Set(grid, FaceSize - 1 - spots[i].X, spots[i].Y, colour);
            }
        }

        /// <summary>A small smile: variant 0 a plain curve, 1 a little open one, 2 a wider curve.</summary>
        private static void Smile(int[] grid, int variant)
        {
            int wide = variant == 2 ? 1 : 0;
            if (wide == 1)
            {
                Set(grid, 11, 22, Charcoal);
                Set(grid, 20, 22, Charcoal);
            }

            Set(grid, 12, 23, Charcoal);
            Set(grid, 19, 23, Charcoal);
            for (int x = 13; x <= 18; x++)
            {
                Set(grid, x, 24, variant == 1 && x > 13 && x < 18 ? Pink : Charcoal);
            }

            if (variant == 1)
            {
                for (int x = 14; x <= 17; x++)
                {
                    Set(grid, x, 25, Charcoal);
                }
            }
        }

        private static void Set(int[] grid, int x, int y, int colour)
        {
            if (x >= 0 && x < FaceSize && y >= 0 && y < FaceSize)
            {
                grid[(y * FaceSize) + x] = colour;
            }
        }

        private static string Encode(int[] grid)
        {
            var chars = new char[grid.Length];
            for (int i = 0; i < grid.Length; i++)
            {
                chars[i] = PixelSkins.Alphabet[grid[i]];
            }

            return new string(chars);
        }
    }
}

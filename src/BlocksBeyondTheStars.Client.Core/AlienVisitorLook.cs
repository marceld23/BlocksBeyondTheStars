// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where an extra box of an alien visitor hangs on the avatar.</summary>
    public enum AlienVisitorAnchor
    {
        /// <summary>The head: its own units (the head is 1 wide, its front at z = 0.5, its top at y = 0.5).</summary>
        Head,

        /// <summary>The left hand's pivot (metres; the hand box hangs 0.06 below it).</summary>
        HandLeft,

        /// <summary>The right hand's pivot.</summary>
        HandRight,

        /// <summary>The left ankle (metres, the knee's frame: the foot box sits at y = −0.44, its front at z = 0.22).</summary>
        FootLeft,

        /// <summary>The right ankle.</summary>
        FootRight,
    }

    /// <summary>One extra box of an alien visitor: where it hangs, its centre, its size and its colour
    /// (<see cref="AlienVisitorLook.SkinColour"/> = the figure's own skin tone).</summary>
    public readonly struct AlienVisitorPart
    {
        public AlienVisitorPart(string name, AlienVisitorAnchor anchor, float x, float y, float z, float sizeX, float sizeY, float sizeZ, int rgb)
        {
            Name = name;
            Anchor = anchor;
            X = x;
            Y = y;
            Z = z;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Rgb = rgb;
        }

        public string Name { get; }

        public AlienVisitorAnchor Anchor { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float SizeX { get; }

        public float SizeY { get; }

        public float SizeZ { get; }

        /// <summary>0xRRGGBB, or <see cref="AlienVisitorLook.SkinColour"/>.</summary>
        public int Rgb { get; }
    }

    /// <summary>
    /// The looks of the two alien visitors an English class designed (#4406, #4407): an NPC whose <c>NetNpc.Look</c> is
    /// <see cref="Ml11"/> or <see cref="Zorby"/>. The server sends the size and the colours; everything else is here, as
    /// plain data the Unity side only has to put on the avatar — the painted face (32 × 32, the pixel-face format:
    /// one base32 palette symbol per pixel, row by row from the top, 0 = transparent), the body paintings
    /// (<see cref="BodyPaint"/>: 32 × 32 chunks per side face, the top row at the shoulder or the hip) and the extra boxes
    /// (antennae, head tips, fingers, toes). Both get a child's big head. Built by hand from the description of the
    /// children's worksheets — the worksheets themselves are in no file and went to no image generator.
    /// <list type="bullet">
    /// <item><b>ML11</b>, from Banana Planet: green, three dark spots on the forehead, two big black slanted eyes with a
    /// blue glint, a wide open smile, two striped antennae with a ball on top; a grey spacesuit with purple collar, cuffs,
    /// waist and ankle bands, a chest panel (a round blue button, a red and a yellow bar), white three-finger gloves and
    /// dark boots.</item>
    /// <item><b>Zorby</b>, from Zorbon: bright green all over and no clothes, a wide head with a pointed tip on each
    /// side, one short antenna with a knob, two huge round grey eyes with a white glint, two dot nostrils, a small wavy
    /// smile, three toes on each foot.</item>
    /// </list>
    /// An older client does not know the looks and shows a plain small NPC.
    /// </summary>
    public static class AlienVisitorLook
    {
        /// <summary>The look ids the server sends.</summary>
        public const string Ml11 = IncidentWire.Ml11Look;
        public const string Zorby = IncidentWire.ZorbyLook;

        /// <summary>The face's and a paint chunk's edge in pixels.</summary>
        public const int Size = 32;

        /// <summary>A part's colour that means "the figure's own skin tone" (the server's <c>SkinRgb</c>).</summary>
        public const int SkinColour = -1;

        // Palette indices (FacePalette.Colors).
        private const int Black = 1, Grey = 3, White = 4, Red = 8, Yellow = 10, Blue = 12, Purple = 13, Charcoal = 16, MidGrey = 17,
            LightGrey = 18, DarkRed = 22, LightRed = 23, DarkGreen = 26, LightGreen = 27, LightBlue = 29, DarkPurple = 30;

        private const string Alphabet = PixelSkins.Alphabet;

        private static readonly string Ml11Face = BuildMl11Face();
        private static readonly string ZorbyFace = BuildZorbyFace();
        private static readonly string[] Ml11Paint = BuildMl11Paint();
        private static readonly string[] ZorbyPaint = BuildZorbyPaint();
        private static readonly AlienVisitorPart[] Ml11Parts = BuildMl11Parts();
        private static readonly AlienVisitorPart[] ZorbyParts = BuildZorbyParts();

        /// <summary>True for a look of one of the two visitors.</summary>
        public static bool Is(string? look) => IncidentWire.IsAlienVisitorLook(look);

        /// <summary>The painted face of a visitor ("" for any other look).</summary>
        public static string FaceFor(string? look) => look == Ml11 ? Ml11Face : look == Zorby ? ZorbyFace : string.Empty;

        /// <summary>The painting of one body part (<see cref="BodyPaint"/>'s part index) of a visitor; "" = not painted.</summary>
        public static string BodyPaintFor(string? look, int part)
        {
            var paint = look == Ml11 ? Ml11Paint : look == Zorby ? ZorbyPaint : null;
            return paint is not null && part >= 0 && part < paint.Length ? paint[part] : string.Empty;
        }

        /// <summary>The extra boxes of a visitor (none for any other look).</summary>
        public static IReadOnlyList<AlienVisitorPart> PartsFor(string? look)
            => look == Ml11 ? Ml11Parts : look == Zorby ? ZorbyParts : Array.Empty<AlienVisitorPart>();

        // ------------------------------------------------------------------------------------------ ML11

        private static string BuildMl11Face()
        {
            var g = new int[Size * Size];
            Rect(g, 9, 5, 10, 6, DarkGreen); // three spots on the forehead
            Rect(g, 15, 3, 16, 4, DarkGreen);
            Rect(g, 21, 5, 22, 6, DarkGreen);
            SlantedEye(g, 9.5f, 14.5f, outerLeft: true);
            SlantedEye(g, 22.5f, 14.5f, outerLeft: false);

            // The wide open smile: a straight top with a row of teeth, a round bottom, a tongue.
            Rect(g, 9, 21, 22, 21, Charcoal);
            int[] half = { 7, 6, 5, 3 };
            for (int i = 0; i < half.Length; i++)
            {
                int y = 22 + i, x0 = 16 - half[i], x1 = 15 + half[i];
                Rect(g, x0, y, x1, y, i == 0 ? White : DarkRed);
                Set(g, x0, y, Charcoal);
                Set(g, x1, y, Charcoal);
            }

            Rect(g, 14, 24, 17, 25, LightRed);
            Rect(g, 13, 26, 18, 26, Charcoal);
            return Encode(g);
        }

        /// <summary>A big black almond eye, its outer end higher than the inner one, with a small blue glint up left.</summary>
        private static void SlantedEye(int[] g, float cx, float cy, bool outerLeft)
        {
            const float rx = 5.2f, ry = 3.1f;
            const float cos = 0.9131f; // a tilt of about 24 degrees, as constants: the painting is the same on every machine
            float sin = outerLeft ? 0.4078f : -0.4078f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float u = (dx * cos) + (dy * sin), v = (-dx * sin) + (dy * cos);
                    if (((u * u) / (rx * rx)) + ((v * v) / (ry * ry)) <= 1f)
                    {
                        g[(y * Size) + x] = Black;
                    }
                }
            }

            int ex = (int)cx, ey = (int)cy;
            Set(g, ex - 2, ey - 1, Blue);
            Set(g, ex - 1, ey - 1, Blue);
            Set(g, ex - 2, ey, LightBlue);
        }

        /// <summary>The grey suit: torso (front, left, back, right), then both arms and both legs (four faces each).</summary>
        private static string[] BuildMl11Paint()
        {
            var paint = new string[BodyPaint.PartCount];
            var torso = new List<int[]>();
            for (int side = 0; side < BodyPaint.ChunksOf(BodyPaint.Torso); side++)
            {
                var g = Filled(Grey);
                Rect(g, 0, 0, 0, 31, MidGrey); // the box's corners, a touch darker
                Rect(g, 31, 0, 31, 31, MidGrey);
                Rect(g, 0, 0, 31, 2, Purple); // the collar
                Rect(g, 0, 3, 31, 3, DarkPurple);
                Rect(g, 0, 20, 31, 22, Purple); // the waist band
                Rect(g, 0, 23, 31, 23, DarkPurple);
                if (side == 0)
                {
                    ChestPanel(g);
                }

                torso.Add(g);
            }

            var arms = new List<int[]>();
            var legs = new List<int[]>();
            for (int limb = 0; limb < 2; limb++)
            {
                for (int face = 0; face < 4; face++)
                {
                    var arm = Filled(face == 3 ? MidGrey : Grey); // the inner side, a touch darker
                    Rect(arm, 0, 21, 31, 23, Purple); // the cuff
                    Rect(arm, 0, 24, 31, 31, White); // the glove
                    Rect(arm, 10, 28, 10, 31, LightGrey); // … with three fingers
                    Rect(arm, 21, 28, 21, 31, LightGrey);
                    arms.Add(arm);

                    var leg = Filled(face == 3 ? MidGrey : Grey);
                    Rect(leg, 0, 21, 31, 23, Purple); // the ankle band
                    Rect(leg, 0, 24, 31, 30, Charcoal); // the boot
                    Rect(leg, 0, 31, 31, 31, Black);
                    legs.Add(leg);
                }
            }

            paint[BodyPaint.Torso] = Strip(torso);
            paint[BodyPaint.Arms] = Strip(arms);
            paint[BodyPaint.Legs] = Strip(legs);
            paint[BodyPaint.Helmet] = string.Empty;
            return paint;
        }

        /// <summary>The chest panel: a light plate with a round blue button, a red bar and a yellow bar.</summary>
        private static void ChestPanel(int[] g)
        {
            Rect(g, 9, 7, 22, 16, LightGrey);
            Outline(g, 9, 7, 22, 16, Charcoal);
            Disc(g, 13.5f, 11.5f, 2.6f, Blue);
            Set(g, 12, 10, LightBlue);
            Rect(g, 18, 9, 20, 10, Red);
            Rect(g, 18, 13, 20, 14, Yellow);
        }

        private static AlienVisitorPart[] BuildMl11Parts()
        {
            const int antennaDark = 0x2F6E38, antennaLight = 0x9ED678, ball = 0x6FD05E, glove = 0xF0F0EC;
            var parts = new List<AlienVisitorPart>();
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "L" : "R";
                float x = side * 0.24f;
                parts.Add(new AlienVisitorPart("AntennaLow" + tag, AlienVisitorAnchor.Head, x, 0.57f, 0f, 0.07f, 0.14f, 0.07f, antennaDark));
                parts.Add(new AlienVisitorPart("AntennaMid" + tag, AlienVisitorAnchor.Head, x, 0.71f, 0f, 0.07f, 0.14f, 0.07f, antennaLight));
                parts.Add(new AlienVisitorPart("AntennaTop" + tag, AlienVisitorAnchor.Head, x, 0.85f, 0f, 0.07f, 0.14f, 0.07f, antennaDark));
                parts.Add(new AlienVisitorPart("AntennaBall" + tag, AlienVisitorAnchor.Head, x, 0.99f, 0f, 0.17f, 0.17f, 0.17f, ball));

                // A big head, wide at the top and narrow at the chin: a slab on each temple.
                parts.Add(new AlienVisitorPart("Temple" + tag, AlienVisitorAnchor.Head, side * 0.56f, 0.2f, 0f, 0.12f, 0.5f, 0.9f, SkinColour));

                // Three fingers under each glove.
                var hand = side < 0f ? AlienVisitorAnchor.HandLeft : AlienVisitorAnchor.HandRight;
                for (int f = -1; f <= 1; f++)
                {
                    parts.Add(new AlienVisitorPart("Finger" + tag + (f + 1), hand, f * 0.07f, -0.17f, 0.02f, 0.05f, 0.08f, 0.09f, glove));
                }
            }

            return parts.ToArray();
        }

        // ------------------------------------------------------------------------------------------ Zorby

        private static string BuildZorbyFace()
        {
            var g = new int[Size * Size];
            RoundEye(g, 9.5f, 13.5f, Blue);
            RoundEye(g, 22.5f, 13.5f, Red);
            Set(g, 14, 22, DarkGreen); // two dot nostrils
            Set(g, 17, 22, DarkGreen);

            // The small wavy smile.
            int[] wave = { 0, 1, 1, 0, -1, -1, 0, 1, 1, 0 };
            for (int i = 0; i < wave.Length; i++)
            {
                Set(g, 11 + i, 26 + wave[i], Charcoal);
            }

            return Encode(g);
        }

        /// <summary>A huge round grey eye: a dark rim, a white glint up left and a small coloured mark down right.</summary>
        private static void RoundEye(int[] g, float cx, float cy, int mark)
        {
            const float outer = 6f, rim = 5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = (float)Math.Sqrt((dx * dx) + (dy * dy));
                    if (d <= outer)
                    {
                        g[(y * Size) + x] = d > rim ? Charcoal : dy > 1.5f ? MidGrey : Grey;
                    }
                }
            }

            int ex = (int)cx, ey = (int)cy;
            Rect(g, ex - 3, ey - 3, ex - 2, ey - 2, White);
            Set(g, ex - 1, ey - 3, LightGrey);
            Set(g, ex + 2, ey + 2, mark);
            Set(g, ex + 3, ey + 2, mark);
        }

        /// <summary>Zorby wears nothing: only a paler belly on the front of the torso.</summary>
        private static string[] BuildZorbyPaint()
        {
            var paint = new string[BodyPaint.PartCount];
            var torso = new List<int[]>();
            for (int side = 0; side < BodyPaint.ChunksOf(BodyPaint.Torso); side++)
            {
                var g = new int[Size * Size];
                if (side == 0)
                {
                    for (int y = 0; y < Size; y++)
                    {
                        for (int x = 0; x < Size; x++)
                        {
                            float dx = (x + 0.5f - 16f) / 8f, dy = (y + 0.5f - 15f) / 10f;
                            if ((dx * dx) + (dy * dy) <= 1f)
                            {
                                g[(y * Size) + x] = LightGreen;
                            }
                        }
                    }
                }

                torso.Add(g);
            }

            paint[BodyPaint.Torso] = Strip(torso);
            paint[BodyPaint.Arms] = string.Empty;
            paint[BodyPaint.Legs] = string.Empty;
            paint[BodyPaint.Helmet] = string.Empty;
            return paint;
        }

        private static AlienVisitorPart[] BuildZorbyParts()
        {
            const int stalk = 0x4FA82A, toe = 0x5FBF30;
            var parts = new List<AlienVisitorPart>
            {
                new AlienVisitorPart("Antenna", AlienVisitorAnchor.Head, 0f, 0.6f, 0f, 0.07f, 0.2f, 0.07f, stalk),
                new AlienVisitorPart("AntennaKnob", AlienVisitorAnchor.Head, 0f, 0.76f, 0f, 0.15f, 0.15f, 0.15f, SkinColour),
            };
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "L" : "R";

                // A wide head with a pointed tip on each side: two steps that get smaller.
                parts.Add(new AlienVisitorPart("HeadWing" + tag, AlienVisitorAnchor.Head, side * 0.58f, 0.06f, 0f, 0.16f, 0.44f, 0.7f, SkinColour));
                parts.Add(new AlienVisitorPart("HeadTip" + tag, AlienVisitorAnchor.Head, side * 0.72f, 0.08f, 0f, 0.12f, 0.2f, 0.4f, SkinColour));

                // Three toes in front of each foot.
                var foot = side < 0f ? AlienVisitorAnchor.FootLeft : AlienVisitorAnchor.FootRight;
                for (int t = -1; t <= 1; t++)
                {
                    parts.Add(new AlienVisitorPart("Toe" + tag + (t + 1), foot, t * 0.085f, -0.46f, 0.27f, 0.065f, 0.08f, 0.12f, toe));
                }
            }

            return parts.ToArray();
        }

        // ------------------------------------------------------------------------------------------ the canvas

        private static int[] Filled(int colour)
        {
            var g = new int[Size * Size];
            for (int i = 0; i < g.Length; i++)
            {
                g[i] = colour;
            }

            return g;
        }

        private static void Set(int[] g, int x, int y, int colour)
        {
            if (x >= 0 && x < Size && y >= 0 && y < Size)
            {
                g[(y * Size) + x] = colour;
            }
        }

        private static void Rect(int[] g, int x0, int y0, int x1, int y1, int colour)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Set(g, x, y, colour);
                }
            }
        }

        private static void Outline(int[] g, int x0, int y0, int x1, int y1, int colour)
        {
            Rect(g, x0, y0, x1, y0, colour);
            Rect(g, x0, y1, x1, y1, colour);
            Rect(g, x0, y0, x0, y1, colour);
            Rect(g, x1, y0, x1, y1, colour);
        }

        private static void Disc(int[] g, float cx, float cy, float r, int colour)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if ((dx * dx) + (dy * dy) <= r * r)
                    {
                        g[(y * Size) + x] = colour;
                    }
                }
            }
        }

        private static string Encode(int[] g)
        {
            var chars = new char[g.Length];
            for (int i = 0; i < g.Length; i++)
            {
                chars[i] = Alphabet[g[i]];
            }

            return new string(chars);
        }

        private static string Strip(List<int[]> chunks)
        {
            var chars = new char[chunks.Count * Size * Size];
            for (int c = 0; c < chunks.Count; c++)
            {
                for (int i = 0; i < Size * Size; i++)
                {
                    chars[(c * Size * Size) + i] = Alphabet[chunks[c][i]];
                }
            }

            return new string(chars);
        }
    }
}

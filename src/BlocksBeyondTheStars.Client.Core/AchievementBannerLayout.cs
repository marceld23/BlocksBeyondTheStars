// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the lines of the HUD's celebration banner sit (#4749), in HUD units. The banner keeps its height, because the boss
    /// bar starts right under it: with one line under the name the head and the name move up (#3082), with two — what was done
    /// and the reward — the four lines stand close, and the banner grows wider when one of the two is long. A large HUD leaves
    /// a narrow canvas: there the banner moves left until it stands inside (<see cref="PlaceFor"/>). Unity-free: the
    /// text widths come from the caller, so the game and its headless test share the rule.
    /// </summary>
    public static class AchievementBannerLayout
    {
        /// <summary>The banner's top edge, height and usual width.</summary>
        public const float Top = 64f, Height = 86f, Width = 480f;

        /// <summary>The widest banner: beyond that a line shrinks, down to <see cref="MinLineSize"/>.</summary>
        public const float MaxWidth = 640f;

        /// <summary>The banner's usual centre: the middle of the HUD's 1536 units.</summary>
        public const float CentreX = TouchLayout.HudRefW / 2f;

        /// <summary>How far left the banner may reach (the vitals end at 236), and what stays free at the canvas's right edge.</summary>
        public const float LeftEdge = 236f + TouchHudLayout.Gap, RightMargin = 10f;

        /// <summary>A touch button may reach this far into the banner's top rim, where no text stands.</summary>
        public const float TouchRim = 4f;

        /// <summary>Where the text starts (the icon is left of it), and what stays free on its right.</summary>
        public const float TextX = 92f, TextPadRight = 12f;

        /// <summary>The size of the lines under the name.</summary>
        public const float LineSize = 13f, MinLineSize = 9f;

        /// <summary>The head's and the name's text size.</summary>
        public const int HeadSize = 15, NameSize = 20;

        /// <summary>The boxes of the head, of the name and of a line under it; a text stands in the middle of its box.</summary>
        public const float HeadH = 22f, NameH = 30f, LineH = 20f;

        /// <summary>Kept free beside a measured line, so that rounding cannot make it shrink.</summary>
        public const float Slack = 4f;

        /// <summary>The top edges of the head, the name and the up to two lines under it.</summary>
        public readonly struct Rows
        {
            public Rows(float head, float name, float first, float second)
            {
                Head = head;
                Name = name;
                First = first;
                Second = second;
            }

            public float Head { get; }

            public float Name { get; }

            public float First { get; }

            public float Second { get; }
        }

        /// <summary>The rows of a banner with <paramref name="lines"/> lines under the name (0, 1 or 2).</summary>
        public static Rows RowsFor(int lines) => lines switch
        {
            <= 0 => new Rows(16f, 40f, 60f, 60f),
            1 => new Rows(8f, 30f, 60f, 60f),
            _ => new Rows(3f, 19f, 45f, 62f),
        };

        /// <summary>The width of a text line in a banner this wide.</summary>
        public static float TextWidth(float bannerWidth) => bannerWidth - TextX - TextPadRight;

        /// <summary>
        /// The banner's centre and width for lines up to <paramref name="widestLine"/> wide at <see cref="LineSize"/>. The width is
        /// the usual one, or as much more as the line needs, up to <see cref="MaxWidth"/>. The centre is the usual one, or as far
        /// left of it as the banner needs to end inside the canvas (<paramref name="canvasW"/> HUD units wide: 960 at 16:9 and a
        /// HUD size of 160 %; 0 = not known yet) and before the touch buttons along the top, which hang on the right edge.
        /// </summary>
        public static (float CentreX, float Width) PlaceFor(float widestLine, TouchReservation touch, float canvasW)
        {
            float edge = canvasW > 0f ? canvasW - RightMargin : float.PositiveInfinity;
            float right = edge;
            foreach (var control in touch.Controls)
            {
                if (control.Bottom > Top + TouchRim && control.Y < Top + Height && control.X > LeftEdge)
                {
                    right = Math.Min(right, control.X - TouchHudLayout.Gap);
                }
            }

            if (right - LeftEdge < Width)
            {
                right = edge; // no room beside the buttons: inside the canvas at least
            }

            float wanted = TextX + widestLine + Slack + TextPadRight;
            float width = Math.Max(Width, Math.Min(wanted, Math.Min(MaxWidth, right - LeftEdge)));
            return (Math.Min(CentreX, right - (width / 2f)), width);
        }
    }
}

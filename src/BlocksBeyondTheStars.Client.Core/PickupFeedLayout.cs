// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the pickup feed's rows ("+3 Iron ore") stand, in HUD units (<see cref="HudRect"/>): a column that grows upward
    /// from the hotbar's right end. By touch the thumb buttons reach into that corner — ► stands over the bar's end at 16:9
    /// (#4748) — so the column steps to the left of them, and a row that would still run into something stands above it.
    /// </summary>
    public static class PickupFeedLayout
    {
        public const int MaxRows = 4;

        public const float RowH = 26f;

        /// <summary>The column's right edge without touch, and the bottom of its first row: at the hotbar's backplate.</summary>
        public static readonly float HomeRight = HotbarLayout.Backplate.Right, Bottom = HotbarLayout.RowY - 14f;

        /// <summary>The room at a row's right end for its icon, and the gap left of its words.</summary>
        private const float IconW = 30f, WordGap = 12f;

        /// <summary>The width a usual row takes: the room the column looks for beside the buttons.</summary>
        private const float UsualW = 150f;

        /// <summary>The column's right edge: the hotbar's end, or left of the touch controls that stand in the column.</summary>
        public static float Right(TouchReservation touch)
        {
            float right = HomeRight;
            for (int guard = 0; guard < touch.Controls.Count; guard++)
            {
                var column = new HudRect(right - UsualW, Bottom - (MaxRows * RowH), UsualW, MaxRows * RowH);
                float free = right;
                for (int i = 0; i < touch.Controls.Count; i++)
                {
                    if (touch.Controls[i].Overlaps(column))
                    {
                        free = Math.Min(free, touch.Controls[i].X - TouchBarButtons.Gap);
                    }
                }

                if (free >= right)
                {
                    break;
                }

                right = free;
            }

            return right;
        }

        /// <summary>What a row with <paramref name="words"/> units of text shows, with its top at <paramref name="y"/>.</summary>
        public static HudRect Shown(float right, float words, float y)
        {
            float w = IconW + words + WordGap;
            return new HudRect(right - w, y + 3f, w, RowH - 6f);
        }

        /// <summary>The top of the row that stands on <paramref name="below"/> (the top of the row under it, or
        /// <see cref="Bottom"/>), risen above every one of <paramref name="taken"/> it would run into.</summary>
        public static float RowY(float right, float words, float below, IReadOnlyList<HudRect> taken)
        {
            float y = below - RowH;
            for (int guard = 0; guard < taken.Count; guard++)
            {
                float free = y;
                for (int i = 0; i < taken.Count; i++)
                {
                    if (taken[i].W > 0f && Shown(right, words, y).Overlaps(taken[i]))
                    {
                        free = Math.Min(free, taken[i].Y - RowH);
                    }
                }

                if (free >= y)
                {
                    break;
                }

                y = free;
            }

            return y;
        }
    }
}

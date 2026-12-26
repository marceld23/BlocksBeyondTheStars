// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The small notes under the HUD's day bar: the weather, the festival, the calendar doors that wait. Each has a row of its
    /// own (#4618): in one row "Snow · Christmas · 24 doors waiting" ran out of the panel in most languages.
    /// </summary>
    public static class ClockChips
    {
        /// <summary>The most rows the panel can grow by.</summary>
        public const int MaxRows = 3;

        /// <summary>Room for one row's text, in HUD pixels.</summary>
        public const float RowWidth = 184f;

        /// <summary>A row's text size, and the smallest one it shrinks to (only the longest festival names need it).</summary>
        public const float FontSize = 14f, MinFontSize = 8f;

        /// <summary>Room for the season beside the day bar, its text size and the smallest one it shrinks to ("wet season" is a
        /// long word in Spanish, Russian and Ukrainian).</summary>
        public const float SeasonWidth = 64f, SeasonFontSize = 12f, SeasonMinFontSize = 8f;

        /// <summary>The rows from top to bottom, without the empty ones. While doors wait and no festival is on, the
        /// calendar's name stands in the festival's place, so the note says which doors it means.</summary>
        public static IReadOnlyList<string> Rows(string? weather, string? festival, string? calendar, string? doors)
        {
            var rows = new List<string>(MaxRows);
            Add(rows, weather);
            Add(rows, string.IsNullOrEmpty(festival) && !string.IsNullOrEmpty(doors) ? calendar : festival);
            Add(rows, doors);
            return rows;
        }

        private static void Add(List<string> rows, string? text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                rows.Add(text!);
            }
        }
    }
}

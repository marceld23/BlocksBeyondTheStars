// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The calendar's note under the clock (#3316): while doors of a festival day calendar wait, a row says so ("2 doors
    /// waiting") — a friendly note, never a countdown. It stands under the festival chip; Advent comes before Christmas's own
    /// festive days, so without a festival chip the calendar's name stands above it. Like the festival chip it stays away while
    /// the player switched the festival mood off; the calendar itself is in the Character tab either way.
    /// </summary>
    public sealed partial class HudUi
    {
        /// <summary>The "doors waiting" note, empty while none waits.</summary>
        private string CalendarDoors(Localizer loc)
        {
            int waiting = Game != null ? Game.CalendarDoorsWaiting : 0;
            if (waiting <= 0 || !FestivalMood.Enabled || loc == null)
            {
                return string.Empty;
            }

            string doors = waiting == 1
                ? loc.Get("ui.calendar.chip_one")
                : loc.Get("ui.calendar.chip").Replace("{n}", waiting.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return $"<color=#ffd27a>{doors}</color>";
        }

        /// <summary>The running calendar's name, empty without one.</summary>
        private string CalendarName(Localizer loc)
        {
            var state = Game != null ? Game.ActiveCalendar : null;
            var def = state != null ? Game.Content?.FindFestivalCalendar(state.Calendar) : null;
            return def != null && loc != null ? $"<color=#ffd27a>{loc.Get(def.NameKey)}</color>" : string.Empty;
        }
    }
}

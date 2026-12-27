// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using BlocksBeyondTheStars.Client.Core;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The compass caption of a net fragment's signal (#4723): when it holds the row it shares with the Guardian core and
    /// VEGA's goal, and when it names the height. The dial is flat, and fragments lie in vaults, inside buildings and on
    /// seabeds: beside one, "Signal 3 m ▼ 16" says that it is 16 blocks below. The arrows are the flight radar's
    /// (<see cref="SpaceRadarMath.Glyph"/>). Unity-free, unit-tested headless.
    /// </summary>
    public static class FragmentCompass
    {
        /// <summary>The caption ("Signal {0} m").</summary>
        public const string CaptionKey = "ui.hud.compass_fragment";

        /// <summary>The height shows within this flat distance (blocks) …</summary>
        public const float HeightRange = 20f;

        /// <summary>… and only beyond this difference: less is the same floor.</summary>
        public const float SameLevel = 4f;

        /// <summary>The caption's state while another line holds the row.</summary>
        public static readonly (int Metres, int Height) Hidden = (-1, 0);

        /// <summary>Whether the fragment has the shared row: never against the core, against VEGA's goal when it is the nearer of
        /// the two or its height has to be told.</summary>
        public static bool TakesRow(bool haveFragment, float fragmentDistance, float rise, bool haveCore, bool haveGoal, float goalDistance)
            => haveFragment && !haveCore
               && (!haveGoal || fragmentDistance < goalDistance || Reading(fragmentDistance, rise).Height != 0);

        /// <summary>What the caption shows, in whole blocks. <paramref name="rise"/> = the fragment's height minus the player's
        /// (0 when an older server sends none); <c>Height</c> is 0 when the caption says nothing about it.</summary>
        public static (int Metres, int Height) Reading(float flatDistance, float rise)
            => ((int)Math.Round(flatDistance),
                flatDistance <= HeightRange && Math.Abs(rise) > SameLevel ? (int)Math.Round(rise) : 0);

        /// <summary>"Signal 120 m", beside one "Signal 3 m ▼ 16"; empty for <see cref="Hidden"/>.</summary>
        public static string Caption((int Metres, int Height) reading, Func<string, string> localize)
        {
            if (reading.Metres < 0)
            {
                return string.Empty;
            }

            string text = StoryMarkerText.Fill(localize(CaptionKey), reading.Metres.ToString(CultureInfo.InvariantCulture));
            return reading.Height == 0
                ? text
                : text + " " + SpaceRadarMath.Glyph(reading.Height) + " " + Math.Abs(reading.Height).ToString(CultureInfo.InvariantCulture);
        }
    }
}

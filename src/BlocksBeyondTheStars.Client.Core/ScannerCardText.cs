// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// The text of the two scanner cards in the HUD's right column (zone E): the weather reading (#4086) and the terrain scan
/// (#4087). Both used to be status toasts. The weather reading was one line of about 170 characters that ran out of the
/// toast plate on both sides; the terrain scan's list of finds was pushed away three seconds later by a second toast with
/// the oil echo. A card has room for one line per part, so nothing is cut. Unity-free, so headless tests pin it; the
/// HUD (<c>HudUi.ScannerCards.cs</c>) only lays the lines out.
/// </summary>
public static class ScannerCardText
{
    /// <summary>How long a card stays once its scanner is put away — as long as the hand scanner's card (#482).</summary>
    public const float LingerSeconds = 20f;

    /// <summary>The terrain card has at most this many rows of finds; with more kinds the last row is "+N more kinds".</summary>
    public const int KindRows = 6;

    /// <summary>A card is up while there is a reading, the player is on foot (not in the space view) and the scanner is
    /// in hand or the reading is at most <see cref="LingerSeconds"/> old.</summary>
    public static bool Shows(bool hasReading, bool spaceView, bool holdingScanner, float age)
        => hasReading && !spaceView && (holdingScanner || age <= LingerSeconds);

    // ---------------- weather reading (#4086) ----------------

    /// <summary>
    /// True once a reading has nothing left to announce: the last announced episode has begun (without any, the current
    /// one has ended). The card then closes, even with the scanner in hand — a fresh scan gives a fresh reading.
    /// </summary>
    public static bool WeatherReadingOver(WeatherForecast reading, float age)
    {
        var upcoming = reading.Upcoming;
        if (upcoming != null && upcoming.Count > 0)
        {
            return age >= upcoming[upcoming.Count - 1].StartsInSeconds;
        }

        return reading.CurrentEndsInSeconds > 0f && age >= reading.CurrentEndsInSeconds;
    }

    /// <summary>
    /// The weather card's lines, <paramref name="age"/> seconds after the reading arrived: "Now: …", one "in …: …" line per
    /// coming episode, the nearest front, and the season line. The times count down, so a card held up stays true; an
    /// episode whose time has come becomes the "Now" line. <paramref name="shownSeason"/> and <paramref name="placeKey"/>
    /// are <see cref="SeasonLook.DisplaySeason"/> and <see cref="SeasonLook.PlaceKey"/> of the player's environment.
    /// </summary>
    public static List<string> WeatherLines(WeatherForecast reading, float age, Func<string, string> text, string shownSeason, string placeKey)
    {
        string now = reading.Current;
        var later = new List<string>();
        foreach (var entry in reading.Upcoming ?? new List<WeatherForecastEntry>())
        {
            float left = entry.StartsInSeconds - age;
            if (left <= 0f)
            {
                now = entry.State; // its time has come: the latest one begun is the weather now
                continue;
            }

            later.Add(Fill(text("weather.forecast.then"), Eta(left, text), StateName(entry.State, text)));
        }

        var lines = new List<string>(later.Count + 3) { Fill(text("weather.forecast.now"), StateName(now, text)) };
        lines.AddRange(later);
        lines.Add(reading.FrontDistance >= 0f
            ? Fill(text("weather.forecast.front"), Whole(reading.FrontDistance))
            : text("weather.forecast.no_front"));
        string season = SeasonLine(reading.SeasonWetness, text, shownSeason ?? string.Empty, placeKey ?? string.Empty);
        if (season.Length > 0)
        {
            lines.Add(season);
        }

        return lines;
    }

    /// <summary>
    /// The season line (#3995, #3996): the wet or dry season of the year where the season shown is another one ("Dry
    /// season · Winter (northern hemisphere)"), and the season itself with where it holds. In the tropics the shown season
    /// IS the wet or dry season, so it is named once ("Wet season (tropics)"). Empty when there is nothing to say.
    /// </summary>
    public static string SeasonLine(float wetness, Func<string, string> text, string shownSeason, string placeKey)
    {
        var parts = new List<string>(2);
        if (shownSeason != PlanetSeasons.Wet && shownSeason != PlanetSeasons.Dry)
        {
            parts.Add(text(wetness >= 0.5f ? "weather.forecast.season_wet" : "weather.forecast.season_dry"));
        }

        if (shownSeason.Length > 0)
        {
            string season = text("ui.season." + shownSeason);
            parts.Add(placeKey.Length == 0 ? season : Fill(text("ui.season.at_place"), season, text(placeKey)));
        }

        parts.RemoveAll(string.IsNullOrEmpty);
        return string.Join(" · ", parts);
    }

    /// <summary>How long until an episode: whole minutes from 90 s on, else seconds — never "0 s" for one still coming.</summary>
    public static string Eta(float seconds, Func<string, string> text) => seconds >= 90f
        ? Fill(text("weather.forecast.minutes"), Whole(seconds / 60f))
        : Fill(text("weather.forecast.seconds"), Math.Max(1, (int)Math.Ceiling(seconds)).ToString(CultureInfo.InvariantCulture));

    private static string StateName(string state, Func<string, string> text) => text("weather." + state);

    // ---------------- terrain scan (#4087) ----------------

    /// <summary>The kinds of finds with their counts, most common first; kinds with the same count keep the order of
    /// their nearest find (the server sends the nearest finds first).</summary>
    public static List<(ushort Block, int Count)> FindsByKind(IReadOnlyList<ushort>? blocks)
    {
        var order = new List<ushort>();
        var counts = new Dictionary<ushort, int>();
        foreach (ushort block in blocks ?? Array.Empty<ushort>())
        {
            if (!counts.TryGetValue(block, out int n))
            {
                order.Add(block);
            }

            counts[block] = n + 1;
        }

        var kinds = new List<(ushort Block, int Count)>(order.Count);
        foreach (ushort block in order)
        {
            kinds.Add((block, counts[block]));
        }

        // A stable sort: List.Sort is not, so the first-seen index breaks ties.
        var index = new Dictionary<ushort, int>(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            index[order[i]] = i;
        }

        kinds.Sort((a, b) => a.Count != b.Count ? b.Count.CompareTo(a.Count) : index[a.Block].CompareTo(index[b.Block]));
        return kinds;
    }

    /// <summary>How many kinds get a row of their own: all of them up to <see cref="KindRows"/>, else one row fewer, so
    /// the "+N more kinds" row keeps the card at <see cref="KindRows"/> rows and always stands for two or more kinds.</summary>
    public static int KindsShown(int kinds) => kinds <= KindRows ? kinds : KindRows - 1;

    /// <summary>"+N more kinds" for the kinds without a row of their own; empty when every kind has one.</summary>
    public static string MoreKindsLine(int kinds, Func<string, string> text)
    {
        int more = kinds - KindsShown(kinds);
        return more > 0 ? Fill(text("ui.scan.ore.more"), more.ToString(CultureInfo.InvariantCulture)) : string.Empty;
    }

    /// <summary>The count line: "12 deposits in range", "80+ deposits in range" when the server capped the list, or
    /// "Nothing in range".</summary>
    public static string CountLine(int hits, bool capped, Func<string, string> text)
        => hits <= 0
            ? text("ui.scan.ore.nothing")
            : Fill(text("ui.scan.ore.count"), hits.ToString(CultureInfo.InvariantCulture) + (capped ? "+" : string.Empty));

    /// <summary>One row of finds: "Iron ore ×8".</summary>
    public static string KindRow(string name, int count) => name + " ×" + count.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The oil echo's line (#2372): how far off the pocket lies (<paramref name="flatDistance"/>, rounded to 10 m from 50 m
    /// on — an echo is a hint, not a survey) and how far below (<paramref name="below"/> &gt; 0) or above the player's feet;
    /// "no pocket within N m" when none answered; empty on a world without oil, where the scan says nothing about oil.
    /// The HUD passes the player's position at every refresh, so the line follows the player while the card is up.
    /// </summary>
    public static string OilLine(OreScanResult scan, float flatDistance, float below, Func<string, string> text)
    {
        if (!scan.OilEcho)
        {
            return string.Empty;
        }

        if (!scan.OilFound)
        {
            return Fill(text("ui.scan.oil_echo.none"), scan.OilEchoRange.ToString(CultureInfo.InvariantCulture));
        }

        int metres = flatDistance < 50f ? Round(flatDistance) : Round(flatDistance / 10f) * 10;
        int down = Round(below);
        string m = metres.ToString(CultureInfo.InvariantCulture);
        if (down >= 3)
        {
            return Fill(text("ui.scan.oil_echo"), m, down.ToString(CultureInfo.InvariantCulture));
        }

        return down <= -3
            ? Fill(text("ui.scan.oil_echo.above"), m, (-down).ToString(CultureInfo.InvariantCulture))
            : Fill(text("ui.scan.oil_echo.level"), m);
    }

    // ---------------- helpers ----------------

    /// <summary>Rounds like Unity's <c>Mathf.RoundToInt</c> (to even), which the toast lines used.</summary>
    private static int Round(float value) => (int)Math.Round(value);

    private static string Whole(float value) => Round(value).ToString(CultureInfo.InvariantCulture);

    /// <summary>Fills {0} and {1} of a localized pattern (a translation that drops one never throws).</summary>
    private static string Fill(string pattern, string arg0, string arg1 = "")
        => (pattern ?? string.Empty).Replace("{0}", arg0 ?? string.Empty).Replace("{1}", arg1 ?? string.Empty);
}

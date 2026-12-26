// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;
using BlocksBeyondTheStars.Client.Festivals;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Weather;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4618: the notes under the clock (weather, festival, waiting calendar doors) stay inside their panel in every language.
/// </summary>
public sealed class ClockChipsTests
{
    /// <summary>What TextMeshPro adds per character and em to a bold HUD line (see <see cref="StatusToastTextTests"/>).</summary>
    private const float BoldTrackingEm = 0.085f;

    /// <summary>The same for a line of normal weight.</summary>
    private const float TrackingEm = 0.005f;

    private readonly ITestOutputHelper _output;

    public ClockChipsTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void EveryNote_HasARowOfItsOwn_AndEmptyOnesTakeNone()
    {
        Assert.Empty(ClockChips.Rows(string.Empty, null, "Advent calendar", string.Empty));
        Assert.Equal(new[] { "Snow" }, ClockChips.Rows("Snow", string.Empty, "Advent calendar", string.Empty));
        Assert.Equal(new[] { "Snow", "Christmas", "24 doors waiting" }, ClockChips.Rows("Snow", "Christmas", "Advent calendar", "24 doors waiting"));

        // Without a festival chip the calendar's name says which doors wait.
        Assert.Equal(new[] { "Advent calendar", "1 door waiting" }, ClockChips.Rows(null, null, "Advent calendar", "1 door waiting"));
        Assert.True(ClockChips.Rows("a", "b", "c", "d").Count <= ClockChips.MaxRows);
    }

    [Fact]
    public void EveryRow_FitsThePanel_InEveryLanguage()
    {
        var content = TestContent.Shared;
        var failures = new List<string>();
        int rows = 0;
        foreach (var locale in Enum.GetValues<GameLocale>())
        {
            var loc = content.CreateLocalizer(locale);
            var texts = WeatherCatalog.AllKeys.Concat(WeatherLook.ChipPrecipitations).Select(w => WeatherLook.Glyph(w) + " " + loc.Get("weather." + w))
                .Concat(content.Festivals.Select(f => FestivalCard.Chip(content, new[] { f.Key }, loc.Get)))
                .Concat(content.FestivalCalendars.Select(c => loc.Get(c.NameKey)))
                .Append(loc.Get("ui.calendar.chip_one"))
                .Concat(content.FestivalCalendars.Select(c => loc.Get("ui.calendar.chip").Replace("{n}", c.Doors.ToString(CultureInfo.InvariantCulture))))
                .ToList();
            foreach (string text in texts)
            {
                rows++;
                float narrow = BoldWidth(text, ClockChips.MinFontSize);
                if (narrow > ClockChips.RowWidth)
                {
                    failures.Add($"{locale} | {narrow:0} px at {ClockChips.MinFontSize} | \"{text}\"");
                }
            }

            string longest = texts.OrderByDescending(t => BoldWidth(t, ClockChips.FontSize)).First();
            _output.WriteLine($"{locale}: \"{longest}\" {BoldWidth(longest, ClockChips.FontSize):0} px at {ClockChips.FontSize}");
        }

        Assert.True(rows > 500, $"only {rows} texts measured");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void TheSeason_FitsBesideTheDayBar_InEveryLanguage()
    {
        var failures = new List<string>();
        foreach (var locale in Enum.GetValues<GameLocale>())
        {
            var loc = TestContent.Shared.CreateLocalizer(locale);
            var texts = new[] { "wet", "dry" }.Select(s => loc.Get("ui.season." + s))
                .Concat(new[] { "spring", "summer", "autumn", "winter" }.SelectMany(s => new[] { "north", "south" }
                    .Select(h => loc.Get("ui.season." + s) + " · " + loc.Get("ui.season.hemi_short." + h))));
            failures.AddRange(texts.Select(t => (Text: t, Width: LineWidth(t, ClockChips.SeasonMinFontSize, TrackingEm)))
                .Where(t => t.Width > ClockChips.SeasonWidth)
                .Select(t => $"{locale} | {t.Width:0} of {ClockChips.SeasonWidth} px | \"{t.Text}\""));
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static float BoldWidth(string text, float size) => LineWidth(text, size, BoldTrackingEm);

    private static float LineWidth(string text, float size, float trackingEm)
        => text.EnumerateRunes().Sum(r => ((UiTextMeasure.Advance(r.Value) / 1000f) + trackingEm) * size);
}

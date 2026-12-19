// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>The range and the four switches of the statistics page: <paramref name="Days"/> (null = everything),
/// <paramref name="IncludeUpdates"/> (<c>updates=1</c>), <paramref name="ShortMinutes"/> (<c>short=</c>),
/// <paramref name="Weekly"/> (<c>by=week</c>: the time charts and per-period tables in Monday-to-Sunday weeks instead of
/// days) and <paramref name="Shares"/> (<c>view=share</c>: the platform chart as each period's share instead of its
/// starts).</summary>
public sealed record StartsView(int? Days, bool IncludeUpdates = false, int ShortMinutes = 0, bool Weekly = false, bool Shares = false)
{
    /// <summary>The page's query string; the switches only when not at their default.</summary>
    public string ToQuery()
        => "days=" + StartsReport.QueryOf(Days) + (IncludeUpdates ? "&updates=1" : string.Empty)
           + (ShortMinutes > 0 ? "&short=" + ShortMinutes.ToString(CultureInfo.InvariantCulture) : string.Empty)
           + (Weekly ? "&by=week" : string.Empty) + (Shares ? "&view=share" : string.Empty);
}

/// <summary>One column of the time charts and one row of the per-period tables: a single day, or a Monday-to-Sunday
/// week cut to the range — <paramref name="First"/> to <paramref name="Last"/> (both inclusive), every day of it in
/// <paramref name="Days"/>.</summary>
public sealed record StartsPeriod(string First, string Last, IReadOnlyList<string> Days)
{
    /// <summary>The day, or <c>first – last</c> for a week.</summary>
    public string Label => First == Last ? First : First + " – " + Last;
}

/// <summary>The time axis of the statistics (days or weeks) and what is counted per period on it.</summary>
public sealed partial class StartsReport
{
    /// <summary>The range and the switches the report was built for.</summary>
    public StartsView View { get; }

    /// <summary>True when the time charts and per-period tables run in weeks (<c>by=week</c>).</summary>
    public bool Weekly => View.Weekly;

    /// <summary>True when the platform chart shows each period's shares (<c>view=share</c>).</summary>
    public bool Shares => View.Shares;

    /// <summary>What one period is called on the page: <c>day</c> or <c>week</c>.</summary>
    public string PeriodWord => Weekly ? "week" : "day";

    /// <summary>The periods of the range, oldest first: one per day, or one per week with <see cref="Weekly"/>.</summary>
    public IReadOnlyList<StartsPeriod> Periods { get; }

    /// <summary>The session lengths of the range per period.</summary>
    public SessionTimeline Timeline { get; private set; } = SessionTimeline.From(Array.Empty<PlaytimeRow>(), Array.Empty<StartsPeriod>());

    /// <summary>The <c>by</c> query: <c>week</c> runs the time axis in weeks; anything else in days.</summary>
    public static bool ParseWeekly(string? query) => query == "week";

    /// <summary>The <c>view</c> query: <c>share</c> shows the platform chart as shares; anything else as starts.</summary>
    public static bool ParseShares(string? query) => query == "share";

    /// <summary>The starts of one period on one platform, after both start switches.</summary>
    public long OnPeriod(StartsPeriod period, string platform) => period.Days.Sum(d => On(d, platform));

    /// <summary>All starts of one period, after both start switches.</summary>
    public long OnPeriod(StartsPeriod period) => period.Days.Sum(OnDay);

    /// <summary>The periods of <paramref name="days"/> (consecutive, oldest first): one per day, or with
    /// <paramref name="weekly"/> one per Monday-to-Sunday week, the first and the last cut to the days given.</summary>
    public static IReadOnlyList<StartsPeriod> PeriodsOf(IReadOnlyList<string> days, bool weekly)
    {
        if (!weekly)
        {
            return days.Select(d => new StartsPeriod(d, d, new[] { d })).ToList();
        }

        var periods = new List<StartsPeriod>();
        var week = new List<string>();
        foreach (string day in days)
        {
            if (week.Count > 0 && DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek == DayOfWeek.Monday)
            {
                periods.Add(new StartsPeriod(week[0], week[^1], week));
                week = new List<string>();
            }

            week.Add(day);
        }

        if (week.Count > 0)
        {
            periods.Add(new StartsPeriod(week[0], week[^1], week));
        }

        return periods;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One key figure of the start statistics: the starts of a period and of the period before it.</summary>
public sealed record StartsFigure(string Label, long Value, long Previous, string PreviousLabel);

/// <summary>One day of the "share on the newest version" line: the newest release counted up to that day and the share
/// of the day's starts on it — null on a day without starts.</summary>
public sealed record StartsNewestShare(string Day, string Version, double? Share);

/// <summary>
/// Everything the <c>/admin/starts</c> page shows, computed once from the <see cref="StartCountStore"/> for one range:
/// the key figures, the day × platform and version × platform counts, the newest-version share per day and the facts
/// of the release-notes feed. The page and the CSV only render it.
/// </summary>
public sealed class StartsReport
{
    /// <summary>The ranges the page offers, in days; null = everything stored.</summary>
    public static readonly IReadOnlyList<int?> Ranges = new int?[] { 7, 30, 90, null };

    private const int DefaultDays = 30;

    private StartsReport(int? days, string fromDay, string toDay)
    {
        Days = days;
        FromDay = fromDay;
        ToDay = toDay;
        DayList = DaysBetween(fromDay, toDay);
    }

    /// <summary>The range in days; null = everything stored.</summary>
    public int? Days { get; }

    /// <summary>The first day of the range (inclusive).</summary>
    public string FromDay { get; }

    /// <summary>The last day of the range (inclusive) — today.</summary>
    public string ToDay { get; }

    /// <summary>Every day of the range, oldest first.</summary>
    public IReadOnlyList<string> DayList { get; }

    /// <summary>Today, yesterday, the last 7 and the last 30 days, each against the period before.</summary>
    public IReadOnlyList<StartsFigure> Figures { get; private set; } = Array.Empty<StartsFigure>();

    /// <summary>Starts per day and platform in the range.</summary>
    public IReadOnlyDictionary<(string Day, string Platform), long> ByDay { get; private set; } = new Dictionary<(string, string), long>();

    /// <summary>Starts per version and platform in the range.</summary>
    public IReadOnlyDictionary<(string Version, string Platform), long> ByVersion { get; private set; } = new Dictionary<(string, string), long>();

    /// <summary>The share of each day's starts on the newest release counted up to that day.</summary>
    public IReadOnlyList<StartsNewestShare> NewestShare { get; private set; } = Array.Empty<StartsNewestShare>();

    /// <summary>The raw rows of the range (for the CSV).</summary>
    public IReadOnlyList<StartCountRow> Rows { get; private set; } = Array.Empty<StartCountRow>();

    /// <summary>True when anything at all is stored (not only in this range).</summary>
    public bool AnyStored { get; private set; }

    /// <summary>When a release-notes file was last uploaded (unix seconds), or null.</summary>
    public long? LastPushUnix { get; private set; }

    /// <summary>The newest version the uploaded feed announces; empty without a feed.</summary>
    public string NewestFeedVersion { get; private set; } = string.Empty;

    /// <summary>All starts in the range.</summary>
    public long Total => Rows.Sum(r => r.Count);

    /// <summary>The versions of the range, newest first (<see cref="StartCountStore.Other"/> last).</summary>
    public IReadOnlyList<string> Versions => ByVersion.Keys.Select(k => k.Version).Distinct()
        .OrderByDescending(StartCountStore.VersionKey).ToList();

    /// <summary>The range of the <c>days</c> query: 7, 30, 90 or <c>all</c> (null); anything else the default 30.</summary>
    public static int? ParseDays(string? query)
    {
        if (query == "all")
        {
            return null;
        }

        return int.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out int days) && Ranges.Contains(days)
            ? days
            : DefaultDays;
    }

    /// <summary>The query value of a range (<c>7</c> … or <c>all</c>).</summary>
    public static string QueryOf(int? days) => days?.ToString(CultureInfo.InvariantCulture) ?? "all";

    /// <summary>Computes the report of <paramref name="days"/> (null = all) up to today.</summary>
    public static StartsReport Build(StartCountStore store, WhatsNewStore whatsNew, int? days)
    {
        string today = store.Today();
        string? first = store.FirstDay();
        string from = days is { } d ? Shift(today, -(d - 1)) : (first != null && string.CompareOrdinal(first, today) < 0 ? first : today);

        var report = new StartsReport(days, from, today)
        {
            Rows = store.Rows(from, today),
            AnyStored = first != null,
            LastPushUnix = whatsNew.LastPushUnix,
            NewestFeedVersion = whatsNew.NewestVersion,
        };
        report.ByDay = report.Rows.GroupBy(r => (r.Day, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
        report.ByVersion = report.Rows.GroupBy(r => (r.Version, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
        report.Figures = BuildFigures(store, today);
        report.NewestShare = BuildNewestShare(store.Rows(null, today), report.DayList);
        return report;
    }

    /// <summary>The starts of one day and platform in the range.</summary>
    public long On(string day, string platform) => ByDay.GetValueOrDefault((day, platform));

    /// <summary>All starts of one day in the range.</summary>
    public long OnDay(string day) => StartCountStore.Platforms.Sum(p => On(day, p));

    /// <summary>All starts of one platform in the range.</summary>
    public long OfPlatform(string platform) => ByDay.Where(kv => kv.Key.Platform == platform).Sum(kv => kv.Value);

    /// <summary>The day <paramref name="offset"/> days from <paramref name="day"/>.</summary>
    public static string Shift(string day, int offset)
        => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static List<string> DaysBetween(string from, string to)
    {
        var days = new List<string>();
        for (string day = from; string.CompareOrdinal(day, to) <= 0; day = Shift(day, 1))
        {
            days.Add(day);
        }

        return days;
    }

    private static List<StartsFigure> BuildFigures(StartCountStore store, string today)
    {
        long Sum(int newest, int span) => store.Total(Shift(today, -(newest + span - 1)), Shift(today, -newest));
        return new List<StartsFigure>
        {
            new("Today (so far)", Sum(0, 1), Sum(1, 1), "yesterday"),
            new("Yesterday", Sum(1, 1), Sum(2, 1), "the day before"),
            new("Last 7 days", Sum(0, 7), Sum(7, 7), "the 7 days before"),
            new("Last 30 days", Sum(0, 30), Sum(30, 30), "the 30 days before"),
        };
    }

    // Walks every stored day up to today: the newest release counted so far moves up the day its first start arrives,
    // and the day's share on it is how far the update has reached. Days of the range only are kept.
    private static List<StartsNewestShare> BuildNewestShare(IReadOnlyList<StartCountRow> allRows, IReadOnlyList<string> range)
    {
        var byDay = allRows.GroupBy(r => r.Day).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        string newest = StartCountStore.Other;
        var inRange = new HashSet<string>(range, StringComparer.Ordinal);
        var shares = new List<StartsNewestShare>();
        foreach (string day in byDay.Keys.Concat(range).Distinct(StringComparer.Ordinal).OrderBy(d => d, StringComparer.Ordinal))
        {
            var rows = byDay.GetValueOrDefault(day) ?? new List<StartCountRow>();
            foreach (var row in rows.Where(r => r.Version != StartCountStore.Other))
            {
                if (StartCountStore.VersionKey(row.Version).CompareTo(StartCountStore.VersionKey(newest)) > 0)
                {
                    newest = row.Version;
                }
            }

            if (!inRange.Contains(day))
            {
                continue;
            }

            long total = rows.Sum(r => r.Count);
            double? share = total == 0 || newest == StartCountStore.Other
                ? null
                : (double)rows.Where(r => r.Version == newest).Sum(r => r.Count) / total;
            shares.Add(new StartsNewestShare(day, newest, share));
        }

        return shares;
    }
}

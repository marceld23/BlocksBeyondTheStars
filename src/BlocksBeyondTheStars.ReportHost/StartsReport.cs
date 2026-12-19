// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One key figure of the start statistics: the starts of a period and of the period before it. With a
/// <paramref name="Note"/> the page prints the note instead of the comparison.</summary>
public sealed record StartsFigure(string Label, long Value, long Previous, string PreviousLabel, string? Note = null);

/// <summary>One day of the "share on the newest version" line: the newest release counted up to that day and the share
/// of the day's starts on it — null on a day without starts.</summary>
public sealed record StartsNewestShare(string Day, string Version, double? Share);

/// <summary>
/// Everything the <c>/admin/starts</c> page shows, computed once from the <see cref="StartCountStore"/> for one range
/// and the switches of a <see cref="StartsView"/>: the key figures, the day × platform and version × platform counts,
/// the newest-version share per day, the update restarts, the session lengths (summed and per period) and the facts of
/// the release-notes feed. The page and the CSV only render it. <see cref="IncludeUpdates"/> adds the update restarts to
/// the starts (hidden by default — one player, one start); <see cref="ShortMinutes"/> above zero subtracts the sessions
/// shorter than that from the starts of their day and platform ("starts adjusted", never below zero) — the key figures,
/// the platform chart and the platform and per-period tables follow both switches, the version table and the
/// newest-version line only the first. <see cref="Weekly"/> and <see cref="Shares"/> only change how the page draws the
/// time axis and the platform chart (<c>StartsReport.Periods.cs</c>).
/// </summary>
public sealed partial class StartsReport
{
    /// <summary>The ranges the page offers, in days; null = everything stored.</summary>
    public static readonly IReadOnlyList<int?> Ranges = new int?[] { 7, 30, 90, null };

    /// <summary>The short-session filters the page offers, in minutes; 0 = no filter.</summary>
    public static readonly IReadOnlyList<int> ShortOptions = new[] { 0, 1, 2, 5, 10 };

    private const int DefaultDays = 30;

    private StartsReport(StartsView view, string fromDay, string toDay)
    {
        View = view;
        FromDay = fromDay;
        ToDay = toDay;
        DayList = DaysBetween(fromDay, toDay);
        Periods = PeriodsOf(DayList, view.Weekly);
    }

    /// <summary>The range in days; null = everything stored.</summary>
    public int? Days => View.Days;

    /// <summary>The first day of the range (inclusive).</summary>
    public string FromDay { get; }

    /// <summary>The last day of the range (inclusive) — today.</summary>
    public string ToDay { get; }

    /// <summary>True when the update restarts are added to the start figures (<c>updates=1</c>).</summary>
    public bool IncludeUpdates => View.IncludeUpdates;

    /// <summary>Sessions shorter than this many minutes are subtracted from the starts (<c>short=</c>); 0 = no filter.</summary>
    public int ShortMinutes => View.ShortMinutes;

    /// <summary>True while the short-session filter changes the start figures.</summary>
    public bool IsAdjusted => ShortMinutes > 0;

    /// <summary>Every day of the range, oldest first.</summary>
    public IReadOnlyList<string> DayList { get; }

    /// <summary>Today, yesterday, the last 7 and the last 30 days, each against the period before, then the update
    /// restarts of the range.</summary>
    public IReadOnlyList<StartsFigure> Figures { get; private set; } = Array.Empty<StartsFigure>();

    /// <summary>Starts per day and platform in the range, after both switches.</summary>
    public IReadOnlyDictionary<(string Day, string Platform), long> ByDay { get; private set; } = new Dictionary<(string, string), long>();

    /// <summary>Starts per version and platform in the range (with the update restarts while they are included).</summary>
    public IReadOnlyDictionary<(string Version, string Platform), long> ByVersion { get; private set; } = new Dictionary<(string, string), long>();

    /// <summary>The share of each day's starts on the newest release counted up to that day.</summary>
    public IReadOnlyList<StartsNewestShare> NewestShare { get; private set; } = Array.Empty<StartsNewestShare>();

    /// <summary>The raw start rows of the range (for the CSV).</summary>
    public IReadOnlyList<StartCountRow> Rows { get; private set; } = Array.Empty<StartCountRow>();

    /// <summary>The raw update-restart rows of the range (for the CSV).</summary>
    public IReadOnlyList<StartCountRow> RestartRows { get; private set; } = Array.Empty<StartCountRow>();

    /// <summary>The raw session-length rows of the range (for the CSV).</summary>
    public IReadOnlyList<PlaytimeRow> PlaytimeRows { get; private set; } = Array.Empty<PlaytimeRow>();

    /// <summary>The session lengths of the range: distribution, total, average, median, coverage.</summary>
    public SessionLengthStats Sessions { get; private set; } = SessionLengthStats.From(Array.Empty<PlaytimeRow>(), Array.Empty<StartCountRow>());

    /// <summary>True when anything at all is stored (not only in this range).</summary>
    public bool AnyStored { get; private set; }

    /// <summary>When a release-notes file was last uploaded (unix seconds), or null.</summary>
    public long? LastPushUnix { get; private set; }

    /// <summary>The newest version the uploaded feed announces; empty without a feed.</summary>
    public string NewestFeedVersion { get; private set; } = string.Empty;

    /// <summary>All starts in the range, after both switches.</summary>
    public long Total => ByDay.Values.Sum();

    /// <summary>All update restarts in the range.</summary>
    public long UpdateRestarts => RestartRows.Sum(r => r.Count);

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

    /// <summary>The <c>updates</c> query: <c>1</c> adds the update restarts to the starts; anything else hides them.</summary>
    public static bool ParseUpdates(string? query) => query == "1";

    /// <summary>The <c>short</c> query: one of <see cref="ShortOptions"/>; anything else 0 (no filter).</summary>
    public static int ParseShort(string? query)
        => int.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) && ShortOptions.Contains(minutes)
            ? minutes
            : 0;

    /// <summary>The query value of a range (<c>7</c> … or <c>all</c>).</summary>
    public static string QueryOf(int? days) => days?.ToString(CultureInfo.InvariantCulture) ?? "all";

    /// <summary>The page's query string for a range and the two start switches; the switches only when not at their
    /// default (the time-axis and platform-chart switches stay at theirs — see <see cref="StartsView.ToQuery"/>).</summary>
    public static string QueryOf(int? days, bool includeUpdates, int shortMinutes)
        => new StartsView(days, includeUpdates, shortMinutes).ToQuery();

    /// <summary>Computes the report of <paramref name="days"/> (null = all) up to today.</summary>
    public static StartsReport Build(StartCountStore store, WhatsNewStore whatsNew, int? days, bool includeUpdates = false,
        int shortMinutes = 0)
        => BuildFor(store, whatsNew, new StartsView(days, includeUpdates, shortMinutes));

    /// <summary>Computes the report of <paramref name="view"/>'s range up to today.</summary>
    public static StartsReport BuildFor(StartCountStore store, WhatsNewStore whatsNew, StartsView view)
    {
        string today = store.Today();
        string? first = store.FirstDay();
        string from = view.Days is { } d
            ? Shift(today, -(d - 1))
            : (first != null && string.CompareOrdinal(first, today) < 0 ? first : today);
        int shortMinutes = view.ShortMinutes;

        var report = new StartsReport(view, from, today)
        {
            Rows = store.Rows(from, today),
            RestartRows = store.UpdateRestartRows(from, today),
            PlaytimeRows = store.PlaytimeRows(from, today),
            AnyStored = first != null,
            LastPushUnix = whatsNew.LastPushUnix,
            NewestFeedVersion = whatsNew.NewestVersion,
        };
        var counted = report.Counted(report.Rows, report.RestartRows);
        report.ByDay = Adjusted(counted, report.PlaytimeRows, shortMinutes);
        report.ByVersion = counted.GroupBy(r => (r.Version, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
        report.Figures = report.BuildFigures(store, today);
        report.NewestShare = BuildNewestShare(report.Counted(store.Rows(null, today), store.UpdateRestartRows(null, today)), report.DayList);
        report.Sessions = SessionLengthStats.From(report.PlaytimeRows, report.Rows);
        report.Timeline = SessionTimeline.From(report.PlaytimeRows, report.Periods);
        return report;
    }

    /// <summary>
    /// The starts per day and platform of <paramref name="counted"/>, less the sessions of <paramref name="sessions"/>
    /// shorter than <paramref name="shortMinutes"/> (direct and late alike, each on the day it is booked), never below
    /// zero. A day × platform without starts stays out, whatever sessions it has.
    /// </summary>
    public static Dictionary<(string Day, string Platform), long> Adjusted(IEnumerable<StartCountRow> counted,
        IEnumerable<PlaytimeRow> sessions, int shortMinutes)
    {
        var map = counted.GroupBy(r => (r.Day, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));
        if (shortMinutes <= 0)
        {
            return map;
        }

        long limit = shortMinutes * 60L;
        foreach (var group in sessions.Where(s => SessionLengthStats.IsShorterThan(s.Bucket, limit)).GroupBy(s => (s.Day, s.Platform)))
        {
            if (map.TryGetValue(group.Key, out long starts))
            {
                map[group.Key] = Math.Max(0, starts - group.Sum(s => s.Count));
            }
        }

        return map;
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

    // The rows that count as starts: the starts, plus the update restarts while they are included.
    private List<StartCountRow> Counted(IReadOnlyList<StartCountRow> starts, IReadOnlyList<StartCountRow> restarts)
        => IncludeUpdates ? starts.Concat(restarts).ToList() : starts.ToList();

    private static List<string> DaysBetween(string from, string to)
    {
        var days = new List<string>();
        for (string day = from; string.CompareOrdinal(day, to) <= 0; day = Shift(day, 1))
        {
            days.Add(day);
        }

        return days;
    }

    // The four start figures over the last sixty days (the longest window and the one before it), after both switches,
    // and the update restarts of the range.
    private List<StartsFigure> BuildFigures(StartCountStore store, string today)
    {
        string since = Shift(today, -59);
        var perDay = Adjusted(Counted(store.Rows(since, today), store.UpdateRestartRows(since, today)),
            store.PlaytimeRows(since, today), ShortMinutes);

        long Sum(int newest, int span)
        {
            string from = Shift(today, -(newest + span - 1)), to = Shift(today, -newest);
            return perDay.Where(kv => string.CompareOrdinal(kv.Key.Day, from) >= 0 && string.CompareOrdinal(kv.Key.Day, to) <= 0)
                .Sum(kv => kv.Value);
        }

        return new List<StartsFigure>
        {
            new("Today (so far)", Sum(0, 1), Sum(1, 1), "yesterday"),
            new("Yesterday", Sum(1, 1), Sum(2, 1), "the day before"),
            new("Last 7 days", Sum(0, 7), Sum(7, 7), "the 7 days before"),
            new("Last 30 days", Sum(0, 30), Sum(30, 30), "the 30 days before"),
            new("Update restarts", UpdateRestarts, 0, string.Empty,
                "in the range · " + (IncludeUpdates ? "added to the starts" : "not in the starts")),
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

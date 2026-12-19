// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The admin page of the game-start statistics (<c>/admin/starts</c>) and its CSV export. Server-rendered like every page
/// of the inbox (<see cref="ReportHostPages.Shell"/>, no script): the range picker and the four switches (update restarts,
/// short sessions, the time axis in days or weeks, the platform chart as starts or shares — plain links), the key
/// figures, the starts per period stacked by platform, the newest-version share per day, the platform and version
/// tables, the raw period × platform table, the session lengths (<c>ReportHostStartsPages.Sessions.cs</c> and
/// <c>.Timeline.cs</c>) and the facts of the release-notes feed. The charts come from <see cref="StartsCharts"/>.
/// </summary>
public static partial class ReportHostStartsPages
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Only what this page adds to the shared admin styles.
    private const string Styles = """
        <style>
         .figures { display:grid; grid-template-columns:repeat(auto-fit, minmax(12rem, 1fr)); gap:.8rem; margin:.8rem 0; }
         .figure { background:#141b33; border:1px solid #26314f; border-radius:8px; padding:.7rem 1rem; }
         .figure .label { color:#8ea0c9; font-size:.85rem; }
         .figure .value { font-size:1.7rem; font-weight:600; }
         .figure .delta { color:#8ea0c9; font-size:.85rem; }
         .range a { padding:.3rem .7rem; border:1px solid #33406a; border-radius:6px; text-decoration:none; color:#dbe4ff; background:#1d2745; }
         .range a[aria-current] { font-weight:700; border-color:#7fb4ff; }
         .chart { width:100%; height:auto; display:block; }
         .chart .hit:hover { fill:rgba(219,228,255,.06); }
         .legend { list-style:none; display:flex; flex-wrap:wrap; gap:.4rem 1rem; padding:0; margin:.2rem 0 .4rem; color:#8ea0c9; font-size:.85rem; }
         .swatch { display:inline-block; width:.75rem; height:.75rem; border-radius:3px; margin-right:.35rem; vertical-align:-1px; }
         td.num, th.num, .num { text-align:right; font-variant-numeric:tabular-nums; }
         .scroll { overflow-x:auto; }
         .bar { display:inline-flex; width:12rem; max-width:40vw; height:.7rem; background:#1d2745; border-radius:3px; overflow:hidden; vertical-align:middle; }
         .bar span { display:block; height:100%; }
        </style>
        """;

    /// <summary>The statistics page of <paramref name="report"/>.</summary>
    public static string Page(StartsReport report)
    {
        var sb = new StringBuilder(Styles);
        sb.Append("<p><a href='/admin'>&larr; back to the reports</a></p>");
        string startsWord = report.IsAdjusted ? "starts adjusted" : "starts";
        sb.Append($"<h1>Game starts <span class='sub'>{E(RangeLabel(report))} · {report.Total.ToString("N0", Inv)} {startsWord}</span></h1>");
        sb.Append("<p class='hint'>Every game start fetches the release notes and names its version and platform; that fetch is " +
                  "counted here. Stored per day (UTC) are only version, platform and the count — no address, no id, no time of day. " +
                  "Counts reach this page within a minute.</p>");
        AppendRangePicker(sb, report);
        AppendSwitches(sb, report);
        AppendFigures(sb, report);

        if (!report.AnyStored)
        {
            sb.Append("<div class='card'><p class='hint'>No starts recorded yet.</p></div>");
        }
        else if (report.Total == 0)
        {
            sb.Append("<div class='card'><p class='hint'>No starts in this range.</p></div>");
        }
        else
        {
            AppendCharts(sb, report);
            AppendPlatformTable(sb, report);
            AppendVersionTable(sb, report);
            AppendRawTable(sb, report);
        }

        if (report.AnyStored)
        {
            AppendSessions(sb, report);
        }

        AppendFooter(sb, report);
        return ReportHostPages.Shell("Game starts — Blocks Beyond the Stars", sb.ToString());
    }

    /// <summary>The header of the CSV export.</summary>
    public const string CsvHeader = "kind,day,version,platform,bucket,late,count,seconds\n";

    /// <summary>The range's raw rows as CSV, whatever the two switches say: <see cref="CsvHeader"/>, then the starts
    /// (<c>start</c>), the update restarts (<c>update_restart</c>) — both with <c>bucket</c>, <c>late</c> and
    /// <c>seconds</c> empty — and the session lengths (<c>playtime</c>: bucket 0–9, late 0/1, count, summed seconds),
    /// each oldest first. Every value is a date, a normalised version, a platform from the list or a number, so nothing
    /// needs quoting.</summary>
    public static string Csv(StartsReport report)
    {
        var sb = new StringBuilder(CsvHeader);
        AppendCountRows(sb, "start", report.Rows);
        AppendCountRows(sb, "update_restart", report.RestartRows);
        foreach (var row in report.PlaytimeRows)
        {
            sb.Append("playtime,").Append(row.Day).Append(',').Append(row.Version).Append(',').Append(row.Platform).Append(',')
              .Append(row.Bucket.ToString(Inv)).Append(',').Append(row.Late ? '1' : '0').Append(',')
              .Append(row.Count.ToString(Inv)).Append(',').Append(row.Seconds.ToString(Inv)).Append('\n');
        }

        return sb.ToString();
    }

    private static void AppendCountRows(StringBuilder sb, string kind, IReadOnlyList<StartCountRow> rows)
    {
        foreach (var row in rows)
        {
            sb.Append(kind).Append(',').Append(row.Day).Append(',').Append(row.Version).Append(',').Append(row.Platform)
              .Append(",,,").Append(row.Count.ToString(Inv)).Append(",\n");
        }
    }

    /// <summary>A change against the period before as the key figures print it.</summary>
    public static string Delta(long value, long previous)
    {
        if (previous == 0)
        {
            return value == 0 ? "no change" : "new";
        }

        double change = ((double)value - previous) / previous;
        string sign = change > 0 ? "▲ +" : change < 0 ? "▼ −" : "± ";
        return sign + Math.Abs(change * 100).ToString("0", Inv) + "%";
    }

    private static string E(string s) => ReportHostPages.E(s);

    private static string N(long n) => n.ToString("N0", Inv);

    private static string RangeLabel(StartsReport report)
        => report.Days is { } d ? $"last {d} days ({report.FromDay} – {report.ToDay})" : $"everything ({report.FromDay} – {report.ToDay})";

    private static void AppendRangePicker(StringBuilder sb, StartsReport report)
    {
        sb.Append("<nav class='filters range' aria-label='range'>");
        foreach (int? range in StartsReport.Ranges)
        {
            string label = range is { } d ? $"{d} days" : "all";
            bool current = range == report.Days;
            sb.Append(Link((report.View with { Days = range }).ToQuery(), label, current));
        }

        sb.Append($"<a href='/admin/starts.csv?days={StartsReport.QueryOf(report.Days)}'>Download CSV</a></nav>");
    }

    // The four switches as plain links that keep the range and the other switches.
    private static void AppendSwitches(StringBuilder sb, StartsReport report)
    {
        var view = report.View;
        sb.Append("<nav class='filters range' aria-label='update restarts'><span class='hint'>Update restarts:</span>");
        sb.Append(Link((view with { IncludeUpdates = false }).ToQuery(), "hidden", !report.IncludeUpdates));
        sb.Append(Link((view with { IncludeUpdates = true }).ToQuery(), "added to the starts", report.IncludeUpdates));
        sb.Append("</nav><nav class='filters range' aria-label='short sessions'><span class='hint'>Short sessions:</span>");
        foreach (int minutes in StartsReport.ShortOptions)
        {
            string label = minutes == 0 ? "counted" : $"remove under {minutes} min";
            sb.Append(Link((view with { ShortMinutes = minutes }).ToQuery(), label, minutes == report.ShortMinutes));
        }

        sb.Append("</nav><nav class='filters range' aria-label='time axis'><span class='hint'>Time axis:</span>");
        sb.Append(Link((view with { Weekly = false }).ToQuery(), "per day", !report.Weekly));
        sb.Append(Link((view with { Weekly = true }).ToQuery(), "per week", report.Weekly));
        sb.Append("</nav><nav class='filters range' aria-label='platform chart'><span class='hint'>Platform chart:</span>");
        sb.Append(Link((view with { Shares = false }).ToQuery(), "starts", !report.Shares));
        sb.Append(Link((view with { Shares = true }).ToQuery(), "share", report.Shares));
        sb.Append("</nav>");
        if (report.IsAdjusted)
        {
            sb.Append($"<p class='hint'>Starts adjusted: every session shorter than {report.ShortMinutes} min (direct and late, " +
                      "on the day it is booked) is taken off the starts of its day and platform, never below zero — in the key " +
                      "figures, the daily chart and the platform and per-day tables.</p>");
        }
    }

    private static string Link(string query, string label, bool current)
        => $"<a href='/admin/starts?{E(query)}'{(current ? " aria-current='page'" : string.Empty)}>{(current ? "✓ " : string.Empty)}{E(label)}</a>";

    private static void AppendFigures(StringBuilder sb, StartsReport report)
    {
        sb.Append("<div class='figures'>");
        foreach (var f in report.Figures)
        {
            string line = f.Note is { } note
                ? E(note)
                : $"{Delta(f.Value, f.Previous)} vs {E(f.PreviousLabel)} ({N(f.Previous)})";
            sb.Append($"<div class='figure'><div class='label'>{E(f.Label)}</div><div class='value'>{N(f.Value)}</div>" +
                      $"<div class='delta'>{line}</div></div>");
        }

        sb.Append("</div>");
    }

    private static void AppendCharts(StringBuilder sb, StartsReport report)
    {
        string per = report.PeriodWord;
        sb.Append(report.Shares
            ? $"<div class='card'><h2>Share of the starts per {per}, by platform</h2>"
            : $"<div class='card'><h2>Starts per {per}, by platform</h2>");
        sb.Append(StartsCharts.Legend());
        sb.Append(StartsCharts.StartColumns(report));
        sb.Append($"<p class='hint'>Hover a {per} for its numbers; every value is also in the table below.");
        if (report.Shares)
        {
            sb.Append(" Every column is 100% of its own starts — with few starts a day the shares jump, the weekly time axis " +
                      "evens them out.");
        }

        if (report.Weekly)
        {
            sb.Append(WeeksHint);
        }

        sb.Append("</p></div>");

        sb.Append("<div class='card'><h2>Share of the starts on the newest version</h2>");
        sb.Append("<p class='hint'>Per day, whatever the time axis: the newest release counted up to that day, and how many of " +
                  "the day's starts already run it — the line drops when a release comes out and climbs while the update " +
                  "reaches the players.</p>");
        sb.Append(StartsCharts.NewestShareLine(report));
        sb.Append("</div>");
    }

    private static void AppendPlatformTable(StringBuilder sb, StartsReport report)
    {
        long total = report.Total;
        sb.Append("<div class='card'><h2>Platforms</h2><table><tr><th>Platform</th><th class='num'>Starts</th><th class='num'>Share</th></tr>");
        foreach (string p in StartCountStore.Platforms)
        {
            long n = report.OfPlatform(p);
            sb.Append($"<tr><td>{Swatch(p)}{StartsCharts.PlatformNames[p]}</td><td class='num'>{N(n)}</td>" +
                      $"<td class='num'>{StartsCharts.Percent(total == 0 ? 0 : (double)n / total)}</td></tr>");
        }

        sb.Append($"<tr><th>Total</th><th class='num'>{N(total)}</th><th class='num'>100%</th></tr></table></div>");
    }

    private static void AppendVersionTable(StringBuilder sb, StartsReport report)
    {
        sb.Append("<div class='card'><h2>Versions</h2><div class='scroll'><table><tr><th>Version</th>");
        AppendPlatformHeaders(sb);
        foreach (string version in report.Versions)
        {
            sb.Append($"<tr><td>{E(version)}</td>");
            long sum = 0;
            foreach (string p in StartCountStore.Platforms)
            {
                long n = report.ByVersion.GetValueOrDefault((version, p));
                sum += n;
                sb.Append($"<td class='num'>{N(n)}</td>");
            }

            sb.Append($"<td class='num'>{N(sum)}</td><td class='num'>{StartsCharts.Percent((double)sum / Math.Max(1, report.Total))}</td></tr>");
        }

        sb.Append("</table></div><p class='hint'>Newest version first; <code>other</code> collects development builds and anything " +
                  "that is not a release version.</p></div>");
    }

    private static void AppendRawTable(StringBuilder sb, StartsReport report)
    {
        string head = report.Weekly ? "Week (UTC)" : "Day (UTC)";
        sb.Append($"<div class='card'><h2>Per {report.PeriodWord}</h2><div class='scroll'><table><tr><th>{head}</th>");
        AppendPlatformHeaders(sb, withShare: false);
        foreach (var period in report.Periods.Reverse())
        {
            sb.Append($"<tr><td>{period.Label}</td>");
            foreach (string p in StartCountStore.Platforms)
            {
                sb.Append($"<td class='num'>{N(report.OnPeriod(period, p))}</td>");
            }

            sb.Append($"<td class='num'>{N(report.OnPeriod(period))}</td></tr>");
        }

        sb.Append("</table></div></div>");
    }

    private static void AppendPlatformHeaders(StringBuilder sb, bool withShare = true)
    {
        foreach (string p in StartCountStore.Platforms)
        {
            sb.Append($"<th class='num'>{Swatch(p)}{StartsCharts.PlatformNames[p]}</th>");
        }

        sb.Append("<th class='num'>Total</th>");
        if (withShare)
        {
            sb.Append("<th class='num'>Share</th>");
        }

        sb.Append("</tr>");
    }

    private static string Swatch(string platform)
        => $"<span class='swatch' style='background:{StartsCharts.PlatformColours[platform]}' aria-hidden='true'></span>";

    private static void AppendFooter(StringBuilder sb, StartsReport report)
    {
        string push = report.LastPushUnix is { } unix
            ? DateTimeOffset.FromUnixTimeSeconds(unix).ToString("yyyy-MM-dd HH:mm", Inv) + " UTC"
            : "never";
        string version = report.NewestFeedVersion.Length > 0 ? report.NewestFeedVersion : "none";
        sb.Append($"<p class='hint'>Release notes: last file uploaded {E(push)} · newest version in the feed {E(version)}.</p>");
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The "Session length" section of the start statistics: four figures (sessions, total time open, average, the bucket of
/// the median), the two charts over time and the per-period table (<c>ReportHostStartsPages.Timeline.cs</c>), the ten
/// length buckets with direct and late reports apart and a bar each, and per platform the share of the starts with a
/// direct length, a late length or none.
/// </summary>
public static partial class ReportHostStartsPages
{
    /// <summary>The colour of the direct reports in the bucket bars (a validated categorical step, see
    /// <see cref="StartsCharts"/>).</summary>
    public const string DirectColour = "#338ced";

    /// <summary>The colour of the late reports in the bucket bars.</summary>
    public const string LateColour = "#d28e05";

    /// <summary>A length as the section prints it: <c>42 s</c>, <c>12 min 5 s</c>, <c>3 h 05 min</c>.</summary>
    public static string Duration(double seconds)
    {
        long s = (long)Math.Round(Math.Max(0, seconds));
        if (s < 60)
        {
            return s.ToString(Inv) + " s";
        }

        if (s < 3600)
        {
            return (s / 60).ToString(Inv) + " min" + (s % 60 > 0 ? " " + (s % 60).ToString(Inv) + " s" : string.Empty);
        }

        return (s / 3600).ToString("N0", Inv) + " h " + (s % 3600 / 60).ToString("00", Inv) + " min";
    }

    private static void AppendSessions(StringBuilder sb, StartsReport report)
    {
        var stats = report.Sessions;
        sb.Append("<div class='card'><h2>Session length</h2>");
        sb.Append("<p class='hint'>How long the game was open, from start to quit (at most 24 h). <b>Direct</b>: reported when " +
                  "the game closed, booked on the day the session started. <b>Late</b>: the report never arrived (crash, kill, " +
                  "no network, browser closed), so the game sent it with its next start — booked on the day it arrived. An " +
                  "update restart continues its session. Stored are only counts per day, version, platform and length bucket.</p>");
        if (stats.Count == 0)
        {
            sb.Append("<p class='hint'>No session lengths in this range.</p></div>");
            return;
        }

        AppendSessionFigures(sb, stats);
        AppendSessionCharts(sb, report);
        AppendBucketTable(sb, stats);
        AppendCoverageTable(sb, stats);
        AppendTimelineTable(sb, report);
        sb.Append("</div>");
    }

    private static void AppendSessionFigures(StringBuilder sb, SessionLengthStats stats)
    {
        string median = stats.MedianBucket is { } m ? StartCountStore.BucketLabels[m] : "—";
        var figures = new (string Label, string Value, string Note)[]
        {
            ("Sessions", N(stats.Count), $"{N(stats.Direct.Sum())} direct · {N(stats.Late.Sum())} late"),
            ("Total play time", Duration(stats.TotalSeconds), "the game open, all sessions"),
            ("Average", Duration(stats.AverageSeconds ?? 0), "per session"),
            ("Median (approx.)", median, "the length bucket that holds it"),
        };
        sb.Append("<div class='figures'>");
        foreach (var (label, value, note) in figures)
        {
            sb.Append($"<div class='figure'><div class='label'>{E(label)}</div><div class='value'>{E(value)}</div>" +
                      $"<div class='delta'>{E(note)}</div></div>");
        }

        sb.Append("</div>");
    }

    private static void AppendBucketTable(StringBuilder sb, SessionLengthStats stats)
    {
        long count = stats.Count;
        long max = Enumerable.Range(0, stats.Direct.Count).Max(i => stats.Direct[i] + stats.Late[i]);
        sb.Append("<h3>Distribution</h3><ul class='legend' aria-label='report kinds'>" +
                  $"<li><span class='swatch' style='background:{DirectColour}'></span>Direct</li>" +
                  $"<li><span class='swatch' style='background:{LateColour}'></span>Late</li></ul>");
        sb.Append("<div class='scroll'><table><tr><th>Length</th><th class='num'>Direct</th><th class='num'>Late</th>" +
                  "<th class='num'>Total</th><th class='num'>Share</th><th></th></tr>");
        for (int i = 0; i < stats.Direct.Count; i++)
        {
            long direct = stats.Direct[i], late = stats.Late[i], total = direct + late;
            string bar = $"<span class='bar' aria-hidden='true'><span style='width:{BarPercent(direct, max)};background:{DirectColour}'></span>" +
                         $"<span style='width:{BarPercent(late, max)};background:{LateColour}'></span></span>";
            sb.Append($"<tr><td>{E(StartCountStore.BucketLabels[i])}</td><td class='num'>{N(direct)}</td><td class='num'>{N(late)}</td>" +
                      $"<td class='num'>{N(total)}</td><td class='num'>{StartsCharts.Percent((double)total / count)}</td><td>{bar}</td></tr>");
        }

        sb.Append($"<tr><th>Total</th><th class='num'>{N(stats.Direct.Sum())}</th><th class='num'>{N(stats.Late.Sum())}</th>" +
                  $"<th class='num'>{N(count)}</th><th class='num'>100%</th><th></th></tr></table></div>");
    }

    private static void AppendCoverageTable(StringBuilder sb, SessionLengthStats stats)
    {
        sb.Append("<h3>Coverage per platform</h3><div class='scroll'><table><tr><th>Platform</th><th class='num'>Starts</th>" +
                  "<th class='num'>Direct length</th><th class='num'>Late length</th><th class='num'>None</th></tr>");
        foreach (string p in StartCountStore.Platforms)
        {
            var c = stats.Coverage[p];
            if (c.Starts == 0 && c.Direct == 0 && c.Late == 0)
            {
                continue;
            }

            sb.Append($"<tr><td>{Swatch(p)}{StartsCharts.PlatformNames[p]}</td><td class='num'>{N(c.Starts)}</td>" +
                      $"<td class='num'>{Share(c.DirectShare)}</td><td class='num'>{Share(c.LateShare)}</td>" +
                      $"<td class='num'>{Share(c.NoneShare)}</td></tr>");
        }

        sb.Append("</table></div><p class='hint'>Of each platform's starts in the range (without update restarts): how many came " +
                  "with a direct length, a late one, or none (the player switched it off, an old version, or the report is still " +
                  "waiting for the next start). Approximate — a late length is booked on the day it arrives, not on its own start.</p>");
    }

    private static string Share(double? share) => share is { } s ? StartsCharts.Percent(s) : "—";

    private static string BarPercent(long value, long max)
        => (max <= 0 ? 0 : 100.0 * value / max).ToString("0.#", Inv) + "%";
}

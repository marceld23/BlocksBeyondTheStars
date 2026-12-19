// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The session lengths over time in the "Session length" section: the sessions per period by length band, the play time
/// per period by platform (both from <see cref="StartsCharts"/>) and a table that holds every value of the two charts,
/// newest period first. A period is a day or, with the weekly time axis, a Monday-to-Sunday week.
/// </summary>
public static partial class ReportHostStartsPages
{
    private const string WeeksHint = " Weeks run Monday to Sunday (UTC); the first and the last week can be cut by the range.";

    private static void AppendSessionCharts(StringBuilder sb, StartsReport report)
    {
        string per = report.PeriodWord;
        string weeks = report.Weekly ? WeeksHint : string.Empty;
        sb.Append($"<h3>Sessions per {per}, by length</h3>");
        sb.Append(StartsCharts.Legend(StartsCharts.BandSeries, "session lengths"));
        sb.Append(StartsCharts.SessionBandColumns(report));
        sb.Append("<p class='hint'>Every session in one of four length bands, the longest at the bottom. A direct length sits " +
                  $"on the {per} its session started, a late one on the {per} it arrived.{weeks}</p>");

        sb.Append($"<h3>Play time per {per}, by platform</h3>");
        sb.Append(StartsCharts.Legend());
        sb.Append(StartsCharts.PlaytimeColumns(report));
        sb.Append($"<p class='hint'>The summed session lengths of the {per}, in hours. The browser sends a length less often than " +
                  "the desktop game (a closed tab reports late or never — see the coverage below), so its play time is " +
                  $"under-counted; one session left open counts up to 24 h and can lift a {per} on its own.{weeks}</p>");
    }

    private static void AppendTimelineTable(StringBuilder sb, StartsReport report)
    {
        var timeline = report.Timeline;
        var platforms = StartCountStore.Platforms.Where(p => timeline.PlatformSeconds(p) > 0).ToList();
        sb.Append($"<h3>Per {report.PeriodWord}</h3><div class='scroll'><table><tr><th>{(report.Weekly ? "Week (UTC)" : "Day (UTC)")}</th>" +
                  "<th class='num'>Sessions</th>");
        foreach (var band in SessionTimeline.Bands)
        {
            sb.Append($"<th class='num'><span class='swatch' style='background:{band.Colour}' aria-hidden='true'></span>{E(band.Label)}</th>");
        }

        sb.Append("<th class='num'>Average</th><th class='num'>Play time</th>");
        foreach (string p in platforms)
        {
            sb.Append($"<th class='num'>{Swatch(p)}{StartsCharts.PlatformNames[p]}</th>");
        }

        sb.Append("</tr>");
        for (int i = timeline.Periods.Count - 1; i >= 0; i--)
        {
            AppendTimelineRow(sb, timeline, i, platforms);
        }

        sb.Append("</table></div><p class='hint'>The values of the two charts above, newest first; the play time per platform " +
                  "only for the platforms with any in the range.</p>");
    }

    private static void AppendTimelineRow(StringBuilder sb, SessionTimeline timeline, int period, IReadOnlyList<string> platforms)
    {
        sb.Append($"<tr><td>{timeline.Periods[period].Label}</td><td class='num'>{N(timeline.Sessions(period))}</td>");
        for (int b = 0; b < SessionTimeline.Bands.Count; b++)
        {
            sb.Append($"<td class='num'>{N(timeline.InBand(period, b))}</td>");
        }

        string average = timeline.AverageSeconds(period) is { } avg ? Duration(avg) : "—";
        sb.Append($"<td class='num'>{E(average)}</td><td class='num'>{E(Duration(timeline.Seconds(period)))}</td>");
        foreach (string p in platforms)
        {
            sb.Append($"<td class='num'>{E(Duration(timeline.Seconds(period, p)))}</td>");
        }

        sb.Append("</tr>");
    }
}

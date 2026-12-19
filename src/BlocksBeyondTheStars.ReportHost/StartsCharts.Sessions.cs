// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The two session charts of the start statistics, both stacked columns per period over <see cref="StartsReport.Timeline"/>:
/// the sessions by length band (the ordinal blue ramp of <see cref="SessionTimeline.Bands"/>, longest at the bottom) and
/// the play time by platform (the platform colours, in hours).
/// </summary>
public static partial class StartsCharts
{
    /// <summary>The length bands as chart series, longest first (bottom of the stack).</summary>
    public static readonly IReadOnlyList<ChartSeries> BandSeries =
        SessionTimeline.Bands.Select(b => new ChartSeries(b.Label, b.Colour)).ToList();

    /// <summary>The sessions of each period of <paramref name="report"/>, stacked by length band.</summary>
    public static string SessionBandColumns(StartsReport report)
    {
        var timeline = report.Timeline;
        int n = timeline.Periods.Count;
        long max = n == 0 ? 0 : Enumerable.Range(0, n).Max(timeline.Sessions);
        string aria = $"{(report.Weekly ? "Weekly" : "Daily")} sessions by length, {n} {report.PeriodWord}s, highest {max.ToString("N0", Inv)}";
        return StackedColumns(new StackedChart(aria, FirstDays(timeline.Periods), BandSeries, (i, b) => timeline.InBand(i, b),
            v => v.ToString("N0", Inv), i => BandTooltip(timeline, i)));
    }

    /// <summary>The play time of each period of <paramref name="report"/> in hours, stacked by platform.</summary>
    public static string PlaytimeColumns(StartsReport report)
    {
        var timeline = report.Timeline;
        int n = timeline.Periods.Count;
        double max = n == 0 ? 0 : Enumerable.Range(0, n).Max(timeline.Seconds) / 3600.0;
        string aria = $"{(report.Weekly ? "Weekly" : "Daily")} play time by platform in hours, {n} {report.PeriodWord}s, highest {Hours(max)}";
        return StackedColumns(new StackedChart(aria, FirstDays(timeline.Periods), PlatformSeries,
            (i, s) => timeline.Seconds(i, StartCountStore.Platforms[s]) / 3600.0, Hours, i => PlaytimeTooltip(timeline, i)));
    }

    /// <summary>Hours as the play-time axis prints them (<c>12.5 h</c>).</summary>
    public static string Hours(double hours) => hours.ToString("0.#", Inv) + " h";

    private static string BandTooltip(SessionTimeline timeline, int period)
    {
        var sb = new StringBuilder($"{timeline.Periods[period].Label}: {timeline.Sessions(period).ToString("N0", Inv)} sessions");
        for (int b = 0; b < SessionTimeline.Bands.Count; b++)
        {
            long n = timeline.InBand(period, b);
            if (n > 0)
            {
                sb.Append($"\n{n.ToString("N0", Inv)}  {SessionTimeline.Bands[b].Label}");
            }
        }

        return sb.ToString();
    }

    private static string PlaytimeTooltip(SessionTimeline timeline, int period)
    {
        var sb = new StringBuilder($"{timeline.Periods[period].Label}: {ReportHostStartsPages.Duration(timeline.Seconds(period))} play time");
        foreach (string p in StartCountStore.Platforms)
        {
            long seconds = timeline.Seconds(period, p);
            if (seconds > 0)
            {
                sb.Append($"\n{ReportHostStartsPages.Duration(seconds)}  {PlatformNames[p]}");
            }
        }

        return sb.ToString();
    }
}

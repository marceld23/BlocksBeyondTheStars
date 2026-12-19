// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.ReportHost;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The start statistics over time (#4467) without HTTP: the periods of the time axis (days, or Monday-to-Sunday weeks cut
/// to the range), the four length bands folded from the ten stored buckets, the session timeline per period (sessions per
/// band, play time, play time per platform, average), the two view switches in the query string, the generic stacked
/// column chart (share view, escaped tooltips) and the page with the new charts, the per-period table and the switches.
/// </summary>
public sealed class StartsTimelineTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_stl_" + Guid.NewGuid().ToString("N"));

    // A Wednesday: the 7-day range 2026-12-03 … 12-09 spans the end of one week and the start of the next (12-07 = Monday).
    private DateTimeOffset _now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private StartCountStore Open() => new(Path.Combine(_root, "startcounts.db"), () => _now, Timeout.InfiniteTimeSpan);

    private WhatsNewStore Files() => new(Path.Combine(_root, "wn"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Windows can hold SQLite WAL handles briefly; temp cleanup is best-effort.
        }
    }

    // ---------------------------------------------------------------- periods and bands

    [Fact]
    public void Periods_PerDay_AreOnePerDay()
    {
        var periods = StartsReport.PeriodsOf(new[] { "2026-12-05", "2026-12-06", "2026-12-07" }, weekly: false);
        Assert.Equal(new[] { "2026-12-05", "2026-12-06", "2026-12-07" }, periods.Select(p => p.Label));
        Assert.All(periods, p => Assert.Single(p.Days));
    }

    [Fact]
    public void Periods_PerWeek_RunMondayToSunday_CutToTheRange()
    {
        var days = Enumerable.Range(0, 14).Select(i => StartsReport.Shift("2026-11-26", i)).ToList(); // Thu 11-26 … Wed 12-09
        var periods = StartsReport.PeriodsOf(days, weekly: true);

        Assert.Equal(new[] { "2026-11-26 – 2026-11-29", "2026-11-30 – 2026-12-06", "2026-12-07 – 2026-12-09" },
            periods.Select(p => p.Label));
        Assert.Equal(new[] { 4, 7, 3 }, periods.Select(p => p.Days.Count));
        Assert.Equal(days, periods.SelectMany(p => p.Days)); // every day in exactly one week
    }

    [Fact]
    public void Periods_PerWeek_OfASingleDay_IsThatDay()
        => Assert.Equal("2026-12-09", Assert.Single(StartsReport.PeriodsOf(new[] { "2026-12-09" }, weekly: true)).Label);

    [Theory]
    [InlineData(0, "<1 min")]
    [InlineData(1, "1–10 min")]
    [InlineData(3, "1–10 min")]
    [InlineData(4, "10–60 min")]
    [InlineData(6, "10–60 min")]
    [InlineData(7, ">1 h")]
    [InlineData(9, ">1 h")]
    public void Bands_FoldTheTenBuckets(int bucket, string band)
        => Assert.Equal(band, SessionTimeline.Bands[SessionTimeline.BandOf(bucket)].Label);

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void Bands_LeaveBucketsOutsideTheTen(int bucket) => Assert.Equal(-1, SessionTimeline.BandOf(bucket));

    [Fact]
    public void Bands_AreLongestFirst_AndCoverEveryBucketOnce()
    {
        Assert.Equal(new[] { ">1 h", "10–60 min", "1–10 min", "<1 min" }, SessionTimeline.Bands.Select(b => b.Label));
        Assert.Equal(Enumerable.Range(0, StartCountStore.BucketStarts.Count),
            SessionTimeline.Bands.SelectMany(b => Enumerable.Range(b.FirstBucket, b.LastBucket - b.FirstBucket + 1)).OrderBy(b => b));
    }

    // ---------------------------------------------------------------- the timeline

    [Fact]
    public void Timeline_CountsSessionsPerBand_AndPlayTimePerPlatform()
    {
        var periods = StartsReport.PeriodsOf(new[] { "2026-12-05", "2026-12-06" }, weekly: false);
        var rows = new[]
        {
            new PlaytimeRow("2026-12-05", "2026.12.5", "win", 0, false, 2, 50),
            new PlaytimeRow("2026-12-05", "2026.12.5", "win", 8, false, 1, 9000),
            new PlaytimeRow("2026-12-05", "2026.12.5", "web", 2, true, 3, 600),
            new PlaytimeRow("2026-12-06", "2026.12.5", "linux", 5, false, 1, 1000),
            new PlaytimeRow("2026-12-04", "2026.12.5", "win", 5, false, 9, 9999), // outside the periods
            new PlaytimeRow("2026-12-06", "2026.12.5", "win", 12, false, 9, 9999), // no such bucket
        };

        var timeline = SessionTimeline.From(rows, periods);
        Assert.Equal(6, timeline.Sessions(0));
        Assert.Equal(new long[] { 1, 0, 3, 2 }, Enumerable.Range(0, 4).Select(b => timeline.InBand(0, b)));
        Assert.Equal(9650, timeline.Seconds(0));
        Assert.Equal(9050, timeline.Seconds(0, "win"));
        Assert.Equal(600, timeline.Seconds(0, "web"));
        Assert.Equal(9650 / 6.0, timeline.AverageSeconds(0));
        Assert.Equal(1, timeline.Sessions(1));
        Assert.Equal(1000, timeline.Seconds(1, "linux"));
        Assert.Equal(9050, timeline.PlatformSeconds("win"));
        Assert.Equal(0, timeline.PlatformSeconds("mac"));
        Assert.True(timeline.Any);
    }

    [Fact]
    public void Timeline_WithoutSessions_HasNoAverage()
    {
        var timeline = SessionTimeline.From(Array.Empty<PlaytimeRow>(), StartsReport.PeriodsOf(new[] { "2026-12-05" }, weekly: false));
        Assert.Null(timeline.AverageSeconds(0));
        Assert.False(timeline.Any);
    }

    [Fact]
    public void Report_PerWeek_SumsTheStartsAndSessionsOfEachWeek()
    {
        using var store = Open();
        _now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero); // Saturday of the first week
        store.Record("2026.12.5", "win");
        store.RecordPlaytime("2026.12.5", "win", 4000, late: false);
        _now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero); // Tuesday of the second week
        store.Record("2026.12.5", "web");
        store.Record("2026.12.5", "win");
        store.RecordPlaytime("2026.12.5", "web", 300, late: true);
        _now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

        var report = StartsReport.BuildFor(store, Files(), new StartsView(7, Weekly: true));
        Assert.Equal(new[] { "2026-12-03 – 2026-12-06", "2026-12-07 – 2026-12-09" }, report.Periods.Select(p => p.Label));
        Assert.Equal(1, report.OnPeriod(report.Periods[0]));
        Assert.Equal(2, report.OnPeriod(report.Periods[1]));
        Assert.Equal(1, report.OnPeriod(report.Periods[1], "web"));
        Assert.Equal(4000, report.Timeline.Seconds(0, "win"));
        Assert.Equal(1, report.Timeline.InBand(1, 2)); // the 5-min browser session in the 1–10 min band
        Assert.Equal(3, report.Total); // the time axis changes no figure
    }

    // ---------------------------------------------------------------- switches

    [Fact]
    public void Query_NamesTheViewSwitches_OnlyWhenNotAtTheirDefault()
    {
        Assert.Equal("days=30", new StartsView(30).ToQuery());
        Assert.Equal("days=7&by=week&view=share", new StartsView(7, Weekly: true, Shares: true).ToQuery());
        Assert.Equal("days=all&updates=1&short=5&by=week", new StartsView(null, true, 5, Weekly: true).ToQuery());
        Assert.Equal("days=all&updates=1&short=5", StartsReport.QueryOf(null, true, 5));
    }

    [Theory]
    [InlineData("week", true)]
    [InlineData("day", false)]
    [InlineData("WEEK", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void WeeklySwitch_IsOnlyWeek(string? query, bool on) => Assert.Equal(on, StartsReport.ParseWeekly(query));

    [Theory]
    [InlineData("share", true)]
    [InlineData("starts", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ShareSwitch_IsOnlyShare(string? query, bool on) => Assert.Equal(on, StartsReport.ParseShares(query));

    // ---------------------------------------------------------------- charts and page

    [Fact]
    public void StackedColumns_InTheShareView_RunToHundredPercent_AndEscapeTheTooltips()
    {
        var series = new[] { new ChartSeries("a", "#338ced"), new ChartSeries("b", "#e76624") };
        double[][] values = { new[] { 1.0, 3.0 }, new[] { 0.0, 0.0 } };
        var chart = new StackedChart("test chart", new[] { "2026-12-08", "2026-12-09" }, series, (i, s) => values[i][s],
            v => v.ToString("0", System.Globalization.CultureInfo.InvariantCulture), i => $"period {i} <1 min & >1 h", Shares: true);

        string svg = StartsCharts.StackedColumns(chart);
        Assert.Contains(">100%</text>", svg);
        Assert.Contains("period 0 &lt;1 min &amp; &gt;1 h", svg);
        Assert.DoesNotContain("<1 min", svg);
        Assert.Equal(2, svg.Split("class='hit'").Length - 1); // a hit area for the empty period too
    }

    [Fact]
    public void Page_ShowsTheChartsOverTime_TheTable_AndTheSwitches()
    {
        using var store = Open();
        store.Record("2026.12.5", "win");
        store.Record("2026.12.5", "web");
        store.RecordPlaytime("2026.12.5", "win", 5000, late: false);
        store.RecordPlaytime("2026.12.5", "web", 30, late: true);

        string html = ReportHostStartsPages.Page(StartsReport.Build(store, Files(), 7));
        Assert.Contains("aria-label='Daily game starts by platform", html);
        Assert.Contains("aria-label='Daily sessions by length, 7 days", html);
        Assert.Contains("aria-label='Daily play time by platform in hours, 7 days", html);
        Assert.Contains("<h3>Sessions per day, by length</h3>", html);
        Assert.Contains("<h3>Per day</h3>", html);
        Assert.Contains("&gt;1 h</th>", html);
        Assert.Contains("1 h 23 min", html); // the Windows play time in the per-day table
        Assert.Contains("✓ per day", html);
        Assert.Contains("✓ starts", html);
        Assert.Contains("href='/admin/starts?days=7&amp;by=week'", html);
        Assert.Contains("href='/admin/starts?days=7&amp;view=share'", html);
        Assert.Contains("href='/admin/starts?days=30'", html);
        Assert.DoesNotContain("<script", html);

        string weekly = ReportHostStartsPages.Page(StartsReport.BuildFor(store, Files(), new StartsView(90, Weekly: true, Shares: true)));
        Assert.Contains("aria-label='Share of the weekly game starts by platform", weekly);
        Assert.Contains("aria-label='Weekly sessions by length", weekly);
        Assert.Contains("<h2>Share of the starts per week, by platform</h2>", weekly);
        Assert.Contains("Week (UTC)", weekly);
        Assert.Contains("Weeks run Monday to Sunday", weekly);
        Assert.Contains("href='/admin/starts?days=7&amp;by=week&amp;view=share'", weekly); // the range keeps both switches
        Assert.Equal(4, weekly.Split("<svg").Length - 1);
    }
}

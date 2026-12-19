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
/// The update restarts and session lengths of the start statistics without HTTP: the ten length buckets and their edges,
/// how a sent length is read and clamped, the day a direct and a late length are booked on (injected clock, across
/// midnight), that update restarts stay out of the starts, and the report built from them — the two switches of the
/// page (update restarts added, short sessions taken off and floored at zero), the coverage per platform, the median
/// bucket — plus the page section and the CSV rows.
/// </summary>
public sealed class StartCountPlaytimeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_scpt_" + Guid.NewGuid().ToString("N"));
    private DateTimeOffset _now = new(2026, 11, 29, 0, 10, 0, TimeSpan.Zero);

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

    // ---------------------------------------------------------------- buckets and parsing

    [Theory]
    [InlineData(0L, 0)]
    [InlineData(59L, 0)]
    [InlineData(60L, 1)]
    [InlineData(119L, 1)]
    [InlineData(120L, 2)]
    [InlineData(299L, 2)]
    [InlineData(300L, 3)]
    [InlineData(599L, 3)]
    [InlineData(600L, 4)]
    [InlineData(899L, 4)]
    [InlineData(900L, 5)]
    [InlineData(1799L, 5)]
    [InlineData(1800L, 6)]
    [InlineData(3599L, 6)]
    [InlineData(3600L, 7)]
    [InlineData(7199L, 7)]
    [InlineData(7200L, 8)]
    [InlineData(14399L, 8)]
    [InlineData(14400L, 9)]
    [InlineData(86400L, 9)]
    public void Bucket_FollowsTheTenRanges(long seconds, int bucket)
        => Assert.Equal(bucket, StartCountStore.BucketOf(seconds));

    [Fact]
    public void Buckets_HaveTenLabels()
    {
        Assert.Equal(10, StartCountStore.BucketStarts.Count);
        Assert.Equal(10, StartCountStore.BucketLabels.Count);
        Assert.Equal("<1 min", StartCountStore.BucketLabels[0]);
        Assert.Equal(">4 h", StartCountStore.BucketLabels[9]);
    }

    [Theory]
    [InlineData("0", 0L)]
    [InlineData("59", 59L)]
    [InlineData("86400", 86400L)]
    [InlineData("86401", 86400L)]
    [InlineData("99999999999999999999999", 86400L)] // too large for a number: still a length, clamped
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("-5", null)]
    [InlineData("+5", null)]
    [InlineData(" 5", null)]
    [InlineData("5.0", null)]
    [InlineData("1e3", null)]
    [InlineData("abc", null)]
    [InlineData("٣", null)] // an Arabic-Indic digit is not an ASCII digit
    public void Seconds_AreANonNegativeIntegerClampedToADay(string? sent, long? read)
        => Assert.Equal(read, StartCountStore.ParseSeconds(sent));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("on", true)]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("no", true)]
    [InlineData("off", false)]
    [InlineData("OFF", false)]
    [InlineData(" Off ", false)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    public void PlaytimeSwitch_IsOnUnlessOffZeroOrFalse(string? value, bool on)
        => Assert.Equal(on, ReportHostConfig.ParseDefaultOnSwitch(value));

    // ---------------------------------------------------------------- the store

    [Fact]
    public void DirectLength_IsBookedOnTheDayTheSessionStarted_AcrossMidnight()
    {
        using var store = Open(); // now: 2026-11-29 00:10 UTC
        store.RecordPlaytime("2026.11.36", "win", 600, late: false); // started 00:00:00 — today
        store.RecordPlaytime("2026.11.36", "win", 601, late: false); // started 23:59:59 the day before
        store.RecordPlaytime("2026.11.36", "win", 1200, late: true); // late: the day it arrives

        var rows = store.PlaytimeRows(null, "2026-12-31");
        Assert.Contains(new PlaytimeRow("2026-11-28", "2026.11.36", "win", 4, false, 1, 601), rows);
        Assert.Contains(new PlaytimeRow("2026-11-29", "2026.11.36", "win", 4, false, 1, 600), rows);
        Assert.Contains(new PlaytimeRow("2026-11-29", "2026.11.36", "win", 5, true, 1, 1200), rows);
        Assert.Equal(3, rows.Count);
        Assert.Equal("2026-11-28", store.FirstDay()); // a length alone is enough for the first day
        Assert.Empty(store.Rows(null, "2026-12-31")); // lengths are no starts
    }

    [Fact]
    public void Correction_MovesTheSameSession_AcrossFlushes_AndKeepsTheCount()
    {
        using var store = Open(); // now: 2026-11-29 00:10 UTC
        store.CorrectPlaytime("2026.12.19", "web", 0, 15); // the first report: a new session
        store.Flush();
        _now = _now.AddSeconds(45);
        store.CorrectPlaytime("2026.12.19", "web", 15, 60); // bucket 0 → bucket 1
        store.Flush();
        _now = _now.AddSeconds(30);
        store.CorrectPlaytime("2026.12.19", "web", 60, 90); // inside bucket 1: only the seconds grow

        var rows = store.PlaytimeRows(null, "2026-12-31");
        Assert.Equal(new[] { new PlaytimeRow("2026-11-29", "2026.12.19", "web", 1, false, 1, 90) }, rows.ToArray());
    }

    [Fact]
    public void Correction_InsideOneFlush_NetsOut()
    {
        using var store = Open();
        store.RecordPlaytime("2026.12.19", "web", 20, late: false); // another session that stays
        store.CorrectPlaytime("2026.12.19", "web", 0, 15);
        store.CorrectPlaytime("2026.12.19", "web", 15, 400);

        var rows = store.PlaytimeRows(null, "2026-12-31");
        Assert.Contains(new PlaytimeRow("2026-11-29", "2026.12.19", "web", 0, false, 1, 20), rows);
        Assert.Contains(new PlaytimeRow("2026-11-29", "2026.12.19", "web", 3, false, 1, 400), rows);
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Correction_WithoutItsFirstReport_NeverGoesBelowZero_AndLeavesNoEmptyRow()
    {
        using var store = Open();
        store.CorrectPlaytime("2026.12.19", "web", 30, 200); // bucket 0 never held it
        store.Flush();
        store.CorrectPlaytime("2026.12.19", "web", 200, 250); // inside bucket 2
        store.CorrectPlaytime("2026.12.19", "web", 70, 100); // inside bucket 1, which has no row: nothing is created

        var rows = store.PlaytimeRows(null, "2026-12-31");
        Assert.Equal(new[] { new PlaytimeRow("2026-11-29", "2026.12.19", "web", 2, false, 1, 250) }, rows.ToArray());
    }

    [Fact]
    public void Correction_ThatIsNotLonger_BooksNothing_AndItsDayIsTheStartDay()
    {
        using var store = Open(); // now: 2026-11-29 00:10 UTC
        store.CorrectPlaytime("2026.12.19", "web", 120, 120);
        store.CorrectPlaytime("2026.12.19", "web", 300, 200);
        Assert.Empty(store.PlaytimeRows(null, "2026-12-31"));

        store.CorrectPlaytime("2026.12.19", "web", 0, 700); // started 23:58:20 the day before
        store.CorrectPlaytime("2026.12.19", "web", 700, 100_000); // clamped to a day: now − 86400 is 11-28 as well
        var rows = store.PlaytimeRows(null, "2026-12-31");
        Assert.Contains(new PlaytimeRow("2026-11-28", "2026.12.19", "web", 9, false, 1, StartCountStore.MaxSessionSeconds), rows);
        Assert.DoesNotContain(rows, r => r.Bucket == 4);
    }

    [Fact]
    public void Lengths_AreClamped_Summed_AndNothingBelowOneSecondIsBooked()
    {
        using (var store = Open())
        {
            store.RecordPlaytime("2026.11.36", "web", 100_000, late: true);
            store.RecordPlaytime("2026.11.36", "web", 86_400, late: true);
            store.RecordPlaytime("2026.11.36", "web", 0, late: true);
            store.RecordPlaytime("2026.11.36", "web", -5, late: false);
            store.RecordPlaytime("2026.11.36", "web", 30, late: false);
            store.RecordPlaytime("2026.11.36", "web", 45, late: false);
            Assert.Equal(2, store.Flush());
        }

        using var reopened = Open();
        var rows = reopened.PlaytimeRows(null, "2026-11-29");
        Assert.Equal(new[]
        {
            new PlaytimeRow("2026-11-29", "2026.11.36", "web", 0, false, 2, 75),
            new PlaytimeRow("2026-11-29", "2026.11.36", "web", 9, true, 2, 172_800),
        }, rows.ToArray());
    }

    [Fact]
    public void UpdateRestarts_AreCountedApart_AndNormalised()
    {
        using var store = Open();
        store.RecordUpdateRestart("2026.11.36", "win");
        store.RecordUpdateRestart("2026.11.36", "win");
        store.RecordUpdateRestart("0.1.0-dev", "XBOX");
        store.RecordPlaytime("dev", " Linux ", 90, late: false);

        Assert.Equal(0, store.Total(null, "2026-11-29"));
        Assert.Equal(new[]
        {
            new StartCountRow("2026-11-29", "2026.11.36", "win", 2),
            new StartCountRow("2026-11-29", "other", "other", 1),
        }, store.UpdateRestartRows(null, "2026-11-29").ToArray());
        var length = Assert.Single(store.PlaytimeRows(null, "2026-11-29"));
        Assert.Equal(("other", "linux"), (length.Version, length.Platform));
    }

    // ---------------------------------------------------------------- the report

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData("true", false)]
    public void UpdatesSwitch_IsOnlyOne(string query, bool on) => Assert.Equal(on, StartsReport.ParseUpdates(query));

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    [InlineData("2", 2)]
    [InlineData("5", 5)]
    [InlineData("10", 10)]
    [InlineData("3", 0)]
    [InlineData("-1", 0)]
    [InlineData("", 0)]
    public void ShortFilter_IsOneOfTheOffered(string query, int minutes) => Assert.Equal(minutes, StartsReport.ParseShort(query));

    [Fact]
    public void Query_KeepsTheSwitches_OnlyWhenNotAtTheirDefault()
    {
        Assert.Equal("days=30", StartsReport.QueryOf(30, false, 0));
        Assert.Equal("days=all&updates=1&short=5", StartsReport.QueryOf(null, true, 5));
    }

    [Theory]
    [InlineData(0, 60L, true)]
    [InlineData(1, 60L, false)]
    [InlineData(1, 120L, true)]
    [InlineData(3, 300L, false)]
    [InlineData(3, 600L, true)]
    [InlineData(9, 86_400L, false)] // the open last bucket is never "shorter than"
    public void ShorterThan_TakesWholeBucketsOnly(int bucket, long limit, bool shorter)
        => Assert.Equal(shorter, SessionLengthStats.IsShorterThan(bucket, limit));

    [Fact]
    public void Report_HidesUpdateRestartsByDefault_AndAddsThemOnRequest()
    {
        using var store = Open();
        store.Record("2026.11.36", "win");
        store.Record("2026.11.36", "win");
        store.Record("2026.11.36", "win");
        store.RecordUpdateRestart("2026.11.36", "win");
        store.RecordUpdateRestart("2026.11.36", "win");

        var hidden = StartsReport.Build(store, Files(), 7);
        Assert.Equal(3, hidden.Total);
        Assert.Equal(2, hidden.UpdateRestarts);
        Assert.Equal(3, hidden.Figures.Single(f => f.Label == "Today (so far)").Value);
        var restarts = hidden.Figures.Single(f => f.Label == "Update restarts");
        Assert.Equal(2, restarts.Value);
        Assert.Equal("in the range · not in the starts", restarts.Note);

        var added = StartsReport.Build(store, Files(), 7, includeUpdates: true);
        Assert.Equal(5, added.Total);
        Assert.Equal(5, added.On("2026-11-29", "win"));
        Assert.Equal(5, added.Figures.Single(f => f.Label == "Today (so far)").Value);
        Assert.Equal(5, added.ByVersion[("2026.11.36", "win")]);
        Assert.Equal("in the range · added to the starts", added.Figures.Single(f => f.Label == "Update restarts").Note);
    }

    [Fact]
    public void Adjusted_TakesShortSessionsOffTheirDayAndPlatform_NeverBelowZero()
    {
        var starts = new[]
        {
            new StartCountRow("2026-11-29", "2026.11.36", "win", 2),
            new StartCountRow("2026-11-29", "2026.11.36", "linux", 4),
        };
        var sessions = new[]
        {
            new PlaytimeRow("2026-11-29", "2026.11.36", "win", 0, false, 2, 40),
            new PlaytimeRow("2026-11-29", "2026.11.36", "win", 0, true, 1, 20), // late ones count too
            new PlaytimeRow("2026-11-29", "2026.11.36", "linux", 2, false, 1, 150),
            new PlaytimeRow("2026-11-29", "2026.11.36", "mac", 0, false, 3, 30), // no starts on that platform
            new PlaytimeRow("2026-11-28", "2026.11.36", "linux", 0, false, 1, 10), // another day
        };

        Assert.Equal(2, StartsReport.Adjusted(starts, sessions, 0)[("2026-11-29", "win")]);
        var oneMinute = StartsReport.Adjusted(starts, sessions, 1);
        Assert.Equal(0, oneMinute[("2026-11-29", "win")]); // 2 − 3, floored
        Assert.Equal(4, oneMinute[("2026-11-29", "linux")]);
        Assert.False(oneMinute.ContainsKey(("2026-11-29", "mac")));
        Assert.Equal(4, StartsReport.Adjusted(starts, sessions, 2)[("2026-11-29", "linux")]); // 150 s is not under 2 min
        Assert.Equal(3, StartsReport.Adjusted(starts, sessions, 5)[("2026-11-29", "linux")]);
    }

    [Fact]
    public void Report_WithTheShortFilter_AdjustsTheFiguresAndTheDays()
    {
        using var store = Open();
        for (int i = 0; i < 4; i++)
        {
            store.Record("2026.11.36", "win");
        }

        store.RecordPlaytime("2026.11.36", "win", 20, late: false); // a screenshot run
        store.RecordPlaytime("2026.11.36", "win", 3000, late: false);
        store.RecordUpdateRestart("2026.11.36", "win");

        var report = StartsReport.Build(store, Files(), 7, includeUpdates: true, shortMinutes: 1);
        Assert.True(report.IsAdjusted);
        Assert.Equal(4, report.Total); // 4 + 1 restart − 1 short session
        Assert.Equal(4, report.OnDay("2026-11-29"));
        Assert.Equal(4, report.Figures.Single(f => f.Label == "Today (so far)").Value);
        Assert.Equal(5, report.ByVersion[("2026.11.36", "win")]); // the version table is not adjusted
        Assert.Equal(4, StartsReport.Build(store, Files(), 7).Total);
    }

    [Fact]
    public void Sessions_HaveTotalAverageMedianAndCoverage()
    {
        using var store = Open();
        for (int i = 0; i < 10; i++)
        {
            store.Record("2026.11.36", "win");
        }

        store.Record("2026.11.36", "web");
        store.Record("2026.11.36", "web");
        store.RecordUpdateRestart("2026.11.36", "win"); // not a start of its own for the coverage
        foreach (long seconds in new long[] { 30, 90, 400, 400, 700, 4000 })
        {
            store.RecordPlaytime("2026.11.36", "win", seconds, late: false);
        }

        store.RecordPlaytime("2026.11.36", "win", 100, late: true);
        store.RecordPlaytime("2026.11.36", "win", 200, late: true);
        store.RecordPlaytime("2026.11.36", "web", 50, late: false);
        store.RecordPlaytime("2026.11.36", "web", 60, late: false);
        store.RecordPlaytime("2026.11.36", "web", 70, late: true);

        var stats = StartsReport.Build(store, Files(), 7).Sessions;
        Assert.Equal(11, stats.Count);
        Assert.Equal(30 + 90 + 400 + 400 + 700 + 4000 + 100 + 200 + 50 + 60 + 70, stats.TotalSeconds);
        Assert.Equal(stats.TotalSeconds / 11.0, stats.AverageSeconds);
        Assert.Equal(new long[] { 2, 2, 0, 2, 1, 0, 0, 1, 0, 0 }, stats.Direct.ToArray());
        Assert.Equal(new long[] { 0, 2, 1, 0, 0, 0, 0, 0, 0, 0 }, stats.Late.ToArray());
        Assert.Equal(1, stats.MedianBucket); // per bucket 2, 4, 1, …: the 6th of 11 sessions is in bucket 1

        var win = stats.Coverage["win"];
        Assert.Equal((10L, 6L, 2L), (win.Starts, win.Direct, win.Late));
        Assert.Equal(0.6, win.DirectShare!.Value, 6);
        Assert.Equal(0.2, win.LateShare!.Value, 6);
        Assert.Equal(0.2, win.NoneShare!.Value, 6);

        var web = stats.Coverage["web"]; // more lengths than starts: capped, adding up to one
        Assert.Equal(1.0, web.DirectShare);
        Assert.Equal(0.0, web.LateShare);
        Assert.Equal(0.0, web.NoneShare);
        Assert.Null(stats.Coverage["mac"].DirectShare);
    }

    [Theory]
    [InlineData(new long[] { 0, 0, 3, 0 }, 2)]
    [InlineData(new long[] { 1, 1 }, 0)] // an even count: the lower median
    [InlineData(new long[] { 1, 0, 0, 2 }, 3)]
    [InlineData(new long[] { 2, 1, 1, 2 }, 1)]
    public void Median_IsTheBucketHoldingIt(long[] perBucket, int bucket)
        => Assert.Equal(bucket, SessionLengthStats.MedianBucketOf(perBucket));

    [Fact]
    public void Median_IsNullWithoutSessions() => Assert.Null(SessionLengthStats.MedianBucketOf(new long[10]));

    [Theory]
    [InlineData(42.0, "42 s")]
    [InlineData(60.0, "1 min")]
    [InlineData(125.0, "2 min 5 s")]
    [InlineData(3600.0, "1 h 00 min")]
    [InlineData(259_260.0, "72 h 01 min")]
    public void Duration_IsPrintedReadably(double seconds, string text)
        => Assert.Equal(text, ReportHostStartsPages.Duration(seconds));

    // ---------------------------------------------------------------- page and CSV

    [Fact]
    public void Page_ShowsTheSwitches_TheRestartFigure_AndTheSessionSection()
    {
        using var store = Open();
        store.Record("2026.11.36", "win");
        string without = ReportHostStartsPages.Page(StartsReport.Build(store, Files(), 7));
        Assert.Contains("No session lengths in this range.", without);
        Assert.Contains("href='/admin/starts?days=7&amp;updates=1'", without);
        Assert.Contains("href='/admin/starts?days=7&amp;short=5'", without);
        Assert.Contains("Update restarts", without);

        store.RecordUpdateRestart("2026.11.36", "win");
        store.RecordPlaytime("2026.11.36", "win", 20, late: false);
        store.RecordPlaytime("2026.11.36", "win", 700, late: true);
        string html = ReportHostStartsPages.Page(StartsReport.Build(store, Files(), 7, includeUpdates: true, shortMinutes: 1));
        Assert.Contains("Session length", html);
        Assert.Contains("Median (approx.)", html);
        Assert.Contains("&lt;1 min", html);
        Assert.Contains("Coverage per platform", html);
        Assert.Contains("1 starts adjusted", html); // 1 start + 1 restart − 1 short session
        Assert.Contains("✓ added to the starts", html);
        Assert.Contains("✓ remove under 1 min", html);
        Assert.Contains("href='/admin/starts?days=30&amp;updates=1&amp;short=1'", html); // the range keeps the switches
        Assert.Contains("Starts adjusted:", html);
        Assert.Equal(4, html.Split("<svg").Length - 1); // the two start charts and the section's two charts over time
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public void Csv_CarriesTheRawRowsOfEveryKind_WhateverTheSwitches()
    {
        using var store = Open();
        store.Record("2026.11.36", "win");
        store.RecordUpdateRestart("2026.11.36", "linux");
        store.RecordPlaytime("2026.11.36", "web", 650, late: true);
        store.RecordPlaytime("2026.11.36", "web", 30, late: false);

        string csv = ReportHostStartsPages.Csv(StartsReport.Build(store, Files(), 7, includeUpdates: true, shortMinutes: 10));
        Assert.Equal(ReportHostStartsPages.CsvHeader +
                     "start,2026-11-29,2026.11.36,win,,,1,\n" +
                     "update_restart,2026-11-29,2026.11.36,linux,,,1,\n" +
                     "playtime,2026-11-29,2026.11.36,web,0,0,1,30\n" +
                     "playtime,2026-11-29,2026.11.36,web,4,1,1,650\n", csv);
    }
}

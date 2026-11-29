// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BlocksBeyondTheStars.ReportHost;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The game-start statistics without HTTP: how a version and a platform are bucketed, the buffer and its flush (and that
/// a reopened store keeps what was written), the day from the injected clock, the report the statistics page is built
/// from (ranges, key figures, the newest-version share) and the page and CSV it renders — plus the release-notes file
/// store's checks and its atomic write.
/// </summary>
public sealed class StartCountStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_scs_" + Guid.NewGuid().ToString("N"));
    private DateTimeOffset _now = new(2026, 11, 28, 23, 59, 0, TimeSpan.Zero);

    private string DbPath => Path.Combine(_root, "startcounts.db");

    private StartCountStore Open() => new(DbPath, () => _now, Timeout.InfiniteTimeSpan);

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

    // ---------------------------------------------------------------- bucketing

    [Theory]
    [InlineData("win", "win")]
    [InlineData(" Linux ", "linux")]
    [InlineData("mac", "mac")]
    [InlineData("web", "web")]
    [InlineData("glitch", "glitch")]
    [InlineData("xbox", "other")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    public void Platform_IsOneOfTheListOrOther(string? sent, string counted)
        => Assert.Equal(counted, StartCountStore.NormalizePlatform(sent));

    [Theory]
    [InlineData("2026.11.34", "2026.11.34")]
    [InlineData("2026.7.1", "2026.7.1")]
    [InlineData("2026.12.123", "2026.12.123")]
    [InlineData("2026.123.1", "other")]
    [InlineData("2026.1.1234", "other")]
    [InlineData("26.11.3", "other")]
    [InlineData("0.1.0-dev", "other")]
    [InlineData("2026.11.34.1", "other")]
    [InlineData("2026.11", "other")]
    [InlineData("２０２６.1.1", "other")] // full-width digits are not release digits
    [InlineData("", "other")]
    [InlineData(null, "other")]
    public void Version_IsAReleaseVersionOrOther(string? sent, string counted)
        => Assert.Equal(counted, StartCountStore.NormalizeVersion(sent));

    [Fact]
    public void VersionKey_SortsReleasesByNumber_AndOtherLast()
    {
        string[] sorted = new[] { "2026.9.2", "other", "2026.11.34", "2026.11.4", "2027.1.1" }
            .OrderByDescending(StartCountStore.VersionKey).ToArray();
        Assert.Equal(new[] { "2027.1.1", "2026.11.34", "2026.11.4", "2026.9.2", "other" }, sorted);
    }

    // ---------------------------------------------------------------- buffer and flush

    [Fact]
    public void Flush_WritesTheBuffer_AndAReopenedStoreKeepsIt()
    {
        using (var store = Open())
        {
            store.Record("2026.11.34", "win");
            store.Record("2026.11.34", "win");
            store.Record("2026.11.34", "linux");
            Assert.Equal(2, store.Flush());
            Assert.Equal(0, store.Flush()); // nothing new

            store.Record("2026.11.34", "win"); // added to the stored row, not a second row
            store.Flush();
        }

        using var reopened = Open();
        var rows = reopened.Rows(null, "2026-11-28");
        Assert.Equal(2, rows.Count);
        Assert.Contains(new StartCountRow("2026-11-28", "2026.11.34", "win", 3), rows);
        Assert.Contains(new StartCountRow("2026-11-28", "2026.11.34", "linux", 1), rows);
    }

    [Fact]
    public void Dispose_WritesWhatIsStillBuffered()
    {
        using (var store = Open())
        {
            store.Record("2026.11.34", "mac");
        }

        using var reopened = Open();
        Assert.Equal(1, reopened.Total(null, "2026-11-28"));
    }

    [Fact]
    public void Day_IsTheUtcDateOfTheClock_AndNothingElseIsStored()
    {
        using var store = Open();
        store.Record("2026.11.34", "web");
        _now = _now.AddMinutes(2); // past midnight UTC
        store.Record("2026.11.34", "web");

        var rows = store.Rows(null, "2026-12-31");
        Assert.Equal(new[] { "2026-11-28", "2026-11-29" }, rows.Select(r => r.Day).ToArray());
        Assert.Equal("2026-11-29", store.Today());
        Assert.Equal("2026-11-28", store.FirstDay());
        Assert.Equal(1, store.Total("2026-11-29", "2026-11-29"));
    }

    [Fact]
    public void Queries_GroupByDayVersionAndPlatform_WithinTheRange()
    {
        using var store = Open();
        store.Record("2026.11.33", "win");
        _now = _now.AddDays(1);
        store.Record("2026.11.34", "win");
        store.Record("2026.11.34", "web");
        store.Record("2026.11.33", "win");

        var byDay = store.ByDayAndPlatform("2026-11-29", "2026-11-29");
        Assert.Equal(2, byDay[("2026-11-29", "win")]);
        Assert.Equal(1, byDay[("2026-11-29", "web")]);
        Assert.False(byDay.ContainsKey(("2026-11-28", "win")));

        var byVersion = store.ByVersionAndPlatform(null, "2026-11-29");
        Assert.Equal(2, byVersion[("2026.11.33", "win")]);
        Assert.Equal(1, byVersion[("2026.11.34", "win")]);
        Assert.Equal(4, store.Total(null, "2026-11-29"));
    }

    // ---------------------------------------------------------------- the report

    [Theory]
    [InlineData("7", 7)]
    [InlineData("30", 30)]
    [InlineData("90", 90)]
    [InlineData("all", null)]
    [InlineData("", 30)]
    [InlineData("12", 30)]
    [InlineData("-7", 30)]
    public void Range_IsOneOfTheOffered(string query, int? days)
        => Assert.Equal(days, StartsReport.ParseDays(query));

    [Fact]
    public void Report_HasTheKeyFiguresAgainstThePeriodBefore()
    {
        using var store = Open();
        _now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        for (int day = 0; day < 9; day++)
        {
            for (int i = 0; i <= day; i++)
            {
                store.Record("2026.11.30", "win"); // 1 start on the 20th, 2 on the 21st … 9 on the 28th
            }

            _now = _now.AddDays(1);
        }

        _now = _now.AddDays(-1); // today = the 28th
        var report = StartsReport.Build(store, new WhatsNewStore(Path.Combine(_root, "wn")), 7);

        Assert.Equal("2026-11-22", report.FromDay);
        Assert.Equal(7, report.DayList.Count);
        var figures = report.Figures.ToDictionary(f => f.Label, f => (f.Value, f.Previous));
        Assert.Equal((9L, 8L), figures["Today (so far)"]);
        Assert.Equal((8L, 7L), figures["Yesterday"]);
        Assert.Equal((3L + 4 + 5 + 6 + 7 + 8 + 9, 1L + 2), figures["Last 7 days"]);
        Assert.Equal((45L, 0L), figures["Last 30 days"]);
        Assert.Equal(42, report.Total);
    }

    [Fact]
    public void Report_NewestShare_FollowsTheNewestReleaseCountedSoFar()
    {
        using var store = Open();
        _now = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
        store.Record("2026.11.33", "win");
        store.Record("2026.11.33", "win");
        _now = _now.AddDays(1); // the 27th: the release arrives
        store.Record("2026.11.34", "win");
        store.Record("2026.11.33", "win");
        store.Record("2026.11.33", "win");
        store.Record("2026.11.33", "web");
        _now = _now.AddDays(1); // the 28th: no starts at all

        var report = StartsReport.Build(store, new WhatsNewStore(Path.Combine(_root, "wn")), 7);
        var share = report.NewestShare.ToDictionary(s => s.Day);

        Assert.Equal(1.0, share["2026-11-26"].Share);
        Assert.Equal("2026.11.33", share["2026-11-26"].Version);
        Assert.Equal(0.25, share["2026-11-27"].Share);
        Assert.Equal("2026.11.34", share["2026-11-27"].Version);
        Assert.Null(share["2026-11-28"].Share);
        Assert.Null(share["2026-11-22"].Share);
        Assert.Equal(new[] { "2026.11.34", "2026.11.33" }, report.Versions);
    }

    [Fact]
    public void Page_RendersEmpty_AndWithData_AsInlineSvgWithoutScript()
    {
        using var store = Open();
        var files = new WhatsNewStore(Path.Combine(_root, "wn"));

        string empty = ReportHostStartsPages.Page(StartsReport.Build(store, files, null));
        Assert.Contains("No starts recorded yet.", empty);
        Assert.Contains("✓ 30 days", ReportHostStartsPages.Page(StartsReport.Build(store, files, 30)));

        store.Record("2026.11.34", "win");
        store.Record("2026.11.34", "glitch");
        store.Record("dev", "xbox");
        files.Put(WhatsNewStore.FeedName, Encoding.UTF8.GetBytes(ReportHostWhatsNewHttpTests.Feed), _now.ToUnixTimeSeconds());

        string html = ReportHostStartsPages.Page(StartsReport.Build(store, files, 7));
        Assert.Equal(2, html.Split("<svg").Length - 1);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("http://", html.Replace("http://www.w3.org", string.Empty, StringComparison.Ordinal));
        Assert.Contains("aria-label='Daily game starts by platform", html);
        Assert.Contains("glitch.fun", html);
        Assert.Contains("2026-11-28 23:59 UTC", html);
        Assert.Contains("newest version in the feed 2026.11.34", html);
        Assert.Contains("✓ 7 days", html);

        string csv = ReportHostStartsPages.Csv(StartsReport.Build(store, files, 7));
        Assert.Equal(ReportHostStartsPages.CsvHeader + "start,2026-11-28,2026.11.34,glitch,,,1,\nstart,2026-11-28,2026.11.34,win,,,1,\n" +
                     "start,2026-11-28,other,other,,,1,\n", csv);
    }

    [Fact]
    public void Page_WithStartsOnlyOutsideTheRange_SaysSo()
    {
        using var store = Open();
        store.Record("2026.11.34", "win");
        _now = _now.AddDays(40);

        string html = ReportHostStartsPages.Page(StartsReport.Build(store, new WhatsNewStore(Path.Combine(_root, "wn")), 30));
        Assert.Contains("No starts in this range.", html);
        Assert.Contains("1 start", ReportHostStartsPages.Page(StartsReport.Build(store, new WhatsNewStore(Path.Combine(_root, "wn")), null)));
    }

    [Theory]
    [InlineData(0L, 0L, "no change")]
    [InlineData(5L, 0L, "new")]
    [InlineData(10L, 10L, "± 0%")]
    [InlineData(15L, 10L, "▲ +50%")]
    [InlineData(5L, 10L, "▼ −50%")]
    public void Delta_SaysTheChange(long value, long previous, string text)
        => Assert.Equal(text, ReportHostStartsPages.Delta(value, previous));

    [Theory]
    [InlineData(0L, 4.0, 1.0)]
    [InlineData(3L, 3.0, 1.0)]
    [InlineData(9L, 10.0, 5.0)]
    [InlineData(37L, 40.0, 10.0)]
    [InlineData(1234L, 1500.0, 500.0)]
    public void NiceScale_EndsOnACleanTick(long max, double top, double step)
        => Assert.Equal((top, step), StartsCharts.NiceScale(max));

    // ---------------------------------------------------------------- the release-notes files

    [Fact]
    public void WhatsNewStore_KnowsTheFeedAndTheTwelveLanguageFiles()
    {
        Assert.Equal(13, WhatsNewStore.AllowedNames.Count());
        Assert.True(WhatsNewStore.IsAllowedName("whatsnew.json"));
        Assert.True(WhatsNewStore.IsAllowedName("zh.json"));
        Assert.False(WhatsNewStore.IsAllowedName("de.json"));
        Assert.False(WhatsNewStore.IsAllowedName("../whatsnew.json"));
        Assert.Throws<ArgumentException>(() => new WhatsNewStore(Path.Combine(_root, "wn")).Put("de.json", new byte[] { 0x7b, 0x7d }, 1));
    }

    [Fact]
    public void WhatsNewStore_Put_ReplacesAtomically_AndAReopenedStoreServesIt()
    {
        string folder = Path.Combine(_root, "wn");
        var files = new WhatsNewStore(folder);
        File.WriteAllText(Path.Combine(folder, "fr.json.tmp-leftover"), "half a file");
        byte[] bytes = Encoding.UTF8.GetBytes(ReportHostWhatsNewHttpTests.French);

        var put = files.Put("fr.json", bytes, 1_800_000_000);
        Assert.Equal(WhatsNewStore.ETagOf(bytes), put.ETag);
        Assert.Matches("^\"[0-9a-f]{64}\"$", put.ETag);
        Assert.Equal(1_800_000_000, files.LastPushUnix);
        Assert.Equal(string.Empty, files.NewestVersion); // no feed yet

        var reopened = new WhatsNewStore(folder);
        Assert.Equal(bytes, reopened.Get("fr.json")!.Bytes);
        Assert.Equal(put.ETag, reopened.Get("fr.json")!.ETag);
        Assert.Equal(new[] { "fr.json" }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray()); // the leftover is gone
    }
}

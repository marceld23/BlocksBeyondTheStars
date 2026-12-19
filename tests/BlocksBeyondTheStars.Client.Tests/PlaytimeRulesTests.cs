// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity-free rules of the anonymous play-time report (<see cref="PlaytimeRules"/>): the record format and its
/// tolerant reading, the start decision (update restart within 10 minutes, late report, nothing), the save cadence, the
/// 24-hour cap, the report address and which answers count as done.
/// </summary>
public sealed class PlaytimeRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    // ------------------------------------------------------------------ record format

    [Fact]
    public void Record_RoundTrips()
    {
        var record = new PlaytimeRecord(754, Now, updateQuit: true);
        string json = PlaytimeRules.Serialize(record);
        Assert.Equal("{\"seconds\":754,\"savedAt\":\"2026-11-29T12:00:00Z\",\"updateQuit\":true}", json);

        var back = PlaytimeRules.Parse(json);
        Assert.NotNull(back);
        Assert.Equal(754, back!.Seconds);
        Assert.Equal(Now, back.SavedAtUtc);
        Assert.Equal(DateTimeKind.Utc, back.SavedAtUtc!.Value.Kind);
        Assert.True(back.UpdateQuit);
    }

    [Fact]
    public void Parse_ReadsTheBrowsersOwnTimestamp()
    {
        // JavaScript's Date.toISOString() writes milliseconds.
        var record = PlaytimeRules.Parse("{\"seconds\":61,\"savedAt\":\"2026-11-29T11:59:30.123Z\",\"updateQuit\":false}");
        Assert.NotNull(record);
        Assert.Equal(61, record!.Seconds);
        Assert.Equal(new DateTime(2026, 11, 29, 11, 59, 30, 123, DateTimeKind.Utc), record.SavedAtUtc);
        Assert.False(record.UpdateQuit);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{broken")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("{\"seconds\":\"12\"}")]
    [InlineData("{\"seconds\":-1}")]
    [InlineData("{\"seconds\":null}")]
    public void Parse_Broken_IsNoRecord(string? json) => Assert.Null(PlaytimeRules.Parse(json));

    [Fact]
    public void Parse_Tolerates_MissingOrBadFields()
    {
        var bare = PlaytimeRules.Parse("{\"seconds\":12.9}");
        Assert.NotNull(bare);
        Assert.Equal(12, bare!.Seconds);
        Assert.Null(bare.SavedAtUtc);
        Assert.False(bare.UpdateQuit);

        var badDate = PlaytimeRules.Parse("{\"seconds\":5,\"savedAt\":\"yesterday\",\"updateQuit\":\"yes\"}");
        Assert.NotNull(badDate);
        Assert.Null(badDate!.SavedAtUtc);
        Assert.False(badDate.UpdateQuit);
    }

    [Fact]
    public void Seconds_AreCappedAt24Hours()
    {
        Assert.Equal(86400, PlaytimeRules.MaxSeconds);
        Assert.Equal(86400, PlaytimeRules.Clamp(200000));
        Assert.Equal(0, PlaytimeRules.Clamp(-5));
        Assert.Equal(0, PlaytimeRules.Clamp(double.NaN));
        Assert.Equal(3, PlaytimeRules.Clamp(3.99));
        Assert.Equal(86400, PlaytimeRules.Parse("{\"seconds\":999999}")!.Seconds);
        Assert.Equal(86400, new PlaytimeRecord(int.MaxValue, Now, false).Seconds);
    }

    // ------------------------------------------------------------------ start decision

    [Fact]
    public void Decide_NothingLeft_IsNothing()
    {
        var d = PlaytimeRules.Decide(null, Now, sendPlaytime: true);
        Assert.False(d.UpdateRestart);
        Assert.Equal(0, d.CarriedSeconds);
        Assert.Equal(0, d.LateSeconds);
    }

    [Fact]
    public void Decide_FreshUpdateQuit_IsAnUpdateRestart_ThatCarriesTheSeconds()
    {
        var pending = new PlaytimeRecord(900, Now.AddMinutes(-3), updateQuit: true);
        var d = PlaytimeRules.Decide(pending, Now, sendPlaytime: true);
        Assert.True(d.UpdateRestart);
        Assert.Equal(900, d.CarriedSeconds);
        Assert.Equal(0, d.LateSeconds); // never k and ls together
    }

    [Fact]
    public void Decide_UpdateQuit_AtExactlyTenMinutes_StillCounts_OneSecondLater_ItIsLate()
    {
        Assert.True(PlaytimeRules.Decide(new PlaytimeRecord(60, Now.AddMinutes(-10), true), Now, true).UpdateRestart);

        var late = PlaytimeRules.Decide(new PlaytimeRecord(60, Now.AddMinutes(-10).AddSeconds(-1), true), Now, true);
        Assert.False(late.UpdateRestart);
        Assert.Equal(0, late.CarriedSeconds);
        Assert.Equal(60, late.LateSeconds);
    }

    [Fact]
    public void Decide_UpdateQuit_FromTheFarFuture_OrWithoutTimestamp_IsNoUpdateRestart()
    {
        Assert.True(PlaytimeRules.IsUpdateRestart(new PlaytimeRecord(1, Now.AddSeconds(30), true), Now));
        Assert.False(PlaytimeRules.IsUpdateRestart(new PlaytimeRecord(1, Now.AddMinutes(5), true), Now));
        Assert.False(PlaytimeRules.IsUpdateRestart(new PlaytimeRecord(1, null, true), Now));
        Assert.False(PlaytimeRules.IsUpdateRestart(new PlaytimeRecord(1, Now, false), Now));
    }

    [Fact]
    public void Decide_OrdinaryLeftover_IsSentLate_FromOneSecond()
    {
        Assert.Equal(1, PlaytimeRules.Decide(new PlaytimeRecord(1, Now.AddDays(-2), false), Now, true).LateSeconds);
        Assert.Equal(0, PlaytimeRules.Decide(new PlaytimeRecord(0, Now, false), Now, true).LateSeconds);
    }

    [Fact]
    public void Decide_SwitchedOff_SendsNoTime_ButKeepsTheUpdateMarker()
    {
        var restart = PlaytimeRules.Decide(new PlaytimeRecord(900, Now.AddMinutes(-1), true), Now, sendPlaytime: false);
        Assert.True(restart.UpdateRestart);
        Assert.Equal(0, restart.CarriedSeconds);

        var late = PlaytimeRules.Decide(new PlaytimeRecord(900, Now.AddMinutes(-1), false), Now, sendPlaytime: false);
        Assert.Equal(0, late.LateSeconds);
        Assert.False(late.UpdateRestart);
    }

    // ------------------------------------------------------------------ cadence

    [Theory]
    [InlineData(0, 15)]
    [InlineData(299.9, 15)]
    [InlineData(300, 60)]
    [InlineData(7200, 60)]
    public void SaveInterval_Is15sForFiveMinutes_Then60s(double elapsed, double interval)
        => Assert.Equal(interval, PlaytimeRules.SaveInterval(elapsed));

    [Theory]
    [InlineData(0, 15)]
    [InlineData(14, 15)]
    [InlineData(15, 60)]
    [InlineData(59, 60)]
    [InlineData(60, 120)]
    [InlineData(240, 300)]
    [InlineData(299, 300)]
    [InlineData(300, 600)]
    [InlineData(601, 900)]
    [InlineData(3600, 3900)]
    public void NextLiveReport_At15s_ThenEveryMinuteForFiveMinutes_ThenEveryFive(int seconds, int next)
        => Assert.Equal(next, PlaytimeRules.NextLiveReport(seconds));

    [Fact]
    public void NextLiveReport_ReachesEveryBucketEdge_OfTheInbox()
    {
        // The inbox's buckets start at 60, 120, 300, 600, 900, 1800, 3600, 7200 and 14400 s: an interim report lands on each.
        var reports = new HashSet<int>();
        for (int s = 0; s < 14_400;)
        {
            s = PlaytimeRules.NextLiveReport(s);
            reports.Add(s);
        }

        Assert.All(new[] { 60, 120, 300, 600, 900, 1800, 3600, 7200, 14_400 }, edge => Assert.Contains(edge, reports));
    }

    [Theory]
    [InlineData(15, 15, false)]
    [InlineData(16, 15, true)]
    [InlineData(60, 60, false)]
    [InlineData(61, 60, true)]
    [InlineData(400, 300, true)]
    public void LiveReportDue_OneSecondAfterTheStep(int seconds, int next, bool due)
        => Assert.Equal(due, PlaytimeRules.LiveReportDue(seconds, next));

    [Fact]
    public void LiveReport_FromAPageClockUpToASecondBehind_StillLandsOnEveryBucketEdge()
    {
        // Unity's tick sees whole session seconds; the page, armed a moment later with whole seconds, is up to a
        // second behind and floors — at worst it says one less than Unity. A WebGL build sent 14, 59, 119 when Unity
        // asked on the step itself.
        var sent = new HashSet<int>();
        int next = PlaytimeRules.FirstLiveReportSeconds;
        for (int unity = 0; unity <= 14_401; unity++)
        {
            if (!PlaytimeRules.LiveReportDue(unity, next))
            {
                continue;
            }

            int page = unity - 1;
            Assert.True(page >= next, $"asked at {unity}, the page would send {page}, short of {next}");
            sent.Add(page);
            next = PlaytimeRules.NextLiveReport(unity);
        }

        Assert.All(new[] { 15, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14_400 }, edge => Assert.Contains(edge, sent));
    }

    // ------------------------------------------------------------------ report address and answers

    [Fact]
    public void ReportUrl_CarriesVersionPlatformAndSeconds()
    {
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/playtime?v=2026.11.36&p=win&s=754",
            PlaytimeRules.ReportUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "win", 754));
        Assert.Equal("http://localhost:31418/api/playtime?v=1.0%2Bx&p=glitch",
            PlaytimeRules.ReportBaseUrl("http://localhost:31418/ ", "1.0+x", "glitch"));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/playtime?v=2026.11.36&p=web&s=86400",
            PlaytimeRules.ReportUrl(null, "2026.11.36", "web", 1_000_000));
    }

    [Fact]
    public void ReportUrl_WithoutVersionOrPlatform_IsEmpty()
    {
        Assert.Equal(string.Empty, PlaytimeRules.ReportBaseUrl(null, "", "win"));
        Assert.Equal(string.Empty, PlaytimeRules.ReportUrl(null, "2026.11.36", null, 5));
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(204, true)]
    [InlineData(400, true)]
    [InlineData(429, true)]
    [InlineData(0, false)]
    [InlineData(301, false)]
    [InlineData(500, false)]
    [InlineData(503, false)]
    public void ReportDone_Is2xxOr4xx(long code, bool done) => Assert.Equal(done, PlaytimeRules.ReportDone(code));

    [Theory]
    [InlineData(200, true)]
    [InlineData(304, true)]
    [InlineData(204, false)]
    [InlineData(404, false)]
    [InlineData(0, false)]
    public void FeedConfirmsLate_OnlyOn200Or304(long code, bool confirms) => Assert.Equal(confirms, PlaytimeRules.FeedConfirmsLate(code));
}

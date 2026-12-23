// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using BlocksBeyondTheStars.ReportHost;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Update restarts and session lengths over HTTP against the real app: <c>k=update</c> and <c>ls=</c> on the feed fetch
/// (under the start limiter, <c>ls</c> under the playtime switch), the direct report <c>POST /api/playtime</c> with its
/// answers 204 / 400 / 429, the switch, CORS and the preflight, the two limiters apart, and the statistics page and CSV
/// with the new rows.
/// </summary>
[Collection(RealTimeSensitiveCollection.Name)] // loopback requests are billed the parallel queue wait otherwise (#1362)
public sealed class ReportHostPlaytimeHttpTests
{
    private const string Feed = ReportHostWhatsNewHttpTests.Feed;

    private static IReadOnlyList<PlaytimeRow> Lengths(WhatsNewTestHost host) => host.Starts.PlaytimeRows(null, host.Starts.Today());

    private static long Restarts(WhatsNewTestHost host) => host.Starts.UpdateRestartRows(null, host.Starts.Today()).Sum(r => r.Count);

    private static long Starts(WhatsNewTestHost host) => host.Starts.Total(null, host.Starts.Today());

    private static async Task<HttpStatusCode> GetStatusAsync(WhatsNewTestHost host, string path, string ip = "10.9.0.1")
    {
        using var response = await host.GetAsync(path, ip);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> PostStatusAsync(WhatsNewTestHost host, string path, string ip = "10.9.0.1")
    {
        using var response = await host.PostAsync(path, ip);
        return response.StatusCode;
    }

    // ---------------------------------------------------------------- the feed fetch: k and ls

    [Fact]
    public async Task Feed_WithKUpdate_CountsAnUpdateRestart_NotAStartAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);

        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&k=update"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&k=UPDATE")); // not the marker
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&k=other"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?k=update")); // no v/p: nothing

        Assert.Equal(1, Restarts(host));
        Assert.Equal(2, Starts(host));
        var restart = Assert.Single(host.Starts.UpdateRestartRows(null, host.Starts.Today()));
        Assert.Equal(("2026.11.36", "win"), (restart.Version, restart.Platform));
    }

    [Fact]
    public async Task Feed_WithLs_BooksALateLengthOnToday_AndIgnoresAnythingElseAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);

        foreach (string ls in new[] { "600", "100000", "0", "-5", "abc", "1.5", "" })
        {
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=linux&ls=" + ls));
        }

        Assert.Equal(7, Starts(host)); // every fetch is a start, whatever its ls
        var lengths = Lengths(host);
        Assert.Equal(2, lengths.Count);
        Assert.All(lengths, r => Assert.True(r.Late));
        Assert.All(lengths, r => Assert.Equal(host.Starts.Today(), r.Day));
        Assert.Contains(lengths, r => r.Bucket == 4 && r.Seconds == 600);
        Assert.Contains(lengths, r => r.Bucket == 9 && r.Seconds == StartCountStore.MaxSessionSeconds);
    }

    [Fact]
    public async Task Feed_WithThePlaytimeSwitchOff_IgnoresLs_ButCountsStartsAndRestartsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(playtime: false);
        await host.UploadAsync("whatsnew.json", Feed);

        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=web&ls=900"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=web&k=update"));

        Assert.Equal(1, Starts(host));
        Assert.Equal(1, Restarts(host));
        Assert.Empty(Lengths(host));
    }

    [Fact]
    public async Task Feed_AboveTheStartLimit_TakesNeitherKNorLsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(startsPerMinute: 1);
        await host.UploadAsync("whatsnew.json", Feed);

        // A minute boundary inside the burst would open a fresh window; retry once so the test never flakes on it.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            long starts = Starts(host), restarts = Restarts(host), lengths = Lengths(host).Sum(r => r.Count);
            string ip = $"10.9.{attempt}.20";
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win", ip));
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&k=update", ip));
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&ls=600", ip));
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != minute)
            {
                continue;
            }

            Assert.Equal(starts + 1, Starts(host));
            Assert.Equal(restarts, Restarts(host));
            Assert.Equal(lengths, Lengths(host).Sum(r => r.Count));
            return;
        }
    }

    // ---------------------------------------------------------------- POST /api/playtime

    [Fact]
    public async Task Post_BooksADirectLengthOnTheStartDay_And204Async()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        string earliest = StartCountStore.DayOf(DateTimeOffset.UtcNow.AddSeconds(-300));

        using var response = await host.PostAsync("/api/playtime?v=2026.11.36&p=WIN&s=300");
        string latest = StartCountStore.DayOf(DateTimeOffset.UtcNow.AddSeconds(-300));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var row = Assert.Single(Lengths(host));
        Assert.Equal(("2026.11.36", "win", 3, false, 1L, 300L), (row.Version, row.Platform, row.Bucket, row.Late, row.Count, row.Seconds));
        Assert.Contains(row.Day, new[] { earliest, latest });
        Assert.Equal(0, Starts(host)); // a length is no start
    }

    [Fact]
    public async Task Post_ClampsALongSession_AndIgnoresTheBodyAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/playtime?v=dev&p=glitch&s=999999")
        {
            Content = new StringContent("{\"seconds\": 5}", Encoding.UTF8, "text/plain"),
        };
        request.Headers.Add("X-Forwarded-For", "10.9.0.30");
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(Lengths(host));
        Assert.Equal(("other", "glitch", 9, StartCountStore.MaxSessionSeconds), (row.Version, row.Platform, row.Bucket, row.Seconds));
    }

    [Fact]
    public async Task Post_WithBadParameters_Is400_AndCountsNothingAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        foreach (string query in new[] { "p=win&s=60", "v=2026.11.36&s=60", "v=2026.11.36&p=win", "v=2026.11.36&p=win&s=",
                     "v=2026.11.36&p=win&s=0", "v=2026.11.36&p=win&s=-1", "v=2026.11.36&p=win&s=abc", "v=2026.11.36&p=win&s=1.5",
                     "v=&p=win&s=60" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostStatusAsync(host, "/api/playtime?" + query));
        }

        Assert.Empty(Lengths(host));
    }

    [Fact]
    public async Task Post_WithR_CorrectsTheSameSession_InsteadOfCountingANewOneAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        host.PinStartCountClock(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero)); // red at 00:04:50 UTC on 2026-12-23

        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=15"));
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=60&r=15"));
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=330&r=60"));
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=330&r=330")); // nothing new
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=45&r=0")); // r=0: new

        var lengths = Lengths(host);
        Assert.Equal(2, lengths.Sum(r => r.Count));
        Assert.Contains(lengths, r => r.Bucket == 3 && r.Count == 1 && r.Seconds == 330);
        Assert.Contains(lengths, r => r.Bucket == 0 && r.Count == 1 && r.Seconds == 45);
        Assert.All(lengths, r => Assert.False(r.Late));
    }

    [Fact]
    public async Task Post_WithABadR_Is400_AndCountsNothingAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        foreach (string r in new[] { "abc", "-5", "1.5", "61", "+3" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostStatusAsync(host, "/api/playtime?v=2026.12.19&p=web&s=60&r=" + r));
        }

        Assert.Empty(Lengths(host));
    }

    [Fact]
    public async Task Post_WithThePlaytimeSwitchOff_Is204_AndCountsNothingAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(playtime: false);
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=120"));
        Assert.Empty(Lengths(host));
    }

    [Fact]
    public async Task Post_AboveThePerIpLimit_Is429_AndNotCountedAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(playtimePerMinute: 2);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            long before = Lengths(host).Sum(r => r.Count);
            string ip = $"10.9.{attempt}.40";
            var answers = new List<HttpStatusCode>();
            for (int i = 0; i < 3; i++)
            {
                answers.Add(await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=120", ip));
            }

            var otherIp = await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=120", $"10.9.{attempt}.41");
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != minute)
            {
                continue;
            }

            Assert.Equal(new[] { HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests }, answers);
            Assert.Equal(HttpStatusCode.NoContent, otherIp);
            Assert.Equal(before + 3, Lengths(host).Sum(r => r.Count));
            return;
        }
    }

    [Fact]
    public async Task TheTwoLimiters_AreApartAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(startsPerMinute: 1, playtimePerMinute: 1);
        await host.UploadAsync("whatsnew.json", Feed);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            long starts = Starts(host), lengths = Lengths(host).Sum(r => r.Count);
            string ip = $"10.9.{attempt}.50";
            var post = await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=120", ip);
            var get = await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win", ip);
            var secondPost = await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=120", ip);
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != minute)
            {
                continue;
            }

            Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.OK, HttpStatusCode.TooManyRequests), (post, get, secondPost));
            Assert.Equal(starts + 1, Starts(host)); // the report did not spend the start budget
            Assert.Equal(lengths + 1, Lengths(host).Sum(r => r.Count));
            return;
        }
    }

    [Fact]
    public async Task Preflight_OfThePlaytimeReport_IsAnsweredAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/playtime?v=2026.11.36&p=web&s=60");
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("POST, OPTIONS", response.Headers.GetValues("Access-Control-Allow-Methods").Single());
        Assert.Empty(Lengths(host)); // a preflight counts nothing
    }

    // ---------------------------------------------------------------- the statistics page

    [Fact]
    public async Task StartsPageAndCsv_ShowRestartsAndLengthsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(host, "/api/whatsnew?v=2026.11.36&p=win&k=update"));
        Assert.Equal(HttpStatusCode.NoContent, await PostStatusAsync(host, "/api/playtime?v=2026.11.36&p=win&s=20"));

        using var page = await host.GetAsync("/admin/starts?days=7&updates=1&short=1&by=week&view=share", admin: true);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        string html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Session length", html);
        Assert.Contains("✓ added to the starts", html);
        Assert.Contains("✓ remove under 1 min", html);
        Assert.Contains("starts adjusted", html);
        Assert.Contains("✓ per week", html); // the two view switches reach the page too
        Assert.Contains("✓ share", html);
        Assert.Contains("Weekly sessions by length", html);

        using var csv = await host.GetAsync("/admin/starts.csv?days=7&updates=1&short=1", admin: true);
        string text = await csv.Content.ReadAsStringAsync();
        Assert.StartsWith(ReportHostStartsPages.CsvHeader, text);
        Assert.Contains($"update_restart,{host.Starts.Today()},2026.11.36,win,,,1,\n", text);
        Assert.Contains(",2026.11.36,win,0,0,1,20\n", text);
        Assert.Equal(4, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}

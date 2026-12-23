// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BlocksBeyondTheStars.ReportHost;
using BlocksBeyondTheStars.Shared.Notifications;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// One in-process inbox for one test of the release-notes routes: its own data folder (so "no file yet" is real), the
/// upload key and the admin UI on, the per-IP start limit set by the test. Disposing stops the app and removes the
/// folder.
/// </summary>
internal sealed class WhatsNewTestHost : IAsyncDisposable
{
    public const string UploadKey = "whatsnew-key-for-tests";
    public const string AdminUser = "admin";
    public const string AdminPassword = "pw-wn";

    private readonly WebApplication _app;
    private readonly ReportStore _store;

    private WhatsNewTestHost(string root, WebApplication app, ReportStore store, HttpClient client)
    {
        Root = root;
        _app = app;
        _store = store;
        Client = client;
    }

    public string Root { get; }

    public HttpClient Client { get; }

    public StartCountStore Starts => _app.Services.GetRequiredService<StartCountStore>();

    public WhatsNewStore Files => _app.Services.GetRequiredService<WhatsNewStore>();

    /// <summary>Stops the start counts' clock at <paramref name="now"/>. A session is booked on the day it began, so a test
    /// that reports several lengths in one instant splits them over two days when it runs shortly after midnight UTC.</summary>
    public void PinStartCountClock(DateTimeOffset now)
    {
        var clock = typeof(StartCountStore).GetField("_clock", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(clock);
        clock.SetValue(Starts, () => now);
    }

    public static string BasicHeader => "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(AdminUser + ":" + AdminPassword));

    /// <summary>Starts a host; <paramref name="prepare"/> may put files into the data folder first.</summary>
    public static async Task<WhatsNewTestHost> StartAsync(string uploadKey = UploadKey, int startsPerMinute = 20,
        Action<string>? prepare = null, int playtimePerMinute = 20, bool playtime = true)
    {
        string root = Path.Combine(Path.GetTempPath(), "bbts_rhwn_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        prepare?.Invoke(root);
        var config = new ReportHostConfig
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            DataDir = root,
            AdminUser = AdminUser,
            AdminPassword = AdminPassword,
            WhatsNewKey = uploadKey,
            StartCountPerMinute = startsPerMinute,
            PlaytimePerMinute = playtimePerMinute,
            PlaytimeEnabled = playtime,
            TrustProxy = true,
        };
        var store = new ReportStore(config, Path.Combine(root, "reports.db"));
        var app = ReportHostApp.Create(config, store, new AdminNotifier(string.Empty, "reports"), Array.Empty<string>());
        await app.StartAsync();
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(app.Urls.First()) };
        return new WhatsNewTestHost(root, app, store, client);
    }

    public async Task<HttpResponseMessage> GetAsync(string path, string ip = "10.9.0.1", string? ifNoneMatch = null, bool admin = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Forwarded-For", ip);
        if (ifNoneMatch != null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
        }

        if (admin)
        {
            request.Headers.TryAddWithoutValidation("Authorization", BasicHeader);
        }

        return await Client.SendAsync(request);
    }

    /// <summary>A body-less POST, as <c>navigator.sendBeacon</c> and the desktop game send the session length.</summary>
    public async Task<HttpResponseMessage> PostAsync(string path, string ip = "10.9.0.1")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-Forwarded-For", ip);
        return await Client.SendAsync(request);
    }

    public async Task<HttpResponseMessage> PutAsync(string name, string body, string? key = UploadKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/whatsnew/files/" + name)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (key != null)
        {
            request.Headers.Add("x-whatsnew-key", key);
        }

        return await Client.SendAsync(request);
    }

    /// <summary>Uploads a file that must be accepted.</summary>
    public async Task UploadAsync(string name, string body)
    {
        using var response = await PutAsync(name, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
        _store.Dispose();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // Windows can hold SQLite WAL handles briefly; temp cleanup is best-effort.
        }
    }
}

/// <summary>
/// The release-notes routes of the inbox over HTTP against the real app: serving the feed and the language files with
/// ETag / "not modified" / 404 and open CORS, counting a game start on every answered feed fetch that names version and
/// platform (with the per-IP cap), the keyed upload with its refusals, and the statistics page with its CSV behind Basic
/// Auth.
/// </summary>
[Collection(RealTimeSensitiveCollection.Name)] // loopback requests are billed the parallel queue wait otherwise (#1362)
public sealed class ReportHostWhatsNewHttpTests
{
    internal const string Feed = """{ "entries": [ { "version": "2026.11.34", "title_en": "Seeds" }, { "version": "2026.11.33" } ] }""";
    internal const string French = """{ "language": "fr", "entries": [ { "version": "2026.11.34", "title": "Graines" } ] }""";

    private static long Counted(WhatsNewTestHost host, string version, string platform)
        => host.Starts.ByVersionAndPlatform(null, host.Starts.Today()).GetValueOrDefault((version, platform));

    // ---------------------------------------------------------------- serving

    [Fact]
    public async Task BothGets_Are404_BeforeAnyFileIsThere_AndCountNothingAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();

        using (var feed = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=win"))
        {
            Assert.Equal(HttpStatusCode.NotFound, feed.StatusCode);
        }

        using (var lang = await host.GetAsync("/api/whatsnew/lang/fr"))
        {
            Assert.Equal(HttpStatusCode.NotFound, lang.StatusCode);
        }

        Assert.Equal(0, host.Starts.Total(null, host.Starts.Today()));
    }

    [Fact]
    public async Task Feed_IsServedWithETag_AndAnswersNotModified_WithOpenCorsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        using (var put = await host.PutAsync("whatsnew.json", Feed))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        using var first = await host.GetAsync("/api/whatsnew");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("application/json; charset=utf-8", first.Content.Headers.ContentType!.ToString());
        Assert.Equal(Feed, await first.Content.ReadAsStringAsync());
        Assert.Equal("*", first.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("no-cache", first.Headers.CacheControl!.ToString());
        string etag = first.Headers.ETag!.Tag;
        Assert.Equal(WhatsNewStore.ETagOf(Encoding.UTF8.GetBytes(Feed)), etag);

        using var again = await host.GetAsync("/api/whatsnew", ifNoneMatch: etag);
        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
        Assert.Equal("*", again.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var weak = await host.GetAsync("/api/whatsnew", ifNoneMatch: "W/" + etag); // as a compressing proxy passes it
        Assert.Equal(HttpStatusCode.NotModified, weak.StatusCode);

        using var stale = await host.GetAsync("/api/whatsnew", ifNoneMatch: "\"0000\"");
        Assert.Equal(HttpStatusCode.OK, stale.StatusCode);
    }

    [Fact]
    public async Task LanguageFile_IsServedWithETag_OnlyForCodesOnTheListAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        using (var put = await host.PutAsync("fr.json", French))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        using var lang = await host.GetAsync("/api/whatsnew/lang/fr?v=2026.11.34&p=win");
        Assert.Equal(HttpStatusCode.OK, lang.StatusCode);
        Assert.Equal(French, await lang.Content.ReadAsStringAsync());
        Assert.Equal("*", lang.Headers.GetValues("Access-Control-Allow-Origin").Single());
        string etag = lang.Headers.ETag!.Tag;

        using var notModified = await host.GetAsync("/api/whatsnew/lang/fr", ifNoneMatch: etag);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);

        foreach (string code in new[] { "es", "de", "whatsnew", "..%2Fwhatsnew" })
        {
            using var missing = await host.GetAsync("/api/whatsnew/lang/" + code);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        Assert.Equal(0, host.Starts.Total(null, host.Starts.Today())); // a language file never counts
    }

    [Fact]
    public async Task Preflight_OfTheFeed_IsAnsweredAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/whatsnew");
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("if-none-match", response.Headers.GetValues("Access-Control-Allow-Headers").Single());
    }

    [Fact]
    public async Task FilesOnDisk_AreServedFromTheStart_WithTheFeedsNewestVersionAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(prepare: root =>
        {
            Directory.CreateDirectory(Path.Combine(root, "whatsnew"));
            File.WriteAllText(Path.Combine(root, "whatsnew", "whatsnew.json"), Feed);
            File.WriteAllText(Path.Combine(root, "whatsnew", "notes.txt"), "not on the list");
        });

        using var feed = await host.GetAsync("/api/whatsnew");
        Assert.Equal(HttpStatusCode.OK, feed.StatusCode);
        Assert.Equal("2026.11.34", host.Files.NewestVersion);
        Assert.NotNull(host.Files.LastPushUnix);
        Assert.Null(host.Files.Get("notes.txt"));
    }

    // ---------------------------------------------------------------- counting

    [Fact]
    public async Task Feed_CountsAStart_On200And304_WhenVersionAndPlatformAreNamedAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);

        using var first = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=win");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=win", ifNoneMatch: first.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        using var linux = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=LINUX");
        Assert.Equal(HttpStatusCode.OK, linux.StatusCode);

        Assert.Equal(2, Counted(host, "2026.11.34", "win"));
        Assert.Equal(1, Counted(host, "2026.11.34", "linux"));
        var row = Assert.Single(host.Starts.Rows(null, host.Starts.Today()), r => r.Platform == "win");
        Assert.Equal(host.Starts.Today(), row.Day);
    }

    [Fact]
    public async Task Feed_CountsUnknownPlatformsAndVersionsAsOther_AndNothingWithoutBothParamsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);

        foreach (string query in new[] { "v=2026.11.34&p=xbox", "v=0.1.0-dev&p=web", "v=2026.11.34.1&p=glitch", "v=26.11.3&p=mac" })
        {
            using var response = await host.GetAsync("/api/whatsnew?" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        foreach (string query in new[] { string.Empty, "?v=2026.11.34", "?p=win", "?v=&p=win" })
        {
            using var response = await host.GetAsync("/api/whatsnew" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); // answered, not counted
        }

        Assert.Equal(1, Counted(host, "2026.11.34", "other"));
        Assert.Equal(1, Counted(host, "other", "web"));
        Assert.Equal(1, Counted(host, "other", "glitch"));
        Assert.Equal(1, Counted(host, "other", "mac"));
        Assert.Equal(4, host.Starts.Total(null, host.Starts.Today()));
    }

    [Fact]
    public async Task Feed_AboveThePerIpLimit_IsStillAnswered_ButNotCountedAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(startsPerMinute: 3);
        await host.UploadAsync("whatsnew.json", Feed);

        // A minute boundary inside the burst would open a fresh window; retry once so the test never flakes on it.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            long before = Counted(host, "2026.11.34", "win");
            long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            for (int i = 0; i < 5; i++)
            {
                using var response = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=win", ip: $"10.9.{attempt}.7");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            using (var otherIp = await host.GetAsync("/api/whatsnew?v=2026.11.34&p=win", ip: $"10.9.{attempt}.8"))
            {
                Assert.Equal(HttpStatusCode.OK, otherIp.StatusCode);
            }

            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60 != minute)
            {
                continue;
            }

            Assert.Equal(before + 4, Counted(host, "2026.11.34", "win")); // three from the first address, one from the second
            return;
        }
    }

    // ---------------------------------------------------------------- upload

    [Fact]
    public async Task Upload_WithoutOrWithAWrongKey_IsForbiddenAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();

        using (var missing = await host.PutAsync("whatsnew.json", Feed, key: null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, missing.StatusCode);
        }

        using (var wrong = await host.PutAsync("whatsnew.json", Feed, key: "not-the-key"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        Assert.Null(host.Files.Get("whatsnew.json"));
    }

    [Fact]
    public async Task Upload_IsSwitchedOff_WhileNoKeyIsConfiguredAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync(uploadKey: string.Empty);

        using (var empty = await host.PutAsync("whatsnew.json", Feed, key: string.Empty))
        {
            Assert.Equal(HttpStatusCode.Forbidden, empty.StatusCode);
        }

        using var any = await host.PutAsync("whatsnew.json", Feed, key: WhatsNewTestHost.UploadKey);
        Assert.Equal(HttpStatusCode.Forbidden, any.StatusCode);
    }

    [Fact]
    public async Task Upload_RefusesUnknownNamesAndContentOfTheWrongShapeAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();

        foreach (string name in new[] { "de.json", "whatsnew.txt", "notes.json" })
        {
            using var unknown = await host.PutAsync(name, Feed);
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        }

        var refused = new (string Name, string Body)[]
        {
            ("whatsnew.json", "not json"),
            ("whatsnew.json", "[]"),
            ("whatsnew.json", """{ "entries": {} }"""),
            ("whatsnew.json", """{ "entries": [ { "title_en": "no version" } ] }"""),
            ("whatsnew.json", """{ "entries": [ { "version": " " } ] }"""),
            ("fr.json", """{ "entries": [] }"""),
            ("fr.json", """{ "language": 3, "entries": [] }"""),
            ("fr.json", """{ "language": "fr" }"""),
        };
        foreach (var (name, body) in refused)
        {
            using var response = await host.PutAsync(name, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("invalid_file", doc.RootElement.GetProperty("error").GetString());
        }

        Assert.Null(host.Files.Get("whatsnew.json"));
        Assert.Null(host.Files.Get("fr.json"));
    }

    [Fact]
    public async Task Upload_ReplacesTheFile_WhichIsThenServedWithItsNewETagAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        string oldTag;
        using (var put = await host.PutAsync("whatsnew.json", Feed))
        {
            using var doc = JsonDocument.Parse(await put.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("whatsnew.json", doc.RootElement.GetProperty("name").GetString());
            oldTag = doc.RootElement.GetProperty("etag").GetString()!;
        }

        const string Newer = """{ "entries": [ { "version": "2026.12.1" }, { "version": "2026.11.34" } ] }""";
        string newTag;
        using (var put = await host.PutAsync("whatsnew.json", Newer))
        {
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            using var doc = JsonDocument.Parse(await put.Content.ReadAsStringAsync());
            newTag = doc.RootElement.GetProperty("etag").GetString()!;
        }

        Assert.NotEqual(oldTag, newTag);
        using var stale = await host.GetAsync("/api/whatsnew", ifNoneMatch: oldTag);
        Assert.Equal(HttpStatusCode.OK, stale.StatusCode);
        Assert.Equal(newTag, stale.Headers.ETag!.Tag);
        Assert.Equal(Newer, await stale.Content.ReadAsStringAsync());
        Assert.Equal("2026.12.1", host.Files.NewestVersion);

        // On disk too, and no temp file left behind.
        string folder = Path.Combine(host.Root, "whatsnew");
        Assert.Equal(Newer, File.ReadAllText(Path.Combine(folder, "whatsnew.json")));
        Assert.Equal(new[] { "whatsnew.json" }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray());
    }

    // ---------------------------------------------------------------- the statistics page

    [Fact]
    public async Task StartsPageAndCsv_NeedBasicAuth_AndRenderWithoutDataAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();

        foreach (string path in new[] { "/admin/starts", "/admin/starts.csv" })
        {
            using var anonymous = await host.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }

        using var page = await host.GetAsync("/admin/starts", admin: true);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        string html = await page.Content.ReadAsStringAsync();
        Assert.Contains("No starts recorded yet.", html);
        Assert.Contains("last file uploaded never", html);
        Assert.DoesNotContain("<svg", html);

        using var csv = await host.GetAsync("/admin/starts.csv?days=7", admin: true);
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.StartsWith("text/csv", csv.Content.Headers.ContentType!.ToString());
        Assert.Equal(ReportHostStartsPages.CsvHeader, await csv.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task StartsPageAndCsv_ShowTheCountedStartsAsync()
    {
        await using var host = await WhatsNewTestHost.StartAsync();
        await host.UploadAsync("whatsnew.json", Feed);

        foreach (string query in new[] { "v=2026.11.34&p=win", "v=2026.11.34&p=web", "v=2026.11.33&p=linux" })
        {
            using var response = await host.GetAsync("/api/whatsnew?" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var page = await host.GetAsync("/admin/starts?days=7", admin: true);
        string html = await page.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("<svg", html);
        Assert.Contains("last 7 days", html);
        Assert.Contains("2026.11.33", html);
        Assert.Contains("newest version in the feed 2026.11.34", html);
        Assert.DoesNotContain("<script", html);

        using var csv = await host.GetAsync("/admin/starts.csv?days=all", admin: true);
        string text = await csv.Content.ReadAsStringAsync();
        string today = host.Starts.Today();
        Assert.Contains($"start,{today},2026.11.34,win,,,1,\n", text);
        Assert.Contains($"start,{today},2026.11.33,linux,,,1,\n", text);
        Assert.Equal(4, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}

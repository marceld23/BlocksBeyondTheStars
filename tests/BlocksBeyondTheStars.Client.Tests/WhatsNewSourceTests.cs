// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The "What's new?" sources (<see cref="WhatsNewSource"/>): inbox addresses with and without the start-counting
/// parameters, the platform words, every reason not to count, the version checks behind the GitHub top-up, and the
/// desktop ETag cache.
/// </summary>
public sealed class WhatsNewSourceTests : IDisposable
{
    private const string Feed =
        "{\"entries\":[{\"version\":\"2026.11.34\",\"title_en\":\"Seeds 🌱\",\"body_en\":\"Grüße\"},{\"version\":\"2026.11.33\"}]}";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bbts_whatsnew_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    // ------------------------------------------------------------------ addresses

    [Fact]
    public void InboxFeedUrl_WithoutParameters_IsTheBareRoute()
    {
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew", WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew", WhatsNewSource.InboxFeedUrl(null));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew", WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.34", ""));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew", WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, null, "win"));
    }

    [Fact]
    public void InboxFeedUrl_WithParameters_CarriesVersionAndPlatform()
    {
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.34&p=win",
            WhatsNewSource.InboxFeedUrl("https://reports.blocksbeyondthestars.de/", "2026.11.34", "win"));
    }

    [Fact]
    public void InboxFeedUrl_EscapesTheValues()
    {
        Assert.Equal(
            "http://localhost:31418/api/whatsnew?v=1.0%2Bx%20y%26z&p=we%3Db",
            WhatsNewSource.InboxFeedUrl("http://localhost:31418", "1.0+x y&z", "we=b"));
    }

    [Fact]
    public void InboxFeedUrl_UpdateRestart_AddsTheKindMarker_AndNoLateLength()
    {
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.36&p=win&k=update",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "win", updateRestart: true));
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.36&p=win&k=update",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "win", updateRestart: true, lateSeconds: 120));
    }

    [Fact]
    public void InboxFeedUrl_LateLength_IsAddedFromOneSecond_AndCapped()
    {
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.36&p=linux&ls=754",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "linux", lateSeconds: 754));
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.36&p=linux&ls=86400",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "linux", lateSeconds: 500000));
        Assert.Equal(
            "https://reports.blocksbeyondthestars.de/api/whatsnew?v=2026.11.36&p=linux",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", "linux", lateSeconds: 0));
    }

    [Fact]
    public void InboxFeedUrl_MarkersNeedTheCountingParameters()
    {
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, null, "win", updateRestart: true));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew",
            WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.36", null, lateSeconds: 60));
    }

    [Fact]
    public void LanguageUrls_NeverCarryParameters()
    {
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew/lang/fr", WhatsNewSource.InboxLanguageUrl(WhatsNewSource.DefaultInboxBase, "fr"));
        Assert.Equal("https://reports.blocksbeyondthestars.de/api/whatsnew/lang/a%2Fb", WhatsNewSource.InboxLanguageUrl(null, "a/b"));
        // The GitHub fallbacks are the committed feed and language files on main. The expected paths are pieced
        // together on purpose: CI's lane filter (scripts/lane-test-filter.py) treats a Client.Tests file that spells
        // them out as a reader of those files, and this test never opens them.
        const string Raw = "https://raw.githubusercontent.com/marceld23/BlocksBeyondTheStars/main/";
        Assert.Equal(Raw + "data" + "-online/whatsnew/fr" + ".json", WhatsNewSource.GitHubLanguageUrl("fr"));
        Assert.Equal(Raw + "data/whatsnew" + ".json", WhatsNewSource.GitHubFeedUrl);
    }

    [Theory]
    [InlineData(null, "https://reports.blocksbeyondthestars.de")]
    [InlineData("", "https://reports.blocksbeyondthestars.de")]
    [InlineData("http://localhost:31418", "http://localhost:31418")]
    [InlineData("http://127.0.0.1:31418/", "http://127.0.0.1:31418")]
    [InlineData("https://inbox.example.org/api/whatsnew", "https://inbox.example.org")]
    [InlineData("http://evil.example.org", "https://reports.blocksbeyondthestars.de")]
    [InlineData("ftp://localhost", "https://reports.blocksbeyondthestars.de")]
    [InlineData("https://", "https://reports.blocksbeyondthestars.de")]
    public void InboxBase_TakesOnlyAnAcceptableOverride(string? variable, string expected)
    {
        Assert.Equal(expected, WhatsNewSource.InboxBase(name => name == WhatsNewSource.InboxBaseVariable ? variable : null));
    }

    [Fact]
    public void InboxBase_WithoutEnvironment_IsTheOfficialInbox()
        => Assert.Equal(WhatsNewSource.DefaultInboxBase, WhatsNewSource.InboxBase(null));

    // ------------------------------------------------------------------ platform words

    [Theory]
    [InlineData("WindowsPlayer", false, "win")]
    [InlineData("LinuxPlayer", false, "linux")]
    [InlineData("OSXPlayer", false, "mac")]
    [InlineData("WebGLPlayer", false, "web")]
    [InlineData("WebGLPlayer", true, "glitch")]
    [InlineData("WindowsPlayer", true, "win")]
    [InlineData("WindowsEditor", false, "")]
    [InlineData("Android", false, "")]
    [InlineData("", false, "")]
    [InlineData(null, false, "")]
    public void PlatformWord_MapsThePlayerPlatforms(string? platform, bool glitch, string expected)
        => Assert.Equal(expected, WhatsNewSource.PlatformWord(platform, glitch));

    // ------------------------------------------------------------------ who is counted

    [Fact]
    public void SendsCountingParameters_ForAPlainPlayerStart()
        => Assert.True(WhatsNewSource.SendsCountingParameters(false, "2026.11.34", new[] { "game.exe", "-dataDir", "x" }, "win"));

    [Fact]
    public void SendsCountingParameters_NotInTheEditor()
        => Assert.False(WhatsNewSource.SendsCountingParameters(true, "2026.11.34", Array.Empty<string>(), "win"));

    [Theory]
    [InlineData("0.1.0-dev")]
    [InlineData("2026.12.1-DEV.3")]
    [InlineData("")]
    [InlineData(null)]
    public void SendsCountingParameters_NotForADevelopmentBuild(string? version)
        => Assert.False(WhatsNewSource.SendsCountingParameters(false, version, Array.Empty<string>(), "win"));

    [Theory]
    [InlineData("-captureShots")]
    [InlineData("-captureClip")]
    [InlineData("-capturePoster")]
    [InlineData("-captureEditors")]
    [InlineData("-captureMenus")]
    [InlineData("-captureTestPilot")]
    [InlineData("-perfProbe")]
    [InlineData("-PERFPROBE")]
    public void SendsCountingParameters_NotForAnUnattendedRun(string flag)
        => Assert.False(WhatsNewSource.SendsCountingParameters(false, "2026.11.34", new[] { "game.exe", flag }, "linux"));

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void SendsCountingParameters_NotOnAnUncountedPlatform(string? word)
        => Assert.False(WhatsNewSource.SendsCountingParameters(false, "2026.11.34", Array.Empty<string>(), word));

    [Fact]
    public void SendsCountingParameters_WithoutACommandLine_StillCounts()
        => Assert.True(WhatsNewSource.SendsCountingParameters(false, "2026.11.34", null, "glitch"));

    [Fact]
    public void EveryUnattendedFlag_IsListed()
    {
        Assert.Equal(
            new[] { "-captureShots", "-captureClip", "-capturePoster", "-captureEditors", "-captureMenus", "-captureTestPilot", "-perfProbe" },
            WhatsNewSource.UnattendedRunFlags);
    }

    // ------------------------------------------------------------------ version checks

    [Fact]
    public void FeedHasVersion_FindsAnyEntry()
    {
        Assert.True(WhatsNewSource.FeedHasVersion(Feed, "2026.11.34"));
        Assert.True(WhatsNewSource.FeedHasVersion(Feed, "2026.11.33"));
        Assert.False(WhatsNewSource.FeedHasVersion(Feed, "2026.11.35"));
        Assert.False(WhatsNewSource.FeedHasVersion(Feed, "0.1.0-dev"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json at all")]
    [InlineData("{\"entries\":[{\"version\":\"2026.11.34\"}")]
    [InlineData("[{\"version\":\"2026.11.34\"}]")]
    [InlineData("{\"entries\":{\"version\":\"2026.11.34\"}}")]
    [InlineData("{\"entries\":[\"2026.11.34\",{\"version\":2026}]}")]
    [InlineData("{\"items\":[{\"version\":\"2026.11.34\"}]}")]
    public void FeedHasVersion_IsFalseForAnythingButAFeed(string? json)
        => Assert.False(WhatsNewSource.FeedHasVersion(json, "2026.11.34"));

    [Fact]
    public void FeedHasVersion_IsFalseForAnEmptyVersion()
    {
        Assert.False(WhatsNewSource.FeedHasVersion("{\"entries\":[{\"version\":\"\"}]}", ""));
        Assert.False(WhatsNewSource.FeedHasVersion(Feed, null));
    }

    [Fact]
    public void LanguageHasVersion_NeedsTitleAndBody()
    {
        const string Lang = "{\"language\":\"fr\",\"entries\":["
                            + "{\"version\":\"2026.11.34\",\"title\":\"Graine\",\"body\":\"Corps\"},"
                            + "{\"version\":\"2026.11.33\",\"title\":\"\",\"body\":\"Corps\"},"
                            + "{\"version\":\"2026.11.32\",\"title\":\"Titre\"}]}";
        Assert.True(WhatsNewSource.LanguageHasVersion(Lang, "2026.11.34"));
        Assert.False(WhatsNewSource.LanguageHasVersion(Lang, "2026.11.33"), "an empty title would only blank out English");
        Assert.False(WhatsNewSource.LanguageHasVersion(Lang, "2026.11.32"), "no body");
        Assert.False(WhatsNewSource.LanguageHasVersion(Lang, "2026.11.35"), "the newest release not translated yet");
        Assert.False(WhatsNewSource.LanguageHasVersion(Lang, ""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("<html>404</html>")]
    [InlineData("{\"language\":\"fr\"}")]
    public void LanguageHasVersion_IsFalseForMalformedFiles(string? json)
        => Assert.False(WhatsNewSource.LanguageHasVersion(json, "2026.11.34"));

    // ------------------------------------------------------------------ the desktop cache

    [Fact]
    public void Cache_RoundTrip_KeepsTheFeedByteForByte()
    {
        string path = Path.Combine(_dir, "whatsnew", "cache.json");
        var cache = new WhatsNewFeedCache(path);

        Assert.True(cache.Store(Feed, "\"abc123\""));
        Assert.True(new WhatsNewFeedCache(path).TryRead(out string json, out string etag));

        Assert.Equal(Feed, json);
        Assert.Equal("\"abc123\"", etag);
        Assert.False(File.Exists(path + ".tmp"), "the temp file is swapped in, not left behind");
    }

    [Fact]
    public void Cache_Store_ReplacesThePreviousCopy()
    {
        string path = Path.Combine(_dir, "cache.json");
        var cache = new WhatsNewFeedCache(path);
        Assert.True(cache.Store(Feed, "W/\"old\""));
        Assert.True(cache.Store("{\"entries\":[]}", "W/\"new\""));

        Assert.True(cache.TryRead(out string json, out string etag));
        Assert.Equal("{\"entries\":[]}", json);
        Assert.Equal("W/\"new\"", etag);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"etag\":\"x\",\"feed\":[1,2]}")]
    [InlineData("{\"etag\":\"\",\"feed\":{\"entries\":[]}}")]
    [InlineData("{\"feed\":{\"entries\":[]}}")]
    [InlineData("{\"etag\":\"x\"}")]
    [InlineData("{\"etag\":\"x\",\"feed\":{\"entries\":[]")]
    [InlineData("[]")]
    public void Cache_Broken_IsNoCache(string content)
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "cache.json");
        File.WriteAllText(path, content, new UTF8Encoding(false));

        Assert.False(new WhatsNewFeedCache(path).TryRead(out string json, out string etag));
        Assert.Equal(string.Empty, json);
        Assert.Equal(string.Empty, etag);
    }

    [Fact]
    public void Cache_Missing_IsNoCache()
    {
        Assert.False(new WhatsNewFeedCache(Path.Combine(_dir, "nothing.json")).TryRead(out _, out _));
        Assert.False(new WhatsNewFeedCache(null).TryRead(out _, out _));
        Assert.False(new WhatsNewFeedCache("").Store(Feed, "\"x\""));
    }

    [Fact]
    public void Cache_StoresNothingWithoutAnETagOrAFeedObject()
    {
        string path = Path.Combine(_dir, "cache.json");
        var cache = new WhatsNewFeedCache(path);

        Assert.False(cache.Store(Feed, ""));
        Assert.False(cache.Store(Feed, null));
        Assert.False(cache.Store("not json", "\"x\""));
        Assert.False(cache.Store("[1]", "\"x\""));
        Assert.False(cache.Store(null, "\"x\""));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Cache_FailedStore_KeepsTheOldCopy()
    {
        string path = Path.Combine(_dir, "cache.json");
        var cache = new WhatsNewFeedCache(path);
        Assert.True(cache.Store(Feed, "\"one\""));

        Assert.False(cache.Store("{broken", "\"two\""));

        Assert.True(cache.TryRead(out string json, out string etag));
        Assert.Equal(Feed, json);
        Assert.Equal("\"one\"", etag);
    }

    [Fact]
    public void ParameterNames_AreStable()
    {
        var url = new Uri(WhatsNewSource.InboxFeedUrl(WhatsNewSource.DefaultInboxBase, "2026.11.34", "mac"));
        var pairs = new List<string>(url.Query.TrimStart('?').Split('&'));
        Assert.Equal(new[] { "v=2026.11.34", "p=mac" }, pairs);
    }
}

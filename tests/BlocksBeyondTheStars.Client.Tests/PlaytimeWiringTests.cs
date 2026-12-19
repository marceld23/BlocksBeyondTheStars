// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity wiring of the play-time report, as source text (the scripts cannot load headless): the start runs before
/// the feed builds its address, the menu's Quit sends before the world save, the update restart marks and sends
/// nothing, the feed confirms the late length, the switch is on every platform and resets, and the browser bridge is
/// guarded and matches its jslib.
/// </summary>
public sealed class PlaytimeWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static string ScriptsDir() => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(ScriptsDir(), name));

    private static string Body(string text, string signature)
    {
        int start = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"'{signature}' moved — keep this guard in step");
        int open = text.IndexOf('{', start);
        int depth = 0;
        for (int i = open; i < text.Length; i++)
        {
            depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
            if (depth == 0)
            {
                return text.Substring(open, i - open + 1);
            }
        }

        return text.Substring(open);
    }

    [Fact]
    public void TheStart_RunsBeforeTheFeedBuildsItsAddress()
    {
        string shell = Script("AppShell.cs");
        int begin = shell.IndexOf("Playtime.Begin(Settings)", StringComparison.Ordinal);
        int fetch = shell.IndexOf("WhatsNew.BeginFetch(", StringComparison.Ordinal);
        Assert.True(begin > 0 && fetch > begin);
    }

    [Fact]
    public void TheMenusQuit_SendsTheReport_BeforeTheWorldSaves()
    {
        string quit = Body(Script("AppShell.cs"), "public void Quit()");
        int report = quit.IndexOf("Playtime.BeginQuitReport()", StringComparison.Ordinal);
        int stop = quit.IndexOf("StopLocalServer()", StringComparison.Ordinal);
        int exit = quit.IndexOf("Application.Quit()", StringComparison.Ordinal);
        Assert.True(report > 0 && stop > report && exit > stop);
    }

    [Fact]
    public void TheUpdateRestart_MarksTheRecord_RightBeforeItsQuit()
    {
        string updater = Script("ClientUpdater.cs");
        int prepare = updater.IndexOf("PrepareRestart?.Invoke();", StringComparison.Ordinal);
        int mark = updater.IndexOf("Playtime.MarkUpdateQuit();", StringComparison.Ordinal);
        int quit = updater.IndexOf("Application.Quit();", mark, StringComparison.Ordinal);
        Assert.True(prepare > 0 && mark > prepare && quit > mark);
        Assert.DoesNotContain("BeginQuitReport", updater);
    }

    [Fact]
    public void TheFeed_CarriesTheMarkers_AndConfirmsTheLateLengthOnlyFromTheInbox()
    {
        string fetch = Script("UiWhatsNew.Fetch.cs");
        Assert.Contains("Playtime.UpdateRestart, Playtime.LateSeconds", fetch);
        string inbox = Body(fetch, "private static IEnumerator FetchInboxFeed(");
        Assert.Contains("Playtime.FeedAnswered(reply.Code)", inbox);
        Assert.Single(Regex.Matches(fetch, @"Playtime\.FeedAnswered\(", RegexOptions.None, RegexTimeout));
    }

    [Fact]
    public void TheSwitch_IsOnEveryPlatform_AppliesAtOnce_AndResets()
    {
        string game = Script("UiSettings.Game.cs");
        int row = game.IndexOf("L(\"ui.settings.send_playtime\")", StringComparison.Ordinal);
        int desktopOnly = game.IndexOf("#if !UNITY_WEBGL", StringComparison.Ordinal);
        Assert.True(row > 0 && desktopOnly > row, "the toggle must not sit in the desktop-only block");
        Assert.Contains("Playtime.SetEnabled(S.SendPlaytime)", game);

        string reset = Body(Script("UiSettings.Reset.cs"), "private void ResetGame(");
        Assert.Contains("S.SendPlaytime = d.SendPlaytime", reset);
        Assert.Contains("Playtime.SetEnabled(S.SendPlaytime)", reset);
        Assert.Contains("public bool SendPlaytime = true;", Script("ClientSettings.cs"));
    }

    [Fact]
    public void TheDesktopQuit_IsHeldOnlyByTheTracker_AndNeverInTheBrowser()
    {
        string tracker = Script("PlaytimeTracker.cs");
        Assert.Contains("Application.wantsToQuit += OnWantsToQuit", tracker);
        Assert.Contains("Application.wantsToQuit -= OnWantsToQuit", tracker);
        Assert.Contains("PlaytimeRules.QuitBudgetSeconds", tracker);
        int guard = tracker.IndexOf("#if !UNITY_WEBGL || UNITY_EDITOR", StringComparison.Ordinal);
        Assert.True(guard > 0 && guard < tracker.IndexOf("Application.wantsToQuit +=", StringComparison.Ordinal));
    }

    [Fact]
    public void TheBrowserBridge_IsGuarded_AndMatchesItsJslib()
    {
        string bridge = Script("Playtime.Browser.cs");
        Assert.DoesNotContain("Velopack", bridge);
        int webgl = bridge.IndexOf("#if UNITY_WEBGL && !UNITY_EDITOR", StringComparison.Ordinal);
        int firstImport = bridge.IndexOf("DllImport(\"__Internal\")", StringComparison.Ordinal);
        int desktop = bridge.IndexOf("#else", firstImport, StringComparison.Ordinal);
        int lastImport = bridge.LastIndexOf("DllImport(\"__Internal\")", StringComparison.Ordinal);
        Assert.True(webgl >= 0 && firstImport > webgl && lastImport < desktop);
        Assert.DoesNotContain("PlaytimeFileStore", bridge.Substring(firstImport, desktop - firstImport));

        string jslib = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Plugins", "BbsPlaytime.jslib"));
        var imports = Regex.Matches(bridge, @"static extern \w+ (?<name>Bbs\w+)\(", RegexOptions.ExplicitCapture, RegexTimeout)
            .Select(m => m.Groups["name"].Value)
            .ToList();
        Assert.Equal(7, imports.Count);
        Assert.All(imports, name => Assert.Contains("  " + name + ": function", jslib));
        Assert.Contains("var url = st.url + \"&s=\" + s;", jslib);
        Assert.Contains("navigator.sendBeacon(url)", jslib);
        Assert.Contains("\"bbs.playtime.session\"", jslib);
        Assert.True(File.Exists(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Plugins", "BbsPlaytime.jslib.meta")));
    }

    [Fact]
    public void ThePage_ReportsWhenHiddenFrozenOrGone_AndCorrectsTheSameSession()
    {
        string jslib = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Plugins", "BbsPlaytime.jslib"));
        Assert.Contains("window.addEventListener(\"pagehide\"", jslib);
        Assert.Contains("document.addEventListener(\"visibilitychange\"", jslib);
        Assert.Contains("document.addEventListener(\"freeze\"", jslib);
        Assert.Contains("url += \"&r=\" + st.reported;", jslib); // later reports correct the session (#4475)
        // The long-hide rule (#4476) holds the same value as the documented constant.
        Assert.Contains("var longHideMs = " + PlaytimeRules.BrowserLongHideSeconds + " * 1000;", jslib);
    }

    [Fact]
    public void TheInterimReport_FollowsTheCadence_AndRestartsWithANewSession()
    {
        string bridge = Script("Playtime.Browser.cs");
        string live = Body(bridge, "private static void ReportBrowserLive()");
        Assert.Contains("_nextLiveReport = PlaytimeRules.NextLiveReport(seconds);", live);
        Assert.Contains("if (!PlaytimeRules.LiveReportDue(seconds, _nextLiveReport))", live);
        Assert.Contains("BbsPlaytimeReport();", live);
        Assert.Contains("_nextLiveReport = PlaytimeRules.FirstLiveReportSeconds;", Body(bridge, "private static void PollBrowserSegment()"));

        string tick = Body(Script("Playtime.cs"), "internal static void Tick()");
        Assert.True(tick.IndexOf("SaveIfDue", StringComparison.Ordinal) < tick.IndexOf("ReportBrowserLive();", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Playtime.cs")]
    [InlineData("Playtime.Browser.cs")]
    [InlineData("PlaytimeTracker.cs")]
    public void EveryNewScript_HasAMetaFile(string name) => Assert.True(File.Exists(Path.Combine(ScriptsDir(), name + ".meta")));
}

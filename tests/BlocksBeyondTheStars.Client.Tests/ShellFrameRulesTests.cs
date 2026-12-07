// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4297: the three decisions the shell's per-frame Update took inline — the one-shot "What's new?" (#543), the in-game
/// Esc priority (#413, #3508) and the never-connected local-server watcher (#409). Each replays the former inline code
/// over every input combination.
/// </summary>
public sealed class ShellFrameRulesTests
{
    [Theory]
    [InlineData("2026.12.6", "2026.12.7", 5, WhatsNewAutoStep.StampAndOpen)]
    [InlineData("", "2026.12.7", 5, WhatsNewAutoStep.StampOnly)]          // a fresh install has nothing "new"
    [InlineData("2026.12.6", "2026.12.7", 0, WhatsNewAutoStep.StampOnly)] // no notes to show
    [InlineData("2026.12.7", "2026.12.7", 5, WhatsNewAutoStep.None)]
    public void WhatsNew_OpensOnlyAfterAnUpdate_WithNotesToShow(string seen, string version, int notes,
        WhatsNewAutoStep expected)
    {
        Assert.Equal(expected, WhatsNewAutoOpen.Decide(seen, version, notes));
    }

    [Fact]
    public void WhatsNew_ReadyAndDecide_MatchTheFormerInlineCheck()
    {
        for (int bits = 0; bits < 64; bits++)
        {
            bool menu = (bits & 1) != 0, done = (bits & 2) != 0, loaded = (bits & 4) != 0;
            bool showing = (bits & 8) != 0, found = (bits & 16) != 0, dismissed = (bits & 32) != 0;
            bool expected = menu && !done && loaded && !showing && (!found || dismissed);
            Assert.Equal(expected, WhatsNewAutoOpen.Ready(menu, done, loaded, showing, found, dismissed));
        }

        foreach (string seen in new[] { "", "2026.12.6", "2026.12.7" })
        {
            foreach (int notes in new[] { 0, 1, 7 })
            {
                const string version = "2026.12.7";
                var expected = seen == version ? WhatsNewAutoStep.None
                    : seen.Length > 0 && notes > 0 ? WhatsNewAutoStep.StampAndOpen : WhatsNewAutoStep.StampOnly;
                Assert.Equal(expected, WhatsNewAutoOpen.Decide(seen, version, notes));
            }
        }
    }

    [Theory]
    [InlineData(true, true, true, false, InGameCancelStep.Ignore)]     // the chat's own Esc wins over everything
    [InlineData(false, true, true, false, InGameCancelStep.CloseCallAdmin)]
    [InlineData(false, true, false, false, InGameCancelStep.ClosePauseMenu)]
    [InlineData(false, false, false, true, InGameCancelStep.Ignore)]   // a menu, modal or cutscene owns the press
    [InlineData(false, false, false, false, InGameCancelStep.OpenPauseMenu)]
    public void InGameEsc_FollowsItsPriority(bool chat, bool pauseOpen, bool callAdmin, bool blocked,
        InGameCancelStep expected)
    {
        Assert.Equal(expected, InGameCancel.Choose(chat, pauseOpen, callAdmin, blocked));
    }

    /// <summary>The caller reads the two dialogs only where the old chain did; the replay feeds them the same way.</summary>
    [Fact]
    public void InGameEsc_MatchesTheFormerInlineChain()
    {
        for (int bits = 0; bits < 16; bits++)
        {
            bool chat = (bits & 1) != 0, confirmQuit = (bits & 2) != 0;
            bool callAdminDialog = (bits & 4) != 0, pauseMenuBlocked = (bits & 8) != 0;

            InGameCancelStep expected;
            if (chat)
            {
                expected = InGameCancelStep.Ignore;
            }
            else if (confirmQuit && callAdminDialog)
            {
                expected = InGameCancelStep.CloseCallAdmin;
            }
            else if (confirmQuit)
            {
                expected = InGameCancelStep.ClosePauseMenu;
            }
            else if (pauseMenuBlocked)
            {
                expected = InGameCancelStep.Ignore;
            }
            else
            {
                expected = InGameCancelStep.OpenPauseMenu;
            }

            bool callAdminOpen = !chat && confirmQuit && callAdminDialog;
            bool pauseBlocked = !chat && !confirmQuit && pauseMenuBlocked;
            Assert.Equal(expected, InGameCancel.Choose(chat, confirmQuit, callAdminOpen, pauseBlocked));
        }
    }

    [Theory]
    [InlineData(true, false, false, LocalServerWatchStep.StopWatching)] // connected: the disconnect screen takes over
    [InlineData(false, false, false, LocalServerWatchStep.Bail)]        // the launch itself failed
    [InlineData(false, true, false, LocalServerWatchStep.Bail)]         // exited before the first connect
    [InlineData(false, true, true, LocalServerWatchStep.Keep)]
    public void LaunchWatch_BailsOnlyInTheNeverConnectedWindow(bool connected, bool launched, bool running,
        LocalServerWatchStep expected)
    {
        Assert.Equal(expected, LocalServerLaunchWatch.Decide(connected, launched, running));
    }

    [Fact]
    public void LaunchWatch_MatchesTheFormerInlineCheck()
    {
        for (int bits = 0; bits < 8; bits++)
        {
            bool connected = (bits & 1) != 0, launched = (bits & 2) != 0, isRunning = (bits & 4) != 0;
            var expected = connected ? LocalServerWatchStep.StopWatching
                : !launched || !isRunning ? LocalServerWatchStep.Bail : LocalServerWatchStep.Keep;
            bool running = !connected && launched && isRunning; // the caller asks the process only here
            Assert.Equal(expected, LocalServerLaunchWatch.Decide(connected, launched, running));
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Persistence;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4760 — the total play time in the HUD follows the server's rule. The old readout added the real time since the join on
/// top of the saved total, so every pause counted, and the next start showed a smaller total than the evening before.
/// </summary>
public sealed class PlaytimeClockTests
{
    [Fact]
    public void ItCountsOnFromTheSavedTotal_AndIsZeroBeforeTheJoin()
    {
        var clock = new PlaytimeClock();
        Assert.Equal(0, clock.Total(500));
        clock.SetHeld(true, 510);
        clock.Correct(99, 520);
        Assert.Equal(0, clock.Total(530));

        clock.Start(3600, 1000);
        Assert.Equal(3600, clock.Total(1000), 6);
        Assert.Equal(3690.5, clock.Total(1090.5), 6);
        Assert.Equal(3600, clock.Total(900), 6); // never below the start
    }

    [Fact]
    public void HeldTimeDoesNotCount_HoweverOftenTheMenuOpens()
    {
        var clock = new PlaytimeClock();
        clock.Start(100, 0);
        clock.SetHeld(true, 10);
        Assert.Equal(110, clock.Total(1000), 6);
        clock.SetHeld(true, 1200); // the same answer twice (another player opened their menu)
        Assert.Equal(110, clock.Total(1300), 6);
        clock.SetHeld(false, 2000);
        Assert.Equal(115, clock.Total(2005), 6);
        clock.SetHeld(false, 2005); // a declined pause keeps counting
        Assert.Equal(120, clock.Total(2010), 6);
    }

    [Fact]
    public void ANewJoin_StartsFromTheServersTotal_AndRunning()
    {
        var clock = new PlaytimeClock();
        clock.Start(100, 0);
        clock.SetHeld(true, 50);
        clock.Start(150, 60); // back in the same world: the time before is already in the server's total
        Assert.Equal(155, clock.Total(65), 6);
    }

    [Fact]
    public void TheServersCountWins_WhenItIsReallyOff_AndAnOlderServerChangesNothing()
    {
        var clock = new PlaytimeClock();
        clock.Start(100, 0);
        clock.Correct(0, 30); // an older server does not send it
        Assert.Equal(130, clock.Total(30), 6);
        clock.Correct(129, 30.4); // whole seconds and the way over: no jump
        Assert.Equal(130.4, clock.Total(30.4), 6);
        clock.Correct(131, 300); // the browser tab was in the background: the world stood still
        Assert.Equal(136, clock.Total(305), 6);
        clock.SetHeld(true, 310);
        clock.Correct(200, 320); // also while held, and it stays held
        Assert.Equal(200, clock.Total(400), 6);
    }

    /// <summary>The two lines stand under each other: a session that counted the pause menu would show 15 minutes over a new
    /// world's 5, and that reads as lost play time.</summary>
    [Fact]
    public void TheSession_FollowsTheSameRule_AndNeverShowsMoreThanTheTotal()
    {
        var clock = new PlaytimeClock();
        Assert.Equal(0, clock.Session(50));
        clock.Start(0, 100);
        clock.SetHeld(true, 400);
        clock.SetHeld(false, 1000);
        Assert.Equal(300, clock.Session(1000), 6);
        Assert.Equal(300, clock.Total(1000), 6);

        clock.Correct(280, 1000); // the server's count corrects both
        Assert.Equal(290, clock.Session(1010), 6);
        clock.Start(285, 1070); // rejoined after a minute without a connection, which the world did not count
        Assert.Equal(285, clock.Session(1070), 6);
        clock.Start(5000, 1080); // others played on meanwhile: that is not this session
        Assert.Equal(295, clock.Session(1080), 6);
        Assert.Equal(5000, clock.Total(1080), 6);
        clock.Start(20, 1090); // the world was put back to an older save
        Assert.InRange(clock.Session(1090), 0, clock.Total(1090));

        var evening = new PlaytimeClock();
        evening.Start(3600, 0);
        Assert.Equal(0, evening.Session(0), 6);
        Assert.Equal(60, evening.Session(60), 6);
    }

    /// <summary>The whole way through a real server: play, pause, play, leave, start again. What the client shows is what
    /// the world has counted, all along.</summary>
    [Fact]
    public void AgainstARealServer_TheShownTotalIsTheWorldsOwn_AlsoAfterAPauseAndARestart()
    {
        var content = TestContent.Shared;
        using var repo = new MemoryWorldRepository(new SaveGamePaths(Path.Combine(Path.GetTempPath(), "bbts_playclock_none"), "playclock"));
        long counted;
        byte[] saved;
        using (var h = new ClientServerHarness(content, repository: repo))
        {
            var (clock, time) = Watch(h);
            h.Join("Pilot");
            Play(h, time, 12);
            Near(h.Server.Metadata.CumulativePlaytimeSeconds, clock, time);

            h.Client.SendPause(true);
            Play(h, time, 40);
            Assert.True(h.Server.IsPaused, "alone in the world the pause menu holds it");
            Assert.InRange(h.Server.Metadata.CumulativePlaytimeSeconds, 10, 15);
            Near(h.Server.Metadata.CumulativePlaytimeSeconds, clock, time);

            h.Client.SendPause(false);
            Play(h, time, 10);
            counted = h.Server.Metadata.CumulativePlaytimeSeconds;
            Assert.InRange(counted, 20, 26);
            Near(counted, clock, time);
            Assert.Equal(clock.Total(time.Seconds), clock.Session(time.Seconds), 6); // a new world: all of it was this session
            h.Server.Stop(); // saves
            saved = repo.ExportSnapshotBlob();
        }

        using var reopened = new MemoryWorldRepository(new SaveGamePaths(Path.Combine(Path.GetTempPath(), "bbts_playclock_none"), "playclock"));
        reopened.ImportSnapshotBlob(saved);
        using var again = new ClientServerHarness(content, repository: reopened);
        var (after, now) = Watch(again);
        again.Join("Pilot");
        Assert.InRange(after.Total(now.Seconds), counted, counted + 3);
        Near(again.Server.Metadata.CumulativePlaytimeSeconds, after, now);
    }

    /// <summary>The environment, which goes out every few seconds, carries the count: a client whose own clock ran on while
    /// the server did not (a browser tab in the background) comes back to it.</summary>
    [Fact]
    public void TheEnvironmentCarriesTheCount_AndPutsADriftedClockRight()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        var (clock, time) = Watch(h);
        h.Join("Pilot");
        time.Seconds += 600; // ten minutes on the wall, none in the world
        Assert.True(clock.Total(time.Seconds) > 590);
        Play(h, time, 15);
        Assert.True(h.Server.Metadata.CumulativePlaytimeSeconds > 10);
        Near(h.Server.Metadata.CumulativePlaytimeSeconds, clock, time);
    }

    /// <summary>GameBootstrap feeds the clock from exactly these three messages, and the HUD shows both of its lines.</summary>
    [Fact]
    public void TheGame_ShowsThisClock()
    {
        string boot = ClientTestPaths.ScriptPartsText("GameBootstrap");
        Assert.Contains("_playtime.Start(m.CumulativePlaytimeSeconds, Time.realtimeSinceStartupAsDouble);", boot, StringComparison.Ordinal);
        Assert.Contains("_playtime.SetHeld(m.Paused, Time.realtimeSinceStartupAsDouble);", boot, StringComparison.Ordinal);
        Assert.Contains("_playtime.Correct(m.PlaytimeSeconds, Time.realtimeSinceStartupAsDouble);", boot, StringComparison.Ordinal);
        Assert.Contains("TotalPlaytimeSeconds => (long)_playtime.Total(Time.realtimeSinceStartupAsDouble);", boot, StringComparison.Ordinal);
        Assert.Contains("SessionPlaytimeSeconds => (long)_playtime.Session(Time.realtimeSinceStartupAsDouble);", boot, StringComparison.Ordinal);
        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("long session = Game.SessionPlaytimeSeconds;", hud, StringComparison.Ordinal);
        Assert.Contains("FormatDuration(Game.TotalPlaytimeSeconds)", hud, StringComparison.Ordinal);
    }

    private sealed class Wall
    {
        public double Seconds { get; set; } = 1000;
    }

    private static (PlaytimeClock Clock, Wall Time) Watch(ClientServerHarness h)
    {
        var clock = new PlaytimeClock();
        var time = new Wall();
        h.Client.JoinAccepted += m => clock.Start(m.CumulativePlaytimeSeconds, time.Seconds);
        h.Client.PauseStateReceived += m => clock.SetHeld(m.Paused, time.Seconds);
        h.Client.WorldEnvironmentReceived += m => clock.Correct(m.PlaytimeSeconds, time.Seconds);
        return (clock, time);
    }

    private static void Play(ClientServerHarness h, Wall time, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.25)
        {
            time.Seconds += 0.25;
            h.Tick(0.25);
        }
    }

    private static void Near(long server, PlaytimeClock clock, Wall time)
        => Assert.InRange(clock.Total(time.Seconds) - server, -PlaytimeClock.Tolerance, PlaytimeClock.Tolerance);
}

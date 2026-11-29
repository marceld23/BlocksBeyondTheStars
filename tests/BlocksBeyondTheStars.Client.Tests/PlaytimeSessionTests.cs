// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// One program run's play-time bookkeeping (<see cref="PlaytimeSession"/>) over an in-memory store and a fixed clock:
/// the leftover session becomes pending, the update restart carries its seconds on, a late length waits for the feed's
/// answer, the saves follow the cadence, the quit report keeps or drops the record by its answer, and the switch.
/// </summary>
public sealed class PlaytimeSessionTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    private sealed class MemoryStore : IPlaytimeStore
    {
        public readonly Dictionary<PlaytimeSlot, string> Texts = new();
        public int Writes;

        public string? Read(PlaytimeSlot slot) => Texts.TryGetValue(slot, out var t) ? t : null;

        public bool Write(PlaytimeSlot slot, string text)
        {
            Texts[slot] = text;
            Writes++;
            return true;
        }

        public void Delete(PlaytimeSlot slot) => Texts.Remove(slot);

        public PlaytimeRecord? Record(PlaytimeSlot slot) => PlaytimeRules.Parse(Read(slot));
    }

    private DateTime _now = Now;

    private PlaytimeSession NewSession(MemoryStore store) => new(store, () => _now);

    private static string Rec(int seconds, DateTime at, bool updateQuit = false)
        => PlaytimeRules.Serialize(new PlaytimeRecord(seconds, at, updateQuit));

    [Fact]
    public void FirstStart_WritesTheSessionRecord_AndSendsNothing()
    {
        var store = new MemoryStore();
        var start = NewSession(store).Begin(enabled: true, realtime: 0.4);

        Assert.False(start.UpdateRestart);
        Assert.Equal(0, start.LateSeconds);
        Assert.Equal(0, store.Record(PlaytimeSlot.Session)!.Seconds);
        Assert.Null(store.Read(PlaytimeSlot.Pending));
    }

    [Fact]
    public void LeftoverSession_BecomesPending_ReplacingAnOlderOne_AndIsSentLate()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Pending] = Rec(30, Now.AddDays(-3));
        store.Texts[PlaytimeSlot.Session] = Rec(1234, Now.AddHours(-5));

        var start = NewSession(store).Begin(true, 0);

        Assert.Equal(1234, start.LateSeconds); // only the youngest is kept
        Assert.Equal(1234, store.Record(PlaytimeSlot.Pending)!.Seconds);
        Assert.Equal(0, store.Record(PlaytimeSlot.Session)!.Seconds); // this run's own record
    }

    [Fact]
    public void LatePending_IsDeletedOnlyWhenTheFeedConfirms()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Pending] = Rec(300, Now.AddDays(-1));
        var session = NewSession(store);
        Assert.Equal(300, session.Begin(true, 0).LateSeconds);
        Assert.NotNull(store.Read(PlaytimeSlot.Pending)); // still there while the feed request runs

        session.ConfirmLateDelivered();
        Assert.Null(store.Read(PlaytimeSlot.Pending));
    }

    [Fact]
    public void UpdateRestart_ContinuesFromTheCarriedSeconds_AndDropsPending()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Session] = Rec(600, Now.AddMinutes(-2), updateQuit: true);
        var session = NewSession(store);

        var start = session.Begin(true, 1.0);
        Assert.True(start.UpdateRestart);
        Assert.Equal(0, start.LateSeconds);
        Assert.Null(store.Read(PlaytimeSlot.Pending));
        Assert.Equal(601, store.Record(PlaytimeSlot.Session)!.Seconds); // written at once: a crash right after keeps it
        Assert.Equal(700, session.Seconds(100));
    }

    [Fact]
    public void BrokenRecords_AreDropped()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Session] = "{broken";
        store.Texts[PlaytimeSlot.Pending] = "nonsense";

        var start = NewSession(store).Begin(true, 0);

        Assert.Equal(0, start.LateSeconds);
        Assert.Null(store.Read(PlaytimeSlot.Pending));
        Assert.Equal(0, store.Record(PlaytimeSlot.Session)!.Seconds);
    }

    [Fact]
    public void Saves_Follow15sThen60s()
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        session.Begin(true, 0);
        int writes = store.Writes;

        Assert.False(session.SaveIfDue(14.9));
        Assert.True(session.SaveIfDue(15));
        Assert.False(session.SaveIfDue(29));
        Assert.True(session.SaveIfDue(30));
        Assert.Equal(30, store.Record(PlaytimeSlot.Session)!.Seconds);

        Assert.True(session.SaveIfDue(300)); // the slow phase begins
        Assert.False(session.SaveIfDue(359));
        Assert.True(session.SaveIfDue(360));
        Assert.Equal(writes + 4, store.Writes);
    }

    [Fact]
    public void Seconds_AreCappedAt24Hours()
    {
        var session = NewSession(new MemoryStore());
        session.Begin(true, 0);
        Assert.Equal(PlaytimeRules.MaxSeconds, session.Seconds(200000));
    }

    [Fact]
    public void QuitReport_Done_DeletesTheRecord()
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        session.Begin(true, 0);

        Assert.Equal(90, session.End(90.7));
        Assert.Equal(90, store.Record(PlaytimeSlot.Session)!.Seconds);
        Assert.False(session.SaveIfDue(10000)); // ended: no more saves
        session.ReportAnswered(204);
        Assert.Null(store.Read(PlaytimeSlot.Session));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(503)]
    public void QuitReport_Failed_KeepsTheRecordForTheLateReport(long code)
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        session.Begin(true, 0);
        session.End(42);
        session.ReportAnswered(code);
        Assert.Equal(42, store.Record(PlaytimeSlot.Session)!.Seconds);

        Assert.Equal(42, NewSession(store).Begin(true, 0).LateSeconds); // the next start sends it as ls
    }

    [Fact]
    public void End_IsIdempotent()
    {
        var session = NewSession(new MemoryStore());
        session.Begin(true, 0);
        Assert.Equal(10, session.End(10));
        Assert.Equal(0, session.End(20));
    }

    [Fact]
    public void UpdateQuit_WritesTheMarkerWithTheSeconds_AndTheRestartContinues()
    {
        var store = new MemoryStore();
        var first = NewSession(store);
        first.Begin(true, 0);
        first.MarkUpdateQuit(500);
        var record = store.Record(PlaytimeSlot.Session)!;
        Assert.True(record.UpdateQuit);
        Assert.Equal(500, record.Seconds);

        _now = Now.AddSeconds(40);
        var second = NewSession(store);
        var start = second.Begin(true, 0);
        Assert.True(start.UpdateRestart);
        Assert.Equal(500, start.CarriedSeconds);
    }

    [Fact]
    public void SwitchedOff_AtStart_KeepsNoRecords_ButStillSeesTheUpdateRestart()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Session] = Rec(0, Now.AddMinutes(-1), updateQuit: true);
        store.Texts[PlaytimeSlot.Pending] = Rec(77, Now.AddDays(-1));
        var session = NewSession(store);

        var start = session.Begin(enabled: false, realtime: 0);

        Assert.True(start.UpdateRestart);
        Assert.Equal(0, start.LateSeconds);
        Assert.Empty(store.Texts);
        Assert.False(session.SaveIfDue(1000));
        Assert.Equal(0, session.End(1000));
        Assert.Empty(store.Texts);
    }

    [Fact]
    public void SwitchedOff_UpdateQuit_CarriesOnlyTheMarker()
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        session.Begin(false, 0);
        session.MarkUpdateQuit(800);
        var record = store.Record(PlaytimeSlot.Session)!;
        Assert.True(record.UpdateQuit);
        Assert.Equal(0, record.Seconds);
    }

    [Fact]
    public void SwitchingOff_DeletesBothRecords_AtOnce_AndOnResumes()
    {
        var store = new MemoryStore();
        store.Texts[PlaytimeSlot.Pending] = Rec(120, Now.AddDays(-1));
        var session = NewSession(store);
        session.Begin(true, 0);

        session.SetEnabled(false, 20);
        Assert.Empty(store.Texts);
        Assert.False(session.SaveIfDue(500));

        session.SetEnabled(true, 600);
        Assert.Equal(600, store.Record(PlaytimeSlot.Session)!.Seconds);
    }

    [Fact]
    public void RestartSegment_CountsFromZeroAgain()
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        session.Begin(true, 0);
        session.RestartSegment(1000);
        Assert.Equal(0, store.Record(PlaytimeSlot.Session)!.Seconds);
        Assert.Equal(25, session.Seconds(1025));
    }

    [Fact]
    public void NotBegun_DoesNothing()
    {
        var store = new MemoryStore();
        var session = NewSession(store);
        Assert.False(session.SaveIfDue(100));
        Assert.Equal(0, session.End(100));
        session.MarkUpdateQuit(100);
        session.ConfirmLateDelivered();
        Assert.Empty(store.Texts);
    }
}

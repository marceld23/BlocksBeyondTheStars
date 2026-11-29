// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The desktop play-time records (<see cref="PlaytimeFileStore"/>): <c>session.json</c> / <c>pending.json</c>
/// in the <c>playtime</c> folder, written by swap, and every failure swallowed.</summary>
public sealed class PlaytimeFileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bbts_playtime_" + Guid.NewGuid().ToString("N"), "playtime");

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_dir)!, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public void Write_CreatesTheFolder_AndReadReturnsTheText()
    {
        var store = new PlaytimeFileStore(_dir);
        Assert.Null(store.Read(PlaytimeSlot.Session));

        Assert.True(store.Write(PlaytimeSlot.Session, "{\"seconds\":1}"));
        Assert.True(store.Write(PlaytimeSlot.Pending, "{\"seconds\":2}"));

        Assert.Equal(Path.Combine(_dir, "session.json"), store.PathOf(PlaytimeSlot.Session));
        Assert.Equal(Path.Combine(_dir, "pending.json"), store.PathOf(PlaytimeSlot.Pending));
        Assert.Equal("{\"seconds\":1}", store.Read(PlaytimeSlot.Session));
        Assert.Equal("{\"seconds\":2}", store.Read(PlaytimeSlot.Pending));
    }

    [Fact]
    public void Write_ReplacesTheOldRecord_AndLeavesNoTempFile()
    {
        var store = new PlaytimeFileStore(_dir);
        store.Write(PlaytimeSlot.Session, "{\"seconds\":1}");
        Assert.True(store.Write(PlaytimeSlot.Session, "{\"seconds\":99}"));

        Assert.Equal("{\"seconds\":99}", store.Read(PlaytimeSlot.Session));
        Assert.Equal(new[] { "session.json" }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Delete_RemovesOnlyThatRecord_AndToleratesAbsence()
    {
        var store = new PlaytimeFileStore(_dir);
        store.Delete(PlaytimeSlot.Pending); // nothing there: no throw
        store.Write(PlaytimeSlot.Session, "a");
        store.Write(PlaytimeSlot.Pending, "b");

        store.Delete(PlaytimeSlot.Pending);

        Assert.Null(store.Read(PlaytimeSlot.Pending));
        Assert.Equal("a", store.Read(PlaytimeSlot.Session));
    }

    [Fact]
    public void WithoutAFolder_NothingIsKept_AndNothingThrows()
    {
        var store = new PlaytimeFileStore(null);
        Assert.False(store.Write(PlaytimeSlot.Session, "x"));
        Assert.Null(store.Read(PlaytimeSlot.Session));
        store.Delete(PlaytimeSlot.Session);
    }

    [Fact]
    public void AFolderThatIsAFile_FailsQuietly()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir)!);
        File.WriteAllText(_dir, "in the way");
        var store = new PlaytimeFileStore(_dir);

        Assert.False(store.Write(PlaytimeSlot.Session, "x"));
        Assert.Null(store.Read(PlaytimeSlot.Session));
        store.Delete(PlaytimeSlot.Session);
    }

    [Fact]
    public void ASessionOverFiles_SurvivesTheNextStart()
    {
        var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var first = new PlaytimeSession(new PlaytimeFileStore(_dir), () => now);
        first.Begin(true, 0);
        first.SaveIfDue(15);
        first.SaveIfDue(30); // then the process dies — no quit report

        var next = new PlaytimeSession(new PlaytimeFileStore(_dir), () => now.AddHours(1));
        Assert.Equal(30, next.Begin(true, 0).LateSeconds);
        Assert.True(File.Exists(Path.Combine(_dir, "pending.json")));
        next.ConfirmLateDelivered();
        Assert.False(File.Exists(Path.Combine(_dir, "pending.json")));
    }
}

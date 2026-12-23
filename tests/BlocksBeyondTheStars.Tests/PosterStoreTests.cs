// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Posters;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4141/#4142: the poster table (<c>poster</c>, keyed by scope + id) in the SQLite save and in the in-memory save's
/// snapshot — the same script against both: insert, replace, delete, scopes kept apart, rows never aliased. A sign
/// (#4249) is a row of the same table with its kind, text and direction.
/// </summary>
public sealed class PosterStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_posterstore_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private static StoredPoster Row(string scope, int id, int x, string owner) => new()
    {
        Scope = scope,
        Id = id,
        X = x,
        Y = 64,
        Z = -7,
        Face = 3,
        W = 2,
        H = 1,
        Palette = PosterFormatTests.Palette(),
        Pixels = PosterFormatTests.Pixels(2, 1),
        OwnerId = owner.ToLowerInvariant(),
        OwnerName = owner,
        CreatedUnix = 1_800_000_000L + id,
    };

    private static void Exercise(IWorldRepository repo)
    {
        repo.SavePoster(Row("sys0-p1", 1, 10, "Elora"));
        repo.SavePoster(Row("sys0-p1", 2, 20, "Kamo"));
        repo.SavePoster(Row("ship:Elora", 1, 3, "Elora")); // the same id in another scope is another poster
        repo.SavePoster(Row("sys0-p1", 2, 21, "Kamo"));     // moved: an upsert
        repo.SavePoster(Row("sys0-p1", 3, 30, "Kamo"));
        repo.DeletePoster("sys0-p1", 3);
        repo.DeletePoster("sys0-p1", 99); // nothing there: no error
        repo.SavePoster(Sign("sys0-p1", 4, "Welcome to my base!"));
        repo.SavePoster(Sign("sys0-p1", 4, "Back in five minutes", style: 4)); // a new text and colour (#4258): an upsert
    }

    private static StoredPoster Sign(string scope, int id, string text, int style = 0)
    {
        var sign = Row(scope, id, 40, "Kamo");
        (sign.Kind, sign.Text, sign.Dir, sign.Face, sign.W, sign.H, sign.Palette, sign.Pixels, sign.Style) =
            (PosterKinds.Sign, text, 5, SignFormat.TopFace, 1, 1, string.Empty, string.Empty, style);
        return sign;
    }

    private static void Check(IWorldRepository repo)
    {
        var world = repo.ListPosters("sys0-p1");
        Assert.Equal(new[] { 1, 2, 4 }, world.Select(p => p.Id));
        Assert.Equal(new[] { 10, 21, 40 }, world.Select(p => p.X));
        var first = world[0];
        Assert.Equal((PosterKinds.Picture, string.Empty, 0, 0), (first.Kind, first.Text, first.Dir, first.Style));
        var sign = world[2];
        Assert.Equal((PosterKinds.Sign, "Back in five minutes", 5, SignFormat.TopFace, string.Empty, 4),
            (sign.Kind, sign.Text, sign.Dir, sign.Face, sign.Pixels, sign.Style));
        Assert.Equal(("sys0-p1", 64, -7, 3, 2, 1, "elora", "Elora", 1_800_000_001L),
            (first.Scope, first.Y, first.Z, first.Face, first.W, first.H, first.OwnerId, first.OwnerName, first.CreatedUnix));
        Assert.Equal(PosterFormatTests.Pixels(2, 1), first.Pixels);
        Assert.Equal(PosterFormatTests.Palette(), first.Palette);
        Assert.Equal(3, Assert.Single(repo.ListPosters("ship:Elora")).X);
        Assert.Empty(repo.ListPosters("sys0-p2"));
    }

    [Fact]
    public void Sqlite_KeepsThePosters_AcrossAReopen()
    {
        var paths = new SaveGamePaths(_root, "poster_sqlite");
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            Exercise(repo);
            Check(repo);
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        Check(reopened);
    }

    [Fact]
    public void AnOldSqliteSave_WithoutTheSignColumns_GetsThem_AndItsPostersStayPictures()
    {
        var paths = new SaveGamePaths(_root, "poster_old");
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            repo.SavePoster(Row("sys0-p1", 1, 10, "Elora"));
        }

        // Turn the table back into the shape a save had before #4249.
        using (var connection = new SqliteConnection($"Data Source={paths.DatabaseFile};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "ALTER TABLE poster DROP COLUMN kind; ALTER TABLE poster DROP COLUMN text; ALTER TABLE poster DROP COLUMN dir; " +
                              "ALTER TABLE poster DROP COLUMN style;";
            cmd.ExecuteNonQuery();
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        var old = Assert.Single(reopened.ListPosters("sys0-p1"));
        Assert.Equal((PosterKinds.Picture, string.Empty, 0, PosterFormatTests.Pixels(2, 1), 0),
            (old.Kind, old.Text, old.Dir, old.Pixels, old.Style));
        reopened.SavePoster(Sign("sys0-p1", 2, "New"));
        Assert.Equal("New", reopened.ListPosters("sys0-p1").Single(p => p.Id == 2).Text);
    }

    [Fact]
    public void AnOldSqliteSave_WithoutTheStyleColumn_GetsIt_AndItsSignsStayWooden()
    {
        var paths = new SaveGamePaths(_root, "poster_old_style");
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            repo.SavePoster(Sign("sys0-p1", 1, "Shed"));
        }

        // Turn the table back into the shape a save had with wooden signs, before #4258.
        using (var connection = new SqliteConnection($"Data Source={paths.DatabaseFile};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "ALTER TABLE poster DROP COLUMN style;";
            cmd.ExecuteNonQuery();
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        var old = Assert.Single(reopened.ListPosters("sys0-p1"));
        Assert.Equal((PosterKinds.Sign, "Shed", SignStyles.Wood), (old.Kind, old.Text, old.Style));
        reopened.SavePoster(Sign("sys0-p1", 2, "Lab", style: 1));
        Assert.Equal(1, reopened.ListPosters("sys0-p1").Single(p => p.Id == 2).Style);
    }

    /// <summary>#4584/#4585: a photo frame's style and a pinboard's notes keep in both stores.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APhotoFrame_AndAPinboard_KeepTheirContent(bool sqlite)
    {
        var board = new Pinboard();
        board.Add(1, 2, 3, "Größe: \"12\" 🚀", "Zoë");
        board.Add(4, 0, 5, "it's here", "Kamo");
        board.Connect(1, 2);
        string notes = PinboardFormat.Write(board);
        var framed = Row("sys0-p1", 1, 10, "Elora");
        framed.Style = PhotoFrameStyles.White;
        var pins = Row("sys0-p1", 2, 20, "Kamo");
        (pins.Kind, pins.Text, pins.W, pins.H, pins.Palette, pins.Pixels) = (PosterKinds.Pinboard, notes, 3, 2, string.Empty, string.Empty);

        var paths = new SaveGamePaths(_root, "poster_pins_" + sqlite);
        IWorldRepository repo = sqlite ? new SqliteWorldRepository(paths) : new MemoryWorldRepository(paths);
        using (repo as IDisposable)
        {
            repo.Initialize();
            repo.SavePoster(framed);
            repo.SavePoster(pins);
            if (!sqlite)
            {
                CheckPins(repo, notes);
                return;
            }
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        CheckPins(reopened, notes);
    }

    private static void CheckPins(IWorldRepository repo, string notes)
    {
        var rows = repo.ListPosters("sys0-p1");
        Assert.Equal((PosterKinds.Picture, PhotoFrameStyles.White), (rows[0].Kind, rows[0].Style));
        Assert.Equal((PosterKinds.Pinboard, notes), (rows[1].Kind, rows[1].Text));
        Assert.True(PinboardFormat.TryParse(rows[1].Text, out var back));
        Assert.True(back.AreConnected(1, 2));
    }

    [Fact]
    public void TheMemorySave_CarriesThePosters_InItsSnapshot_WithoutAliasing()
    {
        var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "poster_memory"));
        repo.Initialize();
        Exercise(repo);
        Check(repo);
        repo.ListPosters("sys0-p1")[0].X = 999; // a read is a copy
        Check(repo);

        var blob = repo.ExportSnapshotBlob();
        var restored = new MemoryWorldRepository(new SaveGamePaths(_root, "poster_memory_2"));
        restored.Initialize();
        restored.SavePoster(Row("sys0-p1", 7, 1, "Stale")); // an import replaces what was there
        restored.ImportSnapshotBlob(blob);
        Check(restored);
    }
}

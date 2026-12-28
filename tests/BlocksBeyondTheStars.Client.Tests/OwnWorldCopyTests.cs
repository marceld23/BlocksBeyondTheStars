// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Security.Cryptography;
using System.Text;
using BlocksBeyondTheStars.Client.Portal;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4746: the copy of an own world for an online world, on real saves the way the server writes them: it is complete, the
/// own world stays untouched, and what the online server would refuse is said before anything is sent.
/// </summary>
public sealed class OwnWorldCopyTests : IDisposable
{
    private static readonly PortalWorldsResult Server = new() { SaveVersion = WorldMetadata.CurrentSaveVersion, UploadMaxBytes = 50L * 1024 * 1024 };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_ownworld_" + Guid.NewGuid().ToString("N"));

    public OwnWorldCopyTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private SqliteWorldRepository OpenWorld(string name, int saveVersion = WorldMetadata.CurrentSaveVersion, long seed = 7)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        repo.Initialize();
        repo.SaveMetadata(new WorldMetadata { WorldName = name, Seed = seed, SaveVersion = saveVersion });
        return repo;
    }

    private string ClosedWorld(string name, int saveVersion = WorldMetadata.CurrentSaveVersion)
    {
        OpenWorld(name, saveVersion).Dispose();
        return Db(name);
    }

    private string Db(string name) => Path.Combine(_root, name, "world.db");

    /// <summary>Every file of a world folder with its content and its time.</summary>
    private string State(string name) => string.Join("\n", Directory.GetFiles(Path.Combine(_root, name), "*", SearchOption.AllDirectories)
        .OrderBy(f => f, StringComparer.Ordinal)
        .Select(f => $"{f} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))} {File.GetLastWriteTimeUtc(f).Ticks}"));

    [Fact]
    public void AClosedWorld_IsCopiedWhole_AndStaysAsItIs()
    {
        string db = ClosedWorld("home");
        string before = State("home");

        var check = OwnWorldCopy.Check(db, Server);
        Assert.Equal(OwnWorldProblem.None, check.Problem);
        Assert.Empty(check.Bytes); // a check copies nothing
        var copy = OwnWorldCopy.Copy(db, Server);

        Assert.Equal(OwnWorldProblem.None, copy.Problem);
        Assert.Equal(File.ReadAllBytes(db), copy.Bytes);
        Assert.Equal(before, State("home"));
    }

    [Fact]
    public void AnOpenWorld_IsRefused_AndCanGoOnceItIsLeft()
    {
        using (OpenWorld("running"))
        {
            // Windows says that somebody holds the file; elsewhere the side files of a running world say it.
            var expected = OperatingSystem.IsWindows() ? OwnWorldProblem.Open : OwnWorldProblem.NotClosed;
            var copy = OwnWorldCopy.Copy(Db("running"), Server);
            Assert.Equal(expected, copy.Problem);
            Assert.Empty(copy.Bytes);
        }

        Assert.Equal(OwnWorldProblem.None, OwnWorldCopy.Check(Db("running"), Server).Problem);
    }

    /// <summary>A game that crashed leaves its newest changes in the write-ahead file. Such a world is refused, and what the
    /// sentence tells the player to do — open it once and leave it — brings the changes into the copy.</summary>
    [Fact]
    public void AWorldThatCrashed_IsRefused_UntilItWasOpenedAndLeftOnce()
    {
        Directory.CreateDirectory(Path.Combine(_root, "crashed"));
        using (var repo = OpenWorld("alive"))
        {
            repo.Flush();
            repo.SaveMetadata(new WorldMetadata { WorldName = "newest change", Seed = 7, SaveVersion = WorldMetadata.CurrentSaveVersion });
            CopyOpenFile(Db("alive"), Db("crashed"));
            CopyOpenFile(Db("alive") + "-wal", Db("crashed") + "-wal");
        }

        string before = State("crashed");
        var refused = OwnWorldCopy.Copy(Db("crashed"), Server);
        Assert.Equal(OwnWorldProblem.NotClosed, refused.Problem);
        Assert.Empty(refused.Bytes);
        Assert.Equal(before, State("crashed"));
        Assert.DoesNotContain("newest change", Encoding.UTF8.GetString(File.ReadAllBytes(Db("crashed"))), StringComparison.Ordinal);

        using (var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "crashed")))
        {
            repo.Initialize();
        }

        var copy = OwnWorldCopy.Copy(Db("crashed"), Server);
        Assert.Equal(OwnWorldProblem.None, copy.Problem);
        Assert.Contains("newest change", Encoding.UTF8.GetString(copy.Bytes), StringComparison.Ordinal);
    }

    private static void CopyOpenFile(string from, string to)
    {
        using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var target = File.Create(to);
        source.CopyTo(target);
    }

    [Fact]
    public void AWorldOverTheLimit_IsRefused_WithItsSize()
    {
        string db = ClosedWorld("big");
        long size = new FileInfo(db).Length;

        var check = OwnWorldCopy.Copy(db, new PortalWorldsResult { UploadMaxBytes = size - 1 });
        Assert.Equal(OwnWorldProblem.TooLarge, check.Problem);
        Assert.Equal((size, size - 1), (check.SizeBytes, check.MaxBytes));
        Assert.Empty(check.Bytes);
        Assert.Equal(OwnWorldProblem.None, OwnWorldCopy.Check(db, new PortalWorldsResult { UploadMaxBytes = size }).Problem);

        Assert.Equal(OwnWorldCopy.DefaultMaxBytes, OwnWorldCopy.Check(db, new PortalWorldsResult()).MaxBytes); // an older WorldHost
        Assert.Equal(51, OwnWorldCopy.Megabytes(OwnWorldCopy.DefaultMaxBytes + 1)); // never "50 MB, 50 MB is the most"
        Assert.Equal(50, OwnWorldCopy.Megabytes(OwnWorldCopy.DefaultMaxBytes));
    }

    /// <summary>The version comes from the sidecar the server writes with every save; without one the online server decides.</summary>
    [Fact]
    public void AWorldNewerThanTheOnlineServer_IsRefused()
    {
        string db = ClosedWorld("newer", WorldMetadata.CurrentSaveVersion);
        Assert.Equal(WorldMetadata.CurrentSaveVersion, OwnWorldCopy.ReadSaveVersion(db));

        var older = new PortalWorldsResult { SaveVersion = WorldMetadata.CurrentSaveVersion - 1 };
        Assert.Equal(OwnWorldProblem.TooNew, OwnWorldCopy.Copy(db, older).Problem);
        Assert.Equal(OwnWorldProblem.None, OwnWorldCopy.Copy(db, Server).Problem);
        Assert.Equal(OwnWorldProblem.None, OwnWorldCopy.Copy(db, new PortalWorldsResult()).Problem); // a server that names no version

        File.Delete(Path.Combine(_root, "newer", "world.meta.json"));
        Assert.Equal(OwnWorldProblem.None, OwnWorldCopy.Copy(db, older).Problem);
    }

    [Fact]
    public void SomethingElse_IsNoWorld()
    {
        string file = Path.Combine(_root, "notes.db");
        Assert.Equal(OwnWorldProblem.Unreadable, OwnWorldCopy.Copy(file, Server).Problem); // not there
        File.WriteAllText(file, string.Empty);
        Assert.Equal(OwnWorldProblem.Unreadable, OwnWorldCopy.Copy(file, Server).Problem);
        File.WriteAllText(file, "a shopping list that is longer than sixteen letters");
        Assert.Equal(OwnWorldProblem.Unreadable, OwnWorldCopy.Copy(file, Server).Problem);
    }

    /// <summary>Every sentence a child can meet on the way exists in all fourteen languages, with what is filled in, and
    /// names no file and no folder.</summary>
    [Fact]
    public void TheSentences_ExistInEveryLanguage_WithoutFileNames()
    {
        var keys = Enum.GetValues<OwnWorldProblem>().Select(OwnWorldCopy.TextKey)
            .Concat(new[] { "own_title", "own_backup", "own_ask", "own_replace", "own_sending", "own_checking", "public_note", "save_hint", "err_upload_stopped", "err_upload_broken" }
                .Select(k => k.StartsWith("ui.", StringComparison.Ordinal) ? k : "ui.portal." + k))
            .Distinct(StringComparer.Ordinal).ToList();
        foreach (var locale in Enum.GetValues<GameLocale>())
        {
            var text = TestContent.Shared.CreateLocalizer(locale);
            foreach (string key in keys)
            {
                Assert.True(text.Has(key), $"{key} is missing in {locale}");
                Assert.DoesNotContain("world.db", text.Get(key), StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(".db", text.Get(key), StringComparison.OrdinalIgnoreCase);
            }

            string large = text.Get(OwnWorldCopy.TextKey(OwnWorldProblem.TooLarge));
            Assert.Contains("{size}", large, StringComparison.Ordinal);
            Assert.Contains("{max}", large, StringComparison.Ordinal);
            Assert.Contains("…", text.Get("ui.portal.own_sending"), StringComparison.Ordinal); // the spinner turns while the text has one
            Assert.Contains("…", text.Get("ui.portal.own_checking"), StringComparison.Ordinal);
        }
    }
}

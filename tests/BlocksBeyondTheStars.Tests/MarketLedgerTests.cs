// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The market's ledger (#4230, <see cref="MarketLedger"/>): only what differs from normal is stored, recovery happens
/// lazily on the next read, a recovered entry and a full purse leave the store, and the ledger survives a write and a
/// reload — while a missing or broken document is simply an empty ledger.
/// </summary>
public sealed class MarketLedgerTests : IDisposable
{
    private static readonly MarketDefinition Market = ContentLoader.LoadFromDirectory(TestPaths.DataDir()).Market;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_marketledger_" + Guid.NewGuid().ToString("N"));
    private readonly SqliteWorldRepository _repo;

    public MarketLedgerTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "ledger"));
        _repo.Initialize();
    }

    private MarketLedger NewLedger() => new(_repo, Market, new NullGameLogger());

    [Fact]
    public void AnUntradedPlace_HasNoEntry_FullPurse_NormalStock()
    {
        var ledger = NewLedger();
        Assert.Equal(40, ledger.Level("p", "iron_ore", 40, 3.0));
        Assert.Equal(400, ledger.Purse("p", 400, 3.0));
        Assert.Equal(0, ledger.Count);
        Assert.False(ledger.Dirty);
    }

    [Fact]
    public void AStock_RecoversLazily_AndLeavesTheStore_OnceBackWithinTolerance()
    {
        var ledger = NewLedger();
        ledger.SetLevel("p", "iron_ore", 10, 40, now: 0);
        Assert.True(ledger.Has("p", "iron_ore"));

        double rate = Market.Rules.RecoveryPerDay;
        Assert.Equal(MarketMath.Recover(10, 40, 2, rate), ledger.Level("p", "iron_ore", 40, now: 2), 9);
        Assert.True(ledger.Has("p", "iron_ore")); // the read leaves it stored as it was (nothing moves on a read)

        Assert.Equal(40, ledger.Level("p", "iron_ore", 40, now: 60));
        Assert.False(ledger.Has("p", "iron_ore"));
        Assert.Equal(0, ledger.Count);

        ledger.SetLevel("p", "iron_ore", 39.7, 40, now: 0); // within half a unit of normal: never stored
        Assert.False(ledger.Has("p", "iron_ore"));
    }

    [Fact]
    public void ThePurse_IsCappedAtItsMaximum_AndNeverBelowZero_AndAFullPurseIsNotStored()
    {
        var ledger = NewLedger();
        ledger.SetPurse("p", 5000, 400, now: 0);
        Assert.False(ledger.Has("p", string.Empty));
        Assert.Equal(400, ledger.Purse("p", 400, 0));

        ledger.SetPurse("p", -30, 400, now: 0);
        Assert.Equal(0, ledger.Purse("p", 400, 0));
        Assert.True(ledger.Purse("p", 400, 4) > 0); // a purse refills over the days, as a stock does

        ledger.SetPurse("p", 399.5, 400, now: 0);
        Assert.False(ledger.Has("p", string.Empty));
    }

    [Fact]
    public void Compact_DropsEveryRecoveredEntry()
    {
        var ledger = NewLedger();
        ledger.SetLevel("a", "iron_ore", 0, 40, now: 0);
        ledger.SetLevel("b", "iron_ore", 0, 40, now: 50);
        ledger.SetPurse("a", 0, 400, now: 0);
        Assert.Equal(3, ledger.Count);

        ledger.Compact(now: 60);

        Assert.Equal(1, ledger.Count);
        Assert.True(ledger.Has("b", "iron_ore"));
    }

    [Fact]
    public void Flush_WritesTheLedger_AndANewLedgerReadsItBack()
    {
        var ledger = NewLedger();
        ledger.SetLevel("settle|x|miners", "iron_ore", 12, 40, now: 3);
        ledger.SetPurse("settle|x|miners", 150, 400, now: 3);
        Assert.True(ledger.Dirty);
        ledger.Flush(now: 3);
        Assert.False(ledger.Dirty);
        Assert.NotNull(_repo.LoadNamedBlob(MarketLedger.BlobName));

        var reloaded = NewLedger();
        Assert.Equal(2, reloaded.Count);
        Assert.Equal(12, reloaded.Level("settle|x|miners", "iron_ore", 40, now: 3), 9);
        Assert.Equal(150, reloaded.Purse("settle|x|miners", 400, now: 3), 9);
    }

    [Fact]
    public void ABrokenOrMissingDocument_IsAnEmptyLedger()
    {
        Assert.Equal(0, NewLedger().Count);

        _repo.SaveNamedBlob(MarketLedger.BlobName, "{ this is not a ledger");
        var broken = NewLedger();
        Assert.Equal(0, broken.Count);
        Assert.Equal(40, broken.Level("p", "iron_ore", 40, 0));
    }

    public void Dispose()
    {
        _repo.Dispose();
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // a locked file on Windows — the temp folder is cleaned up later
        }
    }
}

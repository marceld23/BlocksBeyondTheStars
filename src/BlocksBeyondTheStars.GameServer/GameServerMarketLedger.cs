// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The facade over the shared market's ledger (<see cref="MarketLedger"/>, #4230): stock and purse of a place read and
/// written at the server's in-game clock, and the throttled write — a trade marks the ledger changed and it is written at
/// most every <see cref="MarketLedgerSaveSeconds"/> (the first change after a quiet spell at once), and with every full
/// save (<c>SaveAll</c>: the autosave, a checkpoint, the shutdown), so a click at a counter never writes the database.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The least time between two throttled writes of the ledger.</summary>
    private const double MarketLedgerSaveSeconds = 30.0;

    /// <summary>The uptime from which on the next throttled write may run.</summary>
    private double _marketLedgerSaveAt;

    /// <summary>The market's clock: the server's fractional in-game day counter (the one <c>MarketDay</c> floors).</summary>
    private double MarketNow => _systemTimeDays;

    /// <summary>The stock level of <paramref name="item"/> at <paramref name="place"/> right now.</summary>
    private double MarketLevel(string place, string item, double normal) => _marketLedger.Level(place, item, normal, MarketNow);

    /// <summary>Stores the stock level of <paramref name="item"/> at <paramref name="place"/>.</summary>
    private void SetMarketLevel(string place, string item, double level, double normal)
        => _marketLedger.SetLevel(place, item, level, normal, MarketNow);

    /// <summary>What the purse of <paramref name="place"/> (of kind <paramref name="kind"/>) holds right now.</summary>
    private double MarketPurse(string place, string kind) => _marketLedger.Purse(place, MarketPurses.Of(_content.Market, kind), MarketNow);

    /// <summary>Stores what the purse of <paramref name="place"/> holds (capped at its kind's maximum).</summary>
    private void SetMarketPurse(string place, string kind, double credits)
        => _marketLedger.SetPurse(place, credits, MarketPurses.Of(_content.Market, kind), MarketNow);

    /// <summary>Writes the ledger when it changed: <paramref name="force"/> = now (a full save), else only when the last
    /// throttled write lies <see cref="MarketLedgerSaveSeconds"/> back.</summary>
    private void FlushMarketLedger(bool force)
    {
        if (!_marketLedger.Dirty || (!force && _uptime < _marketLedgerSaveAt))
        {
            return;
        }

        _marketLedgerSaveAt = _uptime + MarketLedgerSaveSeconds;
        _marketLedger.Flush(MarketNow);
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4230): how many entries the ledger stores.</summary>
    internal int MarketLedgerCountForTest => _marketLedger.Count;

    /// <summary>Test seam (#4230): whether the ledger stores an entry for a good (empty: the purse) of a place, as it
    /// stands — nothing is recovered by asking.</summary>
    internal bool MarketLedgerHasForTest(string place, string item) => _marketLedger.Has(place, item);

    /// <summary>Test seam (#4230): the stock level of a good at a place now.</summary>
    internal double MarketLevelForTest(string place, string item, double normal) => MarketLevel(place, item, normal);

    /// <summary>Test seam (#4230): sets the stock level of a good at a place.</summary>
    internal void SetMarketLevelForTest(string place, string item, double level, double normal) => SetMarketLevel(place, item, level, normal);

    /// <summary>Test seam (#4230): what a place's purse holds now.</summary>
    internal double MarketPurseForTest(string place, string kind) => MarketPurse(place, kind);

    /// <summary>Test seam (#4230): sets a place's purse.</summary>
    internal void SetMarketPurseForTest(string place, string kind, double credits) => SetMarketPurse(place, kind, credits);

    /// <summary>Test seam (#4230): writes the ledger now (as a full save does).</summary>
    internal void FlushMarketLedgerForTest() => FlushMarketLedger(force: true);
}

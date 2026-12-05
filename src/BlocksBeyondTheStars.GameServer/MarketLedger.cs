// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Text.Json;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The shared market's memory (#4230, docs/developer/ECONOMY.md): per place, the purse and the stock level of every good —
/// ONE ledger for the whole save, so every player trades against the same stock and the same purse of a place.
/// <list type="bullet">
/// <item><b>Only what differs from normal is stored.</b> A place nobody traded with has no entry: its purse is full and
/// every stock stands at its normal level. An entry holds the level, the normal it drifts back to, and the in-game day
/// (the server's fractional system clock) it was written at.</item>
/// <item><b>Recovery is lazy.</b> No tick moves anything. Whoever reads an entry first moves it to "now" with
/// <see cref="MarketMath.Recover"/> (<see cref="MarketRules.RecoveryPerDay"/> of the gap per in-game day). A stock back
/// within <see cref="StockTolerance"/> of its normal, or a purse within <see cref="PurseTolerance"/> of its maximum, is
/// dropped — on that read, and for every entry when the ledger is written (<see cref="Compact"/>).</item>
/// <item><b>Saved with the world</b> as the named document <see cref="BlobName"/>: written by the server's throttled flush
/// and with every full save, so a restart resets nothing. A missing or unreadable document is an empty ledger — never a
/// failed start.</item>
/// </list>
/// <para><b>Place keys</b> are built by the server (<c>GameServerMarketPlaces.cs</c>) and stay stable across restarts and
/// chunk reloads, and are the same for every player:</para>
/// <list type="table">
/// <item><term><c>settle|&lt;settlement key&gt;|&lt;theme&gt;</c></term><description>a settlement's vendor of a trade
/// (settlement place key: body + name + world seed); purse by the settlement's size — hamlet, village, town, city (a city
/// or a metropolis), village when unknown.</description></item>
/// <item><term><c>lodge|&lt;world&gt;|&lt;lodge&gt;|&lt;theme&gt;</c>, <c>wander|&lt;person&gt;|&lt;theme&gt;</c></term>
/// <description>wilderness folk at their lodge, or on a walk; purse <c>lodge</c>.</description></item>
/// <item><term><c>landmark|&lt;world&gt;|&lt;landmark&gt;|&lt;theme&gt;</c></term><description>a keeper of an inhabited
/// landmark outside any settlement; purse <c>village</c>.</description></item>
/// <item><term><c>station|&lt;station key&gt;|&lt;theme&gt;</c></term><description>a station's crew vendor; purse
/// <c>trade_station</c> on a trading station, else <c>station</c>.</description></item>
/// <item><term><c>visit|docked|&lt;station&gt;|…</c>, <c>visit|landed|&lt;body&gt;|…</c></term><description>a visiting
/// trader pilot; the key names the VISIT (it is minted once per visit), so every visit brings a fresh stock and purse;
/// purse <c>visitor</c>.</description></item>
/// <item><term><c>base|&lt;base key&gt;|&lt;theme&gt;</c>, <c>base|&lt;base key&gt;|guest</c></term><description>the
/// trading post of a player's base (purse <c>base</c>), and a travelling merchant visiting it (purse <c>merchant</c>) —
/// keyed by the base, not the visit, so a base is no money source.</description></item>
/// <item><term><c>machine|&lt;world&gt;|x|y|z</c></term><description>a trade machine, by its canonical cell; purse
/// <c>machine</c>.</description></item>
/// <item><term><c>console|&lt;player id&gt;</c></term><description>the ship's own console — one per player; purse
/// <c>console</c>.</description></item>
/// </list>
/// </summary>
internal sealed class MarketLedger
{
    /// <summary>The named document the ledger is kept in.</summary>
    internal const string BlobName = "market_ledger";

    /// <summary>A stock this close to its normal level counts as recovered and leaves the store.</summary>
    internal const double StockTolerance = 0.5;

    /// <summary>A purse this close to its maximum counts as full and leaves the store.</summary>
    internal const double PurseTolerance = 1.0;

    /// <summary>The good-key of a place's purse entry (a real good key is never empty).</summary>
    private const string PurseItem = "";

    private readonly IWorldRepository _repo;
    private readonly MarketDefinition _market;
    private readonly IGameLogger _log;

    /// <summary>Place + good → entry. Loaded on first use (the repository is ready only once the server has started).</summary>
    private Dictionary<(string Place, string Item), Entry>? _entries;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal MarketLedger(IWorldRepository repo, MarketDefinition market, IGameLogger log)
    {
        _repo = repo;
        _market = market;
        _log = log;
    }

    /// <summary>One stored deviation from normal.</summary>
    private sealed class Entry
    {
        public double Level;
        public double Normal;
        public double Day;
    }

    /// <summary>One entry as written to the document.</summary>
    private sealed class StoredEntry
    {
        public string P { get; set; } = string.Empty;
        public string I { get; set; } = string.Empty;
        public double L { get; set; }
        public double N { get; set; }
        public double D { get; set; }
    }

    private Dictionary<(string Place, string Item), Entry> Entries => _entries ??= Load();

    /// <summary>Whether something changed since the ledger was last written.</summary>
    internal bool Dirty { get; private set; }

    /// <summary>How many entries the store holds (tests and inspection).</summary>
    internal int Count => Entries.Count;

    /// <summary>Whether the store holds an entry for <paramref name="item"/> at <paramref name="place"/> (an empty item:
    /// the purse) — read as it stands, without recovering it.</summary>
    internal bool Has(string place, string item) => Entries.ContainsKey((place, item ?? PurseItem));

    /// <summary>The stock level of <paramref name="item"/> at <paramref name="place"/> now: <paramref name="normal"/>
    /// without an entry, else the stored level moved to <paramref name="now"/> (in-game days). A recovered entry is
    /// dropped.</summary>
    internal double Level(string place, string item, double normal, double now)
        => Read(place, item, Math.Max(0.0, normal), now, StockTolerance);

    /// <summary>Stores the stock level of <paramref name="item"/> at <paramref name="place"/> (never below 0); a level
    /// within <see cref="StockTolerance"/> of normal removes the entry instead.</summary>
    internal void SetLevel(string place, string item, double level, double normal, double now)
        => Write(place, item, Math.Max(0.0, level), Math.Max(0.0, normal), now, StockTolerance);

    /// <summary>What the purse of <paramref name="place"/> holds now (0..<paramref name="max"/>): full without an entry,
    /// else the stored amount moved to <paramref name="now"/>.</summary>
    internal double Purse(string place, int max, double now)
        => Math.Min(max, Read(place, PurseItem, Math.Max(0, max), now, PurseTolerance));

    /// <summary>Stores what the purse of <paramref name="place"/> holds (clamped to 0..<paramref name="max"/>); a purse
    /// within <see cref="PurseTolerance"/> of its maximum removes the entry instead.</summary>
    internal void SetPurse(string place, double credits, int max, double now)
    {
        int top = Math.Max(0, max);
        Write(place, PurseItem, Math.Min(top, Math.Max(0.0, credits)), top, now, PurseTolerance);
    }

    /// <summary>Moves every entry to <paramref name="now"/> against its stored normal and drops the recovered ones.</summary>
    internal void Compact(double now)
    {
        List<(string, string)>? gone = null;
        foreach (var kv in Entries)
        {
            var e = kv.Value;
            double tolerance = kv.Key.Item.Length == 0 ? PurseTolerance : StockTolerance;
            double level = MarketMath.Recover(e.Level, e.Normal, now - e.Day, _market.Rules.RecoveryPerDay);
            if (Math.Abs(level - e.Normal) < tolerance)
            {
                (gone ??= new List<(string, string)>()).Add(kv.Key);
            }
        }

        if (gone is null)
        {
            return;
        }

        foreach (var key in gone)
        {
            Entries.Remove(key);
        }

        Dirty = true;
    }

    /// <summary>Writes the ledger (compacted to <paramref name="now"/> first) when it changed; nothing otherwise.</summary>
    internal void Flush(double now)
    {
        Compact(now);
        if (!Dirty)
        {
            return;
        }

        var rows = new List<StoredEntry>(Entries.Count);
        foreach (var kv in Entries)
        {
            rows.Add(new StoredEntry { P = kv.Key.Place, I = kv.Key.Item, L = kv.Value.Level, N = kv.Value.Normal, D = kv.Value.Day });
        }

        rows.Sort((a, b) =>
        {
            int c = string.CompareOrdinal(a.P, b.P);
            return c != 0 ? c : string.CompareOrdinal(a.I, b.I);
        });
        _repo.SaveNamedBlob(BlobName, JsonSerializer.Serialize(rows));
        Dirty = false;
    }

    private double Read(string place, string item, double normal, double now, double tolerance)
    {
        if (!Entries.TryGetValue((place, item), out var e))
        {
            return normal;
        }

        e.Normal = normal; // the data may have changed since it was written; compaction measures against the current normal
        double level = MarketMath.Recover(e.Level, normal, now - e.Day, _market.Rules.RecoveryPerDay);
        if (Math.Abs(level - normal) < tolerance)
        {
            Entries.Remove((place, item));
            Dirty = true;
            return normal;
        }

        return level;
    }

    private void Write(string place, string item, double level, double normal, double now, double tolerance)
    {
        if (Math.Abs(level - normal) < tolerance)
        {
            if (Entries.Remove((place, item)))
            {
                Dirty = true;
            }

            return;
        }

        Entries[(place, item)] = new Entry { Level = level, Normal = normal, Day = now };
        Dirty = true;
    }

    private Dictionary<(string Place, string Item), Entry> Load()
    {
        var entries = new Dictionary<(string Place, string Item), Entry>();
        string? json = _repo.LoadNamedBlob(BlobName);
        if (string.IsNullOrEmpty(json))
        {
            return entries;
        }

        try
        {
            foreach (var row in JsonSerializer.Deserialize<List<StoredEntry>>(json!) ?? new List<StoredEntry>())
            {
                if (row is not null && !string.IsNullOrEmpty(row.P) && IsFinite(row.L) && IsFinite(row.N) && IsFinite(row.D))
                {
                    entries[(row.P, row.I ?? PurseItem)] = new Entry { Level = Math.Max(0.0, row.L), Normal = Math.Max(0.0, row.N), Day = row.D };
                }
            }
        }
        catch (JsonException e)
        {
            _log.Warn("The market ledger could not be read (" + e.Message + ") — every place starts at normal.");
            entries.Clear();
        }

        return entries;
    }

    private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
}

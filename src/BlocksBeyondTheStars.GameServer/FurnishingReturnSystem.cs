// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Persistence;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Items that wait for their owner (#4338). When the server takes down an item frame the owner did not take down
/// themselves, the frame and the item it showed go back to the owner. An owner who is not online, or who has no room at
/// that moment and is not on this world, gets them here instead, and they are paid at the next login
/// (<c>GameServer.PayPendingFurnishingReturns</c>). The book is one small named document of the save, written only when it
/// changes, so a restart loses nothing.
/// <para>Built once in <c>GameServer.ConstructSystems</c> (ADR 0019). It only keeps the book; giving the items is the
/// server's job.</para>
/// </summary>
internal sealed class FurnishingReturnSystem
{
    /// <summary>The named document of the waiting returns.</summary>
    internal const string Blob = "furnishing_returns";

    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;
    private List<WaitingItem>? _waiting;

    /// <summary>Stores the references only (the repository is only ready once the server has started).</summary>
    internal FurnishingReturnSystem(IWorldRepository repo, IGameLogger log)
    {
        _repo = repo;
        _log = log;
    }

    /// <summary>One item amount that waits for its owner.</summary>
    internal sealed class WaitingItem
    {
        public string PlayerId { get; set; } = string.Empty;
        public string Item { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    private List<WaitingItem> Waiting => _waiting ??= Load();

    /// <summary>Keeps <paramref name="count"/> of <paramref name="item"/> for <paramref name="playerId"/> until the next
    /// login. Nothing for an empty player id, item or count.</summary>
    internal void Keep(string playerId, string item, int count)
    {
        if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(item) || count <= 0)
        {
            return;
        }

        var same = Waiting.FirstOrDefault(w => w.PlayerId == playerId && w.Item == item);
        if (same is null)
        {
            Waiting.Add(new WaitingItem { PlayerId = playerId, Item = item, Count = count });
        }
        else
        {
            same.Count += count;
        }

        Save();
    }

    /// <summary>Takes everything that waits for <paramref name="playerId"/> out of the book (saved). The caller gives it
    /// and puts back what still finds no room.</summary>
    internal List<WaitingItem> TakeFor(string playerId)
    {
        var mine = Waiting.Where(w => w.PlayerId == playerId).ToList();
        if (mine.Count > 0)
        {
            Waiting.RemoveAll(w => w.PlayerId == playerId);
            Save();
        }

        return mine;
    }

    /// <summary>How many of <paramref name="item"/> wait for <paramref name="playerId"/> (tests and inspection).</summary>
    internal int CountFor(string playerId, string item)
        => Waiting.Where(w => w.PlayerId == playerId && w.Item == item).Sum(w => w.Count);

    private List<WaitingItem> Load()
    {
        if (_repo.LoadNamedBlob(Blob) is not { Length: > 0 } json)
        {
            return new List<WaitingItem>();
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<WaitingItem>>(json) ?? new List<WaitingItem>();
            list.RemoveAll(w => w is null || string.IsNullOrEmpty(w.PlayerId) || string.IsNullOrEmpty(w.Item) || w.Count <= 0);
            return list;
        }
        catch (JsonException e)
        {
            // The unreadable text is kept under its own name before the book starts afresh, so nothing is overwritten.
            _repo.SaveNamedBlob(Blob + "_unreadable", json);
            _log.Warn("The waiting furnishing returns could not be read (" + e.Message + ") — kept as " + Blob + "_unreadable.");
            return new List<WaitingItem>();
        }
    }

    private void Save() => _repo.SaveNamedBlob(Blob, JsonSerializer.Serialize(Waiting));
}

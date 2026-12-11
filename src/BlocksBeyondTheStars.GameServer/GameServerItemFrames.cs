// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Item frames (#4338): the poster board's fourth kind (<see cref="PosterKinds.ItemFrame"/>). A small frame on a wall or a
/// pedestal on top of a block (<see cref="ItemFrameStyles"/>, always 1 × 1) that shows one real item — the full item key is
/// the entry's text. Putting an item in takes exactly one piece from the inventory; another item swaps it (the old one comes
/// back); taking the frame down returns the frame and the item. Whatever does not fit a full inventory drops at the
/// player's feet — an item frame never refuses to come down and never eats an item.
/// <para>Only the owner, a world admin or the fleet admin changes a frame or takes it down: it holds somebody's item. The
/// frame goes up on every world (no player content) and shares its cap with the screens on a channel
/// (<see cref="MaxFurnishingsPerWorld"/>, <see cref="MaxFurnishingsPerShip"/>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The item an item frame is made from and turns back into.</summary>
    internal const string ItemFrameItem = "item_frame";

    /// <summary>An item-frame row as it may be loaded: the shape and a storable key (an empty frame too). A key this server
    /// does not know stays — the item comes back the day the content does.</summary>
    private static bool IsWellFormedItemFrame(StoredPoster row)
        => BoardFurnishing.IsItemFrameShape(row.Style, row.Face, row.W, row.H, row.Dir) && BoardFurnishing.IsStorableItemKey(row.Text);

    /// <summary>A new item frame, with the item it shows from the start (or empty).</summary>
    private void HandlePlaceItemFrame(PlayerSession session, PlacePosterIntent intent)
    {
        if (!BoardFurnishing.IsItemFrameShape(intent.Style, intent.Face, intent.W, intent.H, intent.Dir)
            || !BoardFurnishing.IsStorableItemKey(intent.Text))
        {
            return; // a client of ours never sends it
        }

        string shown = intent.Text ?? string.Empty;
        if (shown.Length > 0 && ShownItemRefusal(session, shown) is { } refusal)
        {
            Reject(session, "item_frame", refusal);
            return;
        }

        if (!PaceAccepted(session, "item_frame") || !TryBoardTarget(session, intent.Frame, "item_frame", out var target))
        {
            return;
        }

        var anchor = BoardAnchor(target, intent);
        var cells = FurnishingCellsOf(target.Board, PosterKinds.ItemFrame, anchor, intent);
        if ((FurnishingCellsRefusal(session, target, cells, intent.Face) ?? FurnishingCapRefusal(target, picture: false, exceptId: 0)) is { } cellRefusal)
        {
            Reject(session, "item_frame", cellRefusal);
            return;
        }

        if (!TryTakeBoardItem(session, PosterKinds.ItemFrame, intent.Style))
        {
            return;
        }

        if (shown.Length > 0 && !session.State.Inventory.Remove(shown, 1))
        {
            GiveBack(session, ItemFrameItem, session.State.Position.ToBlock()); // cannot happen after the check; nothing is lost
            Reject(session, "item_frame", "@srv.item_frame.missing_item");
            return;
        }

        CommitSign(session, target.World, target.Frame, target.Board, NewItemFrame(session, target, anchor, intent, shown));
        SendInventory(session); // the shown item moves in every mode
    }

    /// <summary>Why <paramref name="key"/> cannot go into a frame, or null: it must be an item this server knows, one the
    /// player has, and none that carries other items (a filled bag or a packed crate keeps its contents elsewhere).</summary>
    private string? ShownItemRefusal(PlayerSession session, string key)
    {
        if (_content.GetItem(key) is null || session.State.Inventory.CountOf(key) < 1)
        {
            return "@srv.item_frame.missing_item";
        }

        return CarriedContents.HasRecord(key) ? "@srv.item_frame.not_showable" : null;
    }

    private static StoredPoster NewItemFrame(PlayerSession session, BoardTarget target, Vector3i anchor, PlacePosterIntent intent, string shown)
        => new()
        {
            Scope = target.Scope,
            Id = target.Board.NextId++,
            X = anchor.X,
            Y = anchor.Y,
            Z = anchor.Z,
            Face = intent.Face,
            W = 1,
            H = 1,
            Palette = string.Empty,
            Pixels = string.Empty,
            Kind = PosterKinds.ItemFrame,
            Text = shown,
            Dir = intent.Style == ItemFrameStyles.Pedestal ? intent.Dir : 0,
            Style = intent.Style,
            OwnerId = session.State.PlayerId,
            OwnerName = session.State.Name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };

    /// <summary>The owner or an admin puts another item into a frame (or takes the item out with an empty text): exactly one
    /// piece leaves the inventory, the old item comes back — at the feet when the inventory is full. The old item is its
    /// OWNER's: when an admin changes somebody else's frame it goes back to the owner
    /// (<see cref="ReturnToItemFrameOwner"/>), never to the admin. The player is saved at once, so the row (written at
    /// once) and the backpack cannot disagree after a crash.</summary>
    private void EditItemFrame(PlayerSession session, BoardTarget target, StoredPoster frame, string? text)
    {
        string next = text ?? string.Empty;
        if (!BoardFurnishing.IsStorableItemKey(next) || next == frame.Text)
        {
            return;
        }

        if (next.Length > 0 && ShownItemRefusal(session, next) is { } refusal)
        {
            Reject(session, "item_frame", refusal);
            return;
        }

        if (!MayChangeFurnishing(session, target, frame, "item_frame"))
        {
            return;
        }

        if (next.Length > 0 && !session.State.Inventory.Remove(next, 1))
        {
            Reject(session, "item_frame", "@srv.item_frame.missing_item");
            return;
        }

        string old = frame.Text;
        frame.Text = next;
        SaveChangedFurnishing(session, target, frame);
        if (old.Length > 0 && IsOwnItemFrame(session, frame))
        {
            GiveBack(session, old, session.State.Position.ToBlock());
        }
        else if (old.Length > 0)
        {
            ReturnToItemFrameOwner(frame, new List<string> { old }, fallback: null);
        }

        _repo.SavePlayer(session.State);
        SendInventory(session);
    }

    /// <summary>Whether the frame is the acting player's own. A row without an owner (none is written that way) counts as
    /// the acting player's, so its item is never left without anybody to go to.</summary>
    private static bool IsOwnItemFrame(PlayerSession session, StoredPoster frame)
        => string.IsNullOrEmpty(frame.OwnerId) || frame.OwnerId == session.State.PlayerId;

    /// <summary>A frame that came down under its owner's hands: the frame itself (unless placing costs nothing) and the item
    /// it showed (always — it was a real item) go into the inventory; what does not fit drops at
    /// <paramref name="spillAt"/>, or at the player's feet. The player is saved at once: the row goes right after this,
    /// and a crash before the next autosave must not take the item with it.</summary>
    private void GiveItemFrameBack(PlayerSession session, StoredPoster frame, Vector3i? spillAt = null)
    {
        var at = spillAt ?? session.State.Position.ToBlock();
        if (PosterCostsItem(session))
        {
            GiveBack(session, ItemFrameItem, at);
        }

        if (!string.IsNullOrEmpty(frame.Text))
        {
            GiveBack(session, frame.Text, at);
        }

        _repo.SavePlayer(session.State);
        SendInventory(session);
    }

    /// <summary>One item into the inventory; spilled at <paramref name="at"/> when it does not fit.</summary>
    private void GiveBack(PlayerSession session, string item, Vector3i at)
    {
        int left = session.State.Inventory.Add(item, 1, _content.MaxStackOf(item));
        if (left > 0)
        {
            SpillToGround(at, item, left);
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // Taken down by the server: everything goes back to the OWNER, never to the ground in front of it
    // ------------------------------------------------------------------------------------------------------

    /// <summary>An item frame that came down for a reason its owner did not choose: its block was mined (by anybody),
    /// burnt or blown away, a ship's wall was gone when the ship was parked, or an admin took it down. The frame and the
    /// item it showed go back to the owner, never to the ground in front of it, where whoever took the block could pick
    /// them up. An owner who is online gets them in the inventory: what does not fit drops at their feet on this world, or
    /// waits when they are elsewhere. An owner who is offline finds them at the next login
    /// (<see cref="FurnishingReturnSystem"/>). <paramref name="fallback"/> is only for a row without an owner: there the
    /// two items drop on the spot.</summary>
    private void ReturnItemFrameToOwner(StoredPoster frame, Vector3i? fallback)
    {
        var items = new List<string> { ItemFrameItem };
        if (!string.IsNullOrEmpty(frame.Text))
        {
            items.Add(frame.Text);
        }

        ReturnToItemFrameOwner(frame, items, fallback);
    }

    /// <summary>Hands <paramref name="items"/> (one piece each) to the owner of <paramref name="frame"/>, online or not —
    /// the rule of <see cref="ReturnItemFrameToOwner"/>.</summary>
    private void ReturnToItemFrameOwner(StoredPoster frame, List<string> items, Vector3i? fallback)
    {
        if (string.IsNullOrEmpty(frame.OwnerId))
        {
            if (fallback is { } spot)
            {
                items.ForEach(item => SpillToGround(spot, item, 1));
            }

            return;
        }

        if (FindSessionByPlayerId(frame.OwnerId) is not { } owner)
        {
            items.ForEach(item => _furnishingReturnSystem.Keep(frame.OwnerId, item, 1));
            return;
        }

        foreach (string item in items)
        {
            GiveOrKeep(owner, item, 1);
        }

        _repo.SavePlayer(owner.State);
        SendInventory(owner);
    }

    /// <summary>Into the inventory; what does not fit drops at the player's feet when they stand on this world, and waits
    /// for a later login otherwise (in space, on another world).</summary>
    private void GiveOrKeep(PlayerSession owner, string item, int count)
    {
        int left = owner.State.Inventory.Add(item, count, _content.MaxStackOf(item));
        if (left <= 0)
        {
            return;
        }

        if (owner.CurrentLocationId == _worlds.Active.LocationId && !InSpace(owner.State.PlayerId))
        {
            SpillToGround(owner.State.Position.ToBlock(), item, left);
        }
        else
        {
            _furnishingReturnSystem.Keep(owner.State.PlayerId, item, left);
        }
    }

    /// <summary>A joining player gets what their item frames held while they were away (<see cref="ReturnItemFrameToOwner"/>);
    /// what still finds no room drops at their feet or waits again.</summary>
    private void PayPendingFurnishingReturns(PlayerSession session)
    {
        var waiting = _furnishingReturnSystem.TakeFor(session.State.PlayerId);
        if (waiting.Count == 0)
        {
            return;
        }

        foreach (var w in waiting)
        {
            if (_content.GetItem(w.Item) is null)
            {
                _furnishingReturnSystem.Keep(w.PlayerId, w.Item, w.Count); // the content no longer knows it — it waits
                continue;
            }

            GiveOrKeep(session, w.Item, w.Count);
        }

        _repo.SavePlayer(session.State);
        SendInventory(session);
    }

    /// <summary>Test seam: how many of one item wait for a player's next login.</summary>
    internal int WaitingFurnishingItemsForTest(string playerId, string item) => _furnishingReturnSystem.CountFor(playerId, item);

    /// <summary>Test seam: a wall of a parked ship went another way than by the owner's hand (a fight, a redesign) — the
    /// ship-local <paramref name="cell"/> is cleared, then the board is parked again with pruning, as at the next landing.
    /// False when the owner has no ship parked here.</summary>
    internal bool PruneShipBoardForTest(string ownerId, Vector3i cell)
    {
        if (!_worlds.Active.LandedShips.TryGetValue(ownerId, out var rec) || !rec.Placed)
        {
            return false;
        }

        rec.Structure.Set(cell, BlocksBeyondTheStars.Shared.Primitives.BlockId.Air);
        LoadShipPosters(ownerId, rec, prune: true);
        return true;
    }
}

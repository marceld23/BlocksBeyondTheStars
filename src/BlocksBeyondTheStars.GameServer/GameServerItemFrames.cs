// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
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
    /// piece leaves the inventory, the old item comes back — at the feet when the inventory is full.</summary>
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
        if (old.Length > 0)
        {
            GiveBack(session, old, session.State.Position.ToBlock());
        }

        SendInventory(session);
    }

    /// <summary>A frame that came down under the player's hands: the frame itself (unless placing costs nothing) and the item
    /// it showed (always — it was a real item) go into the inventory; what does not fit drops at
    /// <paramref name="spillAt"/>, or at the player's feet.</summary>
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

    /// <summary>The item a frame showed, dropped where the frame fell (support loss of a world frame).</summary>
    private void SpillShownItem(Vector3i at, StoredPoster poster)
    {
        if (poster.Kind == PosterKinds.ItemFrame && !string.IsNullOrEmpty(poster.Text))
        {
            SpillToGround(at, poster.Text, 1);
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The parcel station (#4198): the player's personal locker (<see cref="PlayerState.ParcelLocker"/>, twelve slots) opens at
/// ANY parcel station of the world. The crate screen's messages carry it end to end — open, move one stack, put all
/// materials in, take everything out — addressed with the pseudo container id <c>parcel:x,y,z</c>
/// (<see cref="ParcelLockers"/>); the container facade (GameServerContainers.cs) hands every such id here. The server reads
/// the station's cell out of the id, checks that a parcel station stands there within <see cref="ParcelLockers.Reach"/>, and
/// serves the ASKING player's locker — so two players at one station each see their own, and mining a station loses nothing.
/// The locker is no container: it is not in the world's container store, so the Crystal Net (sensors, sorters, fabricators),
/// explosions and the container broadcast never see it. It rides with the player record (saved with it), never in a
/// per-tick or presence message — its contents go out only to the player who has it open.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The station a locker id names, if a parcel station stands there within reach of the player — else the refusal
    /// is sent and false returned.</summary>
    private bool ParcelStationServes(PlayerSession session, string lockerId, string action)
    {
        if (!ParcelLockers.TryParseId(lockerId, out int x, out int y, out int z)
            || _content.GetBlock(ParcelLockers.BlockKey) is not { } station
            || _world.GetBlock(new Vector3i(x, y, z)).Value != station.NumericId.Value)
        {
            Reject(session, action, "@srv.parcel.no_station");
            return false;
        }

        var centre = new Vector3f(x + 0.5f, y + 0.5f, z + 0.5f);
        if (session.State.AboardShip || WrapDistSq(session.State.Position, centre) > ParcelLockers.Reach * (double)ParcelLockers.Reach)
        {
            Reject(session, action, "@out_of_reach");
            return false;
        }

        return true;
    }

    /// <summary>Opens (or closes) the locker screen at a parcel station: the player's locker goes out at once, and again after
    /// every change while the screen is open.</summary>
    private void OpenParcelLocker(PlayerSession session, OpenContainerIntent intent)
    {
        if (!intent.Open)
        {
            session.OpenContainerId = null;
            return;
        }

        if (!ParcelStationServes(session, intent.ContainerId, "stash"))
        {
            return;
        }

        session.OpenContainerId = intent.ContainerId;
        SendParcelLocker(session, intent.ContainerId);
    }

    /// <summary>The player's locker, as the crate screen reads a crate: its stacks, and the slot count as the capacity.</summary>
    private void SendParcelLocker(PlayerSession session, string lockerId)
    {
        var locker = session.State.ParcelLocker;
        var items = Enumerable.Range(0, locker.SlotCount)
            .Where(i => locker.Slots[i] is { IsEmpty: false })
            .Select(i => new NetItemStack { Slot = i, Item = locker.Slots[i]!.Item, Count = locker.Slots[i]!.Count })
            .ToArray();
        Send(session, new ContainerContents { ContainerId = lockerId, Items = items, StackLimit = locker.SlotCount });
    }

    /// <summary>Moves one kind of item between the backpack and the player's locker — a click on the locker screen, like a
    /// crate's (<see cref="ContainerSystem.MoveContainerItem"/>): in, the clicked stack (or every stack with
    /// <paramref name="all"/>) as far as the locker has room; out, up to one full stack (or everything of that kind) as far as
    /// the backpack has room. Returns true if anything moved.</summary>
    private bool MoveParcelItem(PlayerSession session, string lockerId, string item, bool toLocker, bool all, int fromSlot)
    {
        if (string.IsNullOrEmpty(item) || _content.GetItem(ItemKey.Base(item)) is null
            || !ParcelStationServes(session, lockerId, toLocker ? "stash" : "loot"))
        {
            return false;
        }

        bool moved = toLocker ? PutIntoLocker(session, item, all, fromSlot) : TakeFromLocker(session, item, all);
        if (moved)
        {
            SendInventory(session);
            SendParcelLocker(session, lockerId);
        }

        return moved;
    }

    /// <summary>Into the locker: the clicked stack, or every stack of the item — as much as fits. <paramref name="quiet"/>: no
    /// "locker full" line (the bulk move says it once).</summary>
    private bool PutIntoLocker(PlayerSession session, string item, bool all, int fromSlot, bool quiet = false)
    {
        var inv = session.State.Inventory;
        int max = _content.MaxStackOf(item);
        bool clickedSlot = !all && fromSlot >= 0 && fromSlot < inv.SlotCount && inv.Slots[fromSlot] is { IsEmpty: false } c && c.Item == item;
        int offered = clickedSlot ? inv.Slots[fromSlot]!.Count : all ? inv.CountOf(item) : FirstStackCount(inv, item);
        if (offered <= 0)
        {
            return false;
        }

        int moved = offered - session.State.ParcelLocker.Add(item, offered, max);
        if (moved <= 0)
        {
            if (!quiet)
            {
                Reject(session, "stash", "@srv.parcel.full");
            }

            return false;
        }

        if (clickedSlot)
        {
            int left = inv.Slots[fromSlot]!.Count - moved;
            inv.SetSlot(fromSlot, left > 0 ? new ItemStack(item, left) : null);
        }
        else
        {
            inv.Remove(item, moved);
        }

        return true;
    }

    /// <summary>Out of the locker: one full stack of the item (or all of it) — as much as the backpack takes.
    /// <paramref name="quiet"/>: no "backpack full" line (the bulk move says it once).</summary>
    private bool TakeFromLocker(PlayerSession session, string item, bool all, bool quiet = false)
    {
        var locker = session.State.ParcelLocker;
        int inLocker = locker.CountOf(item);
        if (inLocker <= 0)
        {
            return false;
        }

        int max = _content.MaxStackOf(item);
        int want = all ? inLocker : System.Math.Min(inLocker, max);
        int taken = want - session.State.Inventory.Add(item, want, max);
        if (taken <= 0)
        {
            if (!quiet)
            {
                Reject(session, "loot", "@inventory_full");
            }

            return false;
        }

        locker.Remove(item, taken);
        return true;
    }

    private static int FirstStackCount(Inventory inv, string item)
    {
        for (int i = 0; i < inv.SlotCount; i++)
        {
            if (inv.Slots[i] is { IsEmpty: false } s && s.Item == item)
            {
                return s.Count;
            }
        }

        return 0;
    }

    /// <summary>"Store all materials" at a parcel station (the crate screen's bulk button): every loose material, component and
    /// block stack the crate sweep would take (<see cref="ContainerSystem.Stashable"/>), as far as the locker has room.</summary>
    private void StashIntoParcelLocker(PlayerSession session, string lockerId)
    {
        if (!ParcelStationServes(session, lockerId, "stash"))
        {
            return;
        }

        var inv = session.State.Inventory;
        var kinds = inv.Slots.Where(s => s is { IsEmpty: false } && ContainerSystem.Stashable(_content.GetItem(ItemKey.Base(s.Item))))
            .Select(s => s!.Item).Distinct().ToList();
        if (kinds.Count == 0)
        {
            Reject(session, "stash", "@srv.loot.nothing_to_stash");
            return;
        }

        bool any = false;
        foreach (var item in kinds)
        {
            any |= PutIntoLocker(session, item, all: true, fromSlot: -1, quiet: true);
        }

        if (!any)
        {
            Reject(session, "stash", "@srv.parcel.full");
            return;
        }

        SendInventory(session);
        SendParcelLocker(session, lockerId);
    }

    /// <summary>"Take everything out" at a parcel station: every stack of the locker, as far as the backpack has room.</summary>
    private void TakeAllFromParcelLocker(PlayerSession session, string lockerId)
    {
        if (!ParcelStationServes(session, lockerId, "loot"))
        {
            return;
        }

        var locker = session.State.ParcelLocker;
        var kinds = locker.Slots.Where(s => s is { IsEmpty: false }).Select(s => s!.Item).Distinct().ToList();
        if (kinds.Count == 0)
        {
            Reject(session, "loot", "@srv.parcel.empty");
            return;
        }

        bool any = false;
        foreach (var item in kinds)
        {
            any |= TakeFromLocker(session, item, all: true, quiet: true);
        }

        if (!any)
        {
            Reject(session, "loot", "@inventory_full");
            return;
        }

        SendInventory(session);
        SendParcelLocker(session, lockerId);
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4198): a player opens the locker screen at the parcel station on <paramref name="cell"/>.</summary>
    public void OpenParcelLockerForTest(PlayerSession session, Vector3i cell)
        => HandleOpenContainer(session, new OpenContainerIntent { ContainerId = ParcelLockers.IdFor(cell.X, cell.Y, cell.Z), Open = true });
}

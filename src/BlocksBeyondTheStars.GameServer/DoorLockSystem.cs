// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the door locks ask of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface IDoorLockHost : IServerHost
{
    /// <summary>The doors of the active world.</summary>
    IReadOnlyList<GameServer.ServerDoor> Doors { get; }

    /// <summary>Whether the player stands close enough to work the door by hand.</summary>
    bool InDoorReach(PlayerSession session, GameServer.ServerDoor door);

    /// <summary>The door's name, cleaned and screened like a sign's text; null when it was refused (the player is told).</summary>
    string? ScreenDoorName(PlayerSession session, string? raw);

    /// <summary>Why the player may not change anything where the door hangs (a refusal token), or null.</summary>
    string? BuildRefusal(PlayerSession session, GameServer.ServerDoor door);

    /// <summary>Whether two players are allies.</summary>
    bool AreAllied(string a, string b);

    /// <summary>Saves a door a player hung, with its lock.</summary>
    void StoreDoor(GameServer.ServerDoor door);

    /// <summary>A door opened, shut or was locked: the base walls and the routes of the people beside it follow.</summary>
    void DoorStateChanged(GameServer.ServerDoor door);

    /// <summary>Sends the doors of the active world to everyone in it.</summary>
    void BroadcastDoors();
}

/// <summary>
/// Door locks and their keys (#4620).
/// <list type="bullet">
/// <item><b>The lock</b> is an id with a name and an owner in one small named document of the save. A door only keeps the id
/// and whether it is shut; a key carries the id behind its item key (<see cref="DoorKeys"/>). An entry stays when its door is
/// taken down, so an id is never given twice and an old key never fits a new door.</item>
/// <item><b>Which doors.</b> Every door a player hung in the world. Its owner links the first key. A sliding or an energy door
/// opens by itself while it is unlocked (#4743). Doors of settlements and ships take no key.</item>
/// <item><b>Who may use it.</b> Whoever holds the key in the hand, wherever it came from. The owner without the key stands
/// outside too, and links another blank as a spare.</item>
/// <item><b>Leaves side by side</b> share one lock. <b>A crystal cable</b> beside the door wins over the lock.</item>
/// </list>
/// </summary>
internal sealed class DoorLockSystem
{
    /// <summary>The named document of the locks.</summary>
    internal const string Blob = "door_locks";

    private const string Verb = "door";

    private readonly IDoorLockHost _host;
    private readonly GameContent _content;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;
    private Dictionary<uint, DoorLock>? _locks;

    /// <summary>Stores the references only (the repository is only ready once the server has started).</summary>
    internal DoorLockSystem(IDoorLockHost host, GameContent content, IWorldRepository repo, IGameLogger log)
    {
        _host = host;
        _content = content;
        _repo = repo;
        _log = log;
    }

    /// <summary>One lock: which keys fit, what the door is called, and who linked the first key.</summary>
    internal sealed class DoorLock
    {
        public uint Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Owner { get; set; } = string.Empty;
    }

    private Dictionary<uint, DoorLock> Locks => _locks ??= Load();

    /// <summary>People who walk their routes do not open a locked door, and look for no way through it. One a crystal
    /// signal holds open is open for them too.</summary>
    internal static bool KeepsNpcsOut(GameServer.ServerDoor door) => door.Locked && door.Mode != DoorMode.HeldOpen;

    /// <summary>A key is linked to a door a player hung, whatever its kind; a settlement's or a ship's door takes none.</summary>
    private static bool TakesKey(GameServer.ServerDoor door) => door.PlayerBuilt;

    // ---------------- the player's hand ----------------

    /// <summary>E at a door in reach: the door's key turns the lock, and a locked door stays shut for everything else.
    /// False when the lock has no say: a hand door swings as always, an automatic one does nothing.</summary>
    internal bool HandlePress(PlayerSession session, GameServer.ServerDoor door)
    {
        if (door.LockId == 0)
        {
            return false;
        }

        if (DoorKeys.LockOf(HeldItem(session)) == door.LockId)
        {
            if (door.Mode != DoorMode.Normal)
            {
                _host.Reject(session, Verb, "@srv.door_key.cable");
            }
            else
            {
                Turn(session, door, !door.Locked);
            }

            return true;
        }

        if (!door.Locked || door.Mode != DoorMode.Normal)
        {
            return false; // a crystal signal answers for the door itself
        }

        _host.Reject(session, Verb, "@srv.door_key.needs:" + NameOf(door.LockId));
        return true;
    }

    /// <summary>Locks or unlocks the door and the other leaves of the same lock. Locking shuts it, unlocking opens it: with the
    /// key in the hand one press is enough to get in, and one more to leave it locked. An unlocked automatic door shuts behind
    /// the last player by itself (<c>TickDoors</c>).</summary>
    private void Turn(PlayerSession session, GameServer.ServerDoor door, bool locked)
    {
        foreach (var leaf in LeavesOf(door).Where(d => d.LockId == door.LockId).ToList())
        {
            leaf.Locked = locked;
            leaf.Open = !locked;
            leaf.NpcHeldUntil = 0;
            leaf.AutoCloseTimer = GameServer.SlideDoorAutoClose; // or a leaf nobody stands at would snap shut again at once
            _host.StoreDoor(leaf);
            _host.DoorStateChanged(leaf);
        }

        _host.BroadcastDoors();
        if (!locked)
        {
            _host.RaiseGameEvent(session, GameEventKeys.DoorOpened, door.Kind);
        }
    }

    /// <summary>The intent: links the blank key in the hand to the player's own door, or gives a spare for its lock.</summary>
    internal void HandleLink(PlayerSession session, LinkDoorKeyIntent intent)
    {
        if (session.Spectating || _host.Doors.FirstOrDefault(d => d.Id == intent.DoorId) is not { } door
            || !_host.InDoorReach(session, door))
        {
            return;
        }

        if (LinkRefusal(session, door) is { } refusal)
        {
            _host.Reject(session, Verb, refusal);
            return;
        }

        if (!HasRoomForKey(session.State))
        {
            _host.Reject(session, Verb, "@inventory_full"); // before the lock: a refused link leaves nothing behind
            return;
        }

        bool spare = door.LockId != 0;
        if (!spare)
        {
            if (_host.ScreenDoorName(session, intent.Name) is not { } name)
            {
                return;
            }

            FitLock(session, door, name);
        }

        GiveKey(session.State, door.LockId);
        _host.SendInventory(session);
        _host.BroadcastDoors();
        _host.Send(session, new ServerMessage { Text = (spare ? "@srv.door_key.spare:" : "@srv.door_key.linked:") + NameOf(door.LockId) });
    }

    private string? LinkRefusal(PlayerSession session, GameServer.ServerDoor door)
    {
        if (!TakesKey(door))
        {
            return DoorBlocks.IsHandOperated(door.Kind) ? "@srv.door_key.not_here" : "@srv.door_key.opens_itself";
        }

        if (!DoorKeys.IsBlank(HeldItem(session)))
        {
            return "@srv.door_key.no_blank";
        }

        string owner = door.LockId != 0 ? Locks[door.LockId].Owner : door.Owner;
        if (owner == session.State.PlayerId)
        {
            return null;
        }

        // A door of an old save has no owner on record: whoever may build there takes it over, like with a crystal cable.
        return owner.Length == 0 ? _host.BuildRefusal(session, door) : "@srv.door_key.not_yours";
    }

    /// <summary>Fits a new lock to the door, and to every other leaf that is the player's or an ally's and has no lock
    /// yet. The lock starts unlocked.</summary>
    private void FitLock(PlayerSession session, GameServer.ServerDoor door, string name)
    {
        string me = session.State.PlayerId;
        uint id = NewId();
        Locks[id] = new DoorLock { Id = id, Name = name, Owner = me };
        Save();
        foreach (var leaf in LeavesOf(door).ToList())
        {
            if (leaf.LockId != 0 || (leaf.Owner.Length > 0 && leaf.Owner != me && !_host.AreAllied(leaf.Owner, me)))
            {
                continue;
            }

            if (leaf.Owner.Length == 0)
            {
                leaf.Owner = me;
            }

            leaf.LockId = id;
            leaf.Locked = false;
            _host.StoreDoor(leaf);
        }

        var names = new DoorLockNames { Ids = new[] { id }, Names = new[] { name } };
        foreach (var s in _host.Sessions.Values.Where(s => s.Joined))
        {
            _host.Send(s, names); // on every world: the key may be traded to anybody
        }
    }

    // ---------------- keys in the inventory ----------------

    private static string HeldItem(PlayerSession session)
    {
        var inventory = session.State.Inventory;
        int slot = session.State.SelectedHotbarSlot;
        return slot >= 0 && slot < inventory.SlotCount && inventory.Slots[slot] is { IsEmpty: false } stack ? stack.Item : string.Empty;
    }

    private int MaxStack => _content.GetItem(DoorKeys.Item)?.MaxStack ?? 1;

    /// <summary>Whether the key and the blanks left over both find a place.</summary>
    private bool HasRoomForKey(PlayerState player) => PutKeyInHand(player.Inventory.Clone(), player.SelectedHotbarSlot, 1) == 0;

    private void GiveKey(PlayerState player, uint lockId) => PutKeyInHand(player.Inventory, player.SelectedHotbarSlot, lockId);

    /// <summary>Turns one blank of the hand's stack into the key. The key stays in the hand, so the next press locks the door
    /// instead of using up another blank; the blanks left over move to another slot. Returns how many of them do not fit.</summary>
    private int PutKeyInHand(Inventory inventory, int slot, uint lockId)
    {
        int left = inventory.Slots[slot]!.Count - 1;
        inventory.SetSlot(slot, new ItemStack(DoorKeys.KeyFor(lockId), 1));
        return inventory.Add(DoorKeys.Item, left, MaxStack);
    }

    // ---------------- hanging and taking down ----------------

    /// <summary>A leaf hung beside a locked door of the same player (or, when it is hung new, of an ally) joins its lock, so
    /// the gate stays one gate. True when it joined one; the caller saves the door.</summary>
    internal bool JoinNeighbour(GameServer.ServerDoor door, bool alliesToo)
    {
        if (door.LockId != 0 || !TakesKey(door))
        {
            return false;
        }

        foreach (var other in _host.Doors)
        {
            if (other.LockId == 0 || !GameServer.DoorPairing.AreLeavesBeside(door, other) || !Locks.TryGetValue(other.LockId, out var entry)
                || (entry.Owner != door.Owner && !(alliesToo && _host.AreAllied(entry.Owner, door.Owner))))
            {
                continue;
            }

            door.LockId = other.LockId;
            door.Locked = other.Locked;
            door.Open = other.Open;
            return true;
        }

        return false;
    }

    /// <summary>Puts the lock of a stored door back on it. A lock nobody knows any more is dropped: a door no key could ever
    /// open again would be worse than an unlocked one.</summary>
    internal void Restore(GameServer.ServerDoor door, StoredDoor stored)
    {
        if (stored.LockId != 0 && Locks.ContainsKey(stored.LockId))
        {
            door.LockId = stored.LockId;
            door.Locked = stored.Locked;
        }
    }

    /// <summary>Why the player may not take the door down (a refusal token), or null. A locked door comes off only for whoever
    /// hung it or linked its key, and for an admin; otherwise the lock would be worth one swing of a drill.</summary>
    internal string? TakeDownRefusal(PlayerSession session, string doorOwner, uint lockId, bool locked)
    {
        if (!locked || lockId == 0 || session.State.IsAdmin || !Locks.TryGetValue(lockId, out var entry))
        {
            return null;
        }

        string me = session.State.PlayerId;
        return doorOwner == me || entry.Owner == me ? null : "@srv.door_key.take_down:" + entry.Name;
    }

    // ---------------- what the client knows ----------------

    /// <summary>The locks of the active world's doors, for the door list.</summary>
    internal NetDoorLock[] NetLocks() => _host.Doors.Where(TakesKey).Select(d =>
    {
        var entry = d.LockId != 0 && Locks.TryGetValue(d.LockId, out var found) ? found : null;
        return new NetDoorLock
        {
            DoorId = d.Id,
            Owner = entry?.Owner ?? d.Owner,
            LockId = entry?.Id ?? 0,
            Name = entry?.Name ?? string.Empty,
            Locked = d.Locked,
        };
    }).ToArray();

    /// <summary>The names of all locks, at the join: a key in the pack may belong to a door on another world.</summary>
    internal void SendNames(PlayerSession session)
    {
        if (Locks.Count > 0)
        {
            var all = Locks.Values.ToList();
            _host.Send(session, new DoorLockNames { Ids = all.Select(l => l.Id).ToArray(), Names = all.Select(l => l.Name).ToArray() });
        }
    }

    /// <summary>The name of a lock, empty for one nobody knows.</summary>
    internal string NameOf(uint lockId) => Locks.TryGetValue(lockId, out var entry) ? entry.Name : string.Empty;

    // ---------------- the book ----------------

    /// <summary>The door and every leaf that hangs beside it without a gap: the other half of a double door, or the whole row
    /// of a wide gate.</summary>
    private List<GameServer.ServerDoor> LeavesOf(GameServer.ServerDoor door)
    {
        var row = new List<GameServer.ServerDoor> { door };
        for (int i = 0; i < row.Count; i++)
        {
            row.AddRange(_host.Doors.Where(d => !row.Contains(d) && GameServer.DoorPairing.AreLeavesBeside(row[i], d)).ToList());
        }

        return row;
    }

    /// <summary>An id no lock of this save ever had. Drawn at random, so the keys of one save say nothing about the next.</summary>
    private uint NewId()
    {
        uint id;
        do
        {
            id = BitConverter.ToUInt32(RandomBytes(), 0);
        }
        while (id == 0 || Locks.ContainsKey(id));

        return id;
    }

    private static byte[] RandomBytes()
    {
        var bytes = new byte[4];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        return bytes;
    }

    private Dictionary<uint, DoorLock> Load()
    {
        if (_repo.LoadNamedBlob(Blob) is not { Length: > 0 } json)
        {
            return new Dictionary<uint, DoorLock>();
        }

        try
        {
            var book = new Dictionary<uint, DoorLock>();
            foreach (var entry in JsonSerializer.Deserialize<List<DoorLock>>(json) ?? new List<DoorLock>())
            {
                if (entry is { Id: not 0 })
                {
                    book[entry.Id] = entry;
                }
            }

            return book;
        }
        catch (JsonException e)
        {
            // Kept under its own name before the book starts afresh, so nothing is overwritten.
            _repo.SaveNamedBlob(Blob + "_unreadable", json);
            _log.Warn("The door locks could not be read (" + e.Message + ") — kept as " + Blob + "_unreadable; the doors are unlocked.");
            return new Dictionary<uint, DoorLock>();
        }
    }

    private void Save() => _repo.SaveNamedBlob(Blob, JsonSerializer.Serialize(Locks.Values.ToList()));
}

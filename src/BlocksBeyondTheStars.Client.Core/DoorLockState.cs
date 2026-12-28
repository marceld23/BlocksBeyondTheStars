// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a press of E does at a door, seen from the item in the player's hand (#4620).</summary>
    public enum DoorUse
    {
        /// <summary>The lock has no say: a hand door opens or closes, one that opens by itself has nothing to press.</summary>
        Swing,

        /// <summary>A blank key at the own door without a lock: ask for the name, then link it.</summary>
        LinkKey,

        /// <summary>A blank key at the own door that has a lock: another key for it.</summary>
        SpareKey,

        /// <summary>The door's key: shut and lock it.</summary>
        Lock,

        /// <summary>The door's key: unlock and open it.</summary>
        Unlock,

        /// <summary>Locked, and the hand does not hold its key.</summary>
        NeedsKey,

        /// <summary>The door's key, but a crystal cable beside the door decides.</summary>
        CableDecides,
    }

    /// <summary>A name that floats over a door: one for a single door, one in the middle of a double door (#4620). The point
    /// is on the doorway's floor; <see cref="AxisX"/> says that the wall runs along X.</summary>
    public readonly struct DoorPlate
    {
        public DoorPlate(string name, float x, float y, float z, bool axisX)
        {
            Name = name;
            X = x;
            Y = y;
            Z = z;
            AxisX = axisX;
        }

        public string Name { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public bool AxisX { get; }
    }

    /// <summary>
    /// The client's mirror of the door locks (#4620): which doors of this world take a key, their names and states, and
    /// the names of all locks for the keys in the inventory. It decides what the label over a door offers and whether E opens
    /// the name dialog; the server decides again what really happens.
    /// </summary>
    public sealed class DoorLockState
    {
        private readonly Dictionary<int, NetDoorLock> _byDoor = new Dictionary<int, NetDoorLock>();
        private readonly Dictionary<uint, string> _names = new Dictionary<uint, string>();

        private readonly List<DoorPlate> _plates = new List<DoorPlate>();

        public DoorLockState()
        {
            NameOf = id => _names.TryGetValue(id, out string? name) ? name : null;
        }

        /// <summary>The name of a lock, or null when it is not known: the resolver <c>ItemNames.Display</c> takes. One
        /// delegate for good, because the quick bar asks every frame.</summary>
        public Func<uint, string?> NameOf { get; }

        /// <summary>The names to draw over the doors of this world.</summary>
        public IReadOnlyList<DoorPlate> Plates => _plates;

        /// <summary>Takes the locks of a door list; they replace the old ones, as the doors do.</summary>
        public void Apply(DoorList list)
        {
            ForgetDoors();
            foreach (var entry in list?.Locks ?? Array.Empty<NetDoorLock>())
            {
                if (entry != null)
                {
                    _byDoor[entry.DoorId] = entry;
                }
            }

            if (_byDoor.Count > 0)
            {
                PlacePlates(list!.Doors ?? Array.Empty<NetDoor>());
            }
        }

        /// <summary>One plate per door with a name; two leaves of one lock side by side in a wall share one between them.</summary>
        private void PlacePlates(NetDoor[] doors)
        {
            var open = new List<(NetDoor Door, NetDoorLock Lock)>();
            foreach (var door in doors)
            {
                if (_byDoor.TryGetValue(door.Id, out var entry) && entry.LockId != 0 && !string.IsNullOrEmpty(entry.Name))
                {
                    open.Add((door, entry));
                }
            }

            while (open.Count > 0)
            {
                var (door, entry) = open[0];
                open.RemoveAt(0);
                int mate = open.FindIndex(o => o.Lock.LockId == entry.LockId && SideBySide(door, o.Door));
                float x = door.X, z = door.Z;
                if (mate >= 0)
                {
                    x = (x + open[mate].Door.X) * 0.5f;
                    z = (z + open[mate].Door.Z) * 0.5f;
                    open.RemoveAt(mate);
                }

                _plates.Add(new DoorPlate(entry.Name, x, door.Y, z, door.AxisX));
            }
        }

        private static bool SideBySide(NetDoor a, NetDoor b)
        {
            float along = a.AxisX ? b.X - a.X : b.Z - a.Z;
            float across = a.AxisX ? b.Z - a.Z : b.X - a.X;
            return a.AxisX == b.AxisX && Math.Abs(a.Y - b.Y) < 0.1f && Math.Abs(across) < 0.1f && Math.Abs(Math.Abs(along) - 1f) < 0.1f;
        }

        /// <summary>The world changed: its doors are gone, the names of the locks stay (the keys travel along).</summary>
        public void ForgetDoors()
        {
            _byDoor.Clear();
            _plates.Clear();
        }

        /// <summary>Takes names of locks (all of them at the join, then each new one).</summary>
        public void Apply(DoorLockNames names)
        {
            var ids = names?.Ids ?? Array.Empty<uint>();
            var texts = names?.Names ?? Array.Empty<string>();
            for (int i = 0; i < ids.Length && i < texts.Length; i++)
            {
                if (ids[i] != 0 && !string.IsNullOrEmpty(texts[i]))
                {
                    _names[ids[i]] = texts[i];
                }
            }
        }

        /// <summary>A new session knows no locks until the server names them.</summary>
        public void Reset()
        {
            ForgetDoors();
            _names.Clear();
        }

        /// <summary>The lock entry of a door, or null for a door that takes no key.</summary>
        public NetDoorLock? Of(int doorId) => _byDoor.TryGetValue(doorId, out var entry) ? entry : null;

        /// <summary>What E does at a door with <paramref name="heldItem"/> in the hand. <paramref name="mode"/> is the door's
        /// Crystal Net mode (<see cref="NetDoor.Mode"/>): a cable beside the door wins over the lock.</summary>
        public DoorUse UseFor(int doorId, int mode, string? heldItem, string localPlayerId)
        {
            if (!_byDoor.TryGetValue(doorId, out var entry))
            {
                return DoorUse.Swing;
            }

            if (DoorKeys.IsBlank(heldItem) && (string.IsNullOrEmpty(entry.Owner) || entry.Owner == localPlayerId))
            {
                return entry.LockId == 0 ? DoorUse.LinkKey : DoorUse.SpareKey;
            }

            if (entry.LockId != 0 && DoorKeys.LockOf(heldItem) == entry.LockId)
            {
                return mode != 0 ? DoorUse.CableDecides : entry.Locked ? DoorUse.Unlock : DoorUse.Lock;
            }

            return entry.Locked && mode == 0 ? DoorUse.NeedsKey : DoorUse.Swing;
        }

        /// <summary>#4743: whether E does something at a door that opens by itself: only with a blank for it or its key in the
        /// hand. Without one the door is no target, and the press stays free for whatever else is there.</summary>
        public static bool WorksAutomaticDoor(DoorUse use)
            => use is DoorUse.LinkKey or DoorUse.SpareKey or DoorUse.Lock or DoorUse.Unlock or DoorUse.CableDecides;

        /// <summary>#4743: whether E goes to the aimed door before the things behind it: nobody reaches through a shut door,
        /// and whoever holds something for the lock means the door.</summary>
        public static bool GoesFirst(DoorUse use, bool open) => !open || WorksAutomaticDoor(use);

        /// <summary>#4743: whether a door that opens by itself tells somebody close by, unasked, why it does not help them: it is
        /// locked, or it takes no key while the hand holds a blank.</summary>
        public bool ExplainsItself(int doorId, int mode, string? heldItem, string localPlayerId)
            => UseFor(doorId, mode, heldItem, localPlayerId) == DoorUse.NeedsKey || (DoorKeys.IsBlank(heldItem) && Of(doorId) == null);

        /// <summary>The locale key of the line at a door: as <see cref="HintKey"/>, but a locked door of somebody else names its
        /// owner (<c>{owner}</c>), and one that opens by itself says so where nothing can be pressed.</summary>
        public string LineKey(int doorId, int mode, string? heldItem, string localPlayerId, bool handDoor, bool open)
        {
            var use = UseFor(doorId, mode, heldItem, localPlayerId);
            var entry = Of(doorId);
            if (use == DoorUse.NeedsKey && !string.IsNullOrEmpty(entry?.Owner) && entry!.Owner != localPlayerId)
            {
                return "ui.door_key.hint_locked_by";
            }

            if (use == DoorUse.Swing && !handDoor)
            {
                return entry == null && DoorKeys.IsKey(heldItem) ? "srv.door_key.opens_itself" : "ui.door.opens_itself";
            }

            return HintKey(use, open);
        }

        /// <summary>The locale key of the line over the door for a use: <c>{key}</c> is the interact key, <c>{name}</c> the
        /// door's name.</summary>
        public static string HintKey(DoorUse use, bool open) => use switch
        {
            DoorUse.LinkKey => "ui.door_key.hint_link",
            DoorUse.SpareKey => "ui.door_key.hint_spare",
            DoorUse.Lock => "ui.door_key.hint_lock",
            DoorUse.Unlock => "ui.door_key.hint_unlock",
            DoorUse.NeedsKey => "ui.door_key.hint_locked",
            DoorUse.CableDecides => "srv.door_key.cable",
            _ => open ? "ui.door.hint_close" : "ui.door.hint_open",
        };
    }
}

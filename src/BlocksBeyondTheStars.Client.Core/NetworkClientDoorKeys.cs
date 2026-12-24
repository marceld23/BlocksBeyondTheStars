// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Door keys on the wire (#4620): link a blank key to the own door, and what the server tells about the locks.
    /// Locking and unlocking is the ordinary door press (<see cref="SendDoorInteract"/>): the server looks at the item in the
    /// player's hand itself.</summary>
    public sealed partial class NetworkClient
    {
        /// <summary>The locks of this world's doors and the names of all locks.</summary>
        public DoorLockState DoorLocks { get; } = new DoorLockState();

        /// <summary>Links the blank key in the hand to door <paramref name="doorId"/>; the name only counts for a door without
        /// a lock. The server checks the door, the key and the name again.</summary>
        public void SendLinkDoorKey(int doorId, string name)
            => Send(new LinkDoorKeyIntent { DoorId = doorId, Name = name ?? string.Empty });

        /// <summary>The locks are applied before anybody hears of the new doors, so every listener finds both.</summary>
        private void HandleDoorList(DoorList m)
        {
            DoorLocks.Apply(m);
            DoorsReceived?.Invoke(m);
        }
    }
}

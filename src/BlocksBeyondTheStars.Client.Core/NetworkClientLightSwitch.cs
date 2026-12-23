// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The light switch on the wire (#4587): flip it, ask for the lamps around it, pick or drop one. With a frame the
    /// cells are those of the parked ship of that structure id, ship-local.</summary>
    public sealed partial class NetworkClient
    {
        /// <summary>The lamps around a light switch: asked for, or because the switch has none yet.</summary>
        public event Action<LightSwitchLamps>? LightSwitchLampsReceived;

        /// <summary>Turns the lamps of the switch at the cell on or off.</summary>
        public void SendLightSwitchFlip(int x, int y, int z, string frame)
            => Send(new LightSwitchIntent { X = x, Y = y, Z = z, Frame = frame ?? string.Empty, Action = LightSwitchIntent.ActionFlip });

        /// <summary>Asks for the lamps around the switch at the cell.</summary>
        public void SendLightSwitchList(int x, int y, int z, string frame)
            => Send(new LightSwitchIntent { X = x, Y = y, Z = z, Frame = frame ?? string.Empty, Action = LightSwitchIntent.ActionList });

        /// <summary>Connects (or disconnects) a lamp of the list the server sent.</summary>
        public void SendLightSwitchLamp(LightSwitchLamps list, NetSwitchLamp lamp, bool pick)
            => Send(new LightSwitchIntent
            {
                X = list.X,
                Y = list.Y,
                Z = list.Z,
                Frame = list.Frame,
                Action = pick ? LightSwitchIntent.ActionPick : LightSwitchIntent.ActionDrop,
                LampX = lamp.X,
                LampY = lamp.Y,
                LampZ = lamp.Z,
            });
    }
}

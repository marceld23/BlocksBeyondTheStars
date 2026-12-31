// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the active ship's hold held when the player was last aboard (#4870). The server sends the hold only aboard, but
    /// counts it for the guided path wherever the player stands; without this the path's card asked a player outside for plates
    /// that lie in the ship. Only the path's own counting reads it: what can be crafted right now follows the live list.
    /// The ship flies along, so it stays from world to world; another ship or a new join clears it.
    /// </summary>
    public sealed class PathHold
    {
        /// <summary>The snap aboard a ship just switched to. The new ship's hold comes right after it and before the ship list.</summary>
        public const string SwitchedToken = "@srv.ship.switched";

        private string _ship = string.Empty;
        private bool _switched;

        public NetItemStack[] Stacks { get; private set; } = Array.Empty<NetItemStack>();

        public void OnJoin()
        {
            Stacks = Array.Empty<NetItemStack>();
            _ship = string.Empty;
            _switched = false;
        }

        public void OnInventory(InventoryUpdate m)
        {
            if (m.CargoSlotCount > 0) // 0 = not aboard: the list is empty then, whatever the hold holds
            {
                Stacks = m.Cargo;
            }
        }

        public void OnRespawnNotice(RespawnNotice m)
        {
            if (m.Reason == SwitchedToken)
            {
                Stacks = Array.Empty<NetItemStack>();
                _switched = true;
            }
        }

        public void OnShips(IEnumerable<NetOwnedShip>? ships)
        {
            string active = ships?.FirstOrDefault(s => s.Active)?.Id ?? string.Empty;
            if (_ship.Length > 0 && active != _ship && !_switched)
            {
                Stacks = Array.Empty<NetItemStack>();
            }

            _ship = active;
            _switched = false;
        }
    }
}

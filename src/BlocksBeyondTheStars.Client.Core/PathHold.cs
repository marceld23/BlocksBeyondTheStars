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
    /// What the active ship's hold holds, for the guided path (#4870). The inventory message shows the hold only aboard, but the
    /// path counts it wherever the player stands; without this its card asked a player outside for plates that lie in the ship.
    /// Outside, the path's own message says it (<see cref="GuidedPathState.Hold"/>); in the second until that comes, what the
    /// player saw last aboard counts. Only the path's counting reads it: what can be crafted right now follows the live list.
    /// The ship flies along, so it stays from world to world; another ship or a new join clears it.
    /// </summary>
    public sealed class PathHold
    {
        /// <summary>The snap aboard a ship just switched to. The new ship's hold comes right after it and before the ship list.</summary>
        public const string SwitchedToken = "@srv.ship.switched";

        private NetItemStack[] _seen = Array.Empty<NetItemStack>();
        private NetItemStack[]? _told;
        private string _ship = string.Empty;
        private bool _switched;

        public NetItemStack[] Stacks => _told ?? _seen;

        public void OnJoin()
        {
            _told = null;
            _seen = Array.Empty<NetItemStack>();
            _ship = string.Empty;
            _switched = false;
        }

        public void OnInventory(InventoryUpdate m)
        {
            if (m.CargoSlotCount > 0) // 0 = not aboard: the list is empty then, whatever the hold holds
            {
                _told = null;
                _seen = m.Cargo;
            }
        }

        public void OnPath(GuidedPathState m) => _told = m.HoldTold ? m.Hold : null;

        public void OnRespawnNotice(RespawnNotice m)
        {
            if (m.Reason == SwitchedToken)
            {
                _seen = Array.Empty<NetItemStack>();
                _switched = true;
            }
        }

        public void OnShips(IEnumerable<NetOwnedShip>? ships)
        {
            string active = ships?.FirstOrDefault(s => s.Active)?.Id ?? string.Empty;
            if (_ship.Length > 0 && active != _ship && !_switched)
            {
                _seen = Array.Empty<NetItemStack>();
            }

            _ship = active;
            _switched = false;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a player's own tool looks (#1963) tell the server after entering a world. The looks are edited in the main menu, so
    /// the game announces the ones it has — and, since #4912, takes back the ones it no longer has: "Back to the standard look"
    /// only removed the look from the player's settings, and the server kept showing it to everybody else for good. The server
    /// tells a player entering a world which looks it holds for them; for each one without a look in the settings an empty one
    /// goes back. A server from before #4912 tells nothing, and nothing is taken back there.
    /// <para>The messages go out one by one at the caller's pace (<see cref="TryNext"/>), removals first: a player has at most
    /// <c>ToolLook.MaxLooksPerPlayer</c> on the server, and a new look needs the place of an old one.</para>
    /// </summary>
    public sealed class ToolLookSync
    {
        private readonly Func<string?> _localPlayer;
        private readonly Func<string, string> _ownLook;
        private readonly List<(string Item, string Model)> _pending = new List<(string, string)>();
        private NetworkClient? _network;

        /// <param name="localPlayer">The own player's id, null or empty before the join.</param>
        /// <param name="ownLook">The look the settings hold for a base item key, empty for none.</param>
        public ToolLookSync(Func<string?> localPlayer, Func<string, string> ownLook)
        {
            _localPlayer = localPlayer;
            _ownLook = ownLook;
        }

        /// <summary>True once <see cref="Announce"/> ran: the looks are announced once per world entry.</summary>
        public bool Announced { get; private set; }

        /// <summary>Messages that still wait.</summary>
        public int Waiting => _pending.Count;

        /// <summary>Listens to what the server says it holds; called every frame, subscribes once.</summary>
        public void Follow(NetworkClient? network)
        {
            if (network == null || ReferenceEquals(network, _network))
            {
                return;
            }

            _network = network;
            network.PlayerToolLookReceived += OnStored;
        }

        /// <summary>Queues every look the settings hold.</summary>
        public void Announce(IEnumerable<(string Item, string Model)> looks)
        {
            Announced = true;
            foreach (var look in looks)
            {
                if (!string.IsNullOrEmpty(look.Item) && !string.IsNullOrEmpty(look.Model))
                {
                    _pending.Add(look);
                }
            }
        }

        /// <summary>The next message to send; false when nothing waits.</summary>
        public bool TryNext(out string item, out string model)
        {
            (item, model) = _pending.Count > 0 ? _pending[0] : (string.Empty, string.Empty);
            if (_pending.Count == 0)
            {
                return false;
            }

            _pending.RemoveAt(0);
            return true;
        }

        private void OnStored(PlayerToolLook m)
        {
            string item = m.ItemKey ?? string.Empty;
            if (item.Length == 0 || string.IsNullOrEmpty(m.Model) || string.IsNullOrEmpty(m.PlayerId) || m.PlayerId != _localPlayer()
                || !string.IsNullOrEmpty(_ownLook(item)) || _pending.Contains((item, string.Empty)))
            {
                return; // somebody else's, or a look the player still has: the announced one replaces it
            }

            _pending.Insert(0, (item, string.Empty));
        }
    }
}

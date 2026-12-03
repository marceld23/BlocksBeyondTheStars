// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The random mini events on the wire (#4152): the server switches an incident's client effect on and off
    /// (<see cref="IncidentState"/> — the drive failure, the night of shooting stars). The incident's minigame comes through
    /// the story-minigame channel (<see cref="StoryMinigameStartReceived"/>), its buttons through VEGA's choices.</summary>
    public sealed partial class NetworkClient
    {
        /// <summary>An incident's effect switched on or off.</summary>
        public event Action<IncidentState>? IncidentStateReceived;
    }
}

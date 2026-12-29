// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>The player's body when a flight over a planet begins or ends (#4793).</summary>
    public sealed partial class PlayerController
    {
        /// <summary>The body does not stand yet: the server's place is not known, or its ground is still loading.</summary>
        internal bool AwaitsGround => !_spawned || _settling;

        /// <summary>Arriving in the air: the body goes with the ship and nobody is held. True when a flight took the frame's
        /// snaps.</summary>
        private bool TakeAirArrival() => false;
    }
}

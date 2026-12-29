// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>The dive as long as it plays in the space scene (#4793).</summary>
    public sealed partial class SpaceView
    {
        /// <summary>The glow round the hull, 0 to 1.</summary>
        internal void EntryGlow(float heat)
        {
        }

        /// <summary>Takes a body out of the picture while closed clouds stand before it, and puts it back.</summary>
        internal void EntryHideBody(string bodyId, bool hidden)
        {
        }

        /// <summary>One frame of the ship on its way down (<see cref="AtmosphereEntry.OwnsFlight"/>).</summary>
        private void EntryFly()
        {
        }
    }
}

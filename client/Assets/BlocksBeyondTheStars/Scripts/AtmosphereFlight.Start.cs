// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The own lift-off and the climb into orbit (#4798).</summary>
    public sealed partial class AtmosphereFlight
    {
        /// <summary>One frame of a running lift-off; true when it moves the ship.</summary>
        private bool DriveLiftOff(in AirInput input, float dt, out AirPose pose)
        {
            pose = default;
            return false;
        }

        /// <summary>The way into orbit at the top of the sky.</summary>
        private void TickClimb(in AirInput input, float dt)
        {
        }
    }
}

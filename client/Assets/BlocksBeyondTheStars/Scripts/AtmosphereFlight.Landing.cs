// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Landing (#4795): the ship flies to a good spot or a pad by itself, until the pilot steers.</summary>
    public sealed partial class AtmosphereFlight
    {
        /// <summary>A landing runs.</summary>
        public bool Landing => false;

        /// <summary>The pad chosen in the pad list: fly there and land.</summary>
        public void LandOnPicked(PadPick pick)
        {
        }

        /// <summary>One frame of a running landing; true when it moves the ship.</summary>
        private bool DriveLanding(in AirInput input, in AirGround ground, float dt, out AirPose pose)
        {
            pose = default;
            return false;
        }

        /// <summary>The keys and the line of the landing, every frame without an open menu.</summary>
        private void TickLanding(in AirInput input, float dt)
        {
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The struts and the ramp of the parked ships (#4796), from <see cref="LandedShipModel.GearLegs"/> and its neighbours.</summary>
    public sealed class LandingGearView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>One frame of the landing film of the own ship: the struts come out in its last second.</summary>
        public void FollowTouchdown(Transform stand, float stageTime, float descendSeconds)
        {
        }

        /// <summary>The own ship stands.</summary>
        public void Touched()
        {
        }
    }
}

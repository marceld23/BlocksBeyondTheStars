// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The ring on the ground where the ship would land (#4795).</summary>
    public sealed class LandingRingView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftBy(Vector3 delta)
        {
        }
    }
}

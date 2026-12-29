// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Pushing on against a planet fills a ring, and the ship dives in (#4797).</summary>
    public sealed class DiveRing : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>One flight step in space: where the ship wanted to be before a body pushed it back out, and the thrust ahead.</summary>
        public void Note(SpaceView view, Vector3 wanted, float forward)
        {
        }
    }
}

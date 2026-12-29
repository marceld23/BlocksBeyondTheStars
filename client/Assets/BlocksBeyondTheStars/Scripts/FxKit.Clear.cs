// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Emptying the shared emitters.</summary>
    public sealed partial class FxKit
    {
        /// <summary>Takes away every particle that is in the air. The scene has moved by a lap round the world (#4794), and what was
        /// thrown out before hangs a world away; nothing is created for it.</summary>
        public static void ClearWorldParticles()
        {
            if (Instance == null)
            {
                return;
            }

            foreach (var ps in Instance._emitters.Values)
            {
                if (ps != null)
                {
                    ps.Clear(true);
                }
            }
        }
    }
}

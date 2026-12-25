// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Lit windows: how much a pane with a lamp behind it glows to the outside. A picture only — no lamp gets
    /// brighter and nothing in the world changes.</summary>
    public sealed partial class Sky
    {
        private static readonly int WindowGlowId = Shader.PropertyToID("_Sc_WindowGlow");

        /// <summary>A trace by day, the full glow at night; <paramref name="day"/> is the seen daylight, 0…1. The flight view
        /// has its own strength (<see cref="SpaceLook.WindowGlow"/>), the menu sets the global to 0.</summary>
        private static void PublishWindowGlow(float day)
            => Shader.SetGlobalFloat(WindowGlowId, Mathf.Lerp(1f, 0.10f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(day * 1.5f))));
    }
}

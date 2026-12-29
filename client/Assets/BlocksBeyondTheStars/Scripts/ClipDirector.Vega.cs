// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>A VEGA line in a HUD clip (<see cref="ClipSpec.vegaLine"/>): marketing shots of the story companion speaking.</summary>
    public sealed partial class ClipDirector
    {
        /// <summary>Lets VEGA say the clip's line through her own panel (a client-side line, kept out of the tips log) and waits
        /// <see cref="ClipSpec.vegaSeconds"/> for it to type out: before the first frame, and again before every further view of a clip
        /// that takes several (<see cref="HasViews"/>). No-op without a line or without the panel.</summary>
        private static IEnumerator SayVegaLine(ClipSpec clip, int frame)
        {
            if (string.IsNullOrEmpty(clip.vegaLine) || (frame > 0 && !HasViews(clip)))
            {
                yield break;
            }

            var panel = FindAnyObjectByType<VegaPanel>();
            if (panel == null || !panel.SayLocal(clip.vegaLine, keepInLog: false))
            {
                Debug.LogWarning($"[Clip] {clip.name}: VEGA could not say '{clip.vegaLine}' (no panel, or the VEGA hints are off).");
                yield break;
            }

            Debug.Log($"[Clip] {clip.name}: VEGA says '{clip.vegaLine}'");
            yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, clip.vegaSeconds));
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The held-item sheet of a clip (<see cref="ClipSpec.heldItems"/>): one item per frame in the first-person
    /// hand, as the player would see it there. Display only; what the player carries stays as it is.</summary>
    public sealed partial class ClipDirector
    {
        private static bool ShowsHeldItems(ClipSpec clip) => clip.heldItems != null && clip.heldItems.Length > 0;

        private void ShowHeldItem(ClipSpec clip, Camera eye, int frame)
        {
            if (!ShowsHeldItems(clip) || eye == null || !eye.TryGetComponent<Viewmodel>(out var hand))
            {
                return;
            }

            string item = clip.heldItems[Mathf.Min(frame, clip.heldItems.Length - 1)];
            var content = _boot != null ? _boot.Content : null;
            if (content?.GetItem(item) == null)
            {
                Debug.LogWarning($"[Clip] {clip.name}: unknown held item '{item}' — the hand keeps the last one.");
                return;
            }

            var (kind, tint, block) = HeldItem.For(content, item);
            hand.SetHeldItem(kind, tint, block, item, swap: Viewmodel.Swap.Instant);
            Debug.Log($"[Clip] {clip.name}: frame {frame + 1} holds {item}");
        }
    }
}

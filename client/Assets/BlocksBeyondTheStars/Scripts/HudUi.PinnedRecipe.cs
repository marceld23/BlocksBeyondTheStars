// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pinned card of <see cref="HudUi"/>: made and turned here, placed in the right column's stack. What it shows
    /// is <see cref="HudPinnedRecipe"/>'s.</summary>
    public sealed partial class HudUi
    {
        private HudPinnedRecipe _pinned;

        private void BuildPinnedRecipe(Transform root)
            => _pinned = new HudPinnedRecipe(Panel(root, W - 260f, 460, HudPinnedRecipe.Width, HudPinnedRecipe.OwnHeight).gameObject, Game);

        private void RefreshPinnedRecipe(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            if (_pinned.Refresh(Settings, loc, out bool appeared))
            {
                StackContextCard(_pinned.Panel, appeared); // after the text: the stack reads the card's size
            }
        }
    }
}

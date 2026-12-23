// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pause menu's Feedback row (#4567): the form had only its hotkey in a world, and a pad has no F1.</summary>
    public sealed partial class AppShell
    {
        /// <summary>One row while a world is loaded.</summary>
        private static int PauseFeedbackRowCount(GameBootstrap boot) => boot?.Views.Feedback != null ? 1 : 0;

        private float AddPauseFeedbackRow(Transform panel, float y, GameBootstrap boot)
        {
            if (PauseFeedbackRowCount(boot) == 0)
            {
                return y;
            }

            UiKit.AddTierButton(panel, PauseRowX, y, PauseRowW, 56f, L("ui.menu.feedback"), () =>
            {
                CancelQuit(); // the form takes a picture of the game, not of this menu
                boot.Views.Feedback.OpenSoon();
            }, ButtonTier.Secondary, "btn_feedback");
            return y + PauseRow;
        }
    }
}

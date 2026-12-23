// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The control that opens the console (Tab, the tablet's ≡, the pad's Menu button) — and on a pad, held down, the pause
    /// menu (#4567). Settings, "back to my ship", the feedback form and Leave sit behind the pause menu, which only the
    /// keyboard's Esc and one button inside the console reached; Justus asked how to send a report without a keyboard. Every
    /// console opens its system menu on this button, so the long press does.
    /// </summary>
    public sealed partial class GameMenu
    {
        private readonly TapOrHold _menuButton = new TapOrHold();

        /// <summary>One frame of the menu control; <paramref name="allowed"/>: it may open or close the console now. A key and
        /// the touch button act on the press. The pad's button decides on the release (short: the console) or after
        /// <see cref="TapOrHold.HoldSeconds"/> (long: the pause menu). True when it did something.</summary>
        private bool HandleMenuControl(bool allowed)
        {
            bool padPress = InputMap.PadPressed(InputAction.UiMenu);
            var pad = _menuButton.Tick(padPress && allowed, InputMap.PadHolds(InputAction.UiMenu), Time.unscaledDeltaTime);
            if (!allowed)
            {
                return false;
            }

            if (pad == TapOrHoldResult.Hold)
            {
                return OpenPauseMenuFromPad();
            }

            if (pad != TapOrHoldResult.Tap && (padPress || !InputMap.Down(InputAction.UiMenu)))
            {
                return false;
            }

            Game.MarkMenuInputHandled();
            SetOpen(!_open);
            return true;
        }

        /// <summary>The console closes first — the two are separate owners of the screen and must not stack.</summary>
        private bool OpenPauseMenuFromPad()
        {
            if (_open)
            {
                SetOpen(false);
            }

            var shell = FindAnyObjectByType<AppShell>();
            return shell != null && shell.OpenPauseMenuUnlessBlocked();
        }
    }
}

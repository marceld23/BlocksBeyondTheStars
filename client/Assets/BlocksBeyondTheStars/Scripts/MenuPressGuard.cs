// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Ticks the menu presses once a frame (#4564, <see cref="InputMap.TickMenuPresses"/>), before anything reads a control:
    /// a press that begins while a menu, the chat, a cutscene or the respawn prompt owns the input stays theirs until the
    /// button comes up. "Owns" is asked twice — as the last frame ended and as this one begins — so a menu that closes on the
    /// very press still had it. Runs after the touch controls (−100), which feed the touch source.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class MenuPressGuard : MonoBehaviour
    {
        public GameBootstrap Game;

        private bool _ownedAtFrameEnd;

        private void Update() => InputMap.TickMenuPresses(_ownedAtFrameEnd || MenuOwnsInput());

        private void LateUpdate() => _ownedAtFrameEnd = MenuOwnsInput();

        private void OnDisable()
        {
            _ownedAtFrameEnd = false;
            InputMap.ClearMenuPresses();
        }

        private bool MenuOwnsInput()
            => Game != null && (Game.AwaitingRespawnConfirm
                || ControlFreeze.Frozen(Game.MenuOpen, Game.ChatTyping, Game.CinematicCameraActive, GameBootstrap.CutsceneActive,
                    OnScreenKeyboardUi.IsOpen));
    }
}

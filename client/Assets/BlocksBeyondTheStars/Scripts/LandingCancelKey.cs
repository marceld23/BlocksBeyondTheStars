// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Esc and B break off a landing out of the air (#4795). Steering does it too, but whoever wants to stop something
    /// presses these. <see cref="AtmosphereFlight"/> adds it to itself.</summary>
    [DefaultExecutionOrder(-42)] // before the menus: the Esc that ends the landing must not open the pause menu too
    public sealed class LandingCancelKey : MonoBehaviour
    {
        public AtmosphereFlight Flight;

        private void Update()
        {
            if (Flight == null || Flight.Game == null || !Flight.CanCancelLanding)
            {
                return;
            }

            var game = Flight.Game;
            if (Flight.Player.ControlFrozenByUi || game.AwaitingRespawnConfirm || game.MenuInputHandledThisFrame || UiKit.TextFieldFocused())
            {
                return;
            }

            if (InputMap.Down(InputAction.UiCancel))
            {
                game.MarkMenuInputHandled();
                InputMap.TakeDescendPress(); // B lets the ship sink as well
                Flight.CancelLanding();
            }
        }
    }
}

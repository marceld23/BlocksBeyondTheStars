// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>The controller's side of the glider (#2296): the wing itself is <see cref="PlayerGlide"/>.</summary>
    public sealed partial class PlayerController
    {
        /// <summary>The glider, and where the current fall began — created in <see cref="Awake"/>.</summary>
        private PlayerGlide _glide;

        /// <summary>The glider's wing is open (#2296) — set where the glide opens and folds (<see cref="UpdateGlide"/>); the
        /// HUD gear strip lights the glider from it.</summary>
        public bool Gliding => _glide.Open;

        /// <summary>Opens or folds the glider's wing. Mirrors <see cref="UpdateJetpack"/> — every place that cuts the jetpack
        /// folds the wing too.</summary>
        private void UpdateGlide(bool active) => _glide.Set(active);
    }
}

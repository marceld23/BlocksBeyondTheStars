// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The tuning garage's screen (#4215): E at a city garage's tuning console. Like the trade machine's barter screen
    /// it is mutually exclusive with the Tab menu and the trade screen.</summary>
    public sealed partial class GameMenu
    {
        private TuningGarageUI _garageUi;

        /// <summary>#4215: E at a tuning console — the garage's screen bound to the console on the scene cell (<paramref name="x"/>,
        /// <paramref name="y"/>, <paramref name="z"/>), while the player stays within its reach.</summary>
        public void OpenTuningGarage(int x, int y, int z)
        {
            EnsureTuningGarageUi();
            _vendorUi?.Close();
            _garageUi.Open(x, y, z);
        }

        private void EnsureTuningGarageUi()
        {
            if (_garageUi != null)
            {
                return;
            }

            var go = new GameObject("TuningGarageUI");
            go.transform.SetParent(transform, false);
            _garageUi = go.AddComponent<TuningGarageUI>();
            _garageUi.Game = Game;
            _garageUi.Menu = this;
        }
    }
}

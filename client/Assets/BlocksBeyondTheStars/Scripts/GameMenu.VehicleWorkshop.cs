// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The vehicle workshop's window (#4260): E at a vehicle workshop block. Like the tuning garage's screen it is
    /// mutually exclusive with the Tab menu and the trade screens.</summary>
    public sealed partial class GameMenu
    {
        private VehicleWorkshopUI _workshopUi;

        /// <summary>#4260: E at a vehicle workshop block — its window bound to the block on the scene cell (<paramref name="x"/>,
        /// <paramref name="y"/>, <paramref name="z"/>).</summary>
        public void OpenVehicleWorkshop(int x, int y, int z)
        {
            EnsureVehicleWorkshopUi();
            _vendorUi?.Close();
            _garageUi?.Close();
            _workshopUi.Open(x, y, z);
        }

        private void EnsureVehicleWorkshopUi()
        {
            if (_workshopUi != null)
            {
                return;
            }

            var go = new GameObject("VehicleWorkshopUI");
            go.transform.SetParent(transform, false);
            _workshopUi = go.AddComponent<VehicleWorkshopUI>();
            _workshopUi.Game = Game;
            _workshopUi.Menu = this;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The barter screen bound to a TRADE MACHINE (#4194–#4196) instead of a vendor: the vending, return or poster machine the
    /// player pressed E at. The title is the machine's name, the header line its theme (<c>ui.vendor.theme.&lt;theme&gt;</c>), the
    /// rows only that theme's trades in stock today (<see cref="MarketStock.MachineListFor"/> — no themeless swaps). While the
    /// player stays within the machine's reach (<see cref="MarketStock.MachineInReach"/>, the server's own box) and the machine
    /// still stands there, the list stays; beyond it the "step closer" line takes its place.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        private bool _machine;                          // bound to a trade machine (not a vendor, not the console)
        private int _machineX, _machineY, _machineZ;    // the machine's scene cell
        private string _machineNameKey = string.Empty;  // its block's name key — the title
        private string _machineTheme = string.Empty;    // its trade theme — the header and the rows

        /// <summary>Opens the screen bound to the trade machine on the scene cell (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>), named <paramref name="nameKey"/>, selling <paramref name="theme"/>.</summary>
        public void OpenMachine(int x, int y, int z, string nameKey, string theme)
        {
            Build();
            Menu?.CloseFromUi(); // mutually exclusive with the crafting/Tab menu
            _machine = true;
            _vendorId = 0;
            _machineX = x;
            _machineY = y;
            _machineZ = z;
            _machineNameKey = nameKey ?? string.Empty;
            _machineTheme = theme ?? string.Empty;
            ShowScreen();
        }

        /// <summary>Whether the bound machine still serves the player: it still stands on its cell, and the player is within the
        /// server's machine reach of it.</summary>
        private bool MachineServes()
        {
            if (Game == null || Game.World == null || Game.Content == null)
            {
                return false;
            }

            var def = Game.Content.BlockById(Game.World.GetBlock(_machineX, _machineY, _machineZ));
            if (def == null || !string.Equals(def.TradeTheme, _machineTheme, System.StringComparison.OrdinalIgnoreCase))
            {
                return false; // mined (or replaced) under the open screen
            }

            var p = Game.PlayerPosition;
            return MarketStock.MachineInReach(p.x, p.y, p.z, _machineX, _machineY, _machineZ, Game.Circumference);
        }

        /// <summary>A trade machine's rows: its own theme's trades in stock today, no themeless swaps —
        /// <see cref="MarketStock.MachineListFor"/>, the server's own stock rule.</summary>
        private List<RecipeDefinition> MachineRows(long day)
            => MarketStock.MachineListFor(Game.MarketRecipes(), _machineTheme, day);
    }
}

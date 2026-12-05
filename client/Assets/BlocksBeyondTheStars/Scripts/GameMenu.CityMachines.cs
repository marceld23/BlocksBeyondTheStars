// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The screens of the city machines (#4194–#4197): the trade machine's trade screen and the arcade machine's game.</summary>
    public sealed partial class GameMenu
    {
        /// <summary>#4194–#4196: E at a trade machine — the vendor trade screen bound to the MACHINE on the scene cell
        /// (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>): titled <paramref name="nameKey"/>, listing only
        /// <paramref name="theme"/>'s counter (its lots in stock today and what it buys), while the player stays in the
        /// machine's reach.</summary>
        public void OpenTradeMachine(int x, int y, int z, string nameKey, string theme)
        {
            EnsureVendorUi();
            _vendorUi.OpenMachine(x, y, z, nameKey, theme);
        }

        /// <summary>#4197: E at an arcade machine — the Arcade opens on the machine's game <paramref name="gameKey"/> and starts it
        /// at once, in the same host the data-cube games run in (keyboard, pad and touch alike). Owning the game's data cube is
        /// not needed; a completed run reports its stars like every arcade run.</summary>
        public void OpenArcadeMachine(string gameKey)
        {
            if (string.IsNullOrEmpty(gameKey))
            {
                return;
            }

            EnsureArcadeUi();
            _arcadeUi.Hide(); // a fresh start on the machine's game, even if the Arcade was up
            _arcadeUi.MachineGame = gameKey;
            _browser = BrowserScreen.Arcade;
            SetOpen(true);
        }
    }
}

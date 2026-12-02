// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// When VEGA's continue KEY (default N, rebindable) is ignored (#4133, player report 2026-12-02: the key did nothing in
    /// the inventory). The key used to be dead under every menu, while her panel kept showing "Continue · [N]" — and the
    /// tutorial tells the player to open the inventory on page 1 of 2, so page 2 could only be reached with the mouse.
    /// <list type="bullet">
    /// <item>A focused text field always takes the key: typing an "n" into the chat or a name must never page her.</item>
    /// <item>A menu takes it only while it covers her: under the console (the Tab menu) and the bio lab her panel rises
    /// above the screen and stays readable (<c>VegaPanel.RiseAboveMenu</c>), so the key works there. Trade, a dialogue
    /// and every other panel keep her under them, and a line nobody can see must not be paged away.</item>
    /// </list>
    /// A click or tap on the continue pill is an explicit press and never passes through here.
    /// Unity-free so the rule is covered by plain .NET tests; <c>VegaPanel</c> reads the three facts.
    /// </summary>
    public static class VegaContinueGate
    {
        /// <summary>True when a press of the continue key must not reach VEGA.</summary>
        public static bool KeyCaptured(bool menuOpen, bool vegaAboveMenu, bool textFieldFocused)
            => textFieldFocused || (menuOpen && !vegaAboveMenu);
    }
}

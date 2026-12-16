// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where one open menu sits relative to VEGA's speech panel (#4420). <c>VegaPanel</c> sorts every open menu
    /// owner into one of these.</summary>
    public enum VegaMenuPlace
    {
        /// <summary>The menu covers her panel — the pause menu, trade, the Advent calendar, the F1 dialog once its screenshot
        /// is taken and every other window: she is hidden until it closes, and her line waits.</summary>
        Covers = 0,

        /// <summary>The menu leaves her panel free: an NPC conversation and the taming prompt are laid out clear of it (#3668
        /// — her lessons on those very screens come while they are open), and every HUD-level menu keeps the HUD up, VEGA with
        /// it (the F1 dialog's screenshot shows her line, #2622). She stays where she is.</summary>
        Beside = 1,

        /// <summary>A window she rises above while it is open: the console (the Tab menu), the bio lab, the surface map and
        /// the flight chart, a crate and the bag.</summary>
        Below = 2,
    }

    /// <summary>What the open menus together make of VEGA's panel (#4420).</summary>
    public enum VegaMenuState
    {
        /// <summary>No menu, or only menus laid out beside her: her panel stays where it is.</summary>
        Free = 0,

        /// <summary>At least one window she rises above, and nothing that covers her.</summary>
        RisenAbove = 1,

        /// <summary>Something covers her: the panel is hidden, the line waits.</summary>
        Hidden = 2,
    }

    /// <summary>
    /// When VEGA's continue KEY (default N, rebindable) is ignored, and what an open menu does to her panel.
    /// <list type="bullet">
    /// <item>A focused text field always takes the key: typing an "n" into the chat or a name must never page her.</item>
    /// <item>#4133 (player report 2026-12-02: the key did nothing in the inventory): under the console and the bio lab her
    /// panel rises above the screen and stays readable (<c>VegaPanel.RiseAboveMenu</c>), so the key works there.</item>
    /// <item>#4420 (player report 2026-12-16: VEGA could not be paged with N in a menu): the rule above left her panel
    /// showing "Continue · [N]" under every other menu while the key was dead — and under the Advent calendar, drawn over
    /// her, the key paged lines nobody could read. Now every open menu is sorted (<see cref="VegaMenuPlace"/>): she also
    /// rises above the maps, a crate and the bag; she stays beside a conversation and every HUD-level menu; and under
    /// anything else she is hidden until it closes — a line nobody can see is neither shown nor paged away.</item>
    /// </list>
    /// A click or tap on the continue pill is an explicit press and never passes through here.
    /// Unity-free so the rule is covered by plain .NET tests; <c>VegaPanel</c> reads the facts.
    /// </summary>
    public static class VegaContinueGate
    {
        /// <summary>Folds one more open menu into the state of the ones seen so far; start from
        /// <see cref="VegaMenuState.Free"/>. Anything that covers her wins over a window she rises above.</summary>
        public static VegaMenuState Combine(VegaMenuState soFar, VegaMenuPlace next)
        {
            if (soFar == VegaMenuState.Hidden || next == VegaMenuPlace.Covers)
            {
                return VegaMenuState.Hidden;
            }

            return next == VegaMenuPlace.Below ? VegaMenuState.RisenAbove : soFar;
        }

        /// <summary>True when a press of the continue key must not reach VEGA.</summary>
        public static bool KeyCaptured(VegaMenuState menus, bool textFieldFocused)
            => textFieldFocused || menus == VegaMenuState.Hidden;
    }
}

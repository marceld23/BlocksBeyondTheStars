// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The presses a menu had (#4564). A menu acts on the PRESS of A or B and is gone at once; the button is still down in the
    /// next frame, where the player controller read it as "jump" or "crouch". So the held gameplay controls — jump, crouch /
    /// down, mine, place — ask <see cref="MenuPressLatches"/> whom their current press belongs to. The one tick a frame comes
    /// from <see cref="MenuPressGuard"/>, before anything reads a control.
    /// </summary>
    public static partial class InputMap
    {
        private static readonly MenuPressLatches MenuPresses = new MenuPressLatches();
        private static bool _descendWasHeld; // the sources report no press edge for "down"

        /// <summary>One frame of the presses, read raw — before the latches, the melody bar and the crouch switch.</summary>
        internal static void TickMenuPresses(bool menuOwnsInput)
        {
            MenuPresses.Jump.Tick(_desktop.JumpHeld() || _pad.JumpHeld() || _touch.JumpHeld(),
                _desktop.JumpDown() || _pad.JumpDown() || _touch.JumpDown(), menuOwnsInput);

            bool descend = _desktop.DescendHeld() || _pad.DescendHeld() || _touch.DescendHeld();
            MenuPresses.Descend.Tick(descend, descend && !_descendWasHeld, menuOwnsInput);
            _descendWasHeld = descend;

            MenuPresses.Primary.Tick(_desktop.PrimaryHeld() || _pad.PrimaryHeld() || _touch.PrimaryHeld(),
                _desktop.PrimaryDown() || _pad.PrimaryDown() || _touch.PrimaryDown(), menuOwnsInput);
            MenuPresses.Secondary.Tick(_desktop.SecondaryHeld() || _pad.SecondaryHeld() || _touch.SecondaryHeld(),
                _desktop.SecondaryDown() || _pad.SecondaryDown() || _touch.SecondaryDown(), menuOwnsInput);
        }

        /// <summary>Forgets every press (the world is torn down) — the editors and the main menu read the controls plain.</summary>
        internal static void ClearMenuPresses()
        {
            MenuPresses.Clear();
            _descendWasHeld = false;
        }

        /// <summary>The pad's part of <see cref="Down"/> alone, behind the same gates — for the one control that works
        /// differently on a pad: Menu opens the console on a short press and the pause menu on a long one (#4567).</summary>
        internal static bool PadPressed(InputAction action) => Passes(action) && PadActionDown(action);

        /// <summary>The pad's part of <see cref="Held"/> alone — see <see cref="PadPressed"/>.</summary>
        internal static bool PadHolds(InputAction action) => Passes(action) && _pad.ActionHeld(action);

        /// <summary>The pad's mine / attack control (RB, and RT while the triggers are on) alone, without the melody bar's
        /// claim on it. #4570: it breaches the Guardian core — the stock layout has no other button for that.</summary>
        internal static bool PadPrimaryHeld() => !MenuPresses.Primary.Owned && !MelodyBarCapture && _pad.PrimaryHeld();
    }
}

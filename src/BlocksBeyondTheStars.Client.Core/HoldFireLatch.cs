// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A weapon that goes on firing while the control is held (#4929, <c>holdToFire</c>, the Aquaris Stone Ring). The press itself
    /// is the ordinary shot; this only says whether the hold that follows asks for more. It starts with a press made with that
    /// weapon in the hand and ends with the release, another item, a frame without the on-foot update (a menu, a seat, a flight)
    /// or when the player may not fire (an empty suit battery). After that only a new press starts it again, so a control held
    /// down through a menu never fires by itself. When the next shot is due is decided by the weapon's cooldown, not here.
    /// </summary>
    public sealed class HoldFireLatch
    {
        private bool _armed;
        private string _item = string.Empty;
        private int _frame = int.MinValue;

        /// <summary>One frame of the fire control. True when the hold asks for another shot.</summary>
        /// <param name="frame">The frame's number; a gap ends the hold.</param>
        /// <param name="down">The control went down this frame.</param>
        /// <param name="held">The control is down.</param>
        /// <param name="item">The item in the hand.</param>
        /// <param name="mayRepeat">The item fires while held, and the player may fire now.</param>
        public bool Tick(int frame, bool down, bool held, string? item, bool mayRepeat)
        {
            bool gap = frame != _frame + 1;
            _frame = frame;
            string now = item ?? string.Empty;
            if (down && mayRepeat)
            {
                _armed = true;
                _item = now;
                return false; // the press fires by itself
            }

            if (!held || !mayRepeat || gap || !string.Equals(now, _item, StringComparison.Ordinal))
            {
                _armed = false;
            }

            return _armed;
        }
    }
}

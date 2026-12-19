// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Whether the mouse counts as the player's mouse right now (#4489). Unity's legacy input turns every finger on the
    /// screen into mouse-button state (<c>Input.simulateMouseWithTouches</c>, on by default: one finger is the left
    /// button, a second the right, a third the middle), and a browser adds its own emulated click right after a tap. The
    /// keyboard/mouse source read those as real clicks: on a tablet the thumb on the move stick or the look area mined the
    /// block under the crosshair, and the second finger placed one (or ate the food in hand).
    ///
    /// The rule: while any finger is on the screen the mouse does not count, nor for <see cref="GraceSeconds"/> after the
    /// last finger left — long enough for the browser's late click, short enough that a touch laptop's real mouse works
    /// again at once. The simulation itself stays on: the editors and the map clicks read the mouse directly and need the
    /// finger as a pointer.
    /// </summary>
    public sealed class TouchMouseGuard
    {
        /// <summary>How long after the last finger left the mouse still does not count, in seconds.</summary>
        public const float GraceSeconds = 0.5f;

        private float _lastTouchAt;
        private bool _touched;

        /// <summary>Feeds one frame — the number of fingers on the screen and an unscaled clock in seconds — and answers
        /// whether the mouse counts in it.</summary>
        public bool MouseCounts(int touchCount, float now)
        {
            if (touchCount > 0)
            {
                _touched = true;
                _lastTouchAt = now;
                return false;
            }

            // A clock that went backwards (a new session's timer) never keeps the mouse switched off.
            return !_touched || now < _lastTouchAt || now - _lastTouchAt >= GraceSeconds;
        }
    }
}

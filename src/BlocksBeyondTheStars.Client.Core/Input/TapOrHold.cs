// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What one frame of a <see cref="TapOrHold"/> button says.</summary>
    public enum TapOrHoldResult
    {
        /// <summary>Nothing yet — the button is up, or down and still undecided.</summary>
        None,

        /// <summary>The button came up before the hold time: a short press.</summary>
        Tap,

        /// <summary>The button reached the hold time (reported once, while it is still down).</summary>
        Hold,
    }

    /// <summary>
    /// One button with two meanings: a short press and a long one (#4567 — the pad's Menu button opens the console on a
    /// short press and the pause menu on a long one). The short press is decided on the RELEASE, the long one the moment
    /// the time is up, so the player sees the pause menu while the button is still down.
    /// </summary>
    public sealed class TapOrHold
    {
        /// <summary>Seconds until a press counts as held.</summary>
        public const float HoldSeconds = 0.5f;

        private bool _armed;
        private float _held;

        /// <summary>A press is under way and not decided yet.</summary>
        public bool Armed => _armed;

        /// <summary>One frame: <paramref name="pressed"/> — the button went down and the press counts here;
        /// <paramref name="held"/> — it is down. A press nobody reported as <paramref name="pressed"/> (it began in another
        /// menu) decides nothing, however long it lasts.</summary>
        public TapOrHoldResult Tick(bool pressed, bool held, float deltaSeconds)
        {
            if (pressed)
            {
                _armed = true;
                _held = 0f;
            }
            else if (_armed)
            {
                _held += deltaSeconds > 0f ? deltaSeconds : 0f;
            }

            if (!_armed)
            {
                return TapOrHoldResult.None;
            }

            if (!held)
            {
                _armed = false;
                return TapOrHoldResult.Tap;
            }

            if (_held < HoldSeconds)
            {
                return TapOrHoldResult.None;
            }

            _armed = false;
            return TapOrHoldResult.Hold;
        }

        /// <summary>Drops the press under way (something else took the input over).</summary>
        public void Cancel() => _armed = false;
    }
}

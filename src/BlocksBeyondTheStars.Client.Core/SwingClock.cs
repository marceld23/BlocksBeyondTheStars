// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// When the player's hand may strike or shoot again, on the client's own clock (the server decides; this only keeps the
    /// swing, the sound and the intent from playing early). Two times run beside each other, like the server's: one for the bare
    /// hand, one shared by every weapon — so changing to another weapon does not skip the rest of a pause.
    /// <para><b>The remembered press (#4920).</b> A rifle rests longer than a second between two shots. A press in the last
    /// <see cref="RememberSeconds"/> of that pause would be lost and the gun would feel broken, so it is kept and fires by itself
    /// when the rifle is ready (<see cref="Due"/>). Only a rifle remembers; <see cref="Forget"/> drops the press when the item
    /// changes, a menu opens or the hands are needed for something else.</para>
    /// </summary>
    public sealed class SwingClock
    {
        /// <summary>How long before the end of the pause a press still counts, seconds.</summary>
        public const float RememberSeconds = 0.4f;

        private float _weaponReady;
        private float _fistReady;
        private bool _pressed;

        /// <summary>A punch at <paramref name="now"/>: true when the bare hand may strike, and its next one is
        /// <paramref name="pause"/> seconds away.</summary>
        public bool Punch(float now, float pause)
        {
            if (now < _fistReady)
            {
                return false;
            }

            _fistReady = now + pause;
            return true;
        }

        /// <summary>A press of the fire control with a weapon at <paramref name="now"/>: true when it strikes or shoots, and the
        /// next one is <paramref name="pause"/> seconds away. Too early, a weapon that <paramref name="remembers"/> keeps the
        /// press if the pause is nearly over.</summary>
        public bool Use(float now, float pause, bool remembers)
        {
            if (now < _weaponReady)
            {
                _pressed |= remembers && _weaponReady - now <= RememberSeconds;
                return false;
            }

            _weaponReady = now + pause;
            _pressed = false;
            return true;
        }

        /// <summary>Whether a remembered press may fire now. The shot itself goes through <see cref="Use"/>, which ends it.</summary>
        public bool Due(float now) => _pressed && now >= _weaponReady;

        /// <summary>The remembered press no longer counts.</summary>
        public void Forget() => _pressed = false;
    }
}

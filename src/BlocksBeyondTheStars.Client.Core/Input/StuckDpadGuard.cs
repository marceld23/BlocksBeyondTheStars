// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Keeps a d-pad that never comes back to the middle from cycling the hotbar for ever (#4568). A held d-pad steps through
    /// the nine slots at a steady rate, which is wanted; after one whole round (<see cref="StepsUntilStuck"/>) nobody is
    /// looking for a slot any more. The direction then counts as stuck and is ignored until the d-pad was in the middle or
    /// points the other way. Meanwhile it also no longer counts as "the player uses the pad".
    /// </summary>
    public sealed class StuckDpadGuard
    {
        /// <summary>Steps in one direction without a release after which the direction counts as stuck: the hotbar's nine slots.</summary>
        public const int StepsUntilStuck = 9;

        /// <summary>Deflection from which the d-pad counts as pressed.</summary>
        public const float Pressed = 0.5f;

        private int _direction;
        private int _steps;

        /// <summary>The held direction went once round the hotbar without a release and is ignored.</summary>
        public bool Stuck => _steps >= StepsUntilStuck;

        /// <summary>The d-pad's axis as it reads now (−1..1). Coming back to the middle or changing sides frees it.</summary>
        public void Observe(float axis)
        {
            int direction = Math.Abs(axis) < Pressed ? 0 : Math.Sign(axis);
            if (direction != _direction)
            {
                _direction = direction;
                _steps = 0;
            }
        }

        /// <summary>One hotbar step is due in the observed direction: true when it may happen (and is counted), false while
        /// the direction is stuck.</summary>
        public bool TakeStep()
        {
            if (_direction == 0 || Stuck)
            {
                return false;
            }

            _steps++;
            return true;
        }
    }
}

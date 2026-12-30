// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// When the player cries out in pain: at every state update that lost more than <see cref="MinLoss"/> health, as ever —
    /// except while only hunger costs health (#4847). That loss comes with every update, twice a second, so it is heard at
    /// the first one and then at most every <see cref="StarvingGapSeconds"/>; the stomach (<see cref="StomachGrowls"/>) tells
    /// the rest. Whether it was hunger alone says the server (<c>PlayerStateUpdate.HurtByHungerOnly</c>): the cause the HUD
    /// names is a best guess that reads "starving" for a fall or a fire on an empty stomach too. Unity-free so the rule is
    /// unit-tested.
    /// </summary>
    public sealed class PainCries
    {
        public const float MinLoss = 0.5f;

        public const double StarvingGapSeconds = 8.0;

        private float _health = -1f; // below 0: no update seen yet
        private double _starvingReadyAt = double.NegativeInfinity;

        /// <summary>Takes the health of a state update; true when the pain sound plays for it. Never on the first update, a
        /// heal or the death itself (it has its own sound).</summary>
        public bool Update(float health, bool hungerOnly, double now)
        {
            bool hurt = _health >= 0f && health < _health - MinLoss && health > 0f;
            _health = health;
            if (!hurt || !hungerOnly)
            {
                return hurt;
            }

            if (now < _starvingReadyAt)
            {
                return false;
            }

            _starvingReadyAt = now + StarvingGapSeconds;
            return true;
        }
    }
}

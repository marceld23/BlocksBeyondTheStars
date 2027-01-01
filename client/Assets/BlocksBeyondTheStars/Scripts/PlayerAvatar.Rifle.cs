// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>A rifle on the figure (#4920): when its left hand is free for it. The hold itself is <see cref="RifleHold"/>.</summary>
    public sealed partial class PlayerAvatar
    {
        private readonly RifleHold _hold = new RifleHold(); // how the item is held: its stance, a steady drill, a rifle in both hands

        /// <summary>The left hand does something else: the figure lies, climbs, sits, swims, hangs on a rope or a wing, carries a
        /// block, is down, or makes a gesture. A rifle is in one hand meanwhile, in first person too.</summary>
        public bool LeftHandBusy => _lying || _climbing || _seated || _gliding || _roped || _sitting || _down || _swimming || CarryShows
            || _waveTimer > 0f || _cheerTimer > 0f || _pointTimer > 0f || _danceTimer > 0f || _clapTimer > 0f || _bowEmoteTimer > 0f;

        /// <summary>A rifle's shot (or a tick of its beam): it comes up to the shoulder and kicks. False when no rifle is held.</summary>
        public bool RifleShot()
        {
            if (!_hold.Rifle)
            {
                return false;
            }

            FinishSwap();
            return _hold.Fire();
        }

        /// <summary>The rifle in both hands, after the climb placed its arms and before the shoulder caps follow them.</summary>
        private void PlaceRifle(float dt)
        {
            if (_hold.Rifle)
            {
                bool free = _suit && _stance == Stance.None && _punchTimer <= 0f && !LeftHandBusy;
                _hold.Pose(dt, free, 1f - _swap.Drop, _headPose.LookWanted, _flourish.Active ? _flourish.Pose : default,
                    _armL, _elbowL, _armR, _elbowR, _held != null ? _held.transform : null);
            }
        }
    }
}

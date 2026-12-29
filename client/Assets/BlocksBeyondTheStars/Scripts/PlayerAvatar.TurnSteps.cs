// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.People;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a villager's looks need of its figure (#4780): how far the clothes let the neck and the upper body turn, and small
    /// steps for a body that turns on the spot.</summary>
    public sealed partial class PlayerAvatar
    {
        private float _turnStep; // the walking speed whose steps fit the turn, 0 = none

        /// <summary>The feet step on the spot as at this walking speed (<see cref="TurnSteps"/>); 0 = they stand.</summary>
        public void SetTurnStep(float speed) => _turnStep = speed;

        /// <summary>How far the head turns on the neck in these clothes, in degrees.</summary>
        internal float NeckTurn => _headPose.NeckTurn;

        /// <summary>How far the upper body goes along in these clothes, in degrees.</summary>
        internal float UpperBodyTurnLimit => _headPose.BodyTurnLimit;

        /// <summary>The speed the legs go by: the figure's own, or the steps of a turn.</summary>
        private float StepSpeed(float walking) => Mathf.Max(walking, _turnStep);
    }
}

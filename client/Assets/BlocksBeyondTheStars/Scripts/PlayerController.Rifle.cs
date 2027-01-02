// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What is different with a rifle in the hands (#4920): a press just before the end of its pause fires by itself when it is
    /// ready (<see cref="SwingClock"/>), and the left hand lets go of it while the player climbs, swims or sits. Its aim help is
    /// <see cref="RifleAim"/>; the shot itself is every weapon's (<c>PlayerController.Combat.cs</c>).
    /// </summary>
    public sealed partial class PlayerController
    {
        private bool HoldingRifle => RifleRules.IsRifle(Game?.Content?.GetItem(Game.ItemInSlot(Game.SelectedHotbarSlot) ?? string.Empty));

        /// <summary>Once a frame from the on-foot update, after the fire control was read: the remembered shot. It is the same shot a
        /// press makes, so mouse, key, gamepad and touch behave alike.</summary>
        private void FireRememberedShot()
        {
            if (!HoldingRifle || CarryHoldsHands || BinocularsRaised || _trainExitHoldsFire || _beamTrigger.Beaming || OverThere
                || Game.Health <= 0f)
            {
                _swings.Forget();
                return;
            }

            if (_swings.Due(Time.time) && WeaponSwingReady())
            {
                TriggerSwing();
                AttackNearestEnemy();
            }
        }

        /// <summary>From <c>LateUpdate</c>. A menu, a seat or a vehicle took the input this frame: a remembered press is dropped. And
        /// the first-person view hears whether the left hand is free.</summary>
        private void LateRifle()
        {
            if (_beam.Frame != Time.frameCount)
            {
                _swings.Forget();
            }

            _viewmodel?.SetLeftHandBusy(Avatar != null && Avatar.LeftHandBusy);
        }
    }
}

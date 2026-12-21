// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The trigger of an armed vehicle (#4504, the Guardian speeder's blue laser): while the driver holds fire (left mouse,
    /// the pad's primary, the touch FIRE button of the speeder controls) it sends one <see cref="VehicleFireIntent"/> per
    /// weapon cooldown and plays the shot's sound and a small blue flash at the barrel. The server picks the target and
    /// sends the tracer to everybody; with nothing valid in front the tracer runs straight ahead and hits nothing
    /// (#4523). Owned by <see cref="PlayerVehicleDrive"/>, ticked every driving frame.
    /// </summary>
    internal sealed class VehicleLaserControl
    {
        private float _nextShotAt;
        private WeaponFx _fx;

        /// <summary>The weapon of the vehicle being driven, null when it has none.</summary>
        internal static ToolProperties WeaponOf(GameBootstrap game, NetSpeeder driven)
            => driven == null || game?.Content == null ? null
                : game.Content.GetItem(string.IsNullOrEmpty(driven.Kind) ? "speeder" : driven.Kind)?.Vehicle?.Weapon;

        /// <summary>One driving frame: fire while the trigger is held and the weapon is ready.</summary>
        internal void Tick(GameBootstrap game, NetSpeeder driven, Transform body)
        {
            if (WeaponOf(game, driven) is not { } weapon || !InputMap.PrimaryHeld() || Time.time < _nextShotAt)
            {
                return;
            }

            _nextShotAt = Time.time + Mathf.Max(0.1f, weapon.CooldownSeconds);
            game.Network?.SendVehicleFire(driven.Id);
            ClientAudio.Instance?.Cue("weapon_laser");
            if (_fx == null)
            {
                _fx = Object.FindAnyObjectByType<WeaponFx>();
            }

            _fx?.Flash(body.TransformPoint(GuardianSpeederLook.Muzzle), GuardianSpeederLook.Blue, 0.6f);
        }
    }
}

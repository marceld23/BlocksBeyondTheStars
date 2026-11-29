// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Signal Pistol in the player's hand (#4104): the long reload is felt, not silently swallowed. The server answers
    /// a shot during the reload with nothing, so the client keeps its own clock — armed when the server confirms a shot
    /// (<see cref="OnFlareConfirmed"/>) — and a press before it runs out says how long is left instead of sending.
    /// </summary>
    public sealed partial class PlayerController
    {
        private float _flareReadyAt;

        /// <summary>Where the firework's rocket leaves the local player: the viewmodel's muzzle (the avatar's hand in third
        /// person).</summary>
        public Vector3 FlareMuzzle => Camera != null ? Muzzle(Camera.transform) : transform.position + (Vector3.up * 1.4f);

        /// <summary>The server confirmed the player's own shot: the reload starts now, and the pistol kicks.</summary>
        public void OnFlareConfirmed()
        {
            var tool = Game?.Content?.GetItem(FlareGunRules.ItemKey)?.Tool;
            float reload = tool != null && tool.CooldownSeconds > 0f ? tool.CooldownSeconds : (float)FlareGunRules.DefaultCooldownSeconds;
            _flareReadyAt = Time.time + reload;
            TriggerSwing(); // held like a gun: the recoil snap
            FxCamera.Kick(1.2f);
        }

        /// <summary>True (and the reload line shown) while the pistol is still reloading — the press is not sent then.</summary>
        private bool FlareGunReloading()
        {
            float left = _flareReadyAt - Time.time;
            if (left <= 0f)
            {
                return false;
            }

            string line = Game?.Localizer?.Get("ui.flare.reloading") ?? "The Signal Pistol is still reloading ({0} s).";
            Game?.ShowMessage(line.Replace("{0}", Mathf.CeilToInt(left).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return true;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the Guardian speeder (#4504) has besides its blocks (<see cref="VehicleVoxels"/>, the gun and the lamps are blocks too): the
    /// beam of its headlights that lights the road at night, and the place of the muzzle. In the vehicle root's frame (the driver's
    /// feet at the origin, the bow toward +Z). Render-only, no state.
    /// </summary>
    public static class GuardianSpeederLook
    {
        /// <summary>The escort wing's blue (<see cref="VehicleVoxels.GuardianBlue"/>).</summary>
        public static readonly Color Blue = new Color(0x3D / 255f, 0x8C / 255f, 1f);

        /// <summary>The barrel tip, root-local — where the blue muzzle flash plays (<see cref="VehicleWeaponRules"/> has the
        /// server's copy of the same spot).</summary>
        public static Vector3 Muzzle => new Vector3(0f, VehicleWeaponRules.MuzzleUp, VehicleWeaponRules.MuzzleAhead);

        /// <summary>Adds the headlight beam under <paramref name="root"/>, just ahead of the bow (root-local z 2.5), so that it does not
        /// light the nose itself.</summary>
        public static void Attach(Transform root)
        {
            var go = new GameObject("GuardianHeadlight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.8f, 2.7f);
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f); // a little toward the ground ahead
            var light = go.AddComponent<Light>();
            FxLightBridge.Mirror(light);
            light.type = LightType.Spot;
            light.spotAngle = 55f;
            light.range = 14f;
            light.intensity = 1.6f;
            light.color = Blue;
            light.shadows = LightShadows.None;
        }
    }
}

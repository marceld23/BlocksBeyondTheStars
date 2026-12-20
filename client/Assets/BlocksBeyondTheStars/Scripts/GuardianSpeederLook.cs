// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The parts of the Guardian speeder (#4504) that are not voxels: the laser barrel past the bow with its blue tip, the
    /// glow of the two blue headlights and one blue headlight beam that lights the road at night. Built on top of the voxel
    /// hull (<see cref="VehicleVoxels.GuardianSpeederCells"/>) by <see cref="SpeederView"/>, in the vehicle root's frame
    /// (the seat at the origin, the bow toward +Z), from the held items' shared part cubes. Render-only, no state.
    /// </summary>
    public static class GuardianSpeederLook
    {
        /// <summary>The escort wing's blue (<see cref="VehicleVoxels.GuardianBlue"/>).</summary>
        public static readonly Color Blue = new Color(0x3D / 255f, 0x8C / 255f, 1f);

        private static readonly Color Gunmetal = new Color(0.16f, 0.18f, 0.21f);

        // The bow's front face sits at root-local z = 2.5 (design z = 4, centred); the bow row's middle at y = 0.8.
        private const float BowFace = 2.5f;
        private const float BowRowY = 0.8f;

        /// <summary>The barrel tip, root-local — where the blue muzzle flash plays (<see cref="VehicleWeaponRules"/> has the
        /// server's copy of the same spot).</summary>
        public static Vector3 Muzzle => new Vector3(0f, VehicleWeaponRules.MuzzleUp, VehicleWeaponRules.MuzzleAhead);

        /// <summary>Adds the barrel, its tip, the headlight glows and the headlight beam under <paramref name="root"/>.</summary>
        public static void Attach(Transform root)
        {
            AttachParts(root, Vector3.zero);

            var go = new GameObject("GuardianHeadlight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, BowRowY, BowFace + 0.2f);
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

        /// <summary>The barrel, its blue tip and the two headlight glows under <paramref name="parent"/>, each moved by
        /// <paramref name="shift"/> (zero in the vehicle root's frame; the held miniature passes its hull frame's offset).
        /// No light: the miniature in the hand carries none.</summary>
        public static void AttachParts(Transform parent, Vector3 shift)
        {
            float barrelLength = VehicleWeaponRules.MuzzleAhead - BowFace;
            HeldItem.SolidPart(parent, shift + new Vector3(0f, BowRowY, BowFace + barrelLength * 0.5f), new Vector3(0.2f, 0.2f, barrelLength), Gunmetal);
            HeldItem.SolidPart(parent, shift + new Vector3(0f, BowRowY, BowFace + 0.08f), new Vector3(0.36f, 0.36f, 0.16f), Gunmetal); // the collar
            HeldItem.GlowPart(parent, shift + Muzzle, new Vector3(0.24f, 0.24f, 0.1f), Blue);

            foreach (float x in new[] { -1f, 1f })
            {
                HeldItem.GlowPart(parent, shift + new Vector3(x, BowRowY, BowFace + 0.03f), new Vector3(0.62f, 0.34f, 0.05f), Blue);
            }
        }
    }
}

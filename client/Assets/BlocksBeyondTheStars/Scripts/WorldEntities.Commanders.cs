// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4449 (after Justus' ideas): the looks of the commander scan drone and the legionary on the ground. The commander is the
    /// scan drone of <see cref="BuildDrone"/>, about 1.4 times as big, in darker plates, with long wings to the sides and one
    /// huge round red eye. The legionary is the hunter of <see cref="Build"/> with two big golden horns and the Guardian spear
    /// in its claw instead of the blades along its forearms — the spear is the very item a player crafts, drawn from its own
    /// model. Both are built from the simple meshes and materials the machines already use; the Codex portraits build the
    /// same bodies by key.
    /// </summary>
    public sealed partial class WorldEntities
    {
        /// <summary>The commander scan drone's eye and wings on its pod: a dark rim, the red eye and a dark pupil (discs that
        /// face forward — a cylinder turned on its side), and a long wing on each side with a glowing red front edge and tip.</summary>
        private static void AddCommanderEyeAndWings(Transform body, GuardianSkin skin)
        {
            var facing = new Vector3(90f, 0f, 0f);
            Part(body, "EyeRim", new Vector3(0f, -0.01f, 0.252f), new Vector3(0.32f, 0.01f, 0.32f), skin.Joints, PrimitiveType.Cylinder, facing);
            Part(body, "Eye", new Vector3(0f, -0.01f, 0.262f), new Vector3(0.26f, 0.01f, 0.26f), _eyeMat, PrimitiveType.Cylinder, facing);
            Part(body, "Pupil", new Vector3(0f, -0.01f, 0.272f), new Vector3(0.08f, 0.01f, 0.08f), skin.Joints, PrimitiveType.Cylinder, facing);

            foreach (float side in new[] { -1f, 1f })
            {
                Cube(body, side < 0f ? "WingL" : "WingR", new Vector3(side * 0.62f, 0.04f, -0.02f), new Vector3(0.76f, 0.045f, 0.24f), skin.Plates);
                Cube(body, side < 0f ? "WingEdgeL" : "WingEdgeR", new Vector3(side * 0.62f, 0.04f, 0.11f), new Vector3(0.76f, 0.05f, 0.03f), _eyeMat);
                Cube(body, side < 0f ? "WingTipL" : "WingTipR", new Vector3(side * 1.01f, 0.04f, -0.02f), new Vector3(0.04f, 0.07f, 0.26f), _eyeMat);
            }
        }

        /// <summary>The legionary: the hunter's armour without its forearm blades, two golden horns — bigger than a robot's, in
        /// the core guard's gold, splayed outward with a tip each — and the Guardian spear in the right claw, held like the
        /// plain robot's sword.</summary>
        private static void DressLegionary(Entry en, GuardianSkin skin, Transform eyes)
        {
            AddHunterArmour(en, skin, blades: false);
            var gold = SkinOf(EnemyCatalog.CoreGuard).Trim;
            foreach (float side in new[] { -1f, 1f })
            {
                Part(en.Head, side < 0f ? "GoldHornL" : "GoldHornR", new Vector3(side * 0.17f, 0.36f, -0.04f), new Vector3(0.1f, 0.34f, 0.1f),
                    gold, PrimitiveType.Cube, new Vector3(0f, 0f, -side * 15f));
                Part(en.Head, side < 0f ? "GoldHornTipL" : "GoldHornTipR", new Vector3(side * 0.249f, 0.585f, -0.04f), new Vector3(0.07f, 0.14f, 0.07f),
                    gold, PrimitiveType.Cube, new Vector3(0f, 0f, -side * 30f));
            }

            var rig = new GuardianRig { Key = EnemyCatalog.Legionary, Eyes = eyes, Shoots = false };
            en.Guardian = rig;
            GiveItem(en, rig, HeldItem.Kind.Blade, EnemyCatalog.GuardianSpear, 1.3f);
            en.ArmR.localRotation = Quaternion.Euler(-42f, 0f, 12f);
            rig.Hand.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        }
    }
}

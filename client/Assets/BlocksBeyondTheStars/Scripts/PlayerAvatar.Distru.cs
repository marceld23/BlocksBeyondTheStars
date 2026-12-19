// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The DISTRU protective suit on the avatar (#4446, Justus' idea of the DISTRU-Corporation's people), drawn from the DISTRU
    /// style of the <see cref="GearLook"/> mask (<see cref="GearLook.StyleDistru"/> in a slot) — the same mask on you and on
    /// everybody else:
    /// <list type="bullet">
    /// <item><b>Hood</b>: a closed yellow hood round the whole head, the face behind a black breathing mask with a grey filter
    /// and a short tube at each cheek, and above the mask a small glass eye strip in a black frame. A darker fold-yellow band
    /// over the brow and a seam over the crown. The left cheek's tube runs on along the hood's side to the suit's hose.</item>
    /// <item><b>Suit</b>: the yellow chest plate, arms and waist (the armour cover of #3861) with fold-yellow bracers, belt
    /// and zip; a black backpack on the back (left out while a jetpack or the glider has the back — the back slot stays
    /// free) and a grey hose from the backpack over the left shoulder toward the mask.</item>
    /// <item><b>Trousers</b>: yellow leg and shin plates with fold-yellow knee pads.</item>
    /// <item><b>Boots</b>: black rubber boots with a yellow rim.</item>
    /// </list>
    /// Colours (the DISTRU workers wear the same): suit yellow #F2C81E, fold yellow #C79C12, boots/mask/backpack #1C1C1F, hose
    /// #3A3A40, glass #9FE8FF. The materials are this figure's own (<see cref="OwnLit"/>), made on first use and destroyed
    /// with it; they are found again by name in the figure's own list (<see cref="DistruMaterial"/>), so the figure keeps no
    /// field of its own for them. An older client that does not know the style draws the plain piece of each slot.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private static readonly Color DistruYellow = new Color(0.949f, 0.784f, 0.118f);
        private static readonly Color DistruFold = new Color(0.780f, 0.612f, 0.071f);
        private static readonly Color DistruBlack = new Color(0.110f, 0.110f, 0.122f);
        private static readonly Color DistruHose = new Color(0.227f, 0.227f, 0.251f);
        private static readonly Color DistruGlass = new Color(0.624f, 0.910f, 1f);

        private Material DistruYellowMat => DistruMaterial("DistruYellow", DistruYellow, _suitTex);

        private Material DistruFoldMat => DistruMaterial("DistruFold", DistruFold, _suitTex);

        private Material DistruBlackMat => DistruMaterial("DistruBlack", DistruBlack, null);

        private Material DistruHoseMat => DistruMaterial("DistruHose", DistruHose, null);

        private Material DistruGlassMat => DistruMaterial("DistruGlass", DistruGlass, null);

        /// <summary>The hood, the mask with its cheek tubes and the glass eye strip (head-LOCAL units: the head is a
        /// 0.46-scaled unit cube, its front at z = 0.5). The right side stays clear of the suit lamp's spot.</summary>
        private void BuildDistruHood()
        {
            var yellow = DistruYellowMat;
            DistruPart("HoodTop", _head, new Vector3(0f, 0.70f, 0f), new Vector3(1.36f, 0.14f, 1.36f), yellow);
            DistruPart("HoodBack", _head, new Vector3(0f, 0.07f, -0.66f), new Vector3(1.40f, 1.26f, 0.08f), yellow);
            DistruPart("HoodFront", _head, new Vector3(0f, 0.07f, 0.66f), new Vector3(1.40f, 1.26f, 0.08f), yellow);
            DistruPart("HoodSideL", _head, new Vector3(-0.66f, 0.07f, 0f), new Vector3(0.08f, 1.26f, 1.24f), yellow);
            DistruPart("HoodSideR", _head, new Vector3(0.66f, 0.07f, 0f), new Vector3(0.08f, 1.26f, 1.24f), yellow);

            var fold = DistruFoldMat;
            DistruPart("HoodBrow", _head, new Vector3(0f, 0.46f, 0.715f), new Vector3(1.30f, 0.06f, 0.03f), fold);
            DistruPart("HoodSeam", _head, new Vector3(0f, 0.78f, 0f), new Vector3(0.08f, 0.02f, 1.30f), fold);

            var black = DistruBlackMat;
            DistruPart("EyeFrame", _head, new Vector3(0f, 0.20f, 0.72f), new Vector3(0.92f, 0.30f, 0.03f), black);
            DistruPart("EyeGlass", _head, new Vector3(0f, 0.20f, 0.735f), new Vector3(0.78f, 0.18f, 0.03f), DistruGlassMat);
            DistruPart("Mask", _head, new Vector3(0f, -0.24f, 0.74f), new Vector3(0.60f, 0.42f, 0.10f), black);

            var hose = DistruHoseMat;
            DistruPart("MaskFilter", _head, new Vector3(0f, -0.28f, 0.82f), new Vector3(0.30f, 0.22f, 0.06f), hose);
            foreach (float side in new[] { -1f, 1f })
            {
                // A short tube out of each side of the mask, bent down along the cheek.
                DistruPart("CheekTube", _head, new Vector3(side * 0.40f, -0.30f, 0.74f), new Vector3(0.22f, 0.09f, 0.08f), hose);
                DistruPart("CheekTubeBend", _head, new Vector3(side * 0.52f, -0.40f, 0.74f), new Vector3(0.08f, 0.16f, 0.08f), hose);
            }

            // The left tube runs on round the hood's lower front corner and back along its side, toward the suit's hose.
            DistruPart("HoseFront", _head, new Vector3(-0.66f, -0.44f, 0.74f), new Vector3(0.20f, 0.08f, 0.08f), hose);
            DistruPart("HoseSide", _head, new Vector3(-0.76f, -0.44f, 0.40f), new Vector3(0.08f, 0.08f, 0.68f), hose);
        }

        /// <summary>The closed suit over torso, arms and waist, its folds, the backpack and the hose (body units).</summary>
        private void BuildDistruSuit()
        {
            var yellow = DistruYellowMat;
            var fold = DistruFoldMat;
            DistruPart("Chest", transform, At(AvatarArmourFit.ChestPlate), Size(AvatarArmourFit.ChestPlate), yellow);
            DistruPart("Zip", transform, new Vector3(0f, 1.45f, 0.215f), new Vector3(0.03f, 0.38f, 0.012f), fold);
            DistruPart("Belt", transform, new Vector3(0f, 1.22f, 0f), new Vector3(0.50f, 0.05f, 0.34f), fold);
            AddArmourArms(yellow, fold); // #3861: the suit closes over the arms and the waist

            // The backpack encloses the suit's own life-support pack and its two bottles (no face shared with them); a jetpack
            // or the glider takes the back instead, and the hose then starts at that.
            if (!GearLook.Has(_gearMask, GearLook.Jetpack) && !GearLook.Has(_gearMask, GearLook.Glider))
            {
                DistruPart("Backpack", transform, new Vector3(0f, 1.40f, -0.2825f), new Vector3(0.42f, 0.54f, 0.205f), DistruBlackMat);
            }

            // The hose: out of the backpack's top to the left, then forward along the left side of the head.
            var hose = DistruHoseMat;
            DistruPart("HoseBack", transform, new Vector3(-0.27f, 1.70f, -0.31f), new Vector3(0.20f, 0.05f, 0.05f), hose);
            DistruPart("HoseShoulder", transform, new Vector3(-0.36f, 1.70f, -0.10f), new Vector3(0.05f, 0.05f, 0.40f), hose);
        }

        /// <summary>Yellow plates over thighs and shins, fold-yellow knee pads.</summary>
        private void BuildDistruLegs()
        {
            var yellow = DistruYellowMat;
            DistruPart("LegL", _legL, At(AvatarArmourFit.LegPlate), Size(AvatarArmourFit.LegPlate), yellow);
            DistruPart("LegR", _legR, At(AvatarArmourFit.LegPlate), Size(AvatarArmourFit.LegPlate), yellow);
            if (_kneeL != null && _kneeR != null)
            {
                foreach (var knee in new[] { _kneeL, _kneeR })
                {
                    DistruPart("Knee", knee, At(AvatarArmourFit.KneePad), Size(AvatarArmourFit.KneePad), DistruFoldMat);
                }
            }

            AddArmourShins(yellow); // #3861
        }

        /// <summary>Black rubber boots over the feet (knee-local, the foot hangs at −0.44) with a yellow rim at the top.</summary>
        private void BuildDistruBoots()
        {
            foreach (var knee in new[] { _kneeL, _kneeR })
            {
                DistruPart("Boot", knee, new Vector3(0f, -0.43f, 0.05f), new Vector3(0.29f, 0.16f, 0.37f), DistruBlackMat);
                DistruPart("BootRim", knee, new Vector3(0f, -0.34f, 0.04f), new Vector3(0.30f, 0.05f, 0.33f), DistruYellowMat);
            }
        }

        /// <summary>One cube of the DISTRU suit, kept with the gear (SetGear destroys it with the next change).</summary>
        private void DistruPart(string part, Transform parent, Vector3 at, Vector3 size, Material mat)
            => _gear.Add(AddCube("SetDistru" + part, parent, at, size, mat));

        /// <summary>The DISTRU material called <paramref name="name"/>: the one this figure made before (looked up by name
        /// in its own materials — a gear rebuild never makes a second), or a new one of the figure's own.</summary>
        private Material DistruMaterial(string name, Color color, Texture2D tex)
        {
            foreach (var m in _ownMats)
            {
                if (m != null && string.Equals(m.name, name, StringComparison.Ordinal))
                {
                    return m;
                }
            }

            var made = OwnLit(color, tex);
            made.name = name;
            return made;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The DISTRU suit and the Ressaw diving suit are closed (#4747): while such a chest or leg piece is worn, the body parts
    /// that show between its plates wear the suit's cloth instead of the figure's own colour or painting
    /// (<see cref="ClosedSuit"/> says which). Laid on as the last step of <see cref="ApplyBodyPaint"/>, which puts the
    /// figure's own look back first — so taking the piece off, a new colour or a new painting all go through one place, and
    /// the cloak's glass still comes on top.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private static readonly Color RessawMilk = new Color(0.91f, 0.92f, 0.97f);
        private static readonly Color RessawPurple = new Color(0.294f, 0.165f, 0.471f);

        /// <summary>The colour of a closed suit's cloth — the first-person hand wears the same (<see cref="SuitSleeve"/>).</summary>
        internal static Color SuitClothColor(int style, SuitCloth cloth)
        {
            bool glove = cloth == SuitCloth.Glove;
            return style == GearLook.StyleRessaw ? (glove ? RessawPurple : RessawMilk) : (glove ? DistruBlack : DistruYellow);
        }

        private Material SuitClothMat(int style, SuitCloth cloth)
        {
            bool glove = cloth == SuitCloth.Glove;
            if (style != GearLook.StyleRessaw)
            {
                return glove ? DistruBlackMat : DistruYellowMat;
            }

            EnsureRessawMaterials();
            return glove ? _ressawPurple : _ressawMilk;
        }

        /// <summary>The gear changed from <paramref name="before"/> to the mask worn now: dresses the body again where a closed
        /// suit came on or went off.</summary>
        private void RedressBody(int before)
        {
            TintShell(); // the collar under a hood
            bool arms = ClosedSuit.ChestStyle(before) != ClosedSuit.ChestStyle(_gearMask);
            bool legs = ClosedSuit.LegsStyle(before) != ClosedSuit.LegsStyle(_gearMask);
            if (arms || legs)
            {
                ApplyBodyPaint(BodyPaint.Torso); // the shoulders and the pelvis
            }

            if (arms)
            {
                ApplyBodyPaint(BodyPaint.Arms);
            }

            if (legs)
            {
                ApplyBodyPaint(BodyPaint.Legs);
            }
        }

        /// <summary>Puts the worn suit's cloth over the segments of one body part that it closes.</summary>
        private void CloseSuitOver(int part)
        {
            if (ClosedSuit.ChestStyle(_gearMask) == 0 && ClosedSuit.LegsStyle(_gearMask) == 0)
            {
                return;
            }

            foreach (var seg in _paintSegs[part])
            {
                if (seg.Go == null)
                {
                    continue;
                }

                var (cloth, style) = ClosedSuit.Over(_gearMask, seg.Go.name);
                if (cloth == SuitCloth.None)
                {
                    continue;
                }

                // The plain cube again: a painted mesh reads its texture as a painting.
                RoundLod.Assign(seg.Go.GetComponent<MeshFilter>(), seg.OrigMesh, seg.OrigSharp, FarShare(GameLook.AvatarRoundShare));
                seg.Go.GetComponent<Renderer>().sharedMaterial = SuitClothMat(style, cloth);
            }
        }
    }
}

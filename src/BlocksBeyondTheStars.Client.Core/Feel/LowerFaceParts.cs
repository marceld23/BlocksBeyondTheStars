// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>What a cube of the lower face is made of.</summary>
    public enum LowerFaceMaterial : byte
    {
        /// <summary>The players' teal breather strip.</summary>
        Breather,
        Hair,
        Plate,
        Slot,
    }

    /// <summary>
    /// The cubes of a lower face (#2123, "can this moustache go away — some with no beard, some a beard or a moustache"): the teal
    /// breather strip of the players, a villager's facial hair in its hair tone, an android's small speaker grille on the chin. In
    /// units of the head, whose front is at z 0.5. Kid-friendly by construction: every piece keeps clear of the resting mouth, nothing
    /// covers the face like the bandits' masks, and nothing is red (the Guardians' colour). They stand still; the mouth moves in the
    /// room they leave (<see cref="FaceExpressions"/>).
    /// </summary>
    public static class LowerFaceParts
    {
        private const float Front = 0.51f, Depth = 0.05f; // plates just proud of the resting mouth, whose front is at 0.51

        public static List<(string Name, FaceBox Box, LowerFaceMaterial Material)> For(in FaceShape face)
        {
            var parts = new List<(string, FaceBox, LowerFaceMaterial)>();
            float mouthTop = face.MouthY + 0.0225f, mouthBottom = face.MouthY - 0.0225f, mouthHalf = face.MouthW / 2f;
            switch (face.Lower)
            {
                case LowerFace.Breather:
                    parts.Add(("Visor", At(0f, -0.10f, 0.49f, 0.34f, 0.12f, 0.05f), LowerFaceMaterial.Breather));
                    break;
                case LowerFace.Grille:
                    // A voice grille under the mouth: a metal plate with four upright slots, nothing like facial hair.
                    parts.Add(("Grille", At(0f, -0.32f, 0.50f, 0.26f, 0.12f, 0.04f), LowerFaceMaterial.Plate));
                    for (int i = 0; i < 4; i++)
                    {
                        parts.Add(("GrilleSlot" + i, At(-0.075f + (i * 0.05f), -0.32f, 0.52f, 0.022f, 0.08f, 0.02f), LowerFaceMaterial.Slot));
                    }

                    break;
                case LowerFace.Goatee:
                    // A patch on the chin below the mouth, and a little point under it.
                    float top = mouthBottom - 0.03f, bottom = -0.47f;
                    Hair(parts, "Goatee", At(0f, (top + bottom) / 2f, Front, 0.16f, top - bottom, Depth));
                    Hair(parts, "GoateeTip", At(0f, -0.54f, 0.42f, 0.12f, 0.10f, 0.14f));
                    break;
            }

            if (face.Lower is LowerFace.Moustache or LowerFace.FullBeard)
            {
                // A bar above the lip (a touch prouder than the beard plates, so it never shares their plane); a plain moustache gets
                // two tips hanging beside, never over, the corners of the mouth (a full beard's cheeks are there).
                float y = mouthTop + 0.0425f; // its lower edge 0.0075 above the mouth
                Hair(parts, "Moustache", At(0f, y, Front + 0.01f, Math.Max(0.26f, face.MouthW + 0.16f), 0.07f, Depth));
                if (face.Lower == LowerFace.Moustache)
                {
                    float tip = mouthHalf + 0.05f;
                    Hair(parts, "MoustacheTipL", At(-tip, y - 0.055f, Front, 0.06f, 0.07f, Depth));
                    Hair(parts, "MoustacheTipR", At(tip, y - 0.055f, Front, 0.06f, 0.07f, Depth));
                }
            }

            if (face.Lower is LowerFace.Beard or LowerFace.FullBeard)
            {
                // Jaw: a block wrapping the chin from the front round underneath, and a side piece per cheek that covers the face's
                // outer edge and runs back along the side of the head like a sideburn.
                Hair(parts, "BeardJaw", At(0f, -0.42f, 0.26f, 1.02f, 0.20f, 0.52f));
                Hair(parts, "BeardSideL", At(-0.47f, -0.18f, 0.25f, 0.12f, 0.64f, 0.52f));
                Hair(parts, "BeardSideR", At(0.47f, -0.18f, 0.25f, 0.12f, 0.64f, 0.52f));
            }

            if (face.Lower == LowerFace.FullBeard)
            {
                AroundTheMouth(parts, mouthTop, mouthBottom, mouthHalf);
            }

            return parts;
        }

        /// <summary>Everything around the mouth is beard, the mouth itself stays a clear window, and it hangs below the chin.</summary>
        private static void AroundTheMouth(List<(string, FaceBox, LowerFaceMaterial)> parts, float mouthTop, float mouthBottom, float mouthHalf)
        {
            float jawTop = -0.32f, inner = mouthHalf + 0.03f, outer = 0.5f, chinTop = mouthBottom - 0.0125f;
            Hair(parts, "BeardChin", At(0f, (chinTop + jawTop) / 2f, Front, 1.0f, chinTop - jawTop, Depth));
            float cheekTop = mouthTop + 0.03f, x = (inner + outer) / 2f;
            Hair(parts, "BeardCheekL", At(-x, (cheekTop + chinTop) / 2f, Front, outer - inner, cheekTop - chinTop, Depth));
            Hair(parts, "BeardCheekR", At(x, (cheekTop + chinTop) / 2f, Front, outer - inner, cheekTop - chinTop, Depth));
            Hair(parts, "BeardHang", At(0f, -0.62f, 0.38f, 0.70f, 0.20f, 0.26f));
        }

        private static void Hair(List<(string, FaceBox, LowerFaceMaterial)> parts, string name, FaceBox box) => parts.Add((name, box, LowerFaceMaterial.Hair));

        private static FaceBox At(float x, float y, float z, float w, float h, float d)
            => new FaceBox { X = x, Y = y, Z = z, W = w, H = h, D = d, Shown = true };
    }
}

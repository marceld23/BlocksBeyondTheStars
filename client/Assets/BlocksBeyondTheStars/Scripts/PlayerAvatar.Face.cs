// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Builds the stock face onto the head (#4778): one cube per <see cref="FacePart"/>, all of them from the start, so a mask or a hood
    /// put on later covers every one, and the lower face (<see cref="LowerFaceParts"/>). The head is a unit cube scaled by 0.46, so
    /// its front lies at 0.5 of its own units and every part must stand proud of that. <see cref="AvatarFace"/> moves them.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private Material _lids; // follows the skin in the appearance editor

        private void BuildFace(Color skin, Color hair, int variantSeed, LowerFace lowerFace)
        {
            var shape = FaceShape.For(variantSeed, lowerFace, _suit);
            _face.Begin(GetHashCode(), shape, _head);

            // A villager's brows and mouth stand out from any skin; a player's face is the player's own and is never changed.
            bool own = lowerFace == LowerFace.Breather;
            (float, float, float) skinTone = (skin.r, skin.g, skin.b), hairTone = (hair.r, hair.g, hair.b);
            var white = BodyLit(new Color(0.96f, 0.97f, 1f), null);
            var pupil = BodyLit(new Color(0.04f, 0.04f, 0.07f), null);
            var brow = BodyLit(own ? hair : Tone(FaceTones.Brow(skinTone, hairTone)), null);
            var mouth = BodyLit(Tone(own ? FaceTones.StockMouth : FaceTones.Mouth(skinTone)), null);
            var inside = BodyLit(Tone(own ? FaceTones.Inside : FaceTones.MouthInside(skinTone)), null);
            var teeth = BodyLit(Tone(FaceTones.Teeth), null);
            _lids = BodyLit(Tone(FaceTones.Lid(skinTone)), null);
            for (int i = 0; i < FaceExpressions.PartCount; i++)
            {
                var part = (FacePart)i;
                var box = _face.RestOf(part);
                var go = AddCube(part.ToString(), _head, new Vector3(box.X, box.Y, box.Z), new Vector3(box.W, box.H, box.D), part switch
                {
                    FacePart.EyeL or FacePart.EyeR => white,
                    FacePart.PupilL or FacePart.PupilR => pupil,
                    FacePart.BrowL or FacePart.BrowR => brow,
                    FacePart.Mouth or FacePart.MouthL or FacePart.MouthR => mouth,
                    FacePart.MouthIn => inside,
                    FacePart.Teeth => teeth,
                    _ => _lids,
                });
                var shown = go.GetComponent<Renderer>();
                shown.enabled = _visible && box.Shown;
                if (part > FacePart.Mouth)
                {
                    shown.shadowCastingMode = ShadowCastingMode.Off; // a few millimetres of lid or lip: no shadow anybody could see
                }

                _face.Add(part, go);
            }

            BuildLowerFace(shape, hair);
        }

        /// <summary>The breather strip, the facial hair or the grille. All of them are parts of the face, so a drawn face hides them with
        /// the rest.</summary>
        private void BuildLowerFace(FaceShape shape, Color hair)
        {
            Material hairMat = null, plate = null, slot = null, breather = null;
            foreach (var (name, box, material) in LowerFaceParts.For(shape))
            {
                var mat = material switch
                {
                    LowerFaceMaterial.Breather => breather ??= BodyLit(new Color(0.12f, 0.5f, 0.62f), _visorTex),
                    LowerFaceMaterial.Plate => plate ??= BodyLit(new Color(0.50f, 0.54f, 0.59f), _armorTex),
                    LowerFaceMaterial.Slot => slot ??= BodyLit(new Color(0.10f, 0.12f, 0.15f), null),
                    _ => hairMat ??= BodyLit(hair, null),
                };
                _face.Add(AddCube(name, _head, new Vector3(box.X, box.Y, box.Z), new Vector3(box.W, box.H, box.D), mat));
            }
        }

        private void TintLids(Color skin)
        {
            if (_lids != null)
            {
                _colours.Set(_lids, Tone(FaceTones.Lid((skin.r, skin.g, skin.b))));
            }
        }

        private static Color Tone((float R, float G, float B) c) => new Color(c.R, c.G, c.B);
    }
}

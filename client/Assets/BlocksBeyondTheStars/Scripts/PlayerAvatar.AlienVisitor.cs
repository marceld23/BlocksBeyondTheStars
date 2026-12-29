// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4407: the two alien visitors an English class designed (<see cref="AlienVisitorLook"/>) — ML11 and Zorby. Called
    /// once, right after <c>Build</c> (no suit, no hair, a bare lower face), it puts everything the look data holds on the
    /// figure: the painted face, the body paintings, a child's big head, and the extra boxes — antennae, head tips,
    /// fingers, toes — each hanging on the head, a hand or an ankle, so they move with every gesture and step. The boxes
    /// are plain parts of the figure (no state of their own); a box in the skin tone shares the figure's skin material.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        public void SetAlienVisitorLook(string look)
        {
            if (_head == null || !AlienVisitorLook.Is(look))
            {
                return;
            }

            _colours.Wear(_colours.Clothes.AsVisitor()); // #4777: bare arms and feet, no human clothes
            SetFace(AlienVisitorLook.FaceFor(look));
            for (int part = 0; part < BodyPaint.PartCount; part++)
            {
                string paint = AlienVisitorLook.BodyPaintFor(look, part);
                if (paint.Length > 0)
                {
                    SetBodyPaint(part, paint);
                }
            }

            SetChildProportions();
            var materials = new Dictionary<int, Material>();
            foreach (var p in AlienVisitorLook.PartsFor(look))
            {
                var parent = p.Anchor switch
                {
                    AlienVisitorAnchor.Head => _head,
                    AlienVisitorAnchor.HandLeft => _handL,
                    AlienVisitorAnchor.HandRight => _handR,
                    AlienVisitorAnchor.FootLeft => _ankleL,
                    _ => _ankleR,
                };
                if (parent == null)
                {
                    continue;
                }

                if (!materials.TryGetValue(p.Rgb, out var material))
                {
                    material = p.Rgb == AlienVisitorLook.SkinColour
                        ? _skin
                        : OwnLit(new Color(((p.Rgb >> 16) & 0xFF) / 255f, ((p.Rgb >> 8) & 0xFF) / 255f, (p.Rgb & 0xFF) / 255f), null);
                    materials[p.Rgb] = material;
                }

                AddCube("Visitor" + p.Name, parent, new Vector3(p.X, p.Y, p.Z), new Vector3(p.SizeX, p.SizeY, p.SizeZ), material);
            }
        }
    }
}

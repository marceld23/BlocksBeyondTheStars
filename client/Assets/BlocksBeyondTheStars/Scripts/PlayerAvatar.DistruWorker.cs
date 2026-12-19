// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4446: a worker of the DISTRU-Corporation (<see cref="DistruWorkerLook"/>) — the closed yellow suit and hood, the
    /// black mask with its cheek tubes and the hose into the backpack, the glass eye strip, the black boots. Called once,
    /// right after <c>Build</c> in <see cref="DistruSuitColour"/> (no suit, no hair, a bare lower face): it hides the stock
    /// face under the mask and puts the look's boxes on the head, the body and the ankles, so they move with every step.
    /// Plain parts of the figure — no state of their own, no light, no render texture, nothing per frame.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>The colour the figure is built in: the suit's yellow on skin, torso, arms and legs.</summary>
        public static Color DistruSuitColour => RgbColour(DistruWorkerLook.Suit);

        public void SetDistruWorkerLook()
        {
            if (_head == null)
            {
                return;
            }

            foreach (var feature in _faceFeatures)
            {
                if (feature != null)
                {
                    feature.SetActive(false); // under the mask — a renderer toggle would come back with SetVisible
                }
            }

            var materials = new Dictionary<int, Material>();
            foreach (var p in DistruWorkerLook.Parts)
            {
                var parent = p.Anchor switch
                {
                    DistruWorkerAnchor.Body => transform,
                    DistruWorkerAnchor.Head => _head,
                    DistruWorkerAnchor.FootLeft => _ankleL,
                    _ => _ankleR,
                };
                if (parent == null)
                {
                    continue;
                }

                if (!materials.TryGetValue(p.Rgb, out var material))
                {
                    material = p.Rgb == DistruWorkerLook.Suit ? _torso : OwnLit(RgbColour(p.Rgb), null);
                    materials[p.Rgb] = material;
                }

                AddCube("Distru" + p.Name, parent, new Vector3(p.X, p.Y, p.Z), new Vector3(p.SizeX, p.SizeY, p.SizeZ), material);
            }
        }

        private static Color RgbColour(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}

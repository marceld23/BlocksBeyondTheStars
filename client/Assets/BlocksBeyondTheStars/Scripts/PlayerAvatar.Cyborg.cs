// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4619: the cyborg trader of an implant shop (<see cref="CyborgLook"/>) — an ordinary person with technical joints and
    /// sometimes a metal forearm, a robot eye or something on the head. Called once, right after <c>Build</c>, with the
    /// person's face seed: each box goes onto the pivot of its limb or onto the head, so it follows every pose. Plain parts of
    /// the figure — no state of their own, no texture, no light, nothing per frame.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        public void SetCyborgLook(int seed)
        {
            if (_head == null)
            {
                return;
            }

            var look = CyborgLook.For(seed);
            if (look.EyeSide != 0)
            {
                // The ring stands before the lids and the brow of its side: both brows go above it, so a mood reads on both sides. The
                // robot eye itself has no lid and never shuts, it only glows; the person's own eye blinks and sleeps.
                _face.WearGlasses();
            }

            var materials = new Dictionary<int, Material>();
            foreach (var p in look.Parts)
            {
                var pivot = CyborgPivot(p.Anchor);
                if (pivot == null)
                {
                    continue;
                }

                if (!materials.TryGetValue(p.Rgb, out var material))
                {
                    material = OwnLit(RgbColour(p.Rgb), null);
                    materials[p.Rgb] = material;
                }

                AddCube("Cyborg" + p.Name, pivot, p.Box, material);
            }
        }

        private Transform CyborgPivot(CyborgAnchor anchor) => anchor switch
        {
            CyborgAnchor.ElbowLeft => _elbowL,
            CyborgAnchor.ElbowRight => _elbowR,
            CyborgAnchor.HandLeft => _handL,
            CyborgAnchor.HandRight => _handR,
            CyborgAnchor.KneeLeft => _kneeL,
            CyborgAnchor.KneeRight => _kneeR,
            _ => _head,
        };
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4682-#4684: the teacher, the scrap dealer and the firefighter (<see cref="TownLifeLook"/>) — an ordinary person in the
    /// clothes of the work. The figure is built in the look's colours (or the person's own), then this puts the boxes onto the
    /// body, the head and the limbs' pivots, once, so they follow every pose. Plain parts of the figure — no state of their
    /// own, no texture, no light, nothing per frame.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>A colour of the look, or the person's own where the look has none.</summary>
        public static Color TownLifeColour(int? rgb, Color own) => rgb is { } c ? RgbColour(c) : own;

        public void SetTownLifeLook(TownLifeLook look)
        {
            var materials = new Dictionary<int, Material>();
            foreach (var p in look.Parts)
            {
                var pivot = TownLifePivot(p.Anchor);
                if (pivot == null)
                {
                    continue;
                }

                if (!materials.TryGetValue(p.Rgb, out var material))
                {
                    material = BodyLit(RgbColour(p.Rgb), null); // #4773: clothes
                    materials[p.Rgb] = material;
                }

                AddCube("TownLife" + p.Name, pivot, p.Box, material);
            }

            if (look.HasGlasses)
            {
                _face.WearGlasses(); // the teacher: the brows go above the frame
            }
        }

        private Transform TownLifePivot(TownLifeAnchor anchor) => anchor switch
        {
            TownLifeAnchor.Head => _head,
            TownLifeAnchor.ElbowLeft => _elbowL,
            TownLifeAnchor.ElbowRight => _elbowR,
            TownLifeAnchor.KneeLeft => _kneeL,
            TownLifeAnchor.KneeRight => _kneeR,
            _ => transform,
        };
    }
}

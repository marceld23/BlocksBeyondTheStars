// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4593: the waiter of a restaurant (<see cref="WaiterLook"/>) — white shirt, dark waistcoat, bow tie. The figure is
    /// built in the waiter's colours (<see cref="WaiterWaistcoatColour"/> on the body, the shirt on the arms), then this puts
    /// the shirt front, the bow tie, the buttons and the pocket cloth on the chest, once. Plain parts of the figure — no
    /// state of their own, nothing per frame; face, hair and size stay the person's own.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>The body's colour: the dark waistcoat.</summary>
        public static Color WaiterWaistcoatColour => RgbColour(WaiterLook.Waistcoat);

        /// <summary>The arms' colour: the sleeves of the white shirt.</summary>
        public static Color WaiterShirtColour => RgbColour(WaiterLook.Shirt);

        /// <summary>The legs' colour.</summary>
        public static Color WaiterTrousersColour => RgbColour(WaiterLook.Trousers);

        public void SetWaiterLook()
        {
            var materials = new Dictionary<int, Material>();
            foreach (var p in WaiterLook.Parts)
            {
                if (!materials.TryGetValue(p.Rgb, out var material))
                {
                    material = BodyLit(RgbColour(p.Rgb), null); // #4773: clothes
                    materials[p.Rgb] = material;
                }

                AddCube("Waiter" + p.Name, transform, p.Box, material);
            }
        }
    }
}

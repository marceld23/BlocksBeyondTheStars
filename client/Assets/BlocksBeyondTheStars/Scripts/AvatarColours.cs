// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.People;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The colours of a figure's own parts (#4773): skin, hair, face, clothes, boots, suit. The shader's colour property is an
    /// ordinary Unity colour, which Unity converts for the Linear colour space by itself; the figures converted it once more before
    /// they set it, so every colour came out far too dark (blue jeans black, brown skin red). The figures show their colours as they
    /// were chosen now, with one exception: <b>somebody who painted a skin painted it next to the dark plain parts</b>, so a
    /// figure with a painting anywhere on its body (<see cref="AvatarPaintMap.IsPainted"/>) keeps them. Gear, tools and the lights of
    /// a uniform are no part of this and look as they did.
    /// <para>The same rule decides about the sewn clothes (#4777): <see cref="FigureClothes"/> says who wears them, and a part can have a
    /// colour and a cloth of its own for them (<see cref="Set"/>, <see cref="Sew"/>).</para>
    /// </summary>
    internal sealed class AvatarColours
    {
        private sealed class Part
        {
            public Material Material;
            public Color Chosen, Sewn;
            public Texture Plain, Cloth;
            public bool HasCloth;
        }

        private readonly List<Part> _parts = new List<Part>();

        /// <summary>What decides about the look of this figure's clothes.</summary>
        public FigureClothes Clothes { get; private set; }

        private bool Dark => Clothes.Dark;

        /// <summary>Gives <paramref name="material"/> the colour that was chosen for it, and remembers it for a change of the painting.
        /// <paramref name="sewn"/>: another colour while the figure wears the sewn clothes.</summary>
        public void Set(Material material, Color chosen, Color? sewn = null)
        {
            var part = Of(material);
            part.Chosen = chosen;
            part.Sewn = sewn ?? chosen;
            Show(part);
        }

        /// <summary>Gives <paramref name="material"/> the texture <paramref name="cloth"/> (or none) while the figure wears the sewn clothes, and
        /// <paramref name="plain"/> otherwise.</summary>
        public void Sew(Material material, Texture plain, Texture cloth)
        {
            var part = Of(material);
            part.Plain = plain;
            part.Cloth = cloth;
            part.HasCloth = true;
            Show(part);
        }

        /// <summary>Tells whether the body wears a painting now; a painting put on or taken off later changes the plain parts too.</summary>
        public void SetPainted(bool painted) => Wear(Clothes.With(painted));

        /// <summary>The whole figure is a piece of gear (a DISTRU worker is nothing but its closed suit, the same one a player can
        /// wear): it keeps the tones of the gear.</summary>
        public void KeepGearTones() => Wear(Clothes.AsUniform());

        public void Wear(FigureClothes clothes)
        {
            bool same = Clothes.Dark == clothes.Dark && Clothes.Sewn == clothes.Sewn;
            Clothes = clothes;
            if (same)
            {
                return;
            }

            foreach (var part in _parts)
            {
                if (part.Material != null)
                {
                    Show(part);
                }
            }
        }

        private Part Of(Material material)
        {
            var part = _parts.Find(p => p.Material == material);
            if (part == null)
            {
                part = new Part { Material = material };
                _parts.Add(part);
            }

            return part;
        }

        private void Show(Part part)
        {
            Show(part.Material, Clothes.Sewn ? part.Sewn : part.Chosen);
            if (part.HasCloth)
            {
                part.Material.mainTexture = Clothes.Sewn ? part.Cloth : part.Plain;
            }
        }

        private void Show(Material material, Color chosen) => material.color = Dark ? ShaderColor.Srgb(chosen) : chosen;
    }
}

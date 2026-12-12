// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    // What the indirect light's rays need to know about a block (#4361, #4363; IndirectLight.RayScene.cs). The rays read
    // a surface from the material alone, so what the mesher writes per vertex — how strongly a face glows, the colour a
    // world gives its plants — is published per atlas tile as well. These two lookups keep that table on the mesher's
    // own rules.
    public static partial class ChunkMesher
    {
        /// <summary>How strongly a block's faces glow, 0..1 — the value the mesher writes on them.</summary>
        internal static float EmissionOf(GameContent content, BlockId id) => BlockEmission(content, id);

        /// <summary>How a block's faces take the world's colour, as the mesher's tint mode: 1 = flora (the species'
        /// colour replaces the tile's own), 4 = bark and tinted plant bodies (blended in), 0 = not at all. A plant
        /// whose every cell rolls its own colour (rainbow, palette, bred) has no single one and answers 0, like a
        /// farmed crop, which keeps its painted colours.</summary>
        internal static int WorldTintModeOf(GameContent content, BlockId id)
        {
            uint f = TraitsFor(content).FlagsOf(id);
            if ((f & (TraitRainbowFlora | TraitPaletteFlora | TraitBredPlant)) != 0)
            {
                return 0;
            }

            if ((f & (TraitWood | TraitTintedBody)) != 0)
            {
                return 4;
            }

            return (f & TraitFlora) != 0 && (f & TraitCultivated) == 0 ? 1 : 0;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which ground a geyser vent may wear, and of what its opening is made. Unity-free, so the headless tests ask it for the surface
    /// of every world type in the data.
    /// </summary>
    public static class VentGroundRules
    {
        /// <summary>Every block a world type of the content has as its surface, by itself or in one of its biomes.</summary>
        public static HashSet<string> WorldSurfaces(GameContent content)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var planet in content.Planets.Values)
            {
                keys.Add(planet.SurfaceBlock);
                foreach (var biome in planet.Biomes)
                {
                    keys.Add(biome.SurfaceBlock);
                }
            }

            return keys;
        }

        /// <summary>
        /// Whether a vent may wear a block by what the data say of it: natural ground, no liquid and no tile with a picture. Ground is
        /// every terrain block and whatever else a world has as its surface (#4710: crystal and carbon are ores in the data, and a
        /// vent on a crystal plain wore the stone below it). A building block never, or a vent would turn into the wall beside it.
        /// </summary>
        public static bool MayWear(BlockDefinition? def, HashSet<string> worldSurfaces)
            => def != null && !def.Liquid && def.Key is not ("water" or "lava") && string.IsNullOrEmpty(def.TileKind)
                && (def.Category == "terrain" || (def.Category != "building" && worldSurfaces.Contains(def.Key)));

        /// <summary>Whether a block <see cref="MayWear"/> accepts counts only where the world itself put it: an ore. Every world accepts
        /// the ores that are some world's ground, so a crystal a player set down as decoration beside a vent in a meadow would turn the
        /// vent into a crystal.</summary>
        public static bool OnlyNatural(BlockDefinition def) => def.Category != "terrain";

        /// <summary>The block the opening on a ground is made of. A cover of living plants is a skin on the earth (dirt lies under nearly
        /// all of them; the few biomes with peat, mud or stone below open in dirt too): a rim and a shaft of grass would be a hedge. Any
        /// other ground goes on downwards as it is, moss stone too, which is rock.</summary>
        public static string OpeningOf(string ground)
            => ground is "grass" or "alien_grass" or "mycelium" or "chime_moss" ? "dirt" : ground;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The materials whose faces show a fine relief right before the player. The numbers are written into the atlas'
    /// tile card and read by <c>NearSurface.hlsl</c> (<c>BBTS_NEAR_*</c>), so they stay as they are.</summary>
    public enum NearSurface : byte
    {
        /// <summary>No relief of its own: everything built, glowing, wet, painted or alive. Bare metal shows its wear here.</summary>
        None = 0,

        /// <summary>Loose grains: dents and the wind's ripples.</summary>
        Sand = 1,

        /// <summary>Earth: crumbs with gaps between them.</summary>
        Soil = 2,

        /// <summary>Rock: rough on top, laid down in layers on its walls.</summary>
        Rock = 3,

        /// <summary>Snow: soft drifts.</summary>
        Snow = 4,

        /// <summary>The ridged bark of a trunk.</summary>
        Bark = 5,

        /// <summary>The smooth bark of a pale trunk.</summary>
        SmoothBark = 6,

        /// <summary>Sawn wood: fibres along the board.</summary>
        Plank = 7,

        /// <summary>Rock with an ore's grains, which are the picture: no layers across them.</summary>
        Ore = 8,

        /// <summary>Earth under grass, moss or threads: only its humps show between the blades.</summary>
        Turf = 9,

        /// <summary>A picture, like the front of a machine: no relief, and no brush or scratches of worn metal across it.</summary>
        Picture = 10,
    }

    /// <summary>
    /// Which fine relief a block's faces show close to the player, from what its definition says: a new terrain, ore or
    /// wood block gets a fitting one without a line here. Only what the category cannot tell is named by key. Unity-free, so the
    /// headless suite checks it against the real content.
    /// </summary>
    public static class NearSurfaceRules
    {
        /// <summary>The step between two brightnesses in the tile card's blue channel, and the value that means "the same as the
        /// block's own tile" (<c>BbtsTileTone</c>).</summary>
        public const int ToneSteps = 512, SameTone = 128;

        /// <summary>The material of a block's own tile.</summary>
        public static NearSurface Of(BlockDefinition? def)
        {
            if (def != null && string.Equals(def.TileKind, "picture", StringComparison.Ordinal))
            {
                return NearSurface.Picture;
            }

            if (def == null || !def.Solid || def.Liquid || def.Emission > 0f || def.Metal > 0f)
            {
                return NearSurface.None;
            }

            string key = def.Key ?? string.Empty;
            return def.Category switch
            {
                "ore" => key == "crystal" ? NearSurface.None : NearSurface.Ore, // the cut stone has facets of its own
                "terrain" => Terrain(def, key),
                "building" => Wood(key),
                _ => NearSurface.None,
            };
        }

        /// <summary>The material of a face tile that is no block's own (<c>face_…</c>): the sides of the grass kinds show the earth
        /// under them.</summary>
        public static NearSurface OfFace(string key)
            => key.StartsWith("face_", StringComparison.Ordinal) && key.EndsWith("_side", StringComparison.Ordinal)
               && IsTurf(key.Substring(5, key.Length - 10))
                ? NearSurface.Soil
                : NearSurface.None;

        /// <summary>A tile whose colours were multiplied by <paramref name="factor"/> (as painted, in sRGB), for the tile card: the
        /// shader divides the light by it, so the step is taken in linear light.</summary>
        public static byte ToneCode(float factor)
            => (byte)Math.Clamp((int)Math.Round((Math.Pow(factor, 2.2) - 1.0) * ToneSteps) + SameTone, 0, 255);

        private static NearSurface Terrain(BlockDefinition def, string key)
        {
            switch (key)
            {
                case "snow": return NearSurface.Snow;
                case "salt": return NearSurface.Sand;
                case "bedrock": case "coral_rock": return NearSurface.Rock; // rock that needs no drill
                case "ice":
                case "water":
                case "lava":
                case "tar":
                case "bone":
                case "alien_slime": // drawn in ways of their own, or smooth
                case "scrap_pile":
                case "scrap_metal":
                case "rusted_panel":
                case "broken_machine":
                    return NearSurface.None;
            }

            if (IsTurf(key))
            {
                return NearSurface.Turf;
            }

            // The stems, leaves and petals of the two giant plants are terrain to the server, and alive to the eye.
            if (key.StartsWith("paul_", StringComparison.Ordinal) || key.StartsWith("fifi_", StringComparison.Ordinal))
            {
                return NearSurface.None;
            }

            return def.Granular ? NearSurface.Sand
                : def.RequiredTool == ToolKind.Drill ? NearSurface.Rock
                : NearSurface.Soil;
        }

        private static NearSurface Wood(string key)
            => key == TreeWood.PaleLogKey ? NearSurface.SmoothBark
                : TreeWood.IsKey(key) || key.EndsWith("_log", StringComparison.Ordinal) ? NearSurface.Bark
                : key.Contains("plank", StringComparison.Ordinal) ? NearSurface.Plank
                : NearSurface.None;

        private static bool IsTurf(string key) => key is "grass" or "alien_grass" or "mycelium" or "chime_moss";
    }
}

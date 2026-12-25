// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The hides with a surface of their own (<see cref="CreatureHideSurface"/>) as textures, each made once when a species
    /// first wears it: the calm tile the coat's colour lies on, and the relief the light plays over. Desktop from Medium up; every
    /// other tier, a species somebody drew and a hide a player painted keep the plain tile.</summary>
    internal static class CreatureHideSkins
    {
        private static readonly int HideMapId = Shader.PropertyToID("_HideMap");
        private static readonly int HideId = Shader.PropertyToID("_Hide");
        private static readonly int WetId = Shader.PropertyToID("_Wet");

        private static readonly Dictionary<string, Skin> Skins = new Dictionary<string, Skin>();

        internal sealed class Skin
        {
            public CreatureHideSurface.Finish Finish;

            /// <summary>The calm tile, for a bake (<see cref="CoatBake.Bake"/>) and as a texture.</summary>
            public byte[] Texels;
            public Texture2D Tile, Relief;

            public Vector2 Gloss => new Vector2(Finish.Gloss, Finish.Metal);
        }

        /// <summary>How large the hides lie on a species, 0 = it keeps the plain tiles.</summary>
        public static float GrainFor(NetCreature c)
            => GameLook.FineLight && !LookProbe.AnimalsOff && !AnimalOutlines.KeepsItsDrawing(c.SpeciesId)
                ? CreatureHideSurface.GrainOf(c.SpeciesSize > 0f ? c.SpeciesSize : c.Size)
                : 0f;

        /// <summary>A hide's surface; null for one that has none (fur, feathers), a missing tile and a painted one.</summary>
        public static Skin Of(string hide)
        {
            if (string.IsNullOrEmpty(hide))
            {
                return null;
            }

            if (!Skins.TryGetValue(hide, out var skin))
            {
                Skins[hide] = skin = Make(hide);
            }

            return skin;
        }

        private static Skin Make(string hide)
        {
            var finish = CreatureHideSurface.Of(hide);
            string key = CreatureHides.TileKey(hide);
            byte[] raw = finish == null || GameTextures.ShowsPaintedTile(key) ? null : GameTextures.TileBytes(key);
            if (raw == null || raw.Length != CoatBake.TileBytes)
            {
                return null;
            }

            byte[] tile = CoatBake.Normalize(raw); // the brightness every hide has
            byte[] flat = CreatureHideSurface.Flatten(tile);
            return new Skin
            {
                Finish = finish,
                Texels = flat,
                Tile = Texture(flat, "CreatureHideCalm", FilterMode.Point, false),
                Relief = Texture(CreatureHideSurface.Relief(tile), "CreatureHideRelief", FilterMode.Trilinear, true),
            };
        }

        /// <summary>Slopes are numbers, not colours: linear, and smooth between the texels and the mip levels, so a scale has a
        /// round back up close and fades into its hide far away.</summary>
        private static Texture2D Texture(byte[] rgba, string name, FilterMode filter, bool linear)
        {
            var tex = new Texture2D(CoatMasks.Size, CoatMasks.Size, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = filter,
                ignoreMipmapLimit = true,
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Gives a coat's material its hide's surface; <paramref name="metres"/> = the size of one repeat.</summary>
        public static void Apply(Material material, Skin skin, float metres)
        {
            if (skin != null && material.HasProperty(HideMapId))
            {
                material.SetTexture(HideMapId, skin.Relief);
                material.SetVector(HideId, new Vector4(skin.Finish.Relief, skin.Finish.Shade, 1f / Mathf.Max(0.05f, metres), skin.Finish.Glitter));
                material.SetFloat(WetId, skin.Finish.Wet);
            }
        }
    }
}

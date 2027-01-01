// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Textures;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The plates of the Guardian's machines on the ground, each with a texture key of its own (#4902,
    /// <see cref="EnemyTextureKeys"/>): one shared material per key, which every machine of that look wears.
    /// <list type="bullet">
    /// <item>Without a texture under its key a surface looks as it always did: the circuit plating
    /// (<see cref="EnemyTextureKeys.AllPlating"/>) under a tint — on the coloured variants lifted to a bright mean first
    /// (<see cref="CoatBake.Normalize"/>), so a white or turquoise plate keeps its colour — or a flat colour (trim, stripes,
    /// the spider's tank).</item>
    /// <item>With one — from the player's pack or the world — the surface shows exactly that tile, untinted.</item>
    /// <item>A texture change updates the materials IN PLACE, like the doors' (<see cref="PropTextures"/>): machines that
    /// stand there change their look without being built again.</item>
    /// </list>
    /// The glowing red eyes, and the lights of the spider's tank, are signals and stay as they are.
    /// </summary>
    internal static class EnemyTextures
    {
        /// <summary>What a surface starts from: nothing (a flat colour), the plating as it is, or the plating lifted.</summary>
        private enum Base
        {
            Flat,
            Plating,
            PalePlating,
        }

        private readonly struct Paint
        {
            public Paint(Base tile, Color tint, Color flat)
            {
                Tile = tile;
                Tint = tint;
                Flat = flat;
            }

            public Base Tile { get; }

            /// <summary>The colour over the tile (sRGB).</summary>
            public Color Tint { get; }

            /// <summary>The colour without a tile (a stripped build).</summary>
            public Color Flat { get; }
        }

        private sealed class Entry
        {
            public string Key;
            public Paint Paint;
            public Material Material;
            public Texture2D Own; // the player's or the world's tile, when there is one
        }

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static Texture2D _plating, _palePlating;
        private static bool _platingAsked;
        private static Shader _shader;
        private static bool _subscribed;

        /// <summary>The shared material of a surface of a look (<see cref="EnemyTextureKeys.Looks"/>).</summary>
        public static Material MaterialFor(string look, string surface)
        {
            if (!_subscribed)
            {
                _subscribed = true;
                GameTextures.Changed += OnTexturesChanged;
            }

            string key = EnemyTextureKeys.KeyOf(look, surface);
            if (Entries.TryGetValue(key, out var entry) && entry.Material != null)
            {
                return entry.Material;
            }

            if (_shader == null)
            {
                _shader = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color"); // always in the build
            }

            entry = new Entry { Key = key, Paint = PaintOf(look, surface), Material = WorldEntities.WithFill(new Material(_shader) { name = key }) };
            Entries[key] = entry;
            Apply(entry);
            return entry.Material;
        }

        /// <summary>The tile the texture editor starts from: the surface as it looks without a texture of its own. Null for a key
        /// that is none of these (the shared plating has a tile in the build).</summary>
        public static byte[] StartTile(string key)
        {
            if (!EnemyTextureKeys.TryParse(key, out string look, out string surface))
            {
                return null;
            }

            var paint = PaintOf(look, surface);
            byte[] tile = BaseBytes(paint.Tile);
            var color = MaterialColor(paint, tile != null);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                color = color.linear; // a material's colour reaches the shader turned linear by the engine
            }

            return TileTint.Multiply(tile, color.r, color.g, color.b);
        }

        /// <summary>Whether a surface is the shared plating under a tint and nothing else right now — what an edit of
        /// <see cref="EnemyTextureKeys.AllPlating"/> shows on.</summary>
        public static bool WearsPlating(string look, string surface)
            => PaintOf(look, surface).Tile == Base.Plating && GameTextures.TileBytes(EnemyTextureKeys.KeyOf(look, surface)) == null;

        /// <summary>The colours of every look: the plain machines in the grey plating (the tile carries its brightness, so the
        /// tint stays near one, #1338), the variants in theirs (#4373–#4376, #4447–#4449).</summary>
        private static Paint PaintOf(string look, string surface)
        {
            if (surface == EnemyTextureKeys.Stripe)
            {
                return Plain(new Color(0.80f, 0.10f, 0.08f));
            }

            if (surface == EnemyTextureKeys.Tank)
            {
                return Plain(new Color(0.74f, 0.56f, 0.3f)); // brass
            }

            switch (look)
            {
                case EnemyCatalog.GuardianJetpack: // a light turquoise
                    return Variant(surface, new Color(0.14f, 0.62f, 0.62f), new Color(0.05f, 0.28f, 0.30f), new Color(0.56f, 0.90f, 0.86f));
                case EnemyCatalog.CoreGuard: // near-black and gold
                    return Variant(surface, new Color(0.22f, 0.22f, 0.26f), new Color(0.12f, 0.12f, 0.15f), new Color(0.95f, 0.72f, 0.20f));
                case EnemyCatalog.TrainingGuardian: // white
                    return Variant(surface, new Color(1f, 1f, 1f), new Color(0.62f, 0.64f, 0.68f), new Color(0.80f, 0.82f, 0.86f));
                case EnemyCatalog.ScanDroneCommander: // darker than a scan drone
                    return Variant(surface, new Color(0.30f, 0.31f, 0.34f), new Color(0.15f, 0.15f, 0.17f), new Color(0.52f, 0.54f, 0.58f));
                default:
                    return surface == EnemyTextureKeys.Plates ? new Paint(Base.Plating, new Color(0.95f, 0.95f, 0.97f), new Color(0.40f, 0.41f, 0.44f))
                        : surface == EnemyTextureKeys.Joints ? new Paint(Base.Plating, new Color(0.55f, 0.55f, 0.58f), new Color(0.22f, 0.22f, 0.25f))
                        : Plain(new Color(0.52f, 0.54f, 0.58f)); // plain metal: limbs, antennae, feet
            }
        }

        private static Paint Plain(Color c) => new Paint(Base.Flat, c, c);

        private static Paint Variant(string surface, Color plates, Color joints, Color trim)
            => surface == EnemyTextureKeys.Trim ? Plain(trim)
                : surface == EnemyTextureKeys.Joints ? new Paint(Base.PalePlating, joints, joints)
                : new Paint(Base.PalePlating, plates, plates);

        private static Color MaterialColor(Paint paint, bool tiled) => ShaderColor.Srgb(tiled ? paint.Tint : paint.Flat);

        private static void Apply(Entry entry)
        {
            if (entry.Own != null)
            {
                EditorSceneKit.Discard(entry.Own);
            }

            entry.Own = GameTextures.LoadTileTexture(entry.Key, TextureWrapMode.Repeat); // frame 0: only block shaders play a strip
            if (entry.Own != null)
            {
                entry.Material.mainTexture = entry.Own;
                entry.Material.color = Color.white;
                return;
            }

            LoadPlating();
            var tile = entry.Paint.Tile == Base.Plating ? _plating : entry.Paint.Tile == Base.PalePlating ? _palePlating : null;
            entry.Material.mainTexture = tile;
            entry.Material.color = MaterialColor(entry.Paint, tile != null);
        }

        private static byte[] BaseBytes(Base tile)
        {
            byte[] raw = tile == Base.Flat ? null : GameTextures.TileBytes(EnemyTextureKeys.AllPlating);
            return raw == null || raw.Length != CoatBake.TileBytes ? null : tile == Base.PalePlating ? CoatBake.Normalize(raw) : raw;
        }

        private static void LoadPlating()
        {
            if (_platingAsked)
            {
                return;
            }

            _platingAsked = true;
            _plating = Tile("GuardianPlating", BaseBytes(Base.Plating));
            _palePlating = Tile("GuardianPalePlating", BaseBytes(Base.PalePlating));
        }

        private static Texture2D Tile(string name, byte[] bytes)
        {
            if (bytes == null)
            {
                return null;
            }

            var tex = new Texture2D(TextureTiles.Size, TextureTiles.Size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
            };
            tex.LoadRawTextureData(bytes);
            tex.Apply();
            return tex;
        }

        private static void OnTexturesChanged(IReadOnlyCollection<string> keys)
        {
            bool all = keys == null || keys.Count == 0;
            var changed = all ? null : new HashSet<string>(keys, StringComparer.Ordinal);
            if (all || changed.Contains(EnemyTextureKeys.AllPlating))
            {
                all = true; // every surface may stand on it
                if (_plating != null)
                {
                    EditorSceneKit.Discard(_plating);
                }

                if (_palePlating != null)
                {
                    EditorSceneKit.Discard(_palePlating);
                }

                _plating = _palePlating = null;
                _platingAsked = false;
            }

            foreach (var entry in Entries.Values)
            {
                if (entry.Material != null && (all || changed.Contains(entry.Key)))
                {
                    Apply(entry);
                }
            }
        }
    }
}

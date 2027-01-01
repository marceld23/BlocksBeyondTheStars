// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Textures;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How a texture is shown in the game — which decides the texture editor's 3-D preview.</summary>
    internal enum TexturePreviewKind
    {
        /// <summary>A cube with the tile on every side (most blocks; also the stand-in for non-block textures).</summary>
        Cube,

        /// <summary>A built-in form whose parts cut regions out of a PICTURE tile (bed, campfire, rug, pot, ladder).</summary>
        ShapedPicture,

        /// <summary>Crossed cards with an alpha cutout (plants, torch, lantern).</summary>
        Billboard,

        /// <summary>A Guardian machine of the ground, the surface painted on it (#4902).</summary>
        Enemy,
    }

    /// <summary>One texture the editor can open.</summary>
    internal sealed class TextureEntry
    {
        public string Key;
        public string Label;
        public string Group;
        public BlockDefinition Block; // null for non-block textures
        public TexturePreviewKind Preview;

        /// <summary>Icon mode (#1962): the entry is an ICON of the build (<c>Resources/icons/&lt;name&gt;.png</c>), not a
        /// tile — free alpha, one frame, saved into the pack's icon folder. Null for tiles.</summary>
        public string IconName;

        public bool IsIcon => IconName != null;
    }

    /// <summary>
    /// Everything the texture editor (#1955) can open, read from the RUNNING game — the block list of the loaded
    /// content and the texture resources of the build — never from a developer's folders, so the editor works on any
    /// install. Blocks are grouped by their category; the non-block tiles (creature hides, avatar fabrics, micro
    /// fauna, the robot and the asteroid) follow in groups of their own.
    /// </summary>
    internal static class TextureCatalog
    {
        public const string GroupCreatures = "tex_creatures";
        public const string GroupAvatar = "tex_avatar";
        public const string GroupMicrofauna = "tex_microfauna";
        public const string GroupOther = "tex_other";
        public const string GroupIcons = "tex_icons";
        public const string GroupProps = "tex_props";

        /// <summary>The face tiles of blocks (#2124): casings, lids and sides that are no block of their own
        /// (<c>face_*</c> keys, named by <c>faces[].tile</c> in data/blocks.json).</summary>
        public const string GroupFaces = "tex_faces";

        /// <summary>The materials of held tools, weapons and gadgets (#2836): <c>held_*</c> keys, one light tile per
        /// material that the game multiplies over each part's colour (<see cref="HeldTextures"/>).</summary>
        public const string GroupHeld = "tex_held";

        /// <summary>The plates of the Guardian's machines on the ground (#4902): <c>enemy_*</c> keys, one per machine and surface
        /// (<see cref="EnemyTextures"/>).</summary>
        public const string GroupEnemies = "tex_enemies";

        private static readonly string[] CategoryOrder = { "terrain", "ore", "building", "light", "door", "machine", "flora" };

        public static List<TextureEntry> Build(GameContent content, Func<string, string> localize)
        {
            var entries = new List<TextureEntry>();
            var blockKeys = new HashSet<string>(StringComparer.Ordinal);
            if (content != null)
            {
                foreach (var def in content.Blocks.Values)
                {
                    if (def.NumericId.Value == 0)
                    {
                        continue;
                    }

                    blockKeys.Add(def.Key);
                    string name = localize != null ? localize(def.NameKey) : def.Key;
                    entries.Add(new TextureEntry
                    {
                        Key = def.Key,
                        Label = string.IsNullOrEmpty(name) || name == def.NameKey ? def.Key : name,
                        Group = string.IsNullOrEmpty(def.Category) ? "building" : def.Category,
                        Block = def,
                        Preview = PreviewOf(def),
                    });
                }
            }

            // The non-block tiles: whatever the build bundles under Resources/textures that is not a block (and not
            // the extra animation frames of one).
            foreach (var asset in Resources.LoadAll<TextAsset>("textures"))
            {
                string key = asset.name;
                if (blockKeys.Contains(key) || key.EndsWith(GameTextures.AnimSuffix, StringComparison.Ordinal)
                    || HeldTextures.MaterialOfKey(key) != null || EnemyTextureKeys.IsKey(key)) // listed below, with or without a bundled tile
                {
                    continue;
                }

                // #2832: a flora look is another tile of a block — listed beside it, under its name: "Bush (3)".
                string lookOf = BlocksBeyondTheStars.Shared.World.FloraLooks.BaseKeyOf(key);
                if (lookOf != key && content?.GetBlock(lookOf) is { } lookBlock)
                {
                    string blockName = localize != null ? localize(lookBlock.NameKey) : lookBlock.Key;
                    if (string.IsNullOrEmpty(blockName) || blockName == lookBlock.NameKey)
                    {
                        blockName = lookBlock.Key;
                    }

                    entries.Add(new TextureEntry
                    {
                        Key = key,
                        Label = $"{blockName} ({key.Substring(lookOf.Length + BlocksBeyondTheStars.Shared.World.FloraLooks.Suffix.Length)})",
                        Group = string.IsNullOrEmpty(lookBlock.Category) ? "flora" : lookBlock.Category,
                        Preview = PreviewOf(lookBlock),
                    });
                    continue;
                }

                if (BiomeLookEntry(content, localize, key) is { } biomeLook)
                {
                    entries.Add(biomeLook); // #3289: "Rune Stone (Desert)", beside the rune stone
                    continue;
                }

                entries.Add(new TextureEntry
                {
                    Key = key,
                    Label = key.Replace('_', ' '),
                    Group = key.StartsWith("creature_", StringComparison.Ordinal) ? GroupCreatures
                        : key.StartsWith("face_", StringComparison.Ordinal) ? GroupFaces
                        : key.StartsWith("avatar_", StringComparison.Ordinal) ? GroupAvatar
                        : key.StartsWith("microfauna_", StringComparison.Ordinal) ? GroupMicrofauna
                        : GroupOther,
                    Preview = TexturePreviewKind.Cube,
                });
            }

            // Doors, machines and decor (#1956): parts the game builds from coloured primitives. The build ships no
            // tile for them — the editor starts from the part's colour.
            foreach (var part in PropTextures.All)
            {
                string label = localize != null ? localize(part.LabelKey) : part.Key;
                entries.Add(new TextureEntry
                {
                    Key = part.Key,
                    Label = string.IsNullOrEmpty(label) || label == part.LabelKey ? part.Key.Replace('_', ' ') : label,
                    Group = GroupProps,
                    Preview = TexturePreviewKind.Cube,
                });
            }

            // The materials of held models (#2836): listed whether or not the build ships their tile — without one the
            // parts keep their flat colours and the editor starts from a light grey (HeldTextures.BaseColor).
            foreach (string key in HeldTextures.Keys)
            {
                string labelKey = "ui.tex.held." + HeldTextures.MaterialOfKey(key);
                string label = localize != null ? localize(labelKey) : key;
                entries.Add(new TextureEntry
                {
                    Key = key,
                    Label = string.IsNullOrEmpty(label) || label == labelKey ? key.Replace('_', ' ') : label,
                    Group = GroupHeld,
                    Preview = TexturePreviewKind.Cube,
                });
            }

            foreach (string key in EnemyTextureKeys.All)
            {
                entries.Add(EnemyEntry(localize, key));
            }

            // Icon mode (#1962): the item icons of the build. They come in every size; the editor paints them on its
            // one canvas size (64×64), which is what a hotbar slot shows anyway.
            foreach (var icon in Resources.LoadAll<Texture2D>("icons"))
            {
                if (!icon.name.StartsWith("item_", StringComparison.Ordinal) || !TextureTiles.IsValidKey(icon.name))
                {
                    continue;
                }

                string itemKey = icon.name.Substring("item_".Length);
                string nameKey = content?.GetItem(itemKey)?.NameKey;
                string label = localize != null && !string.IsNullOrEmpty(nameKey) ? localize(nameKey) : null;
                entries.Add(new TextureEntry
                {
                    Key = icon.name,
                    IconName = icon.name,
                    Label = string.IsNullOrEmpty(label) || label == nameKey ? itemKey.Replace('_', ' ') : label,
                    Group = GroupIcons,
                    Preview = TexturePreviewKind.Billboard,
                });
            }

            entries.Sort((a, b) =>
            {
                int ga = Rank(a.Group), gb = Rank(b.Group);
                if (ga != gb)
                {
                    return ga.CompareTo(gb);
                }

                int g = string.CompareOrdinal(a.Group, b.Group);
                return g != 0 ? g : string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase);
            });
            return entries;
        }

        private static int Rank(string group)
        {
            int i = Array.IndexOf(CategoryOrder, group);
            if (i >= 0)
            {
                return i;
            }

            return group.StartsWith("tex_", StringComparison.Ordinal) ? CategoryOrder.Length + 1 : CategoryOrder.Length;
        }

        private static TexturePreviewKind PreviewOf(BlockDefinition def)
        {
            if (PropShapes.DefaultPlaceShape(def.Key) != 0)
            {
                return TexturePreviewKind.ShapedPicture;
            }

            if (def.Key is "torch" or "lantern"
                || (FloraCatalog.IsPlantKey(def.Key) && !FloraCatalog.IsSolid(def.Key)))
            {
                return TexturePreviewKind.Billboard;
            }

            return TexturePreviewKind.Cube;
        }

        /// <summary>#4902: a surface of a Guardian machine, under the machine's name: "Scan Drone – Plates". The plating all of them
        /// start from comes first in the list's own words.</summary>
        private static TextureEntry EnemyEntry(Func<string, string> localize, string key)
        {
            string Localized(string locKey, string fallback)
            {
                string text = localize != null ? localize(locKey) : null;
                return string.IsNullOrEmpty(text) || text == locKey ? fallback : text;
            }

            string label = EnemyTextureKeys.TryParse(key, out string look, out string surface)
                ? $"{Localized("enemy." + look + ".name", look.Replace('_', ' '))} – {Localized("ui.tex.enemy." + surface, surface)}"
                : Localized("ui.tex.enemy.all", key.Replace('_', ' '));
            return new TextureEntry { Key = key, Label = label, Group = GroupEnemies, Preview = TexturePreviewKind.Enemy };
        }

        /// <summary>#3289: a biome look (<c>rune_stone_desert</c>) is another tile of its block — listed beside it, under its
        /// name and the biome's: "Rune Stone (Desert)". Null for any other key.</summary>
        private static TextureEntry BiomeLookEntry(GameContent content, Func<string, string> localize, string key)
        {
            if (content == null || !BiomePalettes.TryParseLookKey(content, key, out var block, out int palette))
            {
                return null;
            }

            string Localized(string locKey, string fallback)
            {
                string text = localize != null ? localize(locKey) : null;
                return string.IsNullOrEmpty(text) || text == locKey ? fallback : text;
            }

            string paletteName = BiomePalettes.Names[palette];
            return new TextureEntry
            {
                Key = key,
                Label = $"{Localized(block.NameKey, block.Key)} ({Localized("ui.tex.biome." + paletteName, paletteName)})",
                Group = string.IsNullOrEmpty(block.Category) ? "building" : block.Category,
                Preview = PreviewOf(block),
            };
        }
    }
}

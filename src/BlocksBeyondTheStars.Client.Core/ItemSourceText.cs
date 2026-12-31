// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4845: the words for "where do I find this?" — the one line under a missing ingredient and the "Where to find it"
    /// lines of an item's page. The facts come from <see cref="OreSources"/>; this only picks and joins the texts.
    /// </summary>
    public static class ItemSourceText
    {
        /// <summary>How many worlds the line under an ingredient names.</summary>
        public const int IngredientWorlds = 3;

        /// <summary>How many it names when the ore also needs a better tool: that sentence takes the room.</summary>
        public const int IngredientWorldsWithTool = 2;

        /// <summary>How many worlds an item's page names.</summary>
        public const int PageWorlds = 6;

        /// <summary>How many other ways the line under an ingredient names; the item's page names them all.</summary>
        public const int IngredientWays = 3;

        /// <summary>From this tool tier on the lines say which tool breaks the ore; the starting tools break everything below.</summary>
        private const int TellToolFromTier = 2;

        /// <summary>The kinds of source a liquid is pumped from; its other ways (a trader) need no pump.</summary>
        private const SourceKinds PumpedFrom = SourceKinds.Water | SourceKinds.Digging | SourceKinds.Ruins;

        /// <summary>The other ways, the easiest for a beginner first: a short line names only the first ones.</summary>
        private static readonly (SourceKinds Kind, string Key)[] KindKeys =
        {
            (SourceKinds.DataCaches, "ui.where.data_caches"),
            (SourceKinds.ShipConsole, "ui.where.console"), // #4865: the player has it with them
            (SourceKinds.Digging, "ui.where.digging"),
            (SourceKinds.Water, "ui.where.water"),
            (SourceKinds.Plants, "ui.where.plants"),
            (SourceKinds.Animals, "ui.where.animals"),
            (SourceKinds.Hives, "ui.where.hives"),
            (SourceKinds.SpaceRocks, "ui.where.space_rocks"),
            (SourceKinds.Traders, "ui.where.traders"),
            (SourceKinds.Machines, "ui.where.machines"),
            (SourceKinds.Robbers, "ui.where.robbers"),
            (SourceKinds.Wrecks, "ui.where.wrecks"),
            (SourceKinds.Ruins, "ui.where.ruins"),
            (SourceKinds.Chests, "ui.where.chests"),
            (SourceKinds.Gifts, "ui.where.gifts"),
        };

        /// <summary>The line under an ingredient the player is short of: how deep to dig here, or which worlds to fly to, or
        /// the other ways. Empty for an item that is only made.</summary>
        /// <param name="here">The planet type the player stands on; null in space, aboard a station or when unknown.</param>
        /// <param name="generation">The world's terrain generation: some veins exist in newer worlds only.</param>
        public static string Line(GameContent content, string item, PlanetType? here, int generation, Func<string, string> text)
        {
            var source = content.Sources.Of(item);
            var worlds = WorldsOf(source, generation);
            var (kinds, plants) = PlantsOf(content, item, source, generation, text);
            if (SaveLacks(source, worlds, kinds))
            {
                return text("ui.where.older_save");
            }

            if (AtFeet(worlds, here) is { } spot)
            {
                // Where the ground under the player's feet has it, the other ways would only distract from digging — unless the
                // tool for it is still missing: then they are the way to get the first of it.
                string dig = Join(HereText(spot, text), ToolText(content, new[] { spot }, text));
                return NeedsTool(spot) ? Join(dig, OthersText(content, source, kinds, plants, true, IngredientWays, text)) : dig;
            }

            int most = worlds.Count > 0 && worlds.All(NeedsTool) ? IngredientWorldsWithTool : IngredientWorlds;
            string places = PlacesText(content, source, worlds, here, most, text);
            return Join(places, OthersText(content, source, kinds, plants, places.Length > 0, IngredientWays, text));
        }

        /// <summary>The lines of an item's page: here, the worlds, the other ways — each left out when it says nothing.</summary>
        public static List<string> Page(GameContent content, string item, PlanetType? here, int generation, Func<string, string> text)
        {
            var source = content.Sources.Of(item);
            var worlds = WorldsOf(source, generation);
            var (kinds, plants) = PlantsOf(content, item, source, generation, text);
            if (SaveLacks(source, worlds, kinds))
            {
                return new List<string> { text("ui.where.older_save") };
            }

            string places = PlacesText(content, source, worlds, here, PageWorlds, text);
            var spot = AtFeet(worlds, here);
            string atHand = spot is null ? string.Empty : Join(HereText(spot, text), ToolText(content, new[] { spot }, text));
            bool special = spot is not null && !worlds.Any(w => !OreSources.IsSpecial(w.Planet));
            string others = OthersText(content, source, kinds, plants, places.Length > 0, int.MaxValue, text);
            var lines = new List<string> { atHand, special ? string.Empty : places, others };
            lines.RemoveAll(l => l.Length == 0);
            return lines;
        }

        private static List<WorldSource> WorldsOf(ItemSource source, int generation)
            => source.Worlds.Where(w => w.MinGeneration <= generation).ToList();

        /// <summary>Only newer worlds have it, and nothing else gives it: searching this save is no use, and a player has to read
        /// that rather than nothing.</summary>
        private static bool SaveLacks(ItemSource source, List<WorldSource> worlds, SourceKinds kinds)
            => worlds.Count == 0 && source.Worlds.Count > 0 && kinds == SourceKinds.None;

        /// <summary>The kinds of source in this save, and the words for the plants among them: the plant's own name when exactly
        /// one wild plant gives the item ("Finger coral" — nobody gets salt from a tree), else "plants and trees". Where none of
        /// its plants grows yet, the plants are left out, unless that would leave nothing.</summary>
        private static (SourceKinds Kinds, string Plants) PlantsOf(GameContent content, string item, ItemSource source, int generation,
            Func<string, string> text)
        {
            string any = text("ui.where.plants");
            var growing = source.Plants.Where(p => (FloraCatalog.Find(p.Key)?.MinGeneration ?? 0) <= generation).ToList();
            if (source.Plants.Count > 0 && growing.Count == 0 && (source.Worlds.Count > 0 || source.Kinds != SourceKinds.Plants))
            {
                return (source.Kinds & ~SourceKinds.Plants, any);
            }

            if (growing.Count != 1 || FloraCatalog.Find(growing[0].Key) is not { Cultivated: false, Authored: false, Fruit: false })
            {
                return (source.Kinds, any); // a tree, a crop or a fruit under a crown: its block is named like the item
            }

            string name = text(growing[0].NameKey);
            return (source.Kinds, content.GetItem(item) is { } def && text(def.NameKey) == name ? any : name);
        }

        private static WorldSource? AtFeet(List<WorldSource> worlds, PlanetType? here)
            => here is null ? null : worlds.Find(w => w.Planet.Key == here.Key);

        private static bool NeedsTool(WorldSource world) => NeedsTool(world.Block);

        private static bool NeedsTool(BlockDefinition block) => MiningRules.IsPumpable(block) || block.MinToolTier >= TellToolFromTier;

        private static string HereText(WorldSource spot, Func<string, string> text)
            => spot.FromDepth <= 0 ? text("ui.where.here_surface") : text("ui.where.here").Replace("{depth}", spot.FromDepth.ToString());

        /// <summary>"You need: Drill." when the starting tools break the item's block on none of <paramref name="worlds"/>.</summary>
        private static string ToolText(GameContent content, IReadOnlyCollection<WorldSource> worlds, Func<string, string> text)
            => ToolText(content, worlds.OrderBy(NeedsTool).ThenBy(w => w.Block.MinToolTier).First().Block, text);

        private static string ToolText(GameContent content, BlockDefinition block, Func<string, string> text)
            => NeedsTool(block) && MiningRules.FirstToolFor(content, block) is { } tool
                ? text("ui.where.needs_tool").Replace("{tool}", text(tool.NameKey))
                : string.Empty;

        /// <summary>"No veins on this world. Found on: Metallic Asteroid (from 4), … and 9 more. You need: Drill." Special worlds
        /// are never named; an item only they have says just that.</summary>
        private static string PlacesText(GameContent content, ItemSource source, List<WorldSource> worlds, PlanetType? here, int most,
            Func<string, string> text)
        {
            var named = worlds.Where(w => !OreSources.IsSpecial(w.Planet)).ToList();
            if (named.Count == 0)
            {
                bool hidden = worlds.Count > 0 && (source.Kinds & SourceKinds.Digging) == 0;
                return hidden ? Join(text("ui.where.special"), ToolText(content, worlds, text)) : string.Empty;
            }

            string places = Listed(named.Select(w => w.FromDepth <= 0
                ? text(w.Planet.NameKey)
                : text("ui.where.world_depth").Replace("{name}", text(w.Planet.NameKey)).Replace("{depth}", w.FromDepth.ToString())).ToList(), most, text);
            string found = Join(text("ui.where.found_on").Replace("{places}", places), ToolText(content, named, text));
            return source.FromVein && here is { Void: false } && AtFeet(worlds, here) is null
                ? Join(text("ui.where.no_veins_here"), found)
                : found;
        }

        /// <summary>"Comes from: lakes and seas. You need: Fluid Pump. Also: traders." — for all but liquids just the ways.</summary>
        private static string OthersText(GameContent content, ItemSource source, SourceKinds kinds, string plants, bool also, int most,
            Func<string, string> text)
        {
            var pumped = source.Liquid is null ? SourceKinds.None : kinds & PumpedFrom;
            if (pumped == SourceKinds.None)
            {
                return WaysText(kinds, plants, also, most, text);
            }

            string first = Join(WaysText(pumped, plants, also, most, text), ToolText(content, source.Liquid!, text));
            return Join(first, WaysText(kinds & ~pumped, plants, true, most, text));
        }

        private static string WaysText(SourceKinds kinds, string plants, bool also, int most, Func<string, string> text)
        {
            var ways = KindKeys.Where(k => (kinds & k.Kind) != 0)
                .Select(k => k.Kind == SourceKinds.Plants ? plants : text(k.Key)).ToList();
            return ways.Count == 0
                ? string.Empty
                : text(also ? "ui.where.also" : "ui.where.ways").Replace("{ways}", Listed(ways, most, text));
        }

        /// <summary>"A, B, C and 4 more".</summary>
        private static string Listed(List<string> names, int most, Func<string, string> text)
        {
            string list = string.Join(", ", names.Take(most));
            return names.Count <= most
                ? list
                : text("ui.where.more").Replace("{places}", list).Replace("{n}", (names.Count - most).ToString());
        }

        private static string Join(string first, string second)
            => first.Length == 0 ? second : second.Length == 0 ? first : first + " " + second;
    }
}

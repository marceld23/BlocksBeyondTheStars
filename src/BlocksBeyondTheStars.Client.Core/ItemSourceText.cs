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

        /// <summary>How many worlds an item's page names.</summary>
        public const int PageWorlds = 6;

        private static readonly (SourceKinds Kind, string Key)[] KindKeys =
        {
            (SourceKinds.Digging, "ui.where.digging"),
            (SourceKinds.Water, "ui.where.water"),
            (SourceKinds.Plants, "ui.where.plants"),
            (SourceKinds.Animals, "ui.where.animals"),
            (SourceKinds.Hives, "ui.where.hives"),
            (SourceKinds.Machines, "ui.where.machines"),
            (SourceKinds.Robbers, "ui.where.robbers"),
            (SourceKinds.Ruins, "ui.where.ruins"),
            (SourceKinds.Wrecks, "ui.where.wrecks"),
            (SourceKinds.Chests, "ui.where.chests"),
            (SourceKinds.Traders, "ui.where.traders"),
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
            string places = HereText(worlds, here, text) ?? PlacesText(source, worlds, here, IngredientWorlds, text);
            string others = OthersText(source, places.Length > 0, text);
            // Where the ground under the player's feet has it, the other ways would only distract from digging.
            return places.Length > 0 && StandsOn(worlds, here) ? places : Join(places, others);
        }

        /// <summary>The lines of an item's page: here, the worlds, the other ways — each left out when it says nothing.</summary>
        public static List<string> Page(GameContent content, string item, PlanetType? here, int generation, Func<string, string> text)
        {
            var source = content.Sources.Of(item);
            var worlds = WorldsOf(source, generation);
            string places = PlacesText(source, worlds, here, PageWorlds, text);
            string atHand = HereText(worlds, here, text) ?? string.Empty;
            bool special = atHand.Length > 0 && !worlds.Any(w => !OreSources.IsSpecial(w.Planet));
            var lines = new List<string> { atHand, special ? string.Empty : places, OthersText(source, places.Length > 0, text) };
            lines.RemoveAll(l => l.Length == 0);
            return lines;
        }

        private static List<WorldSource> WorldsOf(ItemSource source, int generation)
            => source.Worlds.Where(w => w.MinGeneration <= generation).ToList();

        private static bool StandsOn(List<WorldSource> worlds, PlanetType? here)
            => here is not null && worlds.Exists(w => w.Planet.Key == here.Key);

        private static string? HereText(List<WorldSource> worlds, PlanetType? here, Func<string, string> text)
        {
            if (!StandsOn(worlds, here))
            {
                return null;
            }

            int depth = worlds.First(w => w.Planet.Key == here!.Key).FromDepth;
            return depth <= 0 ? text("ui.where.here_surface") : text("ui.where.here").Replace("{depth}", depth.ToString());
        }

        /// <summary>"No veins on this world. Found on: Metallic Asteroid (from 4), … and 9 more". Special worlds are never
        /// named; an item only they have says just that.</summary>
        private static string PlacesText(ItemSource source, List<WorldSource> worlds, PlanetType? here, int most, Func<string, string> text)
        {
            var named = worlds.Where(w => !OreSources.IsSpecial(w.Planet)).ToList();
            if (named.Count == 0)
            {
                bool hidden = worlds.Count > 0 && (source.Kinds & SourceKinds.Digging) == 0;
                return hidden ? text("ui.where.special") : string.Empty;
            }

            string places = string.Join(", ", named.Take(most).Select(w => w.FromDepth <= 0
                ? text(w.Planet.NameKey)
                : text("ui.where.world_depth").Replace("{name}", text(w.Planet.NameKey)).Replace("{depth}", w.FromDepth.ToString())));
            if (named.Count > most)
            {
                places = text("ui.where.more").Replace("{places}", places).Replace("{n}", (named.Count - most).ToString());
            }

            string found = text("ui.where.found_on").Replace("{places}", places);
            return source.FromVein && here is { Void: false } && !StandsOn(worlds, here)
                ? Join(text("ui.where.no_veins_here"), found)
                : found;
        }

        private static string OthersText(ItemSource source, bool also, Func<string, string> text)
        {
            var ways = KindKeys.Where(k => (source.Kinds & k.Kind) != 0).Select(k => text(k.Key)).ToList();
            return ways.Count == 0
                ? string.Empty
                : text(also ? "ui.where.also" : "ui.where.ways").Replace("{ways}", string.Join(", ", ways));
        }

        private static string Join(string first, string second)
            => first.Length == 0 ? second : second.Length == 0 ? first : first + " " + second;
    }
}

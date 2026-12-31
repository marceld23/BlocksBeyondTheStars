// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the menu shows a guided player (#4869), worked out without Unity: which card stands on which page and in which group
    /// (<see cref="Groups"/>), why something is "Later", and where the running step goes on. It only sorts — the page "All"
    /// shows everything as before, and nothing is locked.
    /// </summary>
    public static class GuidedMenu
    {
        /// <summary>The path pages, in sidebar order; "all" follows them.</summary>
        public static readonly IReadOnlyList<string> Pages = new[] { GuidedMenuPages.Now, GuidedMenuPages.Build, GuidedMenuPages.Later };

        /// <summary>The locale key of a path page's name. In the Blueprints tab nothing is built: what stands there instead is
        /// what the player has researched.</summary>
        public static string PageNameKey(MenuTab tab, string page) => page switch
        {
            GuidedMenuPages.Now => "ui.path.entry",
            GuidedMenuPages.Later => "ui.path.later",
            _ => tab == MenuTab.Tech ? "ui.path.known" : "ui.path.build",
        };

        /// <summary>Names the step the player works on, for <see cref="MenuChoices.OnStep"/>: it changes with the running step and
        /// when the path is switched. Empty for a free player.</summary>
        public static string StepKey(GuidedPathState? path)
        {
            if (path is not { Guided: true })
            {
                return string.Empty;
            }

            // A line without a step (the next goal, a chapter's lead) changes often and is no new step.
            return path.Orders.Length == 0 || path.Orders[0].StepId.Length == 0
                ? GuidedMenuPages.Prefix
                : GuidedMenuPages.Prefix + path.Orders[0].PackId + "/" + path.Orders[0].ChapterId + "/" + path.Orders[0].StepId;
        }

        /// <summary>The groups of one page, in order. Every card of the tab stands in exactly one group of one page.</summary>
        public static IReadOnlyList<PathGroup> Groups(MenuTab tab, string page, PathMenuInput input)
        {
            var sorter = new GuidedMenuSorter(tab, input);
            return page switch
            {
                GuidedMenuPages.Now => sorter.NowPage,
                GuidedMenuPages.Build => sorter.BuildPage,
                GuidedMenuPages.Later => sorter.LaterPage,
                _ => Array.Empty<PathGroup>(),
            };
        }

        /// <summary>Why a blueprint is still "Later"; null when none is needed, it is known, or it is on the player's path. Ask
        /// once for a whole list: the player's place on the path is worked out only then.</summary>
        public static Func<string?, PathReason?> Reasons(PathMenuInput input)
        {
            var path = new GuidedMenuPath(input);
            return blueprint => string.IsNullOrEmpty(blueprint) || path.Knows(blueprint!) || path.OnPath(blueprint!)
                ? null
                : path.LaterPlace(blueprint!).Reason;
        }

        /// <summary>Where the running steps go on: a missing blueprint is researched first, then the parts are made, then the
        /// module or the ship is built. Null when no running step asks for anything of the kind.</summary>
        public static PathPlace? NextPlace(PathMenuInput input)
        {
            var path = new GuidedMenuPath(input);
            foreach (var target in path.Orders.SelectMany(path.TargetsOf))
            {
                if (target.Research.Count > 0)
                {
                    return new PathPlace(MenuTab.Tech, PathCardKind.Blueprint, target.Research[0]);
                }

                if (target.OwnPlan.Parts.FirstOrDefault(p => p.Kind != PathPartKind.Target && p.Missing > 0) is { } part)
                {
                    return new PathPlace(MenuTab.Crafting, PathCardKind.Recipe, part.Key);
                }

                if (target.Card is { } card)
                {
                    return new PathPlace(TabOf(card.Kind), card.Kind, card.Key);
                }
            }

            return null;
        }

        /// <summary>Whether a blueprint may announce itself with the "enough knowledge" toast or as the "next" one. Without the
        /// path (or for a free player) every blueprint may; on it only what the running steps need and the section's gear.</summary>
        public static bool Announces(string blueprint, GuidedPathState? path, GameContent content)
            => Asks(blueprint, path, content) || Array.IndexOf(path!.Helpful, PathTargets.Research(blueprint)) >= 0;

        /// <summary>Whether a running step needs this blueprint. Only that lights the dot on the tab: the section's gear is a
        /// suggestion and does not ask. A free player's dot stands for every blueprint.</summary>
        public static bool Asks(string blueprint, GuidedPathState? path, GameContent content)
        {
            if (path is not { Guided: true })
            {
                return true;
            }

            var asked = new HashSet<string>(StringComparer.Ordinal);
            foreach (string word in path.Orders.SelectMany(o => o.Targets))
            {
                AddWithPrerequisites(BlueprintOf(word, content), content, asked);
            }

            return asked.Contains(blueprint);
        }

        /// <summary>The blueprint a target word cannot do without; null = none.</summary>
        internal static string? BlueprintOf(string word, GameContent content)
        {
            var (kind, key) = PathTargets.Parse(word);
            string? blueprint = kind switch
            {
                PathTargetKind.Research => key,
                PathTargetKind.Craft => content.GetRecipe(key)?.RequiredBlueprint,
                PathTargetKind.Item => MakerOf(key, content)?.RequiredBlueprint,
                PathTargetKind.Module => content.GetShipModule(key)?.RequiredBlueprint,
                PathTargetKind.Ship => content.GetShip(key)?.RequiredBlueprint,
                _ => null,
            };
            return string.IsNullOrEmpty(blueprint) ? null : blueprint;
        }

        /// <summary>The recipe that makes an item the player needs; null for one that is dug up or bought. Ore can be won back
        /// from other things too, but nobody researches the detoxifier for a piece of iron ore — the planner's rule for parts.</summary>
        internal static RecipeDefinition? MakerOf(string item, GameContent content)
            => content.CraftDepth(item) > 0 && !content.Sources.IsRaw(item) ? content.PathPlanner.RecipeFor(item) : null;

        private static MenuTab TabOf(PathCardKind kind) => kind switch
        {
            PathCardKind.Recipe => MenuTab.Crafting,
            PathCardKind.Blueprint => MenuTab.Tech,
            _ => MenuTab.Ship,
        };

        private static void AddWithPrerequisites(string? blueprint, GameContent content, HashSet<string> into)
        {
            if (blueprint != null && content.GetBlueprint(blueprint) is { } bp && into.Add(blueprint))
            {
                bp.Prerequisites.ForEach(p => AddWithPrerequisites(p, content, into));
            }
        }
    }
}

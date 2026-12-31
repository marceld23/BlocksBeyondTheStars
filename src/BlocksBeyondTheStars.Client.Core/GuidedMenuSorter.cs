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
    /// Deals the cards of one tab out to the path pages (#4869). Each group takes its cards from what is left, so a card stands
    /// in one place only and what nobody takes ends under "Build" or "Later": together the three pages are "All".
    /// </summary>
    internal sealed class GuidedMenuSorter
    {
        /// <summary>One card of the tab before it has a place.</summary>
        private sealed class Entry
        {
            public PathCardKind Kind;
            public string Key = string.Empty;

            /// <summary>The blueprint it needs; for a blueprint itself.</summary>
            public string? Blueprint;

            public string? Category;

            /// <summary>The player has it, or something better made from it: it is no suggestion any more.</summary>
            public bool Owned;

            /// <summary>No suggestion either: a factory's bulk recipe (its twin from the workshop is), and a module the ship has no
            /// use for.</summary>
            public bool Suggested = true;
        }

        private readonly PathMenuInput _input;
        private readonly GuidedMenuPath _path;
        private readonly MenuTab _tab;
        private readonly List<Entry> _left;

        public GuidedMenuSorter(MenuTab tab, PathMenuInput input)
        {
            _tab = tab;
            _input = input;
            _path = new GuidedMenuPath(input);
            _left = (tab switch
            {
                MenuTab.Crafting => Recipes(),
                MenuTab.Tech => Blueprints(),
                _ => Modules().Concat(Ships()),
            }).ToList();

            NowPage = Now();
            BuildPage = Build();
            LaterPage = Later();
        }

        public IReadOnlyList<PathGroup> NowPage { get; }

        public IReadOnlyList<PathGroup> BuildPage { get; }

        public IReadOnlyList<PathGroup> LaterPage { get; }

        // --- the cards of a tab ---

        private IEnumerable<Entry> Recipes()
        {
            var content = _input.Content;
            return content.Recipes.Values
                .Where(r => r.Outputs.Count > 0 && (string.IsNullOrEmpty(r.RequiredBlueprint)
                    || content.GetBlueprint(r.RequiredBlueprint!) is not { } bp || _input.Shown(bp)))
                .Select(r => new Entry
                {
                    Kind = PathCardKind.Recipe,
                    Key = r.Key,
                    Blueprint = r.RequiredBlueprint,
                    Category = content.Categories.OfItem(r.Outputs[0].Item).FirstOrDefault(),
                    Owned = HasOrOutgrew(r.Outputs[0].Item, new HashSet<string>(StringComparer.Ordinal)),
                    Suggested = r.Station != CraftingStation.Factory,
                });
        }

        private IEnumerable<Entry> Blueprints() => _input.Content.Blueprints.Values.Where(_input.Shown).Select(b => new Entry
        {
            Kind = PathCardKind.Blueprint,
            Key = b.Key,
            Blueprint = b.Key,
            Category = _input.Content.Categories.OfBlueprint(b.Key).FirstOrDefault(),
            Owned = _path.Knows(b.Key),
        });

        /// <summary>As in the Ship tab: no hull essentials, and a built-in module only on the ship that carries it.</summary>
        private IEnumerable<Entry> Modules() => _input.Content.ShipModules.Values
            .Where(m => !m.Mandatory && (!m.BuiltIn || _input.FittedModules.Contains(m.Key)))
            .Select(m => new Entry
            {
                Kind = PathCardKind.Module,
                Key = m.Key,
                Blueprint = m.RequiredBlueprint,
                Category = _input.Content.Categories.OfModule(m.Key).FirstOrDefault(c => c != "ship"), // "ship" is every module's
                Owned = _input.FittedModules.Contains(m.Key),
                Suggested = CraftGate.NoUse(m, _input.Content, _input.FittedModules, _input.NoBoost) == null,
            });

        private IEnumerable<Entry> Ships() => _input.Content.Ships.Values.Where(s => !string.IsNullOrEmpty(s.RequiredBlueprint)).Select(s => new Entry
        {
            Kind = PathCardKind.Ship,
            Key = s.Key,
            Blueprint = s.RequiredBlueprint,
            Category = _input.Content.Categories.OfShip(s.Key).FirstOrDefault(),
            Owned = _input.OwnedShips.Contains(s.Key),
        });

        /// <summary>Whether the player has the item, or a piece for the same suit slot that was made from it: with oxygen tank II
        /// on the back nobody needs tank I any more.</summary>
        private bool HasOrOutgrew(string item, HashSet<string> seen)
        {
            if (!seen.Add(item))
            {
                return false;
            }

            if (CraftGate.Owned(item, _input.Counting) > 0)
            {
                return true;
            }

            string? slot = _input.Content.GetItem(item)?.EquipSlot;
            return !string.IsNullOrEmpty(slot) && _input.Content.Recipes.Values.Any(r => r.Inputs.Exists(i => i.Item == item)
                && r.Outputs.Exists(o => _input.Content.GetItem(o.Item)?.EquipSlot == slot && HasOrOutgrew(o.Item, seen)));
        }

        // --- "My path" ---

        private List<PathGroup> Now()
        {
            var groups = new List<PathGroup>();
            var works = _path.Orders.Select(o => (order: o, targets: _path.TargetsOf(o).ToList()))
                .Select(o => (o.order, o.targets, plan: PlanHere(o.targets))).ToList();
            foreach (var (order, targets, plan) in works)
            {
                var group = new PathGroup(PathGroupKind.Now, "now" + groups.Count, groups.Count == 0 ? "ui.path.now" : "ui.path.for",
                    CardsFor(targets, plan))
                {
                    Order = order,
                    OpenByDefault = true,
                    Collect = plan.Materials.Where(p => p.Missing > 0).ToList(),
                    Stations = StationsFor(plan),
                };

                // The step on the objective line always shows, even when it asks for nothing here.
                if (groups.Count == 0 || group.Cards.Count + group.Collect.Count + group.Stations.Count > 0)
                {
                    groups.Add(group);
                }
            }

            bool busy = groups.Exists(g => g.Cards.Count > 0);
            Add(groups, PathGroupKind.Enough, "enough", "ui.path.enough", works.SelectMany(w => PartsOf(w.plan, p => p.Missing <= 0)).ToList());
            string helpful = _input.State.Section == TrainingSection ? "ui.path.helpful_now" : "ui.path.helpful";
            Add(groups, PathGroupKind.Helpful, "helpful", helpful, Suggest(_path.Helpful), open: !busy);
            foreach (var theme in _path.OpenThemes)
            {
                Add(groups, PathGroupKind.Theme, "theme:" + theme.Id, GuidedMenuPath.ThemeNameKey(theme), Suggest(theme.Blueprints));
            }

            Add(groups, PathGroupKind.Earlier, "earlier", "ui.path.earlier", Suggest(_path.Earlier));
            return groups;
        }

        private string TrainingSection => _input.Content.GuidedPath.Sections.Count > 0 ? _input.Content.GuidedPath.Sections[0].Id : string.Empty;

        private static void Add(List<PathGroup> groups, PathGroupKind kind, string key, string titleKey, IReadOnlyList<PathCard> cards, bool open = false)
        {
            if (cards.Count > 0)
            {
                groups.Add(new PathGroup(kind, key, titleKey, cards) { OpenByDefault = open });
            }
        }

        /// <summary>What a step's targets take together, as far as this tab has the cards for it.</summary>
        private GuidedPlan PlanHere(List<PathTargetWork> targets) => _tab switch
        {
            MenuTab.Tech => _path.PlanOf(targets.SelectMany(t => t.Research), Array.Empty<PathTargetWork>()),
            MenuTab.Crafting => _path.PlanOf(targets.SelectMany(t => t.Research), targets),
            _ => _path.PlanOf(Array.Empty<string>(), targets.Where(t => t.Card?.Kind is PathCardKind.Module or PathCardKind.Ship)),
        };

        /// <summary>The step's targets, then what is missing for them, as far as this tab has the cards.</summary>
        private List<PathCard> CardsFor(List<PathTargetWork> targets, GuidedPlan plan)
        {
            if (_tab == MenuTab.Tech)
            {
                return targets.SelectMany(t => t.Research.Where(b => Take(PathCardKind.Blueprint, b))
                    .Select(b => new PathCard(PathCardKind.Blueprint, b, isTarget: b == t.AskedBlueprint))).ToList();
            }

            var cards = targets.Select(t => t.Card).OfType<PathCard>().Where(c => Take(c.Kind, c.Key)).ToList();
            cards.AddRange(PartsOf(plan, p => p.Missing > 0));
            return cards;
        }

        private List<PathCard> PartsOf(GuidedPlan plan, Func<PathPart, bool> which)
            => _tab != MenuTab.Crafting
                ? new List<PathCard>()
                : plan.Parts.Where(p => p.Kind != PathPartKind.Target && which(p) && Take(PathCardKind.Recipe, p.Key))
                    .Select(p => new PathCard(PathCardKind.Recipe, p.Key, p.Need, p.Have)).ToList();

        private IReadOnlyList<CraftingStation> StationsFor(GuidedPlan plan)
            => _tab != MenuTab.Crafting || _input.Gate.Creative
                ? Array.Empty<CraftingStation>()
                : plan.Stations.Where(s => s is not (CraftingStation.Factory or CraftingStation.Market) && !_input.Gate.StationAvailable(s)).ToList();

        /// <summary>The cards behind some blueprints that the player does not have yet, in the blueprints' order.</summary>
        private List<PathCard> Suggest(IReadOnlyList<string> blueprints)
            => blueprints.SelectMany(b => TakeAll(e => e.Suggested && !e.Owned && e.Blueprint == b))
                .Select(e => CardOf(e, _path.Knows(e.Blueprint!) ? null : _path.JustKnowledge(e.Blueprint!))).ToList();

        // --- "Build" and "Later" ---

        private List<PathGroup> Build()
            => TakeAll(e => string.IsNullOrEmpty(e.Blueprint) || _path.Knows(e.Blueprint!) || (e.Kind == PathCardKind.Module && e.Owned))
                .GroupBy(e => _input.Content.Categories.Find(e.Category)?.Key ?? string.Empty)
                .OrderBy(g => _input.Content.Categories.OrderOf(g.Key))
                .Select(g => new PathGroup(PathGroupKind.Category, "build:" + g.Key,
                    _input.Content.Categories.Find(g.Key)?.NameKey ?? "ui.path.other", g.Select(e => CardOf(e, null)).ToList()))
                .ToList();

        private List<PathGroup> Later()
        {
            var groups = TakeAll(_ => true).Select(e => (entry: e, place: _path.LaterPlace(e.Blueprint!)))
                .GroupBy(e => e.place.Id)
                .OrderBy(g => _path.OrderOfPlace(g.Key))
                .Select(g => LaterGroup(g.Key, g.First().place.Reason, g.Select(e => CardOf(e.entry, e.place.Reason)).ToList()))
                .ToList();
            if (groups.Count > 0)
            {
                groups[0].OpenByDefault = true;
            }

            return groups;
        }

        private static PathGroup LaterGroup(string place, PathReason reason, List<PathCard> cards)
        {
            string title = place.Length == 0 ? "ui.path.any_time" : reason.NameKey.Length > 0 ? reason.NameKey : "ui.path.chapter";
            return new PathGroup(PathGroupKind.Later, "later:" + place, title, cards) { Chapter = reason.Chapter };
        }

        // --- taking cards ---

        private static PathCard CardOf(Entry e, PathReason? reason) => new PathCard(e.Kind, e.Key, reason: reason);

        private bool Take(PathCardKind kind, string key) => _left.RemoveAll(e => e.Kind == kind && e.Key == key) > 0;

        private List<Entry> TakeAll(Predicate<Entry> which)
        {
            var taken = _left.FindAll(which);
            _left.RemoveAll(which);
            return taken;
        }
    }
}

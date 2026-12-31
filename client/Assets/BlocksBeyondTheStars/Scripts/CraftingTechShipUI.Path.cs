// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The pages of <see cref="CraftingTechShipUI"/> in the Crafting, Blueprints and Ship tabs: what the player picked last
    /// stays for the session (#4862), and a guided player (#4869) finds "My path", "Build" and "Later" in front of "All". Which
    /// card stands where is <see cref="GuidedMenu"/>'s work; this part draws it.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        private readonly MenuChoices _choices = new MenuChoices();

        private static readonly Color PathDim = new Color(0.6f, 0.6f, 0.7f);
        private static readonly Color PathAmber = new Color(1f, 0.8f, 0.4f);

        /// <summary>The player's path while it is on; null for a free player and in free building, where nothing is missing.</summary>
        private GuidedPathState ActivePath => Game?.GuidedPath is { Guided: true } path && !FreeCrafting() ? path : null;

        private static bool IsProduction(Mode mode) => mode == Mode.Crafting || mode == Mode.Tech || mode == Mode.Ship;

        private MenuTab PathTab => _mode == Mode.Crafting ? MenuTab.Crafting : _mode == Mode.Tech ? MenuTab.Tech : MenuTab.Ship;

        /// <summary>Whether the list lists everything the tab has, or is one of the path pages — with a search typed those look
        /// through everything too.</summary>
        private bool ListsAll => _category == "all" || GuidedMenuPages.IsPathPage(_category);

        private bool ShowsPathPage => GuidedMenuPages.IsPathPage(_category) && string.IsNullOrEmpty(_search);

        /// <summary>The filter has nothing to do on "My path" (short, and what is missing is the point) and on "Researched".</summary>
        private bool FilterOffered => _category != GuidedMenuPages.Now && !(_mode == Mode.Tech && _category == GuidedMenuPages.Build);

        private bool FilterOn => _craftableOnly && FilterOffered;

        // --- the session's choices (#4862) ---

        /// <summary>The page a tab opens on.</summary>
        private string StartPage(Mode mode)
        {
            if (!IsProduction(mode))
            {
                return mode == Mode.Inventory ? "personal" : "all";
            }

            _choices.OnStep(GuidedMenu.StepKey(ActivePath));
            string page = _choices.Start(mode.ToString(), ActivePath != null ? GuidedMenuPages.Now : "all");
            return ActivePath == null && GuidedMenuPages.IsPathPage(page) ? "all" : page;
        }

        private void KeepPage()
        {
            if (IsProduction(_mode))
            {
                _choices.Pick(_mode.ToString(), _category);
            }
        }

        /// <summary>A click on a sidebar entry. The sidebar is drawn again, so the highlight goes along (and the pad with it).</summary>
        private void PickPage(string key)
        {
            _category = key;
            _selected = string.Empty;
            if (IsProduction(_mode))
            {
                KeepPage();
                if (GuidedMenuPages.IsPathPage(key))
                {
                    _search = string.Empty;
                }

                BuildHeader(); // the filter is not on every page
            }

            RebuildSidebar(selectPicked: true);
            RebuildList();
            RebuildDetail();
        }

        private void ToggleFilter()
        {
            _craftableOnly = !_craftableOnly;
            _choices.SetFilter(_mode.ToString(), _craftableOnly);
            BuildHeader();
            RebuildList();
        }

        // --- the sidebar ---

        /// <summary>A guided player's sidebar is short: the categories come only once "All" or one of them is picked.</summary>
        private bool ListsCategories => ActivePath == null || !(GuidedMenuPages.IsPathPage(_category)
            || _category == "color" || _category == "shape" || _category == "market" || _category == "fleet" || _category == "paint");

        private IEnumerable<(string key, string label, string icon)> PathPageEntries()
        {
            if (ActivePath == null || !IsProduction(_mode))
            {
                yield break;
            }

            foreach (string page in GuidedMenu.Pages)
            {
                yield return (page, L(GuidedMenu.PageNameKey(PathTab, page)),
                    page == GuidedMenuPages.Now ? "cat_mission" : page == GuidedMenuPages.Build ? "cat_tools" : "cat_tech");
            }
        }

        /// <summary>What the refresh hash adds for the three tabs: the path as it last arrived, and the hidden blueprints that show.</summary>
        private int PathHash()
        {
            if (!IsProduction(_mode))
            {
                return 0;
            }

            if (ActivePath == null && GuidedMenuPages.IsPathPage(_category))
            {
                _category = "all"; // the path went off while its page was open
            }

            return (ActivePath?.GetHashCode() ?? 0) + (Game.Network?.ShownHiddenBlueprints.Count ?? 0) * 1741;
        }

        // --- a path page ---

        private PathMenuInput PathInput() => new PathMenuInput(ActivePath, Game.Content, Gate, BlueprintShown)
        {
            Hold = Game.PathCargo, // counted like the server: the hold on foot too
            FittedModules = Game.ShipCombat?.Modules ?? System.Array.Empty<string>(),
            NoBoost = ShipHasNoBoost,
            OwnedShips = Game.OwnedShips?.Select(s => s.Type).ToArray() ?? System.Array.Empty<string>(),
        };

        private float BuildPathPage(float y)
        {
            var input = PathInput();
            var groups = GuidedMenu.Groups(PathTab, _category, input);
            var now = groups.Where(g => g.Kind == PathGroupKind.Now).ToList();
            foreach (var group in now)
            {
                y = NowGroup(group, y);
            }

            if (_category == GuidedMenuPages.Now && now.All(g => g.Cards.Count == 0))
            {
                y = WayOn(input, y);
            }

            float top = y;
            foreach (var group in groups.Where(g => g.Kind != PathGroupKind.Now))
            {
                var cards = InListOrder(group, group.Cards.Where(c => !FilterOn || CanNow(c))).ToList();
                y = cards.Count > 0 ? FoldingGroup(group, cards, y) : y;
            }

            return y > top || _category == GuidedMenuPages.Now ? y : EmptyPageLine(y);
        }

        /// <summary>"My path" keeps the order of the work; elsewhere what can be made comes first, then A–Z.</summary>
        private IEnumerable<PathCard> InListOrder(PathGroup group, IEnumerable<PathCard> cards)
            => group.Kind is PathGroupKind.Category or PathGroupKind.Later
                ? cards.OrderBy(c => CanNow(c) ? 0 : 1).ThenBy(PathCardName, NameOrder)
                : cards;

        /// <summary>A running step: its line, the station that is out of reach, the target with what is missing, and what has to be
        /// found. In this order: without the station nothing below can be made.</summary>
        private float NowGroup(PathGroup group, float y)
        {
            string step = group.TitleKey == "ui.path.for" && HasLoc(group.Order.TitleKey) ? L(group.Order.TitleKey) : StepText(group.Order);
            UiKit.AddMeasuredText(_listContent, 4f, y, 760f, L(group.TitleKey).Replace("{step}", step), 20, UiKit.Cyan, out float height);
            y += height + 10f;
            foreach (var station in group.Stations)
            {
                y = StationLine(StationKeyOf(station), y);
            }

            foreach (var card in group.Cards)
            {
                y = PathCardRow(card, y);
            }

            if (group.Collect.Count > 0)
            {
                string list = string.Join(", ", group.Collect.Select(p => p.Missing + "× " + IngredientName(new ItemAmount(p.Item, p.Missing) { Group = p.Group })));
                UiKit.AddMeasuredText(_listContent, 8f, y, 756f, L("ui.path.collect").Replace("{list}", list), 18, UiKit.TextCol, out height);
                y += height + 12f;
            }

            return y + 8f;
        }

        /// <summary>The step's line as the HUD shows it.</summary>
        private string StepText(NetPathOrder order)
            => VegaObjectiveChip.Format(HudUi.ExpandKeyTokens(Game.Localizer, StoryText(order.TextKey)), string.Join(LineText.ArgSeparator.ToString(), order.TextArgs));

        private float StationLine(string station, float y)
        {
            UiKit.AddMeasuredText(_listContent, 8f, y, 756f, NeedStationText(station), 18, PathAmber, out float height);
            y += height + 6f;
            return CraftStationText.OffersStationBlock(station, AboardShipNow()) && RecipeForStationBlock(station) is { } block
                ? ListButton(L("ui.craft.where_craft"), y, () => JumpToRecipe(block.Key))
                : y;
        }

        /// <summary>The page is never empty: it says that nothing is to do here and leads to the tab where the step goes on.</summary>
        private float WayOn(PathMenuInput input, float y)
        {
            bool running = ActivePath.Orders.Length > 0;
            UiKit.AddMeasuredText(_listContent, 8f, y, 756f, L(running ? "ui.path.nothing_here" : "ui.path.no_order"), 18, UiKit.TextCol, out float height);
            y += height + 10f;
            var place = GuidedMenu.NextPlace(input);
            if (place != null && place.Tab != PathTab)
            {
                var card = new PathCard(place.Kind, place.Key);
                y = ListButton(L("ui.path.go_on").Replace("{name}", PathCardName(card)), y, () => OpenPathCard(place.Tab, card));
            }

            return y + 8f;
        }

        private float ListButton(string label, float y, System.Action onClick)
        {
            var b = UiKit.AddButton(_listContent, 8f, y, 480f, 46f, string.Empty, onClick);
            var t = UiKit.AddText(b.transform, 10f, 0f, 460f, 46f, label.EndsWith("→", System.StringComparison.Ordinal) ? label : label + "  →", 18, UiKit.TextCol,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.FitLabel(t, 11, 18);
            return y + 56f;
        }

        private void OpenPathCard(MenuTab tab, PathCard card)
        {
            switch (tab)
            {
                case MenuTab.Crafting: Menu?.OpenCrafting(); ShowMode(Mode.Crafting); break;
                case MenuTab.Tech: Menu?.OpenTech(); ShowMode(Mode.Tech); break;
                default: Menu?.OpenShip(); ShowMode(Mode.Ship); break;
            }

            JumpTo(GuidedMenuPages.Now, CardSelection(card));
        }

        /// <summary>A group with a heading to fold it: the many things a guided player does not need now are one click away.</summary>
        private float FoldingGroup(PathGroup group, List<PathCard> cards, float y)
        {
            string key = _mode + ":" + group.Key;
            bool open = _choices.IsOpen(key, group.OpenByDefault);
            string title = L(group.TitleKey).Replace("{n}", group.Chapter.ToString());
            var b = UiKit.AddButton(_listContent, 0f, y, 780f, 46f, string.Empty, () =>
            {
                _choices.Toggle(key, group.OpenByDefault);
                RebuildList();
            });
            var t = UiKit.AddText(b.transform, 16f, 0f, 748f, 46f, (open ? "▾  " : "▸  ") + title + "  (" + cards.Count + ")", 20, UiKit.Cyan,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(t, 13, 20);
            y += 54f;
            if (open)
            {
                foreach (var card in cards)
                {
                    y = PathCardRow(card, y);
                }

                y += 6f;
            }

            return y;
        }

        /// <summary>Why the page shows nothing: the filter took everything away, or there is nothing yet.</summary>
        private float EmptyPageLine(float y)
        {
            string key = !FilterOn ? "ui.path.empty" : _mode == Mode.Tech ? "ui.tech.researchable_now_none" : "ui.craft.craftable_now_none";
            UiKit.AddMeasuredText(_listContent, 8f, y + 8f, 756f, L(key), 18, UiKit.CyanDim, out float height);
            return y + height + 20f;
        }
    }
}

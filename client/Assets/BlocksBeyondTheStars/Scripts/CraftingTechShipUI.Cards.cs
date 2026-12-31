// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using UnityEngine;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The cards of the Crafting, Blueprints and Ship tabs of <see cref="CraftingTechShipUI"/>, one builder per kind for the
    /// lists and the path pages, and what a card says: ready, or the first thing really in the way (#4861,
    /// <see cref="CraftGate.BadgeOf(RecipeDefinition, in CraftGateInput)"/>).
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        private (string text, Color color) BadgeLook(CardBadge badge) => (L(CraftGate.BadgeKey(badge)), badge switch
        {
            CardBadge.Ready => UiKit.Ok,
            CardBadge.NeedBlueprint or CardBadge.BetterFitted or CardBadge.NoBoost => PathDim,
            CardBadge.NeedMaterials => new Color(1f, 0.5f, 0.5f),
            _ => PathAmber, // nothing is missing, the player only has to go somewhere or make room
        });

        private CardBadge BadgeOf(RecipeDefinition r) => CraftGate.BadgeOf(r, Gate);

        /// <summary>For a module that is not fitted (<see cref="ModuleFitted"/>).</summary>
        private CardBadge BadgeOf(ShipModuleDefinition m) => CraftGate.BadgeOf(m, Gate, ShipBuildOkNow(), Game.ShipCombat?.Modules, ShipHasNoBoost);

        private bool ShipHasNoBoost => Game.ShipCombat != null && Game.ShipCombat.NoBoost;

        private CardBadge BadgeOf(ShipDefinition s) => CraftGate.BadgeOf(s.RequiredBlueprint, s.CraftCost, Gate);

        private (string text, Color color) ModuleStatus(ShipModuleDefinition m)
            => ModuleFitted(m) ? (L("ui.ship.installed"), UiKit.Cyan) : BadgeLook(BadgeOf(m));

        // --- the four kinds of card; each returns the next y ---

        private float RecipeCard(RecipeDefinition r, (string text, Color color) status, float y)
        {
            string item = r.Outputs[0].Item;
            string title = RecipeTitle(r, item);
            // The factory twin names its terminal — two cards reading "Eisenplatte" with the same icon told a
            // player nothing about which one the ship's workshop makes.
            if (r.Station == CraftingStation.Factory)
            {
                title += " · " + L("ui.craft.station_factory");
            }

            return Card(title, IconFor(item), status, r.Key, item, y);
        }

        private float BlueprintCard(BlueprintDefinition bp, (string text, Color color) status, float y, float indent = 0f)
            => Card(L($"blueprint.{bp.Key}.name"), "cat_tech", status, bp.Key, bp.Key, y, indent);

        private float ModuleCard(ShipModuleDefinition m, (string text, Color color) status, float y)
            => Card(L($"module.{m.Key}.name"), "cat_modules", status, "mod:" + m.Key, m.Key, y);

        private float ShipTypeCard(ShipDefinition s, (string text, Color color) status, float y)
            => Card(L($"ship.{s.Key}.name"), "cat_buildship", status, "newship:" + s.Key, null, y);

        private float Card(string title, string icon, (string text, Color color) status, string selection, string contentKey, float y, float indent = 0f)
        {
            AddCard(y, title, icon, status.text, status.color, selection, () => { _selected = selection; RebuildDetail(); }, indent, contentKey);
            return y + 88f;
        }

        /// <summary>A blueprint's status, with the knowledge it takes against the player's (#1191), so nobody has to open the
        /// detail pane to see which ones their knowledge covers.</summary>
        private (string text, Color color) BlueprintStatus(BlueprintDefinition bp)
        {
            var (label, color) = TechStatus(bp);
            if (bp.KnowledgeCost > 0 && !Game.UnlockedBlueprints.Contains(bp.Key))
            {
                label += "  ·  " + L("ui.tech.card_knowledge").Replace("{have}", Game.Knowledge.ToString()).Replace("{need}", bp.KnowledgeCost.ToString());
            }

            return (label, color);
        }

        // --- the cards of the path pages (#4869) ---

        private float PathCardRow(PathCard card, float y) => card.Kind switch
        {
            PathCardKind.Recipe => RecipeCard(Game.Content.GetRecipe(card.Key), PathStatus(card, BadgeLook(BadgeOf(Game.Content.GetRecipe(card.Key)))), y),
            PathCardKind.Blueprint => BlueprintCard(Game.Content.GetBlueprint(card.Key), PathStatus(card, BlueprintStatus(Game.Content.GetBlueprint(card.Key))), y),
            PathCardKind.Module => ModuleCard(Game.Content.GetShipModule(card.Key), PathStatus(card, ModuleStatus(Game.Content.GetShipModule(card.Key))), y),
            _ => ShipTypeCard(Game.Content.GetShip(card.Key), PathStatus(card, BadgeLook(BadgeOf(Game.Content.GetShip(card.Key)))), y),
        };

        /// <summary>What a card on a path page says: a part "4/12" in front of its badge, a target asked for several times "×3",
        /// and what waits for a blueprint the way to it.</summary>
        private (string text, Color color) PathStatus(PathCard card, (string text, Color color) own)
        {
            if (card.Reason != null && _category == GuidedMenuPages.Later)
            {
                return WithReason(own, card.Reason);
            }

            string amount = card.IsTarget ? (card.Need > 1 ? "×" + card.Need : string.Empty) : card.Need > 0 ? card.Have + "/" + card.Need : string.Empty;
            string text = amount.Length > 0 ? amount + "  ·  " + own.text : own.text;
            return card.Reason != null && card.Kind != PathCardKind.Blueprint
                ? (text + "  ·  " + ReasonText(card.Reason), own.color)
                : (text, own.color);
        }

        /// <summary>With a search typed on a path page the list looks through everything; what is "Later" says why.</summary>
        private System.Func<string, PathReason> SearchReasons()
            => ActivePath != null && GuidedMenuPages.IsPathPage(_category) ? GuidedMenu.Reasons(PathInput()) : _ => null;

        private (string text, Color color) WithReason((string text, Color color) own, PathReason reason)
            => reason == null ? own : (ReasonText(reason), PathDim);

        /// <summary>"Comes in chapter 5  ·  Or research it: from 45 knowledge" — always with the way that is open today.</summary>
        private string ReasonText(PathReason reason)
        {
            string name = reason.NameKey.Length > 0 ? L(reason.NameKey) : string.Empty;
            string why = reason.Kind switch
            {
                PathReasonKind.ComesInChapter => L("ui.path.comes_in").Replace("{n}", reason.Chapter.ToString()),
                PathReasonKind.HelpsFromChapter => L("ui.path.helps_from").Replace("{n}", reason.Chapter.ToString()),
                PathReasonKind.ComesWith => L("ui.path.with").Replace("{name}", name),
                PathReasonKind.BelongsTo => L("ui.path.belongs").Replace("{name}", name),
                PathReasonKind.NeedsFirst => L("ui.path.needs_first").Replace("{name}", name),
                _ => string.Empty,
            };
            string research = L(why.Length > 0 ? "ui.path.or_research" : "ui.path.research_it").Replace("{n}", reason.Knowledge.ToString());
            return why.Length > 0 ? why + "  ·  " + research : research;
        }

        private bool CanNow(PathCard card) => card.Kind switch
        {
            PathCardKind.Recipe => BadgeOf(Game.Content.GetRecipe(card.Key)) == CardBadge.Ready,
            PathCardKind.Blueprint => ResearchableNow(Game.Content.GetBlueprint(card.Key)),
            PathCardKind.Module => ModuleFitted(Game.Content.GetShipModule(card.Key)) || BadgeOf(Game.Content.GetShipModule(card.Key)) == CardBadge.Ready,
            _ => BadgeOf(Game.Content.GetShip(card.Key)) == CardBadge.Ready,
        };

        private string PathCardName(PathCard card) => card.Kind switch
        {
            PathCardKind.Recipe => Game.Content.GetRecipe(card.Key) is { } r ? RecipeTitle(r, r.Outputs.First().Item) : card.Key,
            PathCardKind.Blueprint => L($"blueprint.{card.Key}.name"),
            PathCardKind.Module => ModuleName(card.Key),
            _ => L($"ship.{card.Key}.name"),
        };

        private static string CardSelection(PathCard card) => card.Kind switch
        {
            PathCardKind.Module => "mod:" + card.Key,
            PathCardKind.Ship => "newship:" + card.Key,
            _ => card.Key,
        };
    }
}

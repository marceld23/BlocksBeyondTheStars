// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One line of the pinned card: a name with "have / need". A name that is no amount (a blueprint to research
    /// first) has no numbers.</summary>
    public readonly struct PinLine
    {
        public PinLine(string labelKey, int have, int need)
        {
            LabelKey = labelKey;
            Have = have;
            Need = need;
        }

        public string LabelKey { get; }

        public int Have { get; }

        /// <summary>0 = a name without an amount.</summary>
        public int Need { get; }

        public bool Done => Need > 0 && Have >= Need;
    }

    /// <summary>What the pinned card on the HUD shows (<see cref="PinTargets.Resolve"/>), and its words.</summary>
    public sealed class PinCard
    {
        /// <summary>The player pinned it; false = the current target of the guided path.</summary>
        public bool Own { get; internal set; }

        /// <summary>What it is for; a target that needs a blueprint first is that blueprint.</summary>
        public PathTargetKind Kind { get; internal set; }

        /// <summary>The recipe, item, module, ship or blueprint.</summary>
        public string Key { get; internal set; } = string.Empty;

        public string NameKey { get; internal set; } = string.Empty;

        /// <summary>How many pieces of it.</summary>
        public int Count { get; internal set; } = 1;

        /// <summary>What has to be there, in making order. The player's own pin lists every ingredient; the path's card only what
        /// is still missing.</summary>
        public List<PinLine> Lines { get; } = new List<PinLine>();

        /// <summary>What has to be found or bought and is still missing (the path's card only).</summary>
        public List<PinLine> Collect { get; } = new List<PinLine>();

        /// <summary>Nothing is missing any more.</summary>
        public bool Ready { get; internal set; }

        /// <summary>#4908: the name of the station block the player has but is not near; empty = none is out of reach.</summary>
        public string FarStationKey { get; internal set; } = string.Empty;

        /// <summary>The station of <see cref="FarStationKey"/>, and whether the player is in their ship: a module may do there.</summary>
        internal string FarStation { get; set; } = string.Empty;

        internal bool FarFromAboard { get; set; }

        /// <summary>Everything is there, but part of it lies in the hold and the player is not aboard.</summary>
        public bool InTheHold { get; internal set; }

        public string Header(Localizer loc) => loc.Get(Own ? "ui.hud.pinned" : "ui.hud.path_parts");

        public string Title(Localizer loc)
        {
            string name = loc.Get(NameKey);
            name = Kind == PathTargetKind.Research ? loc.Get("ui.craft.blueprint") + ": " + name : name;
            return Count > 1 ? $"{name}  ×{Count}" : name;
        }

        /// <summary>The card's text. The count carries the meaning (3/5), <paramref name="okColour"/> (<c>#rrggbb</c>) only
        /// underlines it.</summary>
        public string Body(Localizer loc, string okColour)
        {
            var text = new StringBuilder(160);
            int shown = Lines.Count <= PinTargets.MaxLines || Own ? Lines.Count : PinTargets.MaxLines - 1;
            foreach (var line in Lines.Take(shown))
            {
                string words = Words(loc, line);
                NewLine(text).Append(line.Done ? $"<color={okColour}>{words}</color>" : words);
            }

            if (shown < Lines.Count)
            {
                NewLine(text).Append(More(loc, Lines.Count - shown));
            }

            if (Collect.Count > 0)
            {
                var names = Collect.Take(PinTargets.MaxCollect).Select(line => Words(loc, line)).ToList();
                if (Collect.Count > names.Count)
                {
                    names.Add(More(loc, Collect.Count - names.Count));
                }

                NewLine(text).Append(loc.Get("ui.hud.path_collect").Replace("{list}", string.Join(", ", names)));
            }

            if (Ready)
            {
                NewLine(text).Append(loc.Get(ReadyKey));
            }
            else if (Lines.Count == 0 && Collect.Count == 0 && FarStationKey.Length > 0)
            {
                NewLine(text).Append(CraftStationText.NeedStation(FarStation, loc.Get(FarStationKey), FarFromAboard, key => loc.Get(key)));
            }

            return text.ToString();
        }

        /// <summary>What there is to do once everything is there.</summary>
        public string ReadyKey => InTheHold ? "ui.cargo.not_aboard" : Kind switch
        {
            PathTargetKind.Research => "ui.hud.pin_ready_research",
            PathTargetKind.Module => "ui.hud.pin_ready_build",
            PathTargetKind.Ship => "ui.hud.pin_ready_ship",
            _ => "ui.hud.pinned_ready",
        };

        private static StringBuilder NewLine(StringBuilder text) => text.Length > 0 ? text.Append('\n') : text;

        private static string More(Localizer loc, int n) => loc.Get("ui.tech.and_more").Replace("{n}", n.ToString());

        private static string Words(Localizer loc, PinLine line)
            => line.Need > 0 ? $"{loc.Get(line.LabelKey)}  {line.Have}/{line.Need}" : loc.Get("ui.craft.blueprint") + ": " + loc.Get(line.LabelKey);
    }

    /// <summary>
    /// What stands on the pinned card (#4870). The player's own pin always wins. While they pinned nothing, a guided player sees
    /// the parts of what they are working on: the first target of the running steps, taken apart by the planner the server
    /// uses too (<see cref="GuidedPathPlanner"/>). A target behind a blueprint the player does not have yet is that blueprint
    /// first. A station they never had counts as a part (#4908). Counting is the crafting menu's (<see cref="CraftGate.Owned(ItemAmount, in CraftGateInput)"/>); only the path's
    /// card counts the ship's hold on foot as well, as the server does.
    /// </summary>
    public static class PinTargets
    {
        /// <summary>The most lines and the most materials the path's card names; "… and n more" stands for the rest.</summary>
        public const int MaxLines = 6;
        public const int MaxCollect = 6;

        /// <param name="pathParts">The path may use the card: VEGA's hints are on and the player did not switch it off.</param>
        /// <param name="hold">The hold for the path's card (<see cref="PathHold"/>); null = the gate's. The player's own pin
        /// always takes the gate's: it says what a workbench would take now.</param>
        /// <returns>The card, or null for no card.</returns>
        public static PinCard? Resolve(string? pinnedRecipe, GuidedPathState? path, bool pathParts, int knowledge, in CraftGateInput gate,
            NetItemStack[]? hold = null)
        {
            if (!string.IsNullOrEmpty(pinnedRecipe) && gate.Content.GetRecipe(pinnedRecipe!) is { Outputs: { Count: > 0 } } recipe)
            {
                return OwnPin(recipe, gate);
            }

            if (!pathParts || path is not { Guided: true })
            {
                return null;
            }

            var counting = hold == null ? gate : gate.WithCargo(hold);
            foreach (var order in path.Orders)
            {
                for (int i = 0; i < order.Targets.Length; i++)
                {
                    int count = i < order.Counts.Length ? Math.Max(1, order.Counts[i]) : 1;
                    if (ForTarget(order.Targets[i], count, knowledge, counting, path) is { } card)
                    {
                        card.InTheHold = card.Ready && ForTarget(order.Targets[i], count, knowledge, gate, path) is { Ready: false };
                        return card;
                    }
                }
            }

            return null;
        }

        private static PinCard OwnPin(RecipeDefinition recipe, in CraftGateInput gate)
        {
            var card = new PinCard { Own = true, Kind = PathTargetKind.Craft, Key = recipe.Key, NameKey = ItemName(recipe.Outputs[0].Item), Count = recipe.Outputs[0].Count };
            foreach (var need in recipe.Inputs)
            {
                card.Lines.Add(new PinLine(NameOf(need.Item, need.Group), CraftGate.Owned(need, gate), need.Count));
            }

            card.Ready = card.Lines.TrueForAll(line => line.Have >= line.Need);
            return card;
        }

        /// <summary>The card of one target word; null for a word or a key this client does not know (a newer server), and for a
        /// blueprint the player has already.</summary>
        private static PinCard? ForTarget(string target, int count, int knowledge, in CraftGateInput gate, GuidedPathState path)
        {
            var content = gate.Content;
            var (kind, key) = PathTargets.Parse(target);
            if (kind == PathTargetKind.Research)
            {
                return ForBlueprint(key, knowledge, gate);
            }

            string? blueprint = content.PathPlanner.BlueprintOf(target);
            if (!CraftGate.BlueprintOk(blueprint, gate))
            {
                return ForBlueprint(blueprint!, knowledge, gate);
            }

            string name;
            switch (kind)
            {
                case PathTargetKind.Craft when content.GetRecipe(key) is { Outputs: { Count: > 0 } } recipe:
                    count = content.PathPlanner.PiecesOf(target, count); // the message counts runs of the recipe
                    name = ItemName((recipe.Outputs.Find(o => o.Item == key) ?? recipe.Outputs[0]).Item);
                    break;
                case PathTargetKind.Item when content.GetItem(key) is not null:
                    name = ItemName(key);
                    break;
                case PathTargetKind.Module when content.GetShipModule(key) is not null:
                    name = $"module.{key}.name";
                    break;
                case PathTargetKind.Ship when content.GetShip(key) is not null:
                    name = $"ship.{key}.name";
                    break;
                default:
                    return null;
            }

            var card = new PinCard { Kind = kind, Key = key, NameKey = name, Count = count };
            AddStations(card, AddParts(card, target, count, gate), gate, path);
            card.Ready = card.Lines.Count == 0 && card.Collect.Count == 0 && card.FarStationKey.Length == 0;
            return card;
        }

        /// <summary>#4908: the stations the plan needs and the player is not near: one they never had is a part that is missing,
        /// one they carry, made before or have as a ship module only has to be gone to. A host that does not say what is in reach
        /// leaves them out.</summary>
        private static void AddStations(PinCard card, GuidedPlan plan, in CraftGateInput gate, GuidedPathState path)
        {
            foreach (var station in plan.Stations)
            {
                string name = station.ToString().ToLowerInvariant();
                string? block = (gate.Aboard ? CraftStationText.AboardBlockKey(name) : null) ?? CraftStationText.BlockKey(name);
                if (block == null || station is CraftingStation.Factory or CraftingStation.Market || gate.StationAvailable?.Invoke(station) != false)
                {
                    continue;
                }

                if (!path.StationsTold || Array.IndexOf(path.Stations, name) >= 0 || CraftGate.Owned(new ItemAmount(block, 1), gate) > 0)
                {
                    card.FarStationKey = $"block.{block}.name";
                    card.FarStation = name;
                    card.FarFromAboard = gate.Aboard;
                }
                else
                {
                    card.Lines.Insert(0, new PinLine($"block.{block}.name", 0, 1));
                }
            }
        }

        /// <summary>A blueprint to research: the ones before it, the knowledge, and what the research takes.</summary>
        private static PinCard? ForBlueprint(string key, int knowledge, in CraftGateInput gate)
        {
            if (gate.Content.GetBlueprint(key) is not { } blueprint || CraftGate.BlueprintOk(key, gate))
            {
                return null;
            }

            var card = new PinCard { Kind = PathTargetKind.Research, Key = key, NameKey = BlueprintName(key) };
            int cost = blueprint.KnowledgeCost;
            var before = new List<BlueprintDefinition>();
            Before(blueprint, before, gate);
            foreach (var first in before)
            {
                card.Lines.Add(new PinLine(BlueprintName(first.Key), 0, 0));
                cost = Math.Max(cost, first.KnowledgeCost); // knowledge is reached, not spent
            }

            if (knowledge < cost)
            {
                card.Lines.Add(new PinLine("ui.scan.knowledge", knowledge, cost));
            }

            AddParts(card, PathTargets.Research(key), 1, gate);
            card.Ready = card.Lines.Count == 0 && card.Collect.Count == 0;
            return card;
        }

        /// <summary>The blueprints that have to come first and are missing, the deepest first.</summary>
        private static void Before(BlueprintDefinition blueprint, List<BlueprintDefinition> found, in CraftGateInput gate)
        {
            foreach (string key in blueprint.Prerequisites)
            {
                if (!CraftGate.BlueprintOk(key, gate) && gate.Content.GetBlueprint(key) is { } first && !found.Contains(first))
                {
                    Before(first, found, gate);
                    found.Add(first);
                }
            }
        }

        private static GuidedPlan AddParts(PinCard card, string target, int count, in CraftGateInput gate)
        {
            var input = gate;
            var plan = gate.Content.PathPlanner.ForTarget(target, count, need => CraftGate.Owned(need, input));
            foreach (var part in plan.Parts)
            {
                if (part.Kind != PathPartKind.Target && part.Missing > 0)
                {
                    card.Lines.Add(new PinLine(NameOf(part.Item, part.Group), part.Have, part.Need));
                }
            }

            foreach (var material in plan.Materials)
            {
                if (material.Missing > 0)
                {
                    card.Collect.Add(new PinLine(NameOf(material.Item, material.Group), material.Have, material.Need));
                }
            }

            return plan;
        }

        private static string NameOf(string item, string? group)
            => string.IsNullOrEmpty(group) ? ItemName(item) : GameContent.ItemGroupNameKey(group!);

        private static string ItemName(string item) => $"item.{ItemKey.Base(item)}.name";

        private static string BlueprintName(string key) => $"blueprint.{key}.name";
    }
}

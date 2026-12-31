// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What VEGA's tips about making things name (#4864): "you can make this now", "this ore is what you are short of" and "you can
/// research this". The order is the same for all: what a running step or an accepted mission needs, then a better drill, weapon
/// or protection, then the short list of useful things (<see cref="CraftHintIndex"/>). Nothing useful: she says nothing — each of
/// these tips has only three tellings per save. For a guided player all of them stay on the path
/// (<see cref="GuidedPathSystem.ViewOf"/>, #4871). No state of its own.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The line for a part of something bigger: "you can make {0} now, you need it for {1}".</summary>
    internal const string CraftableForLine = "vega.hint.craftable_for";

    /// <summary>A recipe to name; <paramref name="For"/> is what its product is a part of, empty when it is wanted itself.</summary>
    private readonly record struct CraftTip(string Key, string Name, string For);

    /// <summary>Something the player is to make or fetch now, and how VEGA calls it.</summary>
    private readonly record struct WantedThing(GuidedTarget Target, string Name);

    /// <summary>Whether a tip could go out at all: asked before the search behind it, which would otherwise run every second for
    /// a tip whose tellings are used up.</summary>
    private bool TipMaySpeak(PlayerSession session, string id)
        => !session.Vega.VegaHintsMuted
           && !(session.Vega.VegaTipCooldownUntil.TryGetValue(id, out double until) && _uptime < until)
           && VegaTipCount(session.State, id) < VegaTips[id].MaxRepeats;

    // ---------------- "You can make this now" ----------------

    /// <summary>What the player can make right now — blueprint known, every ingredient in the backpack — and has a use for; null
    /// when there is nothing worth a word, or VEGA named it this session.</summary>
    private CraftTip? CraftableNow(PlayerSession session)
    {
        var view = _guidedPathSystem.ViewOf(session);
        if (view is null || view.Recipes.Keys.Any(k => _content.GetRecipe(k) is { } r && Craftable(session, r))) // the cheap look first
        {
            var owned = OwnedBy(session);
            foreach (var wanted in WantedNow(session, view, owned))
            {
                foreach (var (recipe, itself) in ToMakeFor(session, wanted.Target, owned))
                {
                    if (Craftable(session, recipe))
                    {
                        return new CraftTip(recipe.Key, ItemDisplayName(session, recipe.Outputs[0].Item), itself ? string.Empty : wanted.Name);
                    }
                }
            }
        }

        if (view is not null)
        {
            return null; // a guided player hears only of what is on the path
        }

        CraftHintIndex.Hint? best = null;
        int bestRank = int.MaxValue;
        foreach (var hint in _craftHintIndex.All)
        {
            if (Craftable(session, hint.Recipe) && HintRank(session, hint) is { } rank && rank < bestRank)
            {
                best = hint;
                bestRank = rank;
            }
        }

        return best is null ? null : new CraftTip(best.Recipe.Key, ItemDisplayName(session, best.Item.Key), string.Empty);
    }

    private bool Craftable(PlayerSession session, RecipeDefinition recipe)
        => CraftHintIndex.MayBeNamed(recipe) && KnowsPlanOf(session, recipe) && !session.Vega.VegaTipMentioned.Contains("craft:" + recipe.Key)
           && recipe.Inputs.All(i => BackpackCountOf(session.State, i) >= i.Count);

    private static bool KnowsPlanOf(PlayerSession session, RecipeDefinition recipe)
        => string.IsNullOrEmpty(recipe.RequiredBlueprint) || session.State.UnlockedBlueprints.Contains(recipe.RequiredBlueprint);

    /// <summary>How much a hint is worth to this player: 0 to 2 for a better drill, weapon or protection, then the order of
    /// <c>craftTips</c>; null when they have it, or something as good.</summary>
    private int? HintRank(PlayerSession session, CraftHintIndex.Hint hint)
    {
        if (CraftHintIndex.IsGear(hint.Item) && BetterAt(session, hint.Item) is { } better)
        {
            return better;
        }

        return hint.Tip >= 0 && !HasOrMade(session, hint.Item) ? 3 + hint.Tip : null;
    }

    /// <summary>Whether the player has the thing, or the better one it was made into: on them, worn, in the hold, parked — or, for
    /// a block, built once before (it stands somewhere), or their ship or a station beside them does its job.</summary>
    private bool HasOrMade(PlayerSession session, ItemDefinition item)
    {
        var better = _craftHintIndex.MadeInto(item.Key);
        bool Does(ItemDefinition own) => own.Key == item.Key || better.Contains(own.Key);
        if (OwnsGear(session, Does) || GearRules.Holds(_content, session.State.Equipment, Does))
        {
            return true;
        }

        if (item.Vehicle is { } vehicle)
        {
            return session.State.DeployedSpeeders.Any(d => VehicleKind(d) == vehicle.Kind || better.Contains(VehicleKind(d)));
        }

        return !string.IsNullOrEmpty(item.PlacesBlock)
               && (CounterOf(session.State, AchievementCounters.Craft(item.Key)) > 0
                   || (item.PlacesBlock == BioItems.Lab && ShipOf(session).HasModule(BioItems.LabModule)) // no crafting station
                   || (StationModuleForBlock(item.PlacesBlock) is { } module
                       && (ShipOf(session).HasModule(module) || NearStationBlock(session.State, item.PlacesBlock))));
    }

    // ---------------- What the player is to make ----------------

    /// <summary>What the player is after, most important first: for a guided player the open targets of the path, for everybody
    /// else what their running steps ask to be made and what their accepted missions still miss.</summary>
    private List<WantedThing> WantedNow(PlayerSession session, GuidedView? view, Func<ItemAmount, int> owned)
    {
        if (view is not null)
        {
            return view.Targets.Where((t, i) => i < view.Running || !HasTarget(session, t.Target))
                .Select(t => new WantedThing(t, TargetName(session, t.Target))).ToList();
        }

        var wanted = new List<WantedThing>();
        foreach (var (key, progress) in session.State.StepProgress)
        {
            // Several recipes in one step are alternatives: the first one stands for them.
            if (_stepByProgressKey.TryGetValue(key, out var step) && step.Event == GameEventKeys.CraftAny && step.Args.Length > 0
                && PackRunsFor(session, step.Pack) && StepRunsForClient(session, step) // a story put away keeps its counters
                && _content.GetRecipe(step.Args[0]) is not null)
            {
                string target = PathTargets.Craft(step.Args[0]);
                wanted.Add(new WantedThing(new GuidedTarget(target, null, Math.Max(1, step.Required - progress)), TargetName(session, target)));
            }
        }

        foreach (var held in session.State.Missions)
        {
            if (held.Status != MissionStatus.Active || GetMissionDef(held.MissionId) is not { } def)
            {
                continue;
            }

            foreach (var objective in def.Objectives.Where(o => o.Type is MissionObjectiveType.Collect or MissionObjectiveType.Deliver))
            {
                int missing = objective.Required - owned(ObjectiveAmount(def, objective));
                if (missing > 0)
                {
                    wanted.Add(new WantedThing(new GuidedTarget(PathTargets.Item(objective.Target), null, missing), MissionTitleFor(session, def)));
                }
            }
        }

        return wanted;
    }

    /// <summary>The recipes on the way to a target: the target's own first, then the parts that are still missing, in making
    /// order.</summary>
    private IEnumerable<(RecipeDefinition Recipe, bool Itself)> ToMakeFor(PlayerSession session, GuidedTarget target, Func<ItemAmount, int> owned)
    {
        if (_guidedPathSystem.RecipeOf(target) is { } own)
        {
            yield return (own, true);
        }

        foreach (var way in _guidedPathSystem.WaysTo(session, target, owned))
        {
            if (way.Target != target.Target && _guidedPathSystem.RecipeOf(way) is { } gear)
            {
                yield return (gear, false);
            }

            foreach (var part in _guidedPathSystem.PlanOf(way, owned).Parts)
            {
                if (part.Kind == PathPartKind.Part && part.Missing > 0 && _content.GetRecipe(part.Key) is { } recipe)
                {
                    yield return (recipe, false);
                }
            }
        }
    }

    /// <summary>Whether the player has what a target stands for. Gear counts as had when something as good is owned.</summary>
    private bool HasTarget(PlayerSession session, string target)
    {
        var (kind, key) = PathTargets.Parse(target);
        return kind switch
        {
            PathTargetKind.Module => session.Ships.Values.Any(ship => ship.HasModule(key)),
            PathTargetKind.Ship => session.Ships.Values.Any(ship => ship.ShipType == key),
            PathTargetKind.Research => session.State.UnlockedBlueprints.Contains(key),
            PathTargetKind.Craft or PathTargetKind.Item => _content.GetItem(ProductOf(kind, key)) is { } item
                && (HasOrMade(session, item) || (CraftHintIndex.IsGear(item) && BetterAt(session, item) is null)),
            _ => true, // a word of a newer server: nothing to lead to
        };
    }

    private string ProductOf(PathTargetKind kind, string key)
        => kind == PathTargetKind.Craft && _content.GetRecipe(key) is { Outputs.Count: > 0 } recipe ? recipe.Outputs[0].Item : key;

    /// <summary>A target in the player's language.</summary>
    private string TargetName(PlayerSession session, string target)
    {
        var (kind, key) = PathTargets.Parse(target);
        return kind switch
        {
            PathTargetKind.Module => LocalizedName(session.Locale, _content.GetShipModule(key)?.NameKey, key),
            PathTargetKind.Ship => LocalizedName(session.Locale, _content.GetShip(key)?.NameKey, key),
            PathTargetKind.Research => LocalizedName(session.Locale, _content.GetBlueprint(key)?.NameKey, key),
            _ => ItemDisplayName(session, ProductOf(kind, key)),
        };
    }

    // ---------------- "This ore is what you are short of" ----------------

    /// <summary>The nearest of the ores in sight the player is short of for something they want, and what that is.</summary>
    private (string Key, string For)? NeededOre(PlayerSession session, List<(string Key, int DistSq)> ores)
    {
        if (ores.Count == 0 || !TipMaySpeak(session, "needed_ore_near"))
        {
            return null;
        }

        foreach (string key in ores.Select(static o => o.Key).Distinct()) // one entry per block, nearest first; the search is dear
        {
            if (!session.Vega.VegaTipMentioned.Contains("need:" + key) && NeededFor(session, key) is { } target)
            {
                return (key, target);
            }
        }

        return null;
    }

    /// <summary>What the player needs this ore for, directly or for a part — null when it is on no list of theirs.</summary>
    private string? NeededFor(PlayerSession session, string ore)
    {
        var view = _guidedPathSystem.ViewOf(session);
        if (view is not null && !view.Materials.ContainsKey(ore))
        {
            return null;
        }

        var owned = OwnedBy(session);
        bool ShortOf(GuidedTarget target) => _guidedPathSystem.PlanOf(target, owned).Materials.Any(m => m.Item == ore && m.Missing > 0);
        foreach (var wanted in WantedNow(session, view, owned))
        {
            if (_guidedPathSystem.WaysTo(session, wanted.Target, owned).Any(ShortOf))
            {
                return wanted.Name;
            }
        }

        if (view is not null)
        {
            return null;
        }

        CraftHintIndex.Hint? best = null;
        int bestRank = int.MaxValue;
        foreach (var hint in _craftHintIndex.Using(ore))
        {
            if (KnowsPlanOf(session, hint.Recipe) && HintRank(session, hint) is { } rank && rank < bestRank
                && ShortOf(new GuidedTarget(PathTargets.Craft(hint.Recipe.Key), null, 1)))
            {
                best = hint;
                bestRank = rank;
            }
        }

        return best is null ? NeededForResearch(session, ore, owned) : ItemDisplayName(session, best.Item.Key);
    }

    /// <summary>The most useful blueprint whose price lists the ore, among those the player could go for next.</summary>
    private string? NeededForResearch(PlayerSession session, string ore, Func<ItemAmount, int> owned)
    {
        var p = session.State;
        var blueprint = _content.Blueprints.Values
            .Where(bp => bp.UnlockCost.Any(c => c.Item == ore && owned(c) < c.Count) && !p.UnlockedBlueprints.Contains(bp.Key)
                         && bp.Prerequisites.All(p.UnlockedBlueprints.Contains) && !BlueprintHiddenFor(session, bp)) // #3350
            .OrderBy(bp => BlueprintTipRank(session, bp)).FirstOrDefault();
        return blueprint is null ? null : LocalizedName(session.Locale, blueprint.NameKey, blueprint.Key);
    }

    // ---------------- "You can research this" ----------------

    /// <summary>A locked blueprint whose prerequisites are met and whose knowledge + item cost the player
    /// can pay right now, not yet mentioned this session — the most useful one first (<see cref="BlueprintTipRank"/>,
    /// #4829), the data order among equals. For a guided player the first one on the path, else none.</summary>
    private (string Key, string Name)? AffordableBlueprint(PlayerSession session)
    {
        bool Fits(BlueprintDefinition bp) => !session.Vega.VegaTipMentioned.Contains("bp:" + bp.Key) && CanResearch(session, bp)
            && bp.UnlockCost.All(c => BackpackCountOf(session.State, c) >= c.Count);

        BlueprintDefinition? best = null;
        if (_guidedPathSystem.ViewOf(session) is { } view)
        {
            best = ResearchOnPath(session, view, Fits);
        }
        else
        {
            int bestRank = int.MaxValue;
            foreach (var bp in _content.Blueprints.Values)
            {
                if (Fits(bp) && BlueprintTipRank(session, bp) is var rank && rank < bestRank)
                {
                    best = bp;
                    bestRank = rank;
                }
            }
        }

        return best is null ? null : (best.Key, LocalizedName(session.Locale, best.NameKey, best.Key));
    }

    /// <summary>The first fitting blueprint on the way to something a guided player does not have yet.</summary>
    private BlueprintDefinition? ResearchOnPath(PlayerSession session, GuidedView view, Func<BlueprintDefinition, bool> fits)
    {
        if (!view.Blueprints.Keys.Any(k => _content.GetBlueprint(k) is { } bp && fits(bp))) // the cheap look first
        {
            return null;
        }

        var owned = OwnedBy(session);
        return WantedNow(session, view, owned).SelectMany(w => _guidedPathSystem.WaysTo(session, w.Target, owned))
            .Select(way => PathTargets.Parse(way.Target)).Where(static t => t.Kind == PathTargetKind.Research)
            .Select(t => _content.GetBlueprint(t.Key)).OfType<BlueprintDefinition>().FirstOrDefault(fits);
    }

    /// <summary>Everything the research asks for except the price.</summary>
    private bool CanResearch(PlayerSession session, BlueprintDefinition bp)
        => !session.State.UnlockedBlueprints.Contains(bp.Key) && bp.KnowledgeCost <= session.State.KnowledgePoints
           && bp.Prerequisites.All(session.State.UnlockedBlueprints.Contains) && !BlueprintHiddenFor(session, bp); // #3350

    // ---------------- What the player has ----------------

    /// <summary>An ingredient in the backpack, a group ingredient's other members included (#2958: pale logs are wood).</summary>
    private int BackpackCountOf(PlayerState p, ItemAmount need)
    {
        int n = p.Inventory.CountOf(need.Item);
        foreach (var member in _content.GroupMembersOf(need))
        {
            if (member != need.Item)
            {
                n += p.Inventory.CountOf(member);
            }
        }

        return n;
    }

    /// <summary>Counts what the player has anywhere: on them, worn, in the ship's hold.</summary>
    private Func<ItemAmount, int> OwnedBy(PlayerSession session) => MaterialPool.Everything(_content, session.State, ShipOf(session)).Count;

    /// <summary>Test seam: the recipe VEGA would name now, and what it is a part of.</summary>
    internal (string Key, string For)? CraftTipForTest(PlayerSession session) => CraftableNow(session) is { } tip ? (tip.Key, tip.For) : null;

    /// <summary>Test seam: what VEGA would say the ore is for.</summary>
    internal string? NeededForForTest(PlayerSession session, string ore) => NeededFor(session, ore);
}

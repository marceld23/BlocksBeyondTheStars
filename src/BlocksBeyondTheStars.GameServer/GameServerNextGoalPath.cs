// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The next goal of a guided player (#4871): the first blueprint on the path they can research, else the next thing to do for the
/// first target they do not have yet — make a part, get a material, fit the module. With everything of the section in their
/// hands the goals of everybody take over (a village, a world, …).
/// </summary>
public sealed partial class GameServer
{
    private void ReadPathGoals(PlayerSession s, GuidedView view, NextGoalFacts facts)
    {
        var aboard = MaterialPool.WithParkedHold(_content, s.State, ShipOf(s)); // researched and made in the ship: the hold counts
        var here = new MaterialPool(_content, s.State, ShipOf(s));
        if (ResearchOnPath(s, view, bp => CanResearch(s, bp) && aboard.Has(bp.UnlockCost)) is { } plan)
        {
            facts.Blueprint = new GoalThing(plan.Key, LocalizedName(s.Locale, plan.NameKey, plan.Key));
        }

        var owned = OwnedBy(s);
        foreach (var wanted in WantedNow(s, view, owned))
        {
            foreach (var (recipe, _) in ToMakeFor(s, wanted.Target, owned))
            {
                if (CraftHintIndex.MayBeNamed(recipe) && KnowsPlanOf(s, recipe) && PlaceToMake(s, recipe, here, aboard) is { } place)
                {
                    facts.Craft = new GoalThing(recipe.Key, ItemDisplayName(s, recipe.Outputs[0].Item));
                    facts.CraftAt = place.Name;
                    return;
                }
            }

            if (NextPartFor(s, wanted, owned) is { } part)
            {
                facts.PathPart = part;
                return;
            }
        }
    }

    /// <summary>What to fetch next for a target; for a module that has everything, to fit it. Null when nothing can be said, e.g.
    /// while only knowledge is missing.</summary>
    private GoalPart? NextPartFor(PlayerSession s, WantedThing wanted, Func<ItemAmount, int> owned)
    {
        foreach (var way in _guidedPathSystem.WaysTo(s, wanted.Target, owned))
        {
            var plan = _guidedPathSystem.PlanOf(way, owned);
            if (plan.Materials.FirstOrDefault(static m => m.Missing > 0) is { } material)
            {
                return new GoalPart(wanted.Target.Target, wanted.Name, ItemDisplayName(s, material.Item), material.Have, material.Need);
            }

            // All the ore is there, but nothing to smelt it in.
            foreach (var station in plan.Stations)
            {
                if (StationBlockFor(station) is { } block && _content.GetItem(block) is { } item && !HasOrMade(s, item))
                {
                    return new GoalPart(wanted.Target.Target, wanted.Name, ItemDisplayName(s, block), 0, 1);
                }
            }
        }

        var target = wanted.Target;
        return PathTargets.Parse(target.Target).Kind == PathTargetKind.Module
               && _guidedPathSystem.WaysTo(s, target, owned).Count == 1 && _guidedPathSystem.PlanOf(target, owned).Parts.All(static p => p.Kind == PathPartKind.Target || p.Missing == 0)
            ? new GoalPart(target.Target, wanted.Name, string.Empty, 0, 0)
            : null;
    }

    /// <summary>Whether the jump generator is still ahead on this player's path: then it is no goal yet.</summary>
    private bool JumpComesLater(PlayerSession s)
        => _guidedPathSystem.ViewOf(s) is { } view && _content.GetShipModule("jump_generator")?.RequiredBlueprint is { } plan
           && !s.State.UnlockedBlueprints.Contains(plan) && !view.Blueprints.ContainsKey(plan);
}

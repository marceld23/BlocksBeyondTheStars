// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.Shared.Story;

public static partial class StoryPackValidator
{
    /// <summary>#4876: what a step gives when it completes — on <c>onComplete</c> of a side pack only, existing keys, whole
    /// amounts. A blueprint a later step needs must arrive on every way through the chapter: a step that can be infeasible
    /// needs a stand-in that gives the same blueprints and is always feasible itself.</summary>
    private static void ValidateStepGifts(Run run, in StepOwner owner, StoryStep step, string sp)
    {
        if (step.OnStart is { } start && (start.Blueprints is { Count: > 0 } || start.Items is { Count: > 0 }))
        {
            run.Error($"{sp}.onStart", "gifts (blueprints, items) are given on onComplete only");
        }

        var blueprints = step.OnComplete?.Blueprints ?? new List<string>();
        var items = step.OnComplete?.Items ?? new List<Definitions.ItemAmount>();
        if (blueprints.Count == 0 && items.Count == 0)
        {
            return;
        }

        if (run.Tutorial || !run.PlayerPack)
        {
            run.Error($"{sp}.onComplete", "only a side pack's steps give blueprints or items");
        }

        for (int i = 0; i < blueprints.Count; i++)
        {
            if (string.IsNullOrEmpty(blueprints[i]) || (run.Context.BlueprintExists is { } exists && !exists(blueprints[i])))
            {
                run.Error($"{sp}.onComplete.blueprints[{i}]", $"blueprint '{blueprints[i]}' does not exist");
            }
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (string.IsNullOrEmpty(items[i].Item) || (run.Context.ItemExists is { } exists && !exists(items[i].Item)))
            {
                run.Error($"{sp}.onComplete.items[{i}]", $"item '{items[i].Item}' does not exist");
            }

            if (items[i].Count < 1)
            {
                run.Error($"{sp}.onComplete.items[{i}].count", "count must be at least 1");
            }
        }

        if (blueprints.Count > 0 && step.FeasibleIf is { Count: > 0 })
        {
            ValidateGiftStandIn(run, owner, step, blueprints, sp);
        }
    }

    private static void ValidateGiftStandIn(Run run, in StepOwner owner, StoryStep step, List<string> blueprints, string sp)
    {
        var stand = string.IsNullOrEmpty(step.Alternative) ? null : owner.Steps.Find(s => s.Id == step.Alternative);
        if (stand is null)
        {
            run.Error($"{sp}.alternative", "a step that gives blueprints and has 'feasibleIf' needs a stand-in that gives them too");
            return;
        }

        if (stand.FeasibleIf is { Count: > 0 })
        {
            run.Error($"{sp}.alternative", $"the stand-in '{stand.Id}' has a 'feasibleIf' itself: the blueprints could get lost");
        }

        if (!new HashSet<string>(blueprints, StringComparer.Ordinal).SetEquals(stand.OnComplete?.Blueprints ?? new List<string>()))
        {
            run.Error($"{sp}.alternative", $"the stand-in '{stand.Id}' must give the same blueprints ({string.Join(", ", blueprints)})");
        }
    }
}

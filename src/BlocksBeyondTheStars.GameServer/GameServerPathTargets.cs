// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the steps of stories, lessons and projects ask to be made, as target words (#4869). Read off the step's own
/// objective: a recipe, a module, a ship, a blueprint, or a block that has to be made before it can stand somewhere. A step
/// that asks for a deed (scan, land, talk) has none. Where several things would do, the first the player can make counts.</summary>
public sealed partial class GameServer
{
    /// <summary>The targets of every running step of the player, the objective line's step first; empty when none of them
    /// needs anything built. Does not look at the next goal: that one asks the path itself.</summary>
    private IReadOnlyList<GuidedTarget> RunningTargetsOf(PlayerSession s)
    {
        var targets = new List<GuidedTarget>();
        var first = StoryChipCandidates(s, TutorialPackRunning(s)).Select(StepOfChip).FirstOrDefault();
        var steps = RunningPathSteps(s, out _);
        if (first is not null)
        {
            steps.Remove(first);
            steps.Insert(0, first);
        }

        foreach (var target in steps.SelectMany(step => TargetsOf(s, step)))
        {
            if (!targets.Exists(t => t.Target == target.Target))
            {
                targets.Add(target);
            }
        }

        return targets;
    }

    /// <summary>What one open step asks to be made, with the number still missing.</summary>
    private List<GuidedTarget> TargetsOf(PlayerSession s, CompiledStep step)
    {
        if (step.IsMission)
        {
            return WorkOrderTargets(s, step.Args[0]);
        }

        var targets = new List<GuidedTarget>();
        if (step.LeadKind == StoryLeadTypes.Research)
        {
            Aim(targets, PathTargets.Research(step.LeadArg));
        }
        else if (step.LeadKind == StoryLeadTypes.Module)
        {
            Aim(targets, PathTargets.Module(step.LeadArg));
        }
        else
        {
            s.State.StepProgress.TryGetValue(step.ProgressKey, out int done);
            AimByEvent(s, targets, step, Math.Max(1, step.Required - done));
        }

        return targets;
    }

    private void AimByEvent(PlayerSession s, List<GuidedTarget> targets, CompiledStep step, int left)
    {
        switch (step.Event)
        {
            case GameEventKeys.CraftAny:
                Aim(targets, FirstRecipeOf(s, step.Args) is { } recipe ? PathTargets.Craft(recipe.Key) : null, left);
                break;
            case GameEventKeys.ModuleBuilt:
                Aim(targets, step.Args.FirstOrDefault(m => _content.GetShipModule(m) is not null) is { } module ? PathTargets.Module(module) : null);
                break;
            case GameEventKeys.ShipCrafted:
                Aim(targets, step.Args.FirstOrDefault(x => _content.GetShip(x) is not null) is { } ship ? PathTargets.Ship(ship) : null);
                break;
            case GameEventKeys.ResearchAny:
                foreach (string blueprint in step.Args.Where(b => _content.GetBlueprint(b) is not null && !s.State.UnlockedBlueprints.Contains(b)).Take(left))
                {
                    Aim(targets, PathTargets.Research(blueprint));
                }

                break;
            case GameEventKeys.BuildAny or GameEventKeys.BaseBuilt:
                AimAtOneOf(s, targets, step.Args.Select(VehicleBlockItem), left);
                break;
            case GameEventKeys.BodyInstalled:
                AimAtOneOf(s, targets, step.Args, left);
                break;
            case GameEventKeys.StationCoreDeployed:
                AimAtOneOf(s, targets, new[] { StationCoreBlock }, left);
                break;
            case GameEventKeys.BaseFounded:
                AimAtOneOf(s, targets, new[] { BaseCoreBlock }, left);
                break;
            case GameEventKeys.BioLabUsed:
                AimAtTool(s, targets, BioItems.Lab);
                break;
            case GameEventKeys.SampleTaken when step.Args.Contains(SampleKindArg(BioKind.Animal)):
                AimAtTool(s, targets, BioItems.Sampler); // a plant or a crystal gives its sample by hand
                break;
        }
    }

    /// <summary>Something the step is done with, not something it uses up: one is enough, however often the step counts, and one
    /// that was built before still stands somewhere.</summary>
    private void AimAtTool(PlayerSession s, List<GuidedTarget> into, string item)
    {
        if (_content.GetItem(item) is { } tool && !HasOrMade(s, tool))
        {
            AimAtOneOf(s, into, new[] { item }, 1);
        }
    }

    private void Aim(List<GuidedTarget> into, string? target, int count = 1)
    {
        if (target is not null)
        {
            into.Add(new GuidedTarget(target, _content.PathPlanner.BlueprintOf(target), count));
        }
    }

    /// <summary>One of several things that are used up when the step counts them: what the player carries needs no making
    /// any more, and the number is turned into runs of the recipe.</summary>
    private void AimAtOneOf(PlayerSession s, List<GuidedTarget> into, IEnumerable<string?> items, int pieces)
    {
        var known = items.OfType<string>().Where(i => _content.GetItem(i) is not null).ToList();
        int carried = known.Sum(i => CarriedOf(s, i));
        if (known.Count == 0 || carried >= pieces)
        {
            return;
        }

        pieces -= carried;
        string item = known.Find(i => _content.PathPlanner.RecipeFor(i) is { } r && RecipeOpen(s, r)) ?? known[0];
        if (_content.PathPlanner.RecipeFor(item) is not { } recipe)
        {
            Aim(into, PathTargets.Item(item), pieces);
            return;
        }

        int perRun = Math.Max(1, recipe.Outputs.Find(o => o.Item == item)?.Count ?? 1);
        Aim(into, PathTargets.Craft(recipe.Key), (pieces + perRun - 1) / perRun);
    }

    /// <summary>What a work order still needs: the mission asks for a finished machine, so its parts stand in the path file.</summary>
    private List<GuidedTarget> WorkOrderTargets(PlayerSession s, string missionId)
    {
        var targets = new List<GuidedTarget>();
        foreach (string recipe in WorkOrderOf(missionId)?.Build ?? new List<string>())
        {
            if (_content.GetRecipe(recipe) is not null && !s.State.Milestones.Contains(PathMadeKey(missionId, recipe)))
            {
                Aim(targets, PathTargets.Craft(recipe));
            }
        }

        return targets;
    }

    private RecipeDefinition? FirstRecipeOf(PlayerSession s, IEnumerable<string> keys)
    {
        var recipes = keys.Select(k => _content.GetRecipe(k)).OfType<RecipeDefinition>().ToList();
        return recipes.Find(r => RecipeOpen(s, r)) ?? recipes.FirstOrDefault();
    }

    private static bool RecipeOpen(PlayerSession s, RecipeDefinition recipe)
        => string.IsNullOrEmpty(recipe.RequiredBlueprint) || s.State.UnlockedBlueprints.Contains(recipe.RequiredBlueprint);

    /// <summary>In the backpack and in the hold of the active ship: that is what a workbench and a build use.</summary>
    private static int CarriedOf(PlayerSession s, string item)
        => s.State.Inventory.CountOf(item) + (s.Ships.TryGetValue(s.ActiveShipId, out var ship) ? ship.Cargo.CountOf(item) : 0);


    /// <summary>Test seam: the targets of one step, whatever runs.</summary>
    internal IReadOnlyList<GuidedTarget> TargetsOfStepForTest(PlayerSession s, string packId, string stepId)
    {
        _ = PlayerPacks; // compiles them once
        return _stepByProgressKey.TryGetValue(StoryPackKeys.ProgressKey(packId, stepId), out var step) ? TargetsOf(s, step) : new List<GuidedTarget>();
    }

    /// <summary>Test seam: <see cref="RunningTargetsOf"/>.</summary>
    internal IReadOnlyList<GuidedTarget> RunningTargetsForTest(PlayerSession s) => RunningTargetsOf(s);
}

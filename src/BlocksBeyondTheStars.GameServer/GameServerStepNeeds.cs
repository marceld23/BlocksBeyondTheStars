// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4895: "Build a titanium drill" helps nobody whose workshop does not offer the drill yet. While a story step asks to build
/// something, the objective line names the next thing the player can do about it and keeps what it is for in the sentence
/// (#4908, for everybody, guided or not):
/// <list type="number">
/// <item>the blueprint;</item>
/// <item>the station, when it is neither in the ship nor at hand: its material, then the station itself, then a place for it on a
/// world;</item>
/// <item>the first missing material;</item>
/// <item>the way to the station, or "make it here". At the hand, the workshop and the shipyard the step's own text says that.</item>
/// </list>
/// The words are those of the next goal (<see cref="NextGoalRules"/>). Only the line changes: the Journal and the markers keep
/// the step's text. What the player has already asks for nothing.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The world story's chip: the mission's step, or the chapter's lead to a ship module.</summary>
    private VegaChip StoryChipWithNeeds(PlayerSession s, VegaChip chip)
    {
        if (MissionsOnTheLine(s) && MissionChipStep(s) is { } step)
        {
            return MissionStepText(s, step) == (chip.Key, chip.Arg) ? WithNeedsOf(s, step, chip) : chip; // else the story waits
        }

        return s.SupportsPacks && LeadsActive && StoryTrackStarted(s) && LeadsFor(s).Current is { Kind: StoryLeadTypes.Module } lead
               && (lead.ObjKey, lead.ChipArg) == (chip.Key, chip.Arg)
            ? WithNeed(s, new[] { PathTargets.Module(lead.Arg) }, chip)
            : chip;
    }

    /// <summary>A side story's or a project's chip. The training teaches one thing after the other and has its own words.</summary>
    private VegaChip PackChipWithNeeds(PlayerSession s, VegaChip chip)
        => StepOfChip(chip) is { Pack.IsTutorial: false } step ? WithNeedsOf(s, step, chip) : chip;

    /// <summary>The chip of a step, or what the player needs before they can do it. A mission carries its own list of tasks.</summary>
    private VegaChip WithNeedsOf(PlayerSession s, CompiledStep step, VegaChip chip)
    {
        if (step.IsMission || step.LeadKind == StoryLeadTypes.Research || step.Event == GameEventKeys.ResearchAny || !TellsStepNeeds(s))
        {
            return chip;
        }

        // Where several things would do, each of them is looked at: whatever can be made now ends the search.
        var targets = step.LeadKind.Length == 0 && step.Event == GameEventKeys.CraftAny
            ? step.Args.Where(a => _content.GetRecipe(a) is not null).Select(PathTargets.Craft)
            : TargetsOf(s, step).Select(static t => t.Target);
        return WithNeed(s, targets.ToList(), chip);
    }

    private bool TellsStepNeeds(PlayerSession s)
        => s.SupportsGoals && Rules.CraftingCostsMaterialsFor(s.State.ModeOverride);

    /// <summary>What the player has to do before a target: the text of the objective line.</summary>
    private readonly record struct StepNeed(string Key, string Arg, int Have = 0, int Count = 0);

    /// <summary>How many stations may stand in the way of each other before the line gives up (a forge needs a workbench).</summary>
    private const int MaxStationsAhead = 3;

    /// <summary>The chip with the first need of the first target the player may already make, else of the first target. The same
    /// chip when one of the targets can be made right now.</summary>
    private VegaChip WithNeed(PlayerSession s, IReadOnlyList<string> targets, VegaChip chip)
    {
        if (targets.Count == 0 || !TellsStepNeeds(s))
        {
            return chip;
        }

        // What only a factory or a market has is no work of the player's own.
        var own = targets.Where(t => RecipeOfTarget(t)?.Station is not (CraftingStation.Factory or CraftingStation.Market)).ToList();
        var open = own.Where(t => _content.PathPlanner.BlueprintOf(t) is not { } plan || s.State.UnlockedBlueprints.Contains(plan)).ToList();
        var needs = (open.Count > 0 ? open.OrderBy(t => MaterialNeed(s, t, string.Empty) is null ? 0 : 1) : own.Take(1)) // what they hold the parts for
            .Select(t => NeedOf(s, t, TargetName(s, t), 0)).ToList();
        return needs.Count > 0 && needs.TrueForAll(static n => n is not null) && needs[0] is { } first
            ? chip with { Key = first.Key, Arg = first.Arg, Progress = first.Have, Target = first.Count }
            : chip;
    }

    /// <summary>The next thing to do for a target (see the list at the top), or null when its own text says it best: it can be
    /// made now, the story still hides its blueprint, or the client has no text for it.</summary>
    private StepNeed? NeedOf(PlayerSession s, string target, string goal, int stationsAhead)
    {
        if (_content.PathPlanner.BlueprintOf(target) is { } plan && !s.State.UnlockedBlueprints.Contains(plan))
        {
            return FirstMissingBlueprint(s, plan) is { } research ? new StepNeed(NextGoalRules.BlueprintKey, research.Name) : null;
        }

        if (!s.SupportsPath)
        {
            return null; // it knows no text for a material
        }

        if (RecipeOfTarget(target) is { } recipe && StationBlockFor(recipe.Station) is { } block
            && !(StationModuleFor(recipe.Station) is { } module && ShipOf(s).HasModule(module)))
        {
            return AtABlock(s, recipe, block, goal, stationsAhead);
        }

        var missing = MaterialNeed(s, target, goal);
        return missing is null && RecipeOfTarget(target) is { Station: not (CraftingStation.Hand or CraftingStation.Workshop) } aboard
               && CraftPlaceOf(s, aboard) is { } place
            ? new StepNeed(NextGoalRules.CraftKey, NextGoalRules.Pack(goal, place.Name))
            : missing;
    }

    /// <summary>#4908: the next thing to do for a recipe whose station the ship does not have, so it is a block on a world.</summary>
    private StepNeed? AtABlock(PlayerSession s, RecipeDefinition recipe, string block, string goal, int stationsAhead)
    {
        string target = PathTargets.Craft(recipe.Key);
        string station = LocalizedName(s.Locale, _content.GetBlock(block)?.NameKey, block);
        var missing = MaterialNeed(s, target, goal);
        bool near = StationAvailable(s.State, ShipOf(s), recipe.Station);
        bool carried = CarriedOf(s, block) > 0;
        if (!near && carried && s.SupportsGoalSteps) // an older client is told of the material first: its text for this says "you have everything"
        {
            return s.State.Inventory.CountOf(block) > 0
                ? new StepNeed(NextGoalRules.PathPlaceKey, NextGoalRules.Pack(goal, station))
                : new StepNeed(NextGoalRules.MissionFromHoldKey, NextGoalRules.Pack(goal, station));
        }

        if (!near && !carried && _content.GetItem(block) is { } item && !HasOrMade(s, item))
        {
            return StationNeed(s, block, station, goal, stationsAhead);
        }

        if (missing is not null)
        {
            return missing;
        }

        var atHand = near ? new MaterialPool(_content, s.State, ShipOf(s)) : MaterialPool.WithoutHold(_content, s.State);
        if (recipe.Inputs.Find(need => atHand.Count(need) < need.Count) is { } inHold)
        {
            return new StepNeed(NextGoalRules.MissionFromHoldKey, NextGoalRules.Pack(goal, ItemDisplayName(s, inHold.Item)));
        }

        return near
            ? recipe.Station == CraftingStation.Workshop ? null : new StepNeed(NextGoalRules.CraftKey, NextGoalRules.Pack(goal, station))
            : new StepNeed(NextGoalRules.Known(s, NextGoalRules.PathPlaceKey, NextGoalRules.CraftKey), NextGoalRules.Pack(goal, station));
    }

    /// <summary>#4908: what a station the player never had needs first, or the station itself once it can be made.</summary>
    private StepNeed? StationNeed(PlayerSession s, string block, string station, string goal, int stationsAhead)
    {
        if (stationsAhead >= MaxStationsAhead || _content.PathPlanner.RecipeFor(block) is not { } recipe
            || (recipe.Station == CraftingStation.Workshop && HasNoWorkshop(s)) // "make a workbench" would need one: the step's own text says more
            || (!string.IsNullOrEmpty(recipe.RequiredBlueprint) && !s.State.UnlockedBlueprints.Contains(recipe.RequiredBlueprint)
                && FirstMissingBlueprint(s, recipe.RequiredBlueprint) is null)) // the story still hides it
        {
            return null;
        }

        return NeedOf(s, PathTargets.Craft(recipe.Key), goal, stationsAhead + 1)
               ?? new StepNeed(NextGoalRules.Known(s, NextGoalRules.PathMakeKey, NextGoalRules.PathGetKey), NextGoalRules.Pack(goal, station));
    }

    /// <summary>No workshop in the ship the player flies, no workbench beside them, in their bags or made before. A self-built ship
    /// starts like that, and a workbench is itself made at a workshop.</summary>
    private bool HasNoWorkshop(PlayerSession s)
        => StationBlockFor(CraftingStation.Workshop) is { } bench && !StationAvailable(s.State, ShipOf(s), CraftingStation.Workshop)
           && !(StationModuleFor(CraftingStation.Workshop) is { } module && ShipOf(s).HasModule(module))
           && CarriedOf(s, bench) == 0 && !(_content.GetItem(bench) is { } item && HasOrMade(s, item));

    /// <summary>The first material a target still needs, wherever the player keeps what they have; null when everything is there.</summary>
    private StepNeed? MaterialNeed(PlayerSession s, string target, string goal)
    {
        var owned = OwnedBy(s);
        return CostOf(target).Find(need => owned(need) < need.Count) is { } first
            ? new StepNeed(NextGoalRules.PathGetKey, NextGoalRules.Pack(goal, ItemDisplayName(s, first.Item)),
                first.Count > 1 ? owned(first) : 0, first.Count > 1 ? first.Count : 0)
            : null;
    }

    private RecipeDefinition? RecipeOfTarget(string target)
    {
        var (kind, key) = PathTargets.Parse(target);
        return kind == PathTargetKind.Craft ? _content.GetRecipe(key) : null;
    }

    /// <summary>What making a target once uses up.</summary>
    private List<ItemAmount> CostOf(string target)
    {
        var (kind, key) = PathTargets.Parse(target);
        return kind switch
        {
            PathTargetKind.Craft => _content.GetRecipe(key)?.Inputs,
            PathTargetKind.Module => _content.GetShipModule(key)?.BuildCost,
            PathTargetKind.Ship => _content.GetShip(key)?.CraftCost,
            _ => null,
        } ?? new List<ItemAmount>();
    }

    /// <summary>Test seam: the objective line one step would show now, whatever runs.</summary>
    internal (string Key, string Arg) StepLineForTest(PlayerSession s, string packId, string stepId)
    {
        _ = PlayerPacks; // compiles them once
        var step = _stepByProgressKey[StoryPackKeys.ProgressKey(packId, stepId)];
        var (key, arg) = step.Pack.IsStoryMissions ? MissionStepText(s, step) : (StepChipKey(s, step), string.Empty);
        var chip = WithNeedsOf(s, step, new VegaChip(key, arg, 0, 0, ObjectiveSources.Story, false, packId, stepId));
        return (chip.Key, chip.Arg);
    }
}

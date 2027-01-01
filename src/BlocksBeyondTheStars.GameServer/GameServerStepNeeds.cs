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
/// something behind a blueprint, the objective line names what is missing: the blueprint, then the first missing material, and
/// only then the step's own text. The words are those of the next goal (<see cref="NextGoalRules"/>). Only the line changes:
/// the Journal, the markers and the guided path (whose card lists the parts) keep the step's text.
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
        => s.SupportsGoals && !OnPathStory(s) && Rules.CraftingCostsMaterialsFor(s.State.ModeOverride);

    /// <summary>The chip with the first need of the first target the player may already make, else of the first target. The same
    /// chip when nothing is missing, or when one of the targets needs no blueprint: it can be got in other ways too.</summary>
    private VegaChip WithNeed(PlayerSession s, IReadOnlyList<string> targets, VegaChip chip)
    {
        if (targets.Count == 0 || !TellsStepNeeds(s) || targets.Any(t => _content.PathPlanner.BlueprintOf(t) is null))
        {
            return chip;
        }

        var known = targets.Where(t => s.State.UnlockedBlueprints.Contains(_content.PathPlanner.BlueprintOf(t)!)).ToList();
        if (known.Count == 0)
        {
            return FirstMissingBlueprint(s, _content.PathPlanner.BlueprintOf(targets[0])) is { } plan
                ? chip with { Key = NextGoalRules.BlueprintKey, Arg = plan.Name, Progress = 0, Target = 0 }
                : chip; // the story still hides it
        }

        var owned = OwnedBy(s);
        var missing = known.Select(t => CostOf(t).Find(need => owned(need) < need.Count)).OfType<ItemAmount>().ToList();
        if (missing.Count < known.Count || !s.SupportsPath) // one of them can be made now; an older client has no such text
        {
            return chip;
        }

        var first = missing[0];
        return chip with
        {
            Key = NextGoalRules.PathGetKey,
            Arg = NextGoalRules.Pack(TargetName(s, known[0]), ItemDisplayName(s, first.Item)),
            Progress = first.Count > 1 ? owned(first) : 0,
            Target = first.Count > 1 ? first.Count : 0,
        };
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

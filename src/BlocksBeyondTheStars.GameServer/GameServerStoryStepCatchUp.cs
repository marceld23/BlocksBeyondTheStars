// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Open pack steps that settle themselves without a word: one an update made shorter (#4827: "craft 2 iron ingots" is one craft
/// since the workshop makes two at once), and one the player's rules leave nothing of (#4837: eating where no hunger drains).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>At the join: an open pack step whose saved count already reaches what the step asks for today is done, without
    /// a word. It would otherwise wait for one more of what the player did before the update.</summary>
    private void CompleteStepsAlreadyCounted(PlayerSession s)
    {
        foreach (var (key, count) in s.State.StepProgress.ToList())
        {
            if (count > 0 && _stepByProgressKey.TryGetValue(key, out var step) && step.Event.Length > 0 && count >= step.Required
                && TryGetPlayerPack(step.Pack.Id, out _) && PackRunsFor(s, step.Pack))
            {
                CompleteStep(s, step, silent: true);
            }
        }
    }

    /// <summary>The rules that never change by walking somewhere: what a lesson about food, air or weather needs.</summary>
    private static readonly string[] LessonRules = { StoryWorldPredicates.Hunger, StoryWorldPredicates.Oxygen, StoryWorldPredicates.Hazards };

    /// <summary>#4837: an open lesson about food, air or weather the player's rules switch off closes as skipped, without a word —
    /// a save from before the Sandbox counted as "no hunger" may still hold one. A lesson not reached yet is left out when its
    /// turn comes (<c>feasibleIf</c>).</summary>
    private void CloseStepsTheRulesRuleOut(PlayerSession s)
    {
        var off = LessonRules.Where(rule => !WorldPredicates[rule](s)).ToList();
        if (off.Count == 0)
        {
            return;
        }

        foreach (string key in s.State.StepProgress.Keys.ToList())
        {
            if (_stepByProgressKey.TryGetValue(key, out var step) && TryGetPlayerPack(step.Pack.Id, out _) && PackRunsFor(s, step.Pack)
                && off.Any(rule => AsksForRule(step, rule)))
            {
                MarkStepSkipped(s, step);
            }
        }
    }

    private static bool AsksForRule(CompiledStep step, string rule)
        => step.Def.FeasibleIf?.Contains("world:" + rule) == true || step.Def.Requires?.Contains("world:" + rule) == true;

    /// <summary>#4837: an admin gave the player another mode (<c>/mode</c>): the lessons follow the new rules at once.</summary>
    private void LessonsFollowTheMode(PlayerSession s)
    {
        if (!s.Story.StoryPacksJoined)
        {
            return;
        }

        CloseStepsTheRulesRuleOut(s);
        AdvancePlayer(s);
        SendVegaObjective(s);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What is special about VEGA's projects (#4876–#4881, <c>data/stories/quests</c>), for guided and free players alike: a client
/// without <c>path1</c> has no texts for them and never hears of them, a running step looks again every second whether it is
/// done or cannot be done any more, and a project put aside goes on where the player left it.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The pack of VEGA's projects.</summary>
    internal const string QuestPackId = "quests";

    internal static bool IsQuestPack(string packId) => string.Equals(packId, QuestPackId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the player's client knows this pack at all: a shipped client without <c>path1</c> has no texts for
    /// VEGA's projects — for it the pack does not exist.</summary>
    internal static bool PackShownTo(PlayerSession s, string packId) => s.SupportsPath || !IsQuestPack(packId);

    /// <summary>The chapters a pack's "done" asks for: the mandatory ones; in a pack that has none, every chapter this world
    /// offers the player.</summary>
    internal static List<CompiledChapter> ChaptersThatCount(CompiledPack pack, Func<CompiledChapter, bool> visible)
    {
        var mandatory = pack.Chapters.Where(c => !c.Optional).ToList();
        return mandatory.Count > 0 ? mandatory : pack.Chapters.Where(visible).ToList();
    }

    /// <summary>Every chapter that counts is through — never true for a pack that has nothing to offer.</summary>
    private bool PackThrough(PlayerSession s, CompiledPack pack)
    {
        var counting = ChaptersThatCount(pack, c => ChapterVisible(s, c));
        return counting.Count > 0 && counting.All(c => ChapterFinished(s, c));
    }

    /// <summary>
    /// 1 Hz: a running step of a project asks its <c>alreadyDoneIf</c> again (the titanium plates were bought or given, not
    /// made) and its <c>feasibleIf</c> (a friend salvaged the last wreck): such a step would never see its event, and a project
    /// has no skip for a single step. The walk then skips the infeasible one and puts its stand-in there.
    /// </summary>
    private void RecheckQuestSteps(PlayerSession s)
    {
        if (!s.Joined || s.Spectating || !TryGetPlayerPack(QuestPackId, out var pack) || !PackRunsFor(s, pack))
        {
            return;
        }

        bool changed = false;
        foreach (var step in pack.Chapters.Where(c => ChapterRuns(s, c)).SelectMany(c => c.Steps))
        {
            if (!step.IsDo || !StepActive(s, step) || StepComplete(s, step))
            {
                continue;
            }

            if (step.AlreadyDoneIf is not null && EvaluateStoryCondition(step.AlreadyDoneIf, s))
            {
                CompleteStep(s, step, silent: !StepSpeaksWhenDone(s, step));
                changed = true;
            }
            else if (!EvaluateStoryCondition(step.FeasibleIf, s))
            {
                s.State.StepProgress.Remove(step.ProgressKey);
                s.Story.StepEscalation.Remove(step.ProgressKey);
                _stepListenersDirty = true;
                changed = true;
            }
        }

        if (changed)
        {
            AdvancePack(s, pack);
            SyncStepListeners();
            SendVegaObjective(s);
        }
    }

    /// <summary>A project the player left before its end goes on where they left it: the steps they did count for the new round
    /// (their gifts are given already) — a step whose stand-in was done instead counts as well.</summary>
    private static void ResumeLeftQuest(PlayerSession s, CompiledChapter ch)
    {
        var m = MilestonesOf(s);
        if (!IsQuestPack(ch.Pack.Id) || !m.Contains(StoryPackKeys.ChapterSkipped(ch.Pack.Id, ch.Id)))
        {
            return;
        }

        bool Done(CompiledStep step) => m.Contains(StoryPackKeys.StepDone(step.Pack.Id, step.Id));
        foreach (var step in ch.Steps.Where(st => Done(st) || (st.Alternative is { } stand && Done(stand))))
        {
            m.Add(StoryPackKeys.StepReplay(ch.Pack.Id, step.Id));
        }
    }
}

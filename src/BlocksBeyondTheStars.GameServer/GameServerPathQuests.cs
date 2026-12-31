// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

internal sealed partial class GuidedPathMemory
{
    /// <summary>The project's step and its counts at the last look; another value is progress.</summary>
    public string QuestMark { get; set; } = string.Empty;

    /// <summary>Seconds of play the project had the player's attention and did not move.</summary>
    public int QuestIdleSeconds { get; set; }
}

/// <summary>
/// VEGA's projects on the guided path (#4874, #4875): the quests of <c>data/guided_path.json</c>, in the file's order, one at a
/// time, each a chapter of a story pack.
/// <list type="bullet">
/// <item>A project is <b>behind</b> the player when it is done or skipped, when this world does not have it, or when its pack is
/// switched off or not installed. One whose <c>requires</c> does not hold yet <b>waits</b>: the next one goes first, and it
/// is looked at again before every later start.</item>
/// <item>It is left as a whole, never step by step. After <see cref="QuestLeaveAfterSeconds"/> without progress VEGA offers that
/// once.</item>
/// <item>A project made of a mission chain gets the blueprint of each job with the hand-in of the one before.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The project is behind the player, for good: what opened with it stays open.</summary>
    internal const string PathQuestPrefix = "path:quest:";

    /// <summary>VEGA offered to leave the project.</summary>
    internal const string PathLeavePrefix = "path:leave:";

    /// <summary>What the player had in hand for a job that is not handed in yet: once made it is not asked for again, also when
    /// it is built in.</summary>
    internal const string PathMadePrefix = "path:made:";

    /// <summary>The offer to leave a project for now ({0} = its title), and the button that does it.</summary>
    internal const string LeaveQuestLine = "vega.path.leave_quest";
    internal const string ChoiceLeaveQuest = "ui.vega.choice.leave_quest";

    internal const int QuestLeaveAfterSeconds = 600;

    // ---------------------------------------------------------------------------------------------
    // Which one.
    // ---------------------------------------------------------------------------------------------

    private CompiledChapter? QuestChapter(GuidedPathQuest quest)
        => TryGetPlayerPack(quest.Pack, out var pack) && pack.ChaptersById.TryGetValue(quest.Chapter, out var chapter) ? chapter : null;

    /// <summary>The project a guided player works on, or null — also one they started themselves in the Journal.</summary>
    private (GuidedPathQuest Quest, CompiledChapter Chapter)? RunningQuest(PlayerSession s)
    {
        if (!OnPathStory(s))
        {
            return null;
        }

        foreach (var quest in _content.GuidedPath.Quests)
        {
            if (QuestChapter(quest) is { } chapter && QuestChapterRuns(s, chapter))
            {
                return (quest, chapter);
            }
        }

        return null;
    }

    private bool QuestChapterRuns(PlayerSession s, CompiledChapter chapter) => PackRunsFor(s, chapter.Pack) && ChapterRuns(s, chapter);

    bool IGuidedPathHost.QuestRuns(PlayerSession s, string quest)
        => QuestById(quest) is { } known && QuestChapter(known) is { } chapter && QuestChapterRuns(s, chapter);

    bool IGuidedPathHost.QuestPassed(PlayerSession s, string quest)
        => QuestBehind(s, quest) || (QuestById(quest) is { } known && QuestPassed(s, known));

    private GuidedPathQuest? QuestById(string id) => _content.GuidedPath.Quests.Find(q => q.Id == id);

    private bool IsRunningQuest(PlayerSession s, CompiledChapter chapter) => chapter.Optional && RunningQuest(s)?.Chapter == chapter;

    /// <summary>The project's open step, or null while it waits.</summary>
    private CompiledStep? QuestStepOf(PlayerSession s, CompiledChapter chapter)
        => chapter.Steps.Find(st => st.IsDo && StepActive(s, st) && !StepComplete(s, st) && StepRunsForClient(s, st)) is { } step && !StepWaits(s, step)
            ? step
            : null;

    /// <summary>The project's place on the objective line, or null.</summary>
    private PackObjective? QuestObjective(PlayerSession s)
    {
        if (RunningQuest(s) is not { } quest)
        {
            return null;
        }

        if (QuestStepOf(s, quest.Chapter) is not { } step)
        {
            return WaitingCourseObjective(s, quest.Chapter.Pack) is { } waits && waits.ChapterId == quest.Chapter.Id ? waits : null;
        }

        string key = StepChipKey(s, step);
        s.State.StepProgress.TryGetValue(step.ProgressKey, out int count);
        string source = step.IsMission ? ObjectiveSources.Mission : step.Pack.IsTutorial ? ObjectiveSources.Tutorial : ObjectiveSources.Story;
        return key.Length > 0 ? new PackObjective(step.Pack.Id, key, count, step.Required, source, step.Id, ChapterId: step.Chapter.Id) : null;
    }

    /// <summary>The project is over for the player now. A pack that is not installed counts, or its themes would never open; a
    /// chapter missing from an installed pack does not — that is a mistake in the data, and the project just never starts.</summary>
    private bool QuestPassed(PlayerSession s, GuidedPathQuest quest)
        => !TryGetPlayerPack(quest.Pack, out var pack)
           || PackSwitchedOff(s, pack)
           || (QuestChapter(quest) is { } chapter && (ChapterDoneOrSkipped(s, chapter) || !ChapterVisible(s, chapter)));

    /// <summary>By the player or the world. A side story that has only not begun yet is not switched off; a training the player
    /// would have to ask for is — VEGA does not begin it for the sake of one course.</summary>
    private bool PackSwitchedOff(PlayerSession s, CompiledPack pack)
        => pack.IsTutorial ? !StoryPackEnabledFor(s, pack.Id) : PackOptedOut(s, pack) || StoryPackDisabledInWorld(pack.Id);

    private static bool QuestBehind(PlayerSession s, string questId) => s.State.Milestones.Contains(PathQuestPrefix + questId);

    // ---------------------------------------------------------------------------------------------
    // The pass.
    // ---------------------------------------------------------------------------------------------

    /// <summary>1 Hz per guided player whose story runs: notes what is behind them, starts the next project or helps along the
    /// running one.</summary>
    private void TickPathQuests(PlayerSession s)
    {
        foreach (var quest in _content.GuidedPath.Quests)
        {
            if (!QuestBehind(s, quest.Id) && QuestPassed(s, quest))
            {
                s.State.Milestones.Add(PathQuestPrefix + quest.Id);
                s.Story.Path.Dirty = true;
                _repo.SavePlayer(s.State);
            }
        }

        if (RunningQuest(s) is not { } running)
        {
            StartNextQuest(s);
            return;
        }

        GiveNextWorkPlan(s);
        foreach (var (_, workshop) in RunningWorkshops(s))
        {
            NoteMadeForJob(s, QuestStepOf(s, workshop));
        }

        if (QuestStepOf(s, running.Chapter) is { } step)
        {
            TickLeaveOffer(s, running.Quest, step);
        }
    }

    /// <summary>Starts the first project the player may begin, in a moment when VEGA has been quiet.</summary>
    private void StartNextQuest(PlayerSession s)
    {
        if (_uptime - s.Story.Help.LineAt < BesideMissionQuietSeconds || !MissionStartAllowed(s))
        {
            return;
        }

        int section = PathSectionIndex(s);
        foreach (var quest in _content.GuidedPath.Quests)
        {
            if (_content.GuidedPath.Sections.FindIndex(x => x.Id == quest.From) is not (>= 0 and int from) || from > section
                || QuestPassed(s, quest) || QuestChapter(quest) is not { } chapter || !StartsPackFor(s, chapter.Pack))
            {
                continue;
            }

            foreach (string blueprint in quest.StartGifts)
            {
                GivePathBlueprint(s, blueprint); // before the conditions: they may ask for it
            }

            if (!EvaluateStoryCondition(chapter.Requires, s))
            {
                continue;
            }

            if (StartChapter(s, chapter))
            {
                _log.Info($"Project '{quest.Id}' started for '{s.State.Name}'.");
                return;
            }
        }
    }

    /// <summary>The pack runs for the player — or starts now, where it may. The training starts by its own rule only.</summary>
    private bool StartsPackFor(PlayerSession s, CompiledPack pack)
    {
        if (!pack.IsTutorial && !PackStarted(s, pack) && CanStartPackOnRequest(s, pack))
        {
            StartPack(s, pack, playIntro: false);
        }

        return PackRunsFor(s, pack);
    }

    // ---------------------------------------------------------------------------------------------
    // A project made of jobs (the Crystal workshop).
    // ---------------------------------------------------------------------------------------------

    private GuidedPathWorkOrder? WorkOrderOf(string missionId)
        => _content.GuidedPath.Quests.SelectMany(q => q.Orders).FirstOrDefault(o => o.Mission == missionId);

    /// <summary>The blueprint of the first job that is not handed in yet.</summary>
    private void GiveWorkPlan(PlayerSession s, GuidedPathQuest quest)
    {
        if (quest.Orders.Find(o => !s.State.Missions.Any(m => m.MissionId == o.Mission && m.Status == MissionStatus.TurnedIn)) is { Gives.Length: > 0 } next)
        {
            GivePathBlueprint(s, next.Gives);
        }
    }

    /// <summary>Every project made of jobs that runs, whoever started it — also beside another project.</summary>
    private IEnumerable<(GuidedPathQuest Quest, CompiledChapter Chapter)> RunningWorkshops(PlayerSession s)
    {
        foreach (var quest in _content.GuidedPath.Quests)
        {
            if (quest.Orders.Count > 0 && OnPathStory(s) && QuestChapter(quest) is { } chapter && QuestChapterRuns(s, chapter))
            {
                yield return (quest, chapter);
            }
        }
    }

    /// <summary>The same for what runs: at the start and with a hand-in, before anybody hears of it — the next step's line must
    /// not ask for research — and in every pass, for a player who came to the path in the middle.</summary>
    private void GiveNextWorkPlan(PlayerSession s)
    {
        foreach (var (quest, _) in RunningWorkshops(s))
        {
            GiveWorkPlan(s, quest);
        }
    }

    /// <summary>A mission was handed in: its parts are history, and the next job's blueprint is due.</summary>
    private void WorkHandedIn(PlayerSession s, string missionId)
    {
        s.State.Milestones.RemoveWhere(m => m.StartsWith(PathMadeKey(missionId, string.Empty), StringComparison.Ordinal));
        GiveNextWorkPlan(s);
    }

    private static string PathMadeKey(string missionId, string recipe) => PathMadePrefix + missionId + ":" + recipe;

    private void NoteMadeForJob(PlayerSession s, CompiledStep? step)
    {
        if (step is not { IsMission: true } || WorkOrderOf(step.Args[0]) is not { } job)
        {
            return;
        }

        foreach (string key in job.Build)
        {
            if (_content.GetRecipe(key)?.Outputs.FirstOrDefault() is { } made && CarriedOf(s, made.Item) > 0
                && s.State.Milestones.Add(PathMadeKey(job.Mission, key)))
            {
                s.Story.Path.Dirty = true;
                _repo.SavePlayer(s.State);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Leaving it.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The step belongs to the project a guided player works on: it is not skipped alone, and VEGA does not offer
    /// that.</summary>
    private bool LeavesAsAWhole(PlayerSession s, CompiledStep step) => IsRunningQuest(s, step.Chapter);

    /// <summary>Offers once to leave the project. The time only counts while it is the player's task (an order, a mission or a
    /// pinned story goes before it) and they are playing.</summary>
    private void TickLeaveOffer(PlayerSession s, GuidedPathQuest quest, CompiledStep step)
    {
        var path = s.Story.Path;
        string mark = QuestMarkOf(s, step);
        if (mark != path.QuestMark)
        {
            path.QuestMark = mark;
            path.QuestIdleSeconds = 0;
        }

        if (_uptime - path.Clock.MovedAt >= StoryHelpAwaySeconds || !HasTheObjectiveLine(s, step))
        {
            return;
        }

        path.QuestIdleSeconds++;
        if (path.QuestIdleSeconds < QuestLeaveAfterSeconds || _uptime - s.Story.Help.LineAt < StoryHelpQuietSeconds
            || !s.State.Milestones.Add(PathLeavePrefix + quest.Id))
        {
            return;
        }

        _repo.SavePlayer(s.State);
        SendPackLine(s, step.Pack, LeaveQuestLine, Localize(s.Locale, step.Chapter.Def.TitleKey ?? string.Empty), choices: new[]
        {
            ShipAiChoices.Encode(ChoiceKeepTrying, ShipAiChoices.Continue, step.Pack.Id),
            ShipAiChoices.Encode(ChoiceLeaveQuest, StoryPackActions.SkipStep, step.Pack.Id, step.Id), // the one skip word a client knows; it leaves the project (SkipStep)
        });
    }

    private static string QuestMarkOf(PlayerSession s, CompiledStep step)
    {
        s.State.StepProgress.TryGetValue(step.ProgressKey, out int count);
        string mark = step.ProgressKey + "|" + count.ToString(CultureInfo.InvariantCulture);
        return step.IsMission && s.State.Missions.FirstOrDefault(m => m.MissionId == step.Args[0]) is { } job
            ? mark + "|" + job.Status + "|" + string.Join(",", job.ObjectiveProgress)
            : mark;
    }

    /// <summary>Test seam: the project the player works on, or null.</summary>
    internal string? RunningQuestForTest(PlayerSession s) => RunningQuest(s)?.Quest.Id;
}

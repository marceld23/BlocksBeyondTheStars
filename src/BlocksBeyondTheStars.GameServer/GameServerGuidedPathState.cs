// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

internal partial interface IGuidedPathHost
{
    /// <summary>The index of the player's section in <c>data/guided_path.json</c>.</summary>
    int PathSectionOf(PlayerSession s);

    /// <summary>Fills in what the player works on now, and which projects and themes are behind them.</summary>
    void FillPath(PlayerSession s, GuidedPathState state);

    /// <summary>The project (its id in <c>data/guided_path.json</c>) is behind the player for good: done, skipped, not in this
    /// world, or its pack switched off by the player or the world.</summary>
    bool QuestPassed(PlayerSession s, string quest);

    /// <summary>The project's chapter runs for the player, whoever started it.</summary>
    bool QuestRuns(PlayerSession s, string quest);

    /// <summary>The player just switched to the path: gifts and orders come at once, not with the next pass.</summary>
    void OnPathChosen(PlayerSession s);
}

/// <summary>Where a guided player is and what they work on (#4869): the section, the order of the objective line (#4871) and the
/// content of <see cref="GuidedPathState"/>.</summary>
public sealed partial class GameServer
{
    // ---------------------------------------------------------------------------------------------
    // The section.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// The training until the story starts. Then the section of the first open order, so that nobody is sent on without their
    /// drill; without one the section of the player's chapter. Never backwards, except for an order that was reopened.
    /// </summary>
    private int PathSectionIndex(PlayerSession s)
    {
        if (_story is null || !StoryTrackStarted(s))
        {
            return 0;
        }

        var sections = _content.GuidedPath.Sections;
        int chapter = TrackChapterIndex(s);
        if (!_storyState.GuardianDefeated && StoryMissionsPack is { } pack)
        {
            foreach (var (section, order) in PathOrdersIn(pack))
            {
                if (order.StoryChapterIndex <= chapter && !ChapterDoneOrSkipped(s, order.Chapter))
                {
                    return sections.IndexOf(section);
                }
            }
        }

        string id = ChapterAt(chapter)?.Id ?? string.Empty;
        return Math.Max(FurthestPathSection(s), Math.Max(0, sections.FindIndex(x => x.Chapters.Contains(id))));
    }

    /// <summary>The last section the player ever was in, or -1.</summary>
    private int FurthestPathSection(PlayerSession s)
        => _content.GuidedPath.Sections.FindLastIndex(x => s.State.Milestones.Contains(PathSectionPrefix + x.Id));

    int IGuidedPathHost.PathSectionOf(PlayerSession s) => PathSectionIndex(s);

    // ---------------------------------------------------------------------------------------------
    // The objective line (#4871).
    // ---------------------------------------------------------------------------------------------

    /// <summary>The first ranks of the objective line for a guided player whose story runs: finale, the pinned story, the order and
    /// the chapter's mission, the project, a mission kept from an earlier chapter (its marker may be far away for hours), the
    /// training, and only then the chapter's leads. What follows is everybody's
    /// (<see cref="StoryChipCandidates"/>).</summary>
    private IEnumerable<VegaChip> GuidedChipCandidates(PlayerSession s, bool tutorialActive)
    {
        bool finale = FinaleOpen && !PathOrderLeadsToFinale(s);
        var story = StoryChip(s, tutorialActive);
        if (finale)
        {
            yield return story;
        }

        if (s.State.TrackedStoryId.Length > 0 && PinnedChip(s, tutorialActive) is { } pinned)
        {
            yield return pinned;
        }

        bool task = !finale && story.StepId.Length > 0;
        bool kept = task && IsKeptFromEarlier(s, story);
        if (task && !kept)
        {
            yield return story;
        }

        if (QuestObjective(s) is { } quest)
        {
            yield return PackChipWithNeeds(s, PackChip(quest, tutorialActive)); // #4908
        }

        if (kept)
        {
            yield return story;
        }

        if (BasicTrainingObjective(s) is { } basic)
        {
            yield return PackChip(basic, tutorialActive);
        }

        if (!finale && !task && story.Key.Length > 0)
        {
            yield return story;
        }
    }

    /// <summary>The chip's mission belongs to a chapter the player has left behind, and it is not the path's order.</summary>
    private bool IsKeptFromEarlier(PlayerSession s, VegaChip chip)
        => StepOfChip(chip) is { } step && MissionOf(step.Chapter) is { } mission && mission != RunningPathOrder(s)
           && mission.StoryChapterIndex != TrackChapterIndex(s);

    /// <summary>The story's chip with the step behind it, for the path's page: the mission's step, else the chapter.</summary>
    private VegaChip WithStoryStep(PlayerSession s, VegaChip chip)
    {
        bool waits = StoryWaitingFor() is not null && RunningPathOrder(s) is null;
        return !waits && MissionsOnTheLine(s) && MissionChipStep(s) is { } step
            ? chip with { StepId = step.Id, ChapterId = step.Chapter.Id }
            : chip with { ChapterId = ChapterAt(TrackChapterIndex(s))?.Id ?? string.Empty };
    }

    // ---------------------------------------------------------------------------------------------
    // The message.
    // ---------------------------------------------------------------------------------------------

    void IGuidedPathHost.FillPath(PlayerSession s, GuidedPathState state)
    {
        state.Orders = PathOrdersNow(s);
        state.QuestsThrough = _content.GuidedPath.Quests.Where(q => QuestBehind(s, q.Id)).Select(q => q.Id).ToArray();
        state.OpenThemes = _content.GuidedPath.Themes.Where(t => ThemeOpen(s, t)).Select(t => t.Id).ToArray();
        if (!s.State.AboardShip && s.Ships.TryGetValue(s.ActiveShipId, out var ship)) // the ship CarriedOf counts
        {
            state.HoldTold = true;
            state.Hold = DumpInventory(ship.Cargo);
        }

        state.StationsTold = true; // #4908
        state.Stations = GatedStations
            .Where(x => (StationBlockFor(x) is { } block && CounterOf(s.State, AchievementCounters.Craft(block)) > 0)
                        || (StationModuleFor(x) is { } module && ShipOf(s).HasModule(module)))
            .Select(static x => x.ToString().ToLowerInvariant()).ToArray();
    }

    /// <summary>A theme opens with a project that is behind the player, or with a section they reached — also when a reopened order
    /// took them back since.</summary>
    private bool ThemeOpen(PlayerSession s, GuidedPathTheme theme)
    {
        if (theme.Opens.StartsWith(GuidedPathTheme.QuestPrefix, StringComparison.Ordinal))
        {
            return QuestBehind(s, theme.Opens.Substring(GuidedPathTheme.QuestPrefix.Length));
        }

        int from = _content.GuidedPath.Sections.FindIndex(x => theme.Opens == GuidedPathTheme.SectionPrefix + x.Id);
        return from >= 0 && FurthestPathSection(s) >= from; // a section passed over in one go counts
    }

    /// <summary>What to do now: the objective line first, whatever it says; then the order and the project; then every other
    /// running step that asks for something to be made.</summary>
    private NetPathOrder[] PathOrdersNow(PlayerSession s)
    {
        var orders = new List<NetPathOrder>();
        var chip = LiveVegaChip(s);
        var first = StepOfChip(chip);
        if (chip.Key.Length > 0)
        {
            var order = first is null ? new NetPathOrder { PackId = chip.PackId, ChapterId = chip.ChapterId } : PathOrderOf(s, first);
            order.TextKey = chip.Key;
            order.TextArgs = chip.Arg.Length > 0 ? new[] { chip.Arg } : Array.Empty<string>();
            orders.Add(order);
        }

        foreach (var step in RunningPathSteps(s, out int named))
        {
            named--;
            if (step == first)
            {
                continue;
            }

            var order = PathOrderOf(s, step);
            if (named >= 0 || order.Targets.Length > 0)
            {
                orders.Add(order);
            }
        }

        return orders.ToArray();
    }

    private NetPathOrder PathOrderOf(PlayerSession s, CompiledStep step)
    {
        var (key, arg) = step.Pack.IsStoryMissions ? MissionStepText(s, step) : (StepChipKey(s, step), string.Empty);
        var targets = TargetsOf(s, step);
        return new NetPathOrder
        {
            PackId = step.Pack.Id,
            ChapterId = step.Chapter.Id,
            StepId = step.Id,
            TitleKey = (MissionOf(step.Chapter) is { } mission ? mission.Def.TitleKey : step.Chapter.Optional ? step.Chapter.Def.TitleKey : null) ?? string.Empty,
            TextKey = key,
            TextArgs = arg.Length > 0 ? new[] { arg } : Array.Empty<string>(),
            Targets = targets.Select(t => t.Target).ToArray(),
            Counts = targets.Select(t => t.Count).ToArray(),
        };
    }

    private CompiledStep? StepOfChip(VegaChip chip)
        => chip.StepId.Length > 0 && _stepByProgressKey.TryGetValue(StoryPackKeys.ProgressKey(chip.PackId, chip.StepId), out var step) ? step : null;

    /// <summary>The open step of everything the player works on: the order and the project (<paramref name="named"/> of them), then
    /// the story's missions, the lessons, the courses and the side stories.</summary>
    private List<CompiledStep> RunningPathSteps(PlayerSession s, out int named)
    {
        var steps = new List<CompiledStep>();
        void Add(CompiledStep? step)
        {
            if (step is not null && !steps.Contains(step))
            {
                steps.Add(step);
            }
        }

        Add(RunningPathOrder(s) is { } order ? CurrentStepOf(s, order) : null);
        Add(RunningQuest(s) is { } quest ? QuestStepOf(s, quest.Chapter) : null);
        named = steps.Count;
        if (StoryMissionsRunFor(s, out var missions))
        {
            missions.Missions.ForEach(m => Add(ChapterRuns(s, m.Chapter) ? CurrentStepOf(s, m) : null));
        }

        foreach (var pack in PlayerPacks)
        {
            Add(ChipStepOf(s, pack, optional: false));
            Add(ChipStepOf(s, pack, optional: true));
        }

        return steps;
    }
}

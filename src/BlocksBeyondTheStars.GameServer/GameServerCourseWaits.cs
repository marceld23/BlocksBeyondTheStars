// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A course that waits says what it waits for (#4839). The player started it, and its next step needs another course or a
/// blueprint first (an unmet <c>requires</c>). It has no step then, so its place on the objective line and its row in the Journal
/// name what comes first.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>What a waiting course needs: the text for the line, and the locale key of the course's or the blueprint's name.</summary>
    internal readonly record struct CourseNeed(string GoalKey, string NameKey, string Id);

    /// <summary>The objective of a tutorial pack whose running course waits, or null. A client without the goal texts gets
    /// none, as before.</summary>
    private PackObjective? WaitingCourseObjective(PlayerSession s, CompiledPack pack)
    {
        if (!s.SupportsGoals || !pack.IsTutorial || !PackRunsFor(s, pack))
        {
            return null;
        }

        foreach (var ch in pack.Chapters)
        {
            if (ch.Optional && ChapterRuns(s, ch) && NeedOf(s, ch) is { } need)
            {
                return new PackObjective(pack.Id, need.GoalKey, 0, 0, ObjectiveSources.Tutorial, Arg: LocalizedName(s.Locale, need.NameKey, need.Id), ChapterId: ch.Id);
            }
        }

        return null;
    }

    /// <summary>What a running course waits for: the first course in its way the player can start now, else a blueprint; null
    /// while it has an open step.</summary>
    internal CourseNeed? NeedOf(PlayerSession s, CompiledChapter ch)
    {
        foreach (var step in ch.Steps)
        {
            if (StepComplete(s, step) || !step.IsDo || step.IsAlternative || !StepRunsForClient(s, step))
            {
                continue;
            }

            return StepActive(s, step) || step.Requires is not { } condition ? null : MissingIn(s, condition, deeper: true);
        }

        return null;
    }

    private CourseNeed? MissingIn(PlayerSession s, StoryCondition condition, bool deeper)
    {
        if (EvaluateStoryCondition(condition, s))
        {
            return null;
        }

        switch (condition.Kind)
        {
            case StoryConditionKind.All or StoryConditionKind.Any:
                var needs = condition.Children.Select(child => MissingIn(s, child, deeper)).OfType<CourseNeed>().ToList();
                return needs.Count == 0 ? null : needs.OrderBy(static n => n.GoalKey == NextGoalRules.CourseKey ? 0 : 1).First();
            case StoryConditionKind.Blueprint:
                return _content.Blueprints.TryGetValue(condition.Id, out var bp) && !BlueprintHiddenFor(s, bp)
                    ? new CourseNeed(NextGoalRules.CourseBlueprintKey, bp.NameKey, bp.Key)
                    : null;
            case StoryConditionKind.Chapter or StoryConditionKind.Step when CourseOf(condition) is { } course && !ChapterRuns(s, course):
                if (!EvaluateStoryCondition(course.Requires, s))
                {
                    return deeper ? MissingIn(s, course.Requires!, deeper: false) : null; // locked itself: what opens it
                }

                return ChapterVisible(s, course) && !ChapterSpentFor(s, course)
                    ? new CourseNeed(NextGoalRules.CourseKey, course.Def.TitleKey ?? string.Empty, course.Id)
                    : null;
            default:
                return null;
        }
    }

    /// <summary>The course a condition asks for, by itself or by one of its steps.</summary>
    private CompiledChapter? CourseOf(StoryCondition condition)
        => PlayerPacks.FirstOrDefault(p => string.Equals(p.Id, condition.PackId, StringComparison.OrdinalIgnoreCase))?.Chapters
            .FirstOrDefault(c => c.Optional && (condition.Kind == StoryConditionKind.Chapter
                ? c.Id == condition.Id
                : c.Steps.Any(st => st.Id == condition.Id)));
}

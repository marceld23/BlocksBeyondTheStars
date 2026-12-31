// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA keeps for later on the guided path (#4871): <c>holdHints</c> and <c>holdCourses</c> of
/// <c>data/guided_path.json</c>. A held hint is not burned and a held course not offered, so both come later by themselves.</summary>
internal sealed partial class GuidedPathSystem
{
    /// <summary>The milestone of a section the player reached (<c>path:section:&lt;id&gt;</c>).</summary>
    internal const string SectionMilestone = "path:section:";

    public bool HoldsHint(PlayerSession s, string hintId)
        => Path.HoldHints.TryGetValue(hintId, out string? until) && GuidedFor(s) && !Reached(s, until);

    public bool HoldsCourse(PlayerSession s, string courseId)
        => Path.HoldCourses.TryGetValue(courseId, out string? until) && GuidedFor(s) && !Reached(s, until);

    /// <summary>A mission of a project's chain is no next goal before the project's turn. It can still be taken.</summary>
    internal bool HoldsMission(PlayerSession s, string missionId)
        => Path.Quests.Find(q => q.Orders.Exists(o => o.Mission == missionId)) is { } quest && GuidedFor(s) && !QuestBegun(s, quest);

    /// <summary>Whether the player's path has come to this section or project. A section once reached stays reached, also when an
    /// earlier order is opened again.</summary>
    private bool Reached(PlayerSession s, string id)
    {
        int wanted = Path.Sections.FindIndex(x => x.Id == id);
        if (wanted < 0)
        {
            return Path.Quests.Find(q => q.Id == id) is not { } quest || QuestBegun(s, quest);
        }

        string section = SectionOf(s);
        return Path.Sections.Skip(wanted).Any(x => x.Id == section || s.State.Milestones.Contains(SectionMilestone + x.Id));
    }

    /// <summary>The project was started, or is behind the player: done, skipped, or its pack switched off by them.</summary>
    private static bool QuestBegun(PlayerSession s, GuidedPathQuest quest)
    {
        var m = s.State.Milestones;
        return m.Contains(StoryPackKeys.ChapterActive(quest.Pack, quest.Chapter)) || m.Contains(StoryPackKeys.ChapterDone(quest.Pack, quest.Chapter))
               || m.Contains(StoryPackKeys.ChapterSkipped(quest.Pack, quest.Chapter)) || m.Contains(StoryPackKeys.OptOut(quest.Pack));
    }
}

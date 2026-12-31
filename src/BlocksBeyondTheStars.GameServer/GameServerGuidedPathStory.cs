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

internal sealed partial class GuidedPathMemory
{
    /// <summary>VEGA said this session that a reward waits for room.</summary>
    public bool RewardWaitSaid { get; set; }
}

/// <summary>
/// The story's side of the guided path (#4872, #4873, #4874).
/// <list type="bullet">
/// <item><b>Gifts.</b> When a section of <c>data/guided_path.json</c> begins, VEGA hands over its blueprints
/// (<see cref="GivePathGifts"/>). A gift is not research: it pays no chapter bonus.</item>
/// <item><b>Orders.</b> The section's story mission does not lapse with its chapter while the player's setting is the path
/// (<see cref="StaysOpen"/>). Orders come one at a time, beside the chapter's own mission, until the Guardian is beaten.</item>
/// <item><b>Rewards.</b> Once per section, for an order that was really played.</item>
/// <item><b>The start.</b> A player who does not get on with the training gets the story after an hour of play.</item>
/// </list>
/// Everything that lasts is a milestone of the player; nothing here applies to a free player.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The path was in force in the last pass. Its return is when orders are reopened and old deeds are looked at.</summary>
    internal const string PathOnKey = "path:on";

    internal const string PathSectionPrefix = "path:section:";
    internal const string PathGiftPrefix = "path:gift:";
    internal const string PathRewardPrefix = "path:reward:";

    /// <summary>Behind a reward key: earned, waiting for room.</summary>
    internal const string PathRewardDue = ":due";

    /// <summary>The player skipped this order themselves: it stays skipped.</summary>
    internal const string PathSkippedPrefix = "path:skipped:";

    /// <summary>Said when VEGA starts the story for a player who is still in the training.</summary>
    internal const string PathStoryStartsLine = "vega.path.story_starts";

    /// <summary>Seconds of play after which the story starts whatever the training says.</summary>
    internal const int PathStoryAfterSeconds = 3600;

    /// <summary>The same for a player who knows <see cref="PathStoryKnowledge"/> already.</summary>
    internal const int PathStoryEarlySeconds = 1800;

    internal const int PathStoryKnowledge = 45;

    // ---------------------------------------------------------------------------------------------
    // Who and which.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The path is in force and the player's story runs: everything below is about these players.</summary>
    private bool OnPathStory(PlayerSession s) => _story is not null && StoryTrackStarted(s) && _guidedPathSystem.GuidedFor(s);

    private bool IsPathOrder(string missionId) => _content.GuidedPath.Sections.Exists(x => x.Order == missionId);

    /// <summary>The sections with an order the active story has, in the file's order.</summary>
    private IEnumerable<(GuidedPathSection Section, CompiledMission Order)> PathOrdersIn(CompiledPack pack)
    {
        foreach (var section in _content.GuidedPath.Sections)
        {
            if (section.Order is { Length: > 0 } id && pack.Missions.Find(m => m.Id == id) is { } order)
            {
                yield return (section, order);
            }
        }
    }

    /// <summary>The mission is handed out by the path now, not by the chapter.</summary>
    private bool RunsAsPathOrder(PlayerSession s, CompiledMission mission)
        => !_storyState.GuardianDefeated && IsPathOrder(mission.Id) && _guidedPathSystem.GuidedFor(s);

    /// <summary>The mission outlives its chapter. For an order the SETTING decides, not whether the path is in force: an evening
    /// with an older client must not cost anybody their radar.</summary>
    private bool StaysOpen(PlayerSession s, CompiledMission mission) => mission.Keep || OutlivesAsPathOrder(s, mission);

    private bool OutlivesAsPathOrder(PlayerSession s, CompiledMission mission)
        => !_storyState.GuardianDefeated && IsPathOrder(mission.Id) && _guidedPathSystem.SettingGuided(s);

    /// <summary>The order the player works on, or null.</summary>
    private CompiledMission? RunningPathOrder(PlayerSession s)
    {
        if (_storyState.GuardianDefeated || !_guidedPathSystem.GuidedFor(s) || !StoryMissionsRunFor(s, out var pack))
        {
            return null;
        }

        foreach (var (_, order) in PathOrdersIn(pack))
        {
            if (ChapterRuns(s, order.Chapter))
            {
                return order;
            }
        }

        return null;
    }

    /// <summary>The finale is open, but the ship cannot jump there: the order on the way comes before it.</summary>
    private bool PathOrderLeadsToFinale(PlayerSession s) => FinaleOpen && FinaleNeedsJump(s) && RunningPathOrder(s) is not null;

    /// <summary>Whether a mission may stand on the objective line at all: not over the open finale.</summary>
    private bool MissionsOnTheLine(PlayerSession s) => !FinaleOpen || PathOrderLeadsToFinale(s);

    /// <summary>What an order is for is there already: the drill, or the module in any of the player's ships.</summary>
    private bool PathGoalHolds(PlayerSession s, CompiledMission order)
        => LastTaskOf(order) is { } last
           && (last.LeadKind == StoryLeadTypes.Module
               ? FittedInAnyShip(s, last.LeadArg)
               : last.AlreadyDoneIf is not null && EvaluateStoryCondition(last.AlreadyDoneIf, s));

    private static CompiledStep? LastTaskOf(CompiledMission mission)
        => mission.Chapter.Steps.LastOrDefault(st => st.IsDo && !st.IsAlternative);

    // ---------------------------------------------------------------------------------------------
    // Gifts.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Hands over the blueprints of every section whose first chapter the player reached, all at once. Asked again and
    /// again; costs a few lookups when nothing is due.</summary>
    private void GivePathGifts(PlayerSession s)
    {
        if (!OnPathStory(s))
        {
            return;
        }

        int current = TrackChapterIndex(s);
        foreach (var section in _content.GuidedPath.Sections)
        {
            if (section.Gifts.Count == 0 || section.Chapters.Count == 0
                || StoryChapters.IndexOf(_story!, section.Chapters[0]) is not (>= 0 and int from) || from > current)
            {
                continue;
            }

            foreach (string blueprint in section.Gifts)
            {
                GivePathBlueprint(s, blueprint);
            }
        }
    }

    /// <summary>A blueprint from VEGA. The note is written first: what the blueprint closes must already know that it was a
    /// gift.</summary>
    private void GivePathBlueprint(PlayerSession s, string key)
    {
        if (s.State.UnlockedBlueprints.Contains(key))
        {
            return;
        }

        s.State.Milestones.Add(PathGiftPrefix + key);
        if (!GiveBlueprint(s, key))
        {
            s.State.Milestones.Remove(PathGiftPrefix + key);
        }
    }

    /// <summary>The lead was not followed but given away: no bonus for the chapter, no memory.</summary>
    private static bool FollowedByGift(PlayerSession s, ResolvedStoryLead lead)
        => lead.Kind == StoryLeadTypes.Research && s.State.Milestones.Contains(PathGiftPrefix + lead.Arg);

    // ---------------------------------------------------------------------------------------------
    // Orders.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Hands out the first open order whose chapter the player reached, when none runs. Returns whether anything
    /// changed.</summary>
    private bool StartPathOrder(PlayerSession s, CompiledPack pack, int current)
    {
        if (_storyState.GuardianDefeated || !_guidedPathSystem.GuidedFor(s) || RunningPathOrder(s) is not null || !MissionStartAllowed(s))
        {
            return false;
        }

        foreach (var (section, order) in PathOrdersIn(pack))
        {
            if (order.StoryChapterIndex > current || ChapterDoneOrSkipped(s, order.Chapter))
            {
                continue;
            }

            GivePathGifts(s); // before the first step speaks: it must not ask for research
            if (PathGoalHolds(s, order))
            {
                OwePathNothing(s, section);
            }

            if (EvaluateStoryCondition(order.FeasibleIf, s))
            {
                BeginMission(s, order);
            }
            else
            {
                CompleteChapter(s, order.Chapter, skipped: true, silent: true);
            }

            return true;
        }

        return false;
    }

    /// <summary>Orders that lapsed while the player went without the path come back — not one they skipped themselves, and not one
    /// whose goal they reached another way.</summary>
    private void ReopenPathOrders(PlayerSession s)
    {
        if (_storyState.GuardianDefeated || StoryMissionsPack is not { } pack)
        {
            return;
        }

        var m = MilestonesOf(s);
        foreach (var (_, order) in PathOrdersIn(pack))
        {
            string skipped = StoryPackKeys.ChapterSkipped(pack.Id, order.Id);
            if (!m.Contains(skipped) || m.Contains(PathSkippedPrefix + order.Id) || PathGoalHolds(s, order))
            {
                continue;
            }

            m.Remove(skipped);
            foreach (var step in order.Chapter.Steps)
            {
                if (m.Remove(StoryPackKeys.StepSkipped(pack.Id, step.Id)))
                {
                    s.State.StepTimes.Remove(step.ProgressKey); // it will be through again, and that is the time that counts
                }
            }
        }
    }

    /// <summary>The player's own skip of a mission: an order skipped like that never comes back.</summary>
    private void NotePathOrderSkippedByHand(PlayerSession s, CompiledChapter? mission)
    {
        if (mission is not null && IsPathOrder(mission.Id)
            && MilestonesOf(s).Contains(StoryPackKeys.ChapterSkipped(mission.Pack.Id, mission.Id))
            && MilestonesOf(s).Add(PathSkippedPrefix + mission.Id))
        {
            _repo.SavePlayer(s.State);
        }
    }

    /// <summary>Whether a finished mission counts as played: any step done — for an order the last one, since a gift closes the
    /// first.</summary>
    private bool MissionWasPlayed(PlayerSession s, CompiledMission mission)
    {
        var m = MilestonesOf(s);
        string packId = mission.Chapter.Pack.Id;
        return IsPathOrder(mission.Id) && _guidedPathSystem.SettingGuided(s)
            ? LastTaskOf(mission) is { } last && m.Contains(StoryPackKeys.StepDone(packId, last.Id))
            : mission.Chapter.Steps.Any(st => m.Contains(StoryPackKeys.StepDone(packId, st.Id)));
    }

    // ---------------------------------------------------------------------------------------------
    // Rewards.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The section's reward is not to be had any more.</summary>
    private static void OwePathNothing(PlayerSession s, GuidedPathSection section)
    {
        if (section.Reward.Count > 0 && !s.State.Milestones.Contains(PathRewardPrefix + section.Id + PathRewardDue))
        {
            s.State.Milestones.Add(PathRewardPrefix + section.Id);
        }
    }

    private static void OwePathReward(PlayerSession s, GuidedPathSection section)
    {
        if (section.Reward.Count > 0 && !s.State.Milestones.Contains(PathRewardPrefix + section.Id))
        {
            s.State.Milestones.Add(PathRewardPrefix + section.Id + PathRewardDue);
        }
    }

    /// <summary>A mission was finished by playing: the path owes the reward of its section if it was an order.</summary>
    private void NotePathOrderPlayed(PlayerSession s, CompiledMission mission)
    {
        if (RunsAsPathOrder(s, mission) && _content.GuidedPath.Sections.Find(x => x.Order == mission.Id) is { } section)
        {
            OwePathReward(s, section);
            PayPathRewards(s);
        }
    }

    /// <summary>Pays what is owed. Without room it stays owed, and VEGA says so once a session.</summary>
    private void PayPathRewards(PlayerSession s)
    {
        if (!_guidedPathSystem.GuidedFor(s))
        {
            return;
        }

        var m = s.State.Milestones;
        foreach (var section in _content.GuidedPath.Sections)
        {
            string paid = PathRewardPrefix + section.Id;
            if (section.Reward.Count == 0 || !m.Remove(paid + PathRewardDue))
            {
                continue;
            }

            m.Add(paid); // first the note, then the goods: they are saved together
            if (HandOver(s, section.Reward))
            {
                Send(s, new ServerMessage
                {
                    Text = Localize(s.Locale, "srv.path.reward").Replace("{items}", PlanetItemList(s, section.Reward), StringComparison.Ordinal),
                });
                continue;
            }

            m.Remove(paid);
            m.Add(paid + PathRewardDue);
            if (!s.Story.Path.RewardWaitSaid)
            {
                s.Story.Path.RewardWaitSaid = true;
                Send(s, new ServerMessage { Text = Localize(s.Locale, "srv.path.reward_waits") });
            }
        }
    }

    /// <summary>Notes every section up to the player's as reached, also one the story passed over: tips, courses and themes ask
    /// for exactly that. A section without an order pays when the player goes on from it — whoever was in it on the
    /// path.</summary>
    private void NotePathSection(PlayerSession s)
    {
        var sections = _content.GuidedPath.Sections;
        int now = PathSectionIndex(s);
        bool changed = false;
        for (int i = 0; i <= now; i++)
        {
            bool isNew = s.State.Milestones.Add(PathSectionPrefix + sections[i].Id);
            changed |= isNew;
            if (i == now || sections[i].Order is not null)
            {
                continue;
            }

            if (isNew) // passed over
            {
                OwePathNothing(s, sections[i]);
            }
            else
            {
                OwePathReward(s, sections[i]);
            }
        }

        if (changed)
        {
            s.Story.Path.Dirty = true;
            _repo.SavePlayer(s.State);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Coming to the path, and the start of the story.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The path came into force: by the switch, with a new world, or back with a newer client. What the player did
    /// before earns nothing now; what lapsed meanwhile opens again.</summary>
    private void PathBegins(PlayerSession s)
    {
        if (!s.State.Milestones.Add(PathOnKey))
        {
            return;
        }

        s.Story.Path.Dirty = true;
        int now = PathSectionIndex(s);
        var sections = _content.GuidedPath.Sections;
        for (int i = 0; i < sections.Count; i++)
        {
            bool behind = sections[i].Order is not { Length: > 0 } id
                ? i < now
                : StoryMissionsPack?.Missions.Find(x => x.Id == id) is { } order
                  && (PathGoalHolds(s, order) || MilestonesOf(s).Contains(StoryPackKeys.ChapterDone(order.Chapter.Pack.Id, order.Id)));
            if (behind)
            {
                OwePathNothing(s, sections[i]);
            }
        }

        ReopenPathOrders(s);
        GivePathGifts(s);
        _repo.SavePlayer(s.State);
    }

    void IGuidedPathHost.OnPathChosen(PlayerSession s)
    {
        s.State.Milestones.Remove(PathOnKey); // off and on within one second: no pass has seen it
        PathBegins(s);
        AdvanceStoryMissions(s);
        SendVegaObjective(s);
    }

    /// <summary>The training does not come to an end: the story starts beside it. Nothing is pinned, the lessons stay open. Does not
    /// ask whether the player wants VEGA's hints — they would never get the story.</summary>
    private void TickPathStoryStart(PlayerSession s)
    {
        int played = s.State.ActivePlaySeconds;
        if (StoryTrackStarted(s) || _story?.Start?.EarlyOptIn != true
            || (played < PathStoryAfterSeconds && (played < PathStoryEarlySeconds || s.State.KnowledgePoints < PathStoryKnowledge))
            || _uptime - s.Story.Help.LineAt < StoryHelpQuietSeconds
            || IncidentDangerRefusal(s) is not null || StagedMomentRefusal(s) is not null)
        {
            return;
        }

        MigrateStoryTrack(s);
        SendVegaLine(s, PathStoryStartsLine, 2); // the story's own voice: never muted with the hints
        StartStoryTrack(s, StoryTrackReasons.Path);
    }

    /// <summary>1 Hz per player, before the leads are looked at: a gift must be there before a lead asks for its blueprint.</summary>
    private void TickGuidedPathStory(PlayerSession s)
    {
        if (!_guidedPathSystem.GuidedFor(s))
        {
            s.Story.Path.Dirty |= s.State.Milestones.Remove(PathOnKey);
            return;
        }

        PathBegins(s);
        TickPathStoryStart(s);
        if (!StoryTrackStarted(s))
        {
            return;
        }

        GivePathGifts(s);
        NotePathSection(s);
        PayPathRewards(s);
        TickPathQuests(s);
    }

    /// <summary>Test seam: one second of the path's story side for one player.</summary>
    internal void TickGuidedPathStoryForTest(PlayerSession s) => TickGuidedPathStory(s);

    /// <summary>Test seam: the order the player works on, or null.</summary>
    internal string? RunningPathOrderForTest(PlayerSession s) => RunningPathOrder(s)?.Id;
}

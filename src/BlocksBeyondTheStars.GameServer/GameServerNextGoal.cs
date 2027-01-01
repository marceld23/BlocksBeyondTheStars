// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The next goal on the server (#4839): the facade of <see cref="NextGoalSystem"/> (ADR 0019). It closes the objective order —
/// while anything a player can do exists, <see cref="ChipCandidates"/> has a row. The facts are read in
/// <c>GameServerNextGoalFacts.cs</c>.
/// </summary>
public sealed partial class GameServer : INextGoalHost
{
    /// <summary>
    /// The player's objectives in the order of the line; the first is on it, the Journal's <see cref="ObjectiveList"/> goes on.
    /// The stories, the training and the events come first (<see cref="StoryChipCandidates"/>). Since #4839 a client that knows the
    /// texts also gets:
    /// <list type="bullet">
    /// <item>a fallen player's way back, instead of everything they cannot do now;</item>
    /// <item>the next goal, when nothing else is open. The story's general "explore" is no concrete task: a goal goes before it,
    /// only the always-possible one after it.</item>
    /// </list>
    /// Lazy: the goal is not looked at while a story has a task.
    /// </summary>
    private IEnumerable<VegaChip> ChipCandidates(PlayerSession session, bool tutorialActive)
    {
        if (!session.SupportsGoals)
        {
            foreach (var chip in StoryChipCandidates(session, tutorialActive))
            {
                yield return chip;
            }

            yield break;
        }

        if (session.Respawn.Fallen)
        {
            yield return new VegaChip(_nextGoalSystem.FallenKey(session), string.Empty, 0, 0, ObjectiveSources.Rescue, tutorialActive);
            yield break;
        }

        bool open = false;
        VegaChip? explore = null;
        foreach (var chip in StoryChipCandidates(session, tutorialActive))
        {
            if (chip.Key is StoryLeads.ExploreKey or StoryLeads.ExplorePeacefulKey)
            {
                explore ??= chip;
                continue;
            }

            if (!open && IsRepeatedLead(session, chip) && _nextGoalSystem.HeldJobFor(session) is { } job)
            {
                yield return GoalChip(job, tutorialActive); // #4910: what the player has taken on comes before "another job?"
            }

            open = true;
            yield return chip;
        }

        NextGoal? goal = open ? null : _nextGoalSystem.GoalFor(session);
        if (goal is { Rank: not NextGoalRank.Free } next)
        {
            yield return GoalChip(next, tutorialActive);
        }

        if (explore is { } story)
        {
            yield return story;
        }
        else if (goal is { Rank: NextGoalRank.Free } free)
        {
            yield return GoalChip(free, tutorialActive);
        }
    }

    /// <summary>#4910: whether a chip is the story's goal that was done before and only comes again because nothing else is open.</summary>
    private bool IsRepeatedLead(PlayerSession s, VegaChip chip)
        => chip.PackId.Length > 0 && chip.PackId == _story?.Id && LeadsActive && LeadsFor(s).Current is { Repeated: true } lead
           && (chip.Key, chip.Arg) == (lead.ObjKey, lead.ChipArg);

    private static VegaChip GoalChip(NextGoal goal, bool tutorialActive)
        => new(goal.Key, goal.Arg, goal.Progress, goal.Target,
            goal.Rank == NextGoalRank.Training ? ObjectiveSources.Tutorial : ObjectiveSources.Goal, tutorialActive);

    /// <summary>The goal the player's line shows right now, or null when something else is on it.</summary>
    private NextGoal? GoalOnTheLine(PlayerSession s)
        => s.Story.NextGoal.Goal is { } goal && _vegaObjectiveSent.TryGetValue(s.ConnectionId, out var sent)
           && sent.Source == ObjectiveSources.Goal && sent.Key == goal.Key && sent.Arg == goal.Arg
            ? goal
            : null;

    /// <summary>1 Hz, after the chip: a goal in space becomes the pilot's waypoint, once per place in flight and body (the client
    /// sets it only while none is set, and drops it at a jump). On the ground the villages the player walks into are noted.</summary>
    private void PointAtNextGoal(PlayerSession s)
    {
        NoteVillageEntered(s);
        var state = s.Story.NextGoal;
        bool flies = InSpace(s.State.PlayerId);
        string at = flies ? s.CurrentLocationId ?? string.Empty : string.Empty;
        if (at != state.WaypointAt)
        {
            (state.WaypointAt, state.WaypointFor) = (at, string.Empty);
        }

        if (!flies)
        {
            return;
        }

        if (!s.Vega.VegaHintsMuted && GoalOnTheLine(s) is { BodyId.Length: > 0 } goal && goal.BodyId != state.WaypointFor)
        {
            state.WaypointFor = goal.BodyId;
            SendVegaWithObjective(s, new ShipAiLine { Kind = 0, SpaceWaypointId = goal.BodyId });
        }
    }

    /// <summary>The id of the goal's marker on the player's world, empty without one. Part of the story markers' signature: the
    /// marker comes and goes with the goal.</summary>
    private string NextGoalMarkerId(PlayerSession s)
        => !s.Vega.VegaHintsMuted && !InSpace(s.State.PlayerId) && GoalOnTheLine(s) is { Spot: not null } goal
            ? StoryMarkerIdPrefix + "goal:" + goal.Id
            : string.Empty;

    private void AddNextGoalMarker(PlayerSession viewer, List<NetMarker> into)
    {
        string id = NextGoalMarkerId(viewer);
        if (id.Length == 0 || viewer.Story.NextGoal.Goal is not { Spot: { } at } goal)
        {
            return;
        }

        into.Add(new NetMarker
        {
            Id = id,
            OwnerId = viewer.State.PlayerId,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Ping = true,
            Story = true,
            LabelKey = NextGoalRules.MarkerKey,
            LabelArg = goal.SpotName,
            GoalLine = NetMarker.GoalLineOn, // #4909: it only shows while the goal is on the line
        });
    }

    // INextGoalHost: each member delegates to the server's own member of the same name.
    NextGoalFacts INextGoalHost.NextGoalFactsOf(PlayerSession session) => NextGoalFactsOf(session);

    float INextGoalHost.FallenRestartIn(PlayerSession session) => FallenRestartIn(session);

    /// <summary>Test seam: the facts are looked at again at once.</summary>
    internal void LookAtNextGoalAgainForTest(PlayerSession session) => session.Story.NextGoal.LookAt = double.NegativeInfinity;

    /// <summary>Test seam: what the goal is chosen from.</summary>
    internal NextGoalFacts NextGoalFactsForTest(PlayerSession session) => NextGoalFactsOf(session);

    /// <summary>Test seam: every objective of the player in the order of the line (key, source).</summary>
    internal List<(string Key, string Source)> ObjectiveOrderForTest(PlayerSession session)
        => ChipCandidates(session, TutorialPackRunning(session)).Select(c => (c.Key, c.Source)).ToList();
}

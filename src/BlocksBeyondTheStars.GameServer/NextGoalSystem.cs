// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the next goal asks of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface INextGoalHost : IServerHost
{
    /// <summary>What this player has and can do now, read with their own world active.</summary>
    NextGoalFacts NextGoalFactsOf(PlayerSession session);

    /// <summary>Seconds until a fallen player may start again at the ship; below zero while somebody can still help them.</summary>
    float FallenRestartIn(PlayerSession session);
}

/// <summary>One player's next goal (#4839). RAM only.</summary>
internal sealed class NextGoalState
{
    /// <summary>The goal of the last look, or null before the first.</summary>
    public NextGoal? Goal { get; set; }

    /// <summary>Server uptime since when <see cref="Goal"/> stands.</summary>
    public double Since { get; set; }

    /// <summary>No new look before this.</summary>
    public double LookAt { get; set; } = double.NegativeInfinity;

    /// <summary>Where the player was at the last look: another place is looked at again at once.</summary>
    public string Place { get; set; } = string.Empty;

    /// <summary>#4910: the last look was only for a job the player holds (<see cref="NextGoalSystem.HeldJobFor"/>).</summary>
    public bool JobsOnly { get; set; }

    /// <summary>The body whose space waypoint went out at <see cref="WaypointAt"/>.</summary>
    public string WaypointFor { get; set; } = string.Empty;

    /// <summary>Where the flight was when <see cref="WaypointFor"/> went out, empty on the ground. A jump in flight changes it,
    /// and the client has dropped its target by then.</summary>
    public string WaypointAt { get; set; } = string.Empty;
}

/// <summary>
/// The next goal (#4839): what the objective line says when no story, training, mission of VEGA's or event is open. The facts
/// come from the server, the order and the holding from <see cref="NextGoalRules"/>; this class only keeps the time. It is asked
/// once a second at most and looks at the facts every <see cref="LookEverySeconds"/>, so the line is cheap and does not flicker.
/// </summary>
internal sealed class NextGoalSystem
{
    internal const double LookEverySeconds = 2.0;

    private readonly INextGoalHost _host;

    internal NextGoalSystem(INextGoalHost host)
    {
        _host = host;
    }

    /// <summary>The player's goal. Never without one.</summary>
    internal NextGoal GoalFor(PlayerSession session) => Look(session, jobsOnly: false)!.Value;

    /// <summary>#4910: the job the player has taken on and can do something for now, or null without one.</summary>
    internal NextGoal? HeldJobFor(PlayerSession session) => Look(session, jobsOnly: true);

    private NextGoal? Look(PlayerSession session, bool jobsOnly)
    {
        var state = session.Story.NextGoal;
        string place = (session.OtherSide ? "other:" : _host.InSpace(session.State.PlayerId) ? "space:" : string.Empty)
                       + (session.CurrentLocationId ?? string.Empty);
        double now = _host.Uptime;
        if (jobsOnly == state.JobsOnly && (jobsOnly || state.Goal is not null) && now < state.LookAt
            && string.Equals(place, state.Place, StringComparison.Ordinal))
        {
            return state.Goal;
        }

        IReadOnlyList<NextGoal> goals = session.OtherSide ? NextGoalRules.OtherSideGoals : NextGoalRules.Candidates(_host.NextGoalFactsOf(session));
        if (jobsOnly)
        {
            goals = goals.Where(NextGoalRules.IsHeldJob).ToList();
        }

        NextGoal? goal = goals.Count > 0 ? NextGoalRules.Choose(state.Goal, now - state.Since, goals) : null;
        if (!string.Equals(state.Goal?.Id, goal?.Id, StringComparison.Ordinal))
        {
            state.Since = now;
        }

        state.Goal = goal;
        state.JobsOnly = jobsOnly;
        state.LookAt = now + LookEverySeconds;
        state.Place = place;
        return goal;
    }

    /// <summary>How a fallen player gets back.</summary>
    internal string FallenKey(PlayerSession session) => _host.FallenRestartIn(session) switch
    {
        < 0f => NextGoalRules.FallenWaitKey,
        > 0f => NextGoalRules.FallenSoonKey,
        _ => NextGoalRules.FallenShipKey,
    };
}

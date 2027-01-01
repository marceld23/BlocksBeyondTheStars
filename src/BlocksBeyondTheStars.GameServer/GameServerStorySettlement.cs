// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The settlement the story points at (#4909). "Help a settlement" used to look for the nearest one whenever anything about the
/// player changed, so a launch, a scan or a friend's find moved the marker to another village under the same words. Now the
/// settlement is chosen once and kept with the player (<see cref="PlayerState.StorySettlement"/>):
/// <list type="bullet">
/// <item>it is the nearest one with a mission board when the goal comes up, and the line names it;</item>
/// <item>it stays through launches, landings, scans and restarts — from another body of the system the line names its world and
/// sets the flight target;</item>
/// <item>once a job from its board is handed in it is done: it holds on its own world only, and the next world with a settlement
/// names its own. Another one also takes its place when the player walks into it while the goal is on the line, or in another
/// star system that has one where they are.</item>
/// </list>
/// The net fragment of a world that has none of its own (#4907) leads to the same settlement, see
/// <c>GameServerStoryFragmentGoal.cs</c>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The settlement a lead points at; <paramref name="Spot"/> is null while the player is not on its world.</summary>
    private readonly record struct SettlementGoal(StorySettlement Place, Vector3f? Spot);

    /// <summary>The settlement the story points this player at now, or null when there is none to name. Changes nothing: it is
    /// kept once its goal is the current one (<see cref="KeepStorySettlement"/>).</summary>
    private SettlementGoal? StorySettlementFor(PlayerSession s, LoadedWorld? world)
    {
        if (s.State.StorySettlement is { WorldId.Length: > 0 } kept)
        {
            if (world is not null && string.Equals(kept.WorldId, world.LocationId, StringComparison.Ordinal))
            {
                if (world.Settlements.Find(t => HasMissionBoard(t) && PlaceKeyOn(world, t) == kept.PlaceKey) is { } town)
                {
                    return GoalAt(s, world, town);
                }
            }
            else if (!kept.Done && (InSystemOfPlayer(s, kept.WorldId) || (world is null && CanReachBody(s, kept.WorldId))))
            {
                return new SettlementGoal(kept, null);
            }
        }

        if (world is not null && NearestSettlement(s, world) is { } nearest)
        {
            return GoalAt(s, world, nearest);
        }

        return s.State.StorySettlement is { WorldId.Length: > 0 } far && far.WorldId != world?.LocationId && CanReachBody(s, far.WorldId)
            ? new SettlementGoal(far, null)
            : null;
    }

    private SettlementGoal GoalAt(PlayerSession s, LoadedWorld world, SettlementInstance town)
    {
        string key = PlaceKeyOn(world, town);
        bool done = s.State.StorySettlement is { Done: true } kept && kept.PlaceKey == key && kept.WorldId == world.LocationId;
        var place = new StorySettlement { WorldId = world.LocationId, PlaceKey = key, Name = SettlementNameFor(town, s.Locale), Done = done };
        return new SettlementGoal(place, SettlementMiddle(town));
    }

    /// <summary><see cref="SettlementPlaceKey"/> for a loaded world that need not be the active one.</summary>
    private string PlaceKeyOn(LoadedWorld world, SettlementInstance town)
        => town.PlaceKey ??= SettlementLocationKeyFor(world.LocationId, town.Name, _meta.Seed);

    private bool InSystemOfPlayer(PlayerSession s, string bodyId)
        => _galaxy?.FindBody(bodyId) is { } body && ResolveLocationHostBody(s.CurrentLocationId)?.SystemId == body.SystemId;

    /// <summary>A body as the player's flight target, or empty when it cannot be one: a flight knows the bodies of its own system,
    /// and the one it started from only as "home" — its id would take the client's one waypoint and lead nowhere.</summary>
    private string FlightTargetFor(PlayerSession s, string bodyId)
        => bodyId != s.CurrentLocationId && InSystemOfPlayer(s, bodyId) ? bodyId : string.Empty;

    /// <summary>The nearest settlement with a mission board on the player's world, or null when it has none (#4723: the lead asks
    /// for a job from its board).</summary>
    private static SettlementInstance? NearestSettlement(PlayerSession s, LoadedWorld world)
    {
        SettlementInstance? best = null;
        double bestSq = double.MaxValue;
        foreach (var town in world.Settlements)
        {
            double d = HasMissionBoard(town)
                ? WorldConstants.WrapDistanceSquared(SettlementMiddle(town), s.State.Position, world.World.Circumference)
                : double.MaxValue;
            if (d < bestSq)
            {
                bestSq = d;
                best = town;
            }
        }

        return best;
    }

    /// <summary>"Help a settlement" for this player: which one, its text and where it points.</summary>
    private void ResolveSettlementHelp(PlayerSession s, ResolvedStoryLead lead, LoadedWorld? world)
    {
        if (StorySettlementFor(s, world) is { } goal)
        {
            PointAtSettlement(s, lead, goal, NextGoalRules.SettlementKey);
        }
    }

    private void PointAtSettlement(PlayerSession s, ResolvedStoryLead lead, SettlementGoal goal, string textKey)
    {
        lead.Feasible = true;
        lead.Settlement = goal.Place;
        lead.GoalKey = NextGoalRules.Known(s, textKey, StoryLeads.ObjPrefix + StoryLeadTypes.SettlementHelp);
        string name = goal.Place.Name;
        if (goal.Spot is { } spot)
        {
            lead.GroundTarget = spot;
        }
        else
        {
            lead.TargetBodyId = goal.Place.WorldId;
            lead.WaypointId = FlightTargetFor(s, goal.Place.WorldId);
            name = _galaxy?.FindBody(goal.Place.WorldId) is { } body ? name + " (" + StarMapBodyName(s, body) + ")" : name;
        }

        lead.ChipArg = s.SupportsGoalSteps ? name : string.Empty; // the older text has no place for it
    }

    /// <summary>The settlement of the goal on the line is kept from now on.</summary>
    private static void KeepStorySettlement(PlayerSession s, ResolvedStoryLead? lead)
    {
        if (lead?.Settlement is { } place && !ReferenceEquals(place, s.State.StorySettlement))
        {
            s.State.StorySettlement = place;
        }
    }

    /// <summary>1 Hz, on a world: whoever walks into another settlement with a board is sent to that one from now on. Only while
    /// the line points at one — a village passed earlier is no choice.</summary>
    private void NoteStorySettlementEntered(PlayerSession s)
    {
        if (!s.Story.StoryLeads.SettlementShown || !OwnWorldActive(s) || !OnFoot(s) || s.OtherSide || _worlds.Active is not { } world)
        {
            return;
        }

        SettlementInstance? entered = null;
        foreach (var town in world.Settlements)
        {
            if (!HasMissionBoard(town) || !PlayerInSettlement(s.State, town))
            {
                continue;
            }

            if (PlaceKeyOn(world, town) == s.State.StorySettlement?.PlaceKey)
            {
                return; // in the chosen one
            }

            entered ??= town;
        }

        if (entered is not null)
        {
            s.State.StorySettlement = GoalAt(s, world, entered).Place;
            s.Story.StoryLeads.Epoch++;
        }
    }

    /// <summary>A job was handed in: its settlement is done with, and another world's goal names another one.</summary>
    private static void ReleaseStorySettlement(PlayerSession s, string placeKey)
    {
        if (placeKey.Length > 0 && s.State.StorySettlement is { } place && place.PlaceKey == placeKey)
        {
            place.Done = true;
            s.Story.StoryLeads.Epoch++;
        }
    }

    /// <summary>The place key of the settlement a job belongs to, whatever kind it is — a job of the board, a bounty, a case of the
    /// police, a step of a mission chain — or empty for a job from anywhere else.</summary>
    private string SettlementOfJob(PlayerState p, MissionDefinition def, MissionProgress? held)
    {
        if (def.Id.StartsWith(SettlementKeyPrefix, StringComparison.Ordinal))
        {
            int end = def.Id.IndexOf('_', SettlementKeyPrefix.Length);
            return end > 0 ? def.Id[..end] : def.Id;
        }

        string from = IsChainMission(def) ? held?.AcceptedFrom ?? string.Empty
            : IsStandAloneBoardJob(def) ? CurrentPlaceKey(p)
            : string.Empty;
        return from.StartsWith(SettlementKeyPrefix, StringComparison.Ordinal) ? from : string.Empty;
    }

    /// <summary>Test seam: the settlement the story points this player at, as (world, place key), or null.</summary>
    internal (string World, string Place)? StorySettlementForTest(PlayerSession s)
        => s.State.StorySettlement is { } place ? (place.WorldId, place.PlaceKey) : null;
}

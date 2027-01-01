// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// "Find a net fragment" on a world that has none (#4907). The step asks whether the save has fragments left, not the world the
/// player stands on — so about one start world in four had a goal without a place. Now the goal always has one:
/// <list type="number">
/// <item>a fragment on the player's world: the goal names the world, the fragment's own signal marks it (as before);</item>
/// <item>else a settlement with a mission board, while a job from it still gives a fragment (the pack's mission thread,
/// <see cref="MissionThread"/>): the first finished job of any kind hands it over;</item>
/// <item>else the nearest planet or moon of the star system that has one: the goal names it, it becomes the flight target, and
/// VEGA says so once. When none has, the nearest one is given a fragment — and keeps it (<see cref="StoryState.FragmentWorlds"/>).</item>
/// </list>
/// The chapter's stand-in "a fragment" stays what it was: one that lies here.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The word of a mission thread that means every job from a settlement's board.</summary>
    private const string SettlementThreadWord = "settlement";

    /// <summary>VEGA lets her last line stand this long before she names the world of the fragment.</summary>
    internal const double FragmentWorldQuietSeconds = 8.0;

    /// <summary>Resolves the fragment lead. Returns whether its text has a place to name.</summary>
    private bool ResolveFragment(PlayerSession s, ResolvedStoryLead lead, LoadedWorld? world)
    {
        if (world is not null && world.NetFragments.Exists(FragmentUnread))
        {
            lead.Feasible = true;
            lead.TargetBodyId = world.LocationId;
            lead.ChipArg = GalaxyBodyName(world.LocationId);
            s.Story.StoryLeads.FragmentWorldId = world.LocationId;
            return lead.ChipArg.Length > 0;
        }

        if (lead.StandIn || lead.Done || s.OtherSide)
        {
            return true;
        }

        var settlement = StorySettlementFor(s, world);
        if (settlement is { } goal && SettlementJobGivesFragment())
        {
            PointAtSettlement(s, lead, goal, NextGoalRules.SettlementFragmentKey);
        }
        else if ((settlement is null || lead.Number == 0) && NearestFragmentWorld(s) is { } body) // else the chapter's stand-in asks for a job there
        {
            lead.Feasible = true;
            lead.TargetBodyId = body.Id;
            lead.WaypointId = FlightTargetFor(s, body.Id);
            lead.ChipArg = StarMapBodyName(s, body);
        }

        return true;
    }

    /// <summary>Whether a job from a settlement's board still hands over a fragment nobody has read.</summary>
    private bool SettlementJobGivesFragment()
        => _story is not null && _story.MissionThreads.Any(t => IsSettlementThread(t) && !string.IsNullOrEmpty(t.FragmentKey)
                                                                && !_storyState.FoundFragmentKeys.Contains(t.FragmentKey));

    private static bool IsSettlementThread(MissionThread thread)
        => string.Equals(thread.MissionIdContains, SettlementThreadWord, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a finished mission belongs to a thread: by its id or name as before, and every job from a settlement's
    /// board to the settlements' one.</summary>
    private static bool ThreadMatches(MissionThread thread, MissionDefinition def, bool fromSettlement)
    {
        string needle = thread.MissionIdContains ?? string.Empty;
        return needle.Length == 0
               || (fromSettlement && IsSettlementThread(thread))
               || def.NameKey?.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0
               || def.Id?.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>The planet or moon of the player's star system to send them to: the one named before while it may still have a
    /// fragment, else the nearest that has one, else the nearest that is given one now. Null when every fragment is read or no
    /// world can hold one.</summary>
    private CelestialBody? NearestFragmentWorld(PlayerSession s)
    {
        var from = ResolveLocationHostBody(s.CurrentLocationId);
        var home = _galaxy?.Systems.Find(x => x.Id == from?.SystemId);
        if (_story is null || from is null || home is null || !_story.Fragments.Exists(f => !_storyState.FoundFragmentKeys.Contains(f.Key)))
        {
            return null;
        }

        bool onGround = !InSpace(s.State.PlayerId);
        var worlds = home.Bodies
            .Where(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon && (!onGround || b.Id != s.CurrentLocationId)
                        && _content.GetPlanet(b.PlanetType ?? string.Empty) is { } planet && NetFragmentsLieOn(planet, b.Id))
            .OrderBy(b => Math.Pow(b.SystemX - from.SystemX, 2) + Math.Pow(b.SystemZ - from.SystemZ, 2))
            .ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
        var cache = s.Story.StoryLeads;
        var target = worlds.Find(b => b.Id == cache.FragmentWorldId && _worlds.Find(b.Id)?.NetFragments.Exists(FragmentUnread) != false)
                     ?? worlds.Find(HoldsFragment)
                     ?? worlds.Find(b => _worlds.Find(b.Id) is null);
        if (target is not null && !HoldsFragment(target) && target.Id != cache.FragmentWorldId)
        {
            _storyState.FragmentWorlds.Add(target.Id); // none has one: this one gets it at its next load, and keeps it
            PersistStoryState();
        }

        cache.FragmentWorldId = target?.Id ?? string.Empty;
        return target;
    }

    /// <summary>Whether a body has an unread fragment: a loaded world answers itself, another one by the roll its load will make
    /// — without the pity budget, which another world may have spent by then.</summary>
    private bool HoldsFragment(CelestialBody body)
    {
        if (_worlds.Find(body.Id) is { } world)
        {
            return world.NetFragments.Exists(FragmentUnread);
        }

        int pity = 0;
        return _storyState.FragmentWorlds.Contains(body.Id) || RollNetFragmentCount(SurfaceFragmentRandom(body.Id), ref pity) > 0;
    }

    /// <summary>Test seam: the worlds that were given a fragment.</summary>
    internal IReadOnlyCollection<string> FragmentWorldsForTest => _storyState.FragmentWorlds;

    /// <summary>Test seam: a world is given a fragment, as the pity budget or the goal does it.</summary>
    internal void GiveFragmentForTest(string bodyId)
    {
        _storyState.FragmentWorlds.Add(bodyId);
        PersistStoryState();
    }

    /// <summary>VEGA names the world of the fragment once per world, in a quiet moment, while the goal is on the line.</summary>
    private void TellFragmentWorld(PlayerSession s, ResolvedStoryLead? lead)
    {
        if (lead is not { Kind: StoryLeadTypes.Fragment, WaypointId.Length: > 0, Settlement: null } || s.Vega.VegaHintsMuted || !s.SupportsPacks
            || _uptime - s.Story.Help.LineAt < FragmentWorldQuietSeconds
            || !_vegaObjectiveSent.TryGetValue(s.ConnectionId, out var sent) || (sent.Key, sent.Arg) != (lead.ObjKey, lead.ChipArg)
            || GalaxySystemName(s, lead.WaypointId) is not { Length: > 0 } system
            || !s.State.Milestones.Add(StoryPackKeys.Lead(_story!.Id, lead.ChapterId, 0) + ":world:" + lead.WaypointId))
        {
            return;
        }

        _repo.SavePlayer(s.State);
        SendVegaLine(s, StepMarkedWorldLine, 1, lead.ChipArg + LineText.ArgSeparator + system);
    }
}

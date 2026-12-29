// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The random mini events' quiet check (#4152): no incident starts while the player is in danger, in a staged moment, in the
/// basic training, right after story progress, in Creative mode or somewhere an incident does not belong — and the place
/// model it reads (<see cref="IncidentPlaceOf"/>). Also the story-progress stamp and the calm-flight hold an incident may ask
/// for (no bandit, hunter or boss arrives while it holds).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>A player this close to the centre of an inhabited settlement is "at a village".</summary>
    internal const float IncidentVillageRange = 96f;

    /// <summary>No incident starts this many seconds after the player's last story progress.</summary>
    internal const double IncidentStoryQuietSeconds = 300.0;

    /// <summary>No incident starts this many seconds after a cutscene went out to the player.</summary>
    internal const double IncidentCutsceneQuietSeconds = 60.0;

    /// <summary>Health or oxygen below this share of the maximum counts as danger.</summary>
    internal const float IncidentLowVitalShare = 0.3f;

    /// <summary>When a calm-flight hold ends, an ambush that was due sooner is pushed to at least this many seconds on.</summary>
    internal const double IncidentHoldReleaseGrace = 60.0;

    // ---------------------------------------------------------------------------------------------
    // The place model.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Where the player is, as the incidents see it: piloting in a flight (not on a spacewalk), inside the own ship floating
    /// in space, aboard a station no player built (not a derelict, not a giant wreck's hull), or on a real planet or moon (a
    /// galaxy body of that kind whose world is not a void world) — with the village and base flags of that spot. Anything
    /// else (a flight over a planet, a spacewalk, a visit aboard a friend's ship, a derelict, a wreck, a void or vault world) is
    /// <see cref="IncidentPlace.Nowhere"/>.
    /// </summary>
    internal IncidentPlace IncidentPlaceOf(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        string loc = s.CurrentLocationId ?? string.Empty;
        if (_playerInstance.TryGetValue(pid, out var instanceId))
        {
            return s.State.InEva ? IncidentPlace.Nowhere : new IncidentPlace(IncidentPlaceKind.Flight, instanceId, false, false);
        }

        if (IsAirborne(s) || IsVisitingShip(pid))
        {
            return IncidentPlace.Nowhere;
        }

        if (InShipInterior(pid))
        {
            return string.Equals(loc, ShipInteriorLoc(pid), StringComparison.Ordinal)
                ? new IncidentPlace(IncidentPlaceKind.Ship, loc, false, false)
                : IncidentPlace.Nowhere;
        }

        if (InStation(pid))
        {
            return IsNpcStationWorld(loc) ? new IncidentPlace(IncidentPlaceKind.Station, loc, false, false) : IncidentPlace.Nowhere;
        }

        var world = _worlds.Find(loc);
        if (world is null || world.World.Planet is null || world.World.Planet.Void
            || ResolveLocationBody(loc) is not { Kind: CelestialKind.Planet or CelestialKind.Moon })
        {
            return IncidentPlace.Nowhere;
        }

        return new IncidentPlace(IncidentPlaceKind.Planet, loc, NearInhabitedSettlement(world, s.State.Position), InOwnOrAlliedBaseZone(s, loc, world.World.Circumference));
    }

    /// <summary>A station world (<c>station:&lt;id&gt;</c>) that no player built and that is no derelict or giant wreck.</summary>
    private bool IsNpcStationWorld(string loc)
    {
        if (!loc.StartsWith(StationLocationIdPrefix, StringComparison.Ordinal) || IsPlayerStationWorld(loc) || IsDerivedStationWorld(loc))
        {
            return false;
        }

        string stationId = loc.Substring(StationLocationIdPrefix.Length);
        return !IsDerelictId(stationId) && !IsShipWreckId(stationId);
    }

    private static bool NearInhabitedSettlement(LoadedWorld world, Vector3f at)
    {
        double range2 = (double)IncidentVillageRange * IncidentVillageRange;
        int circ = world.World.Circumference;
        foreach (var s in world.Settlements)
        {
            if (!s.Ruined && !string.IsNullOrEmpty(s.Name)
                && WorldConstants.WrapDistanceSquared(at, SettlementSquareCentre(s), circ) <= range2)
            {
                return true;
            }
        }

        return false;
    }

    private bool InOwnOrAlliedBaseZone(PlayerSession s, string loc, int circ)
    {
        string pid = s.State.PlayerId;
        var p = s.State.Position;
        var cell = new Vector3i((int)Math.Floor(p.X), (int)Math.Floor(p.Y), (int)Math.Floor(p.Z));
        foreach (var b in _bases)
        {
            if (b.Planet == loc && (b.OwnerId == pid || AreAllied(b.OwnerId, pid))
                && Math.Abs(WorldConstants.WrapDeltaX(cell.X - b.Cell.X, circ)) <= BaseProtectionRadius
                && Math.Abs(cell.Y - b.Cell.Y) <= BaseProtectionRadius
                && Math.Abs(WorldConstants.WrapDeltaZ(cell.Z - b.Cell.Z, circ)) <= BaseProtectionRadius)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------------------------------------
    // The quiet check.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Whether an incident may start for this player now. False with a short reason word when any of these holds: not joined
    /// (<c>joined</c>), observing or fallen (<c>observing</c>), the join still placing them (<c>placement</c>), on the Other
    /// Side (<c>otherside</c>), dead or waiting to respawn (<c>dead</c>); the world rule Off (<c>rule_off</c>), Creative mode
    /// (<c>creative</c>); a fight or a robber's demand (<c>combat</c>), a hostile near (<c>hostile</c>), falling (<c>falling</c>),
    /// health or oxygen below 30 % (<c>health</c>, <c>oxygen</c>); a cutscene waiting or sent in the last minute
    /// (<c>cutscene</c>), an automatic transit (<c>transit</c>), the finale's system (<c>finale</c>); the basic training
    /// (<c>tutorial</c>); story progress in the last five minutes (<c>story</c>); in a flight: a hostile there
    /// (<c>flight_hostile</c>), a bandit ship or hunter shuttle (<c>flight_ambush</c>), a boss there or on its way
    /// (<c>flight_boss</c>), ECHO's call followed (<c>echo</c>); on a spacewalk (<c>eva</c>); and anywhere that is no place for
    /// an incident (<c>place</c>).
    /// </summary>
    private bool IncidentAllowed(PlayerSession s, out string reason)
    {
        reason = IncidentPersonRefusal(s) ?? IncidentRuleRefusal(s) ?? IncidentDangerRefusal(s) ?? IncidentStagingRefusal(s)
                 ?? IncidentFlightRefusal(s) ?? (IncidentPlaceOf(s).Kind == IncidentPlaceKind.None ? "place" : null) ?? string.Empty;
        return reason.Length == 0;
    }

    private static string? IncidentPersonRefusal(PlayerSession s)
    {
        if (!s.Joined)
        {
            return "joined";
        }

        if (s.Watching)
        {
            return "observing";
        }

        if (s.InJoinPlacement)
        {
            return "placement";
        }

        if (s.OtherSide)
        {
            return "otherside";
        }

        return s.Respawn.ChoicePending || s.State.Health <= 0f ? "dead" : null;
    }

    private string? IncidentRuleRefusal(PlayerSession s)
    {
        if (Rules.Incidents == IncidentFrequency.Off)
        {
            return "rule_off";
        }

        return Rules.ModeFor(s.State.ModeOverride) == GameMode.Creative ? "creative" : null;
    }

    private string? IncidentDangerRefusal(PlayerSession s)
    {
        if (InCombat(s))
        {
            return "combat";
        }

        if (HostileNear(s))
        {
            return "hostile";
        }

        if (IsFalling(s))
        {
            return "falling";
        }

        if (s.State.Health < 100f * IncidentLowVitalShare)
        {
            return "health";
        }

        return s.State.Oxygen < MaxOxygen(s.State) * IncidentLowVitalShare ? "oxygen" : null;
    }

    private string? IncidentStagingRefusal(PlayerSession s)
    {
        if (StagedMomentRefusal(s) is { } staged)
        {
            return staged;
        }

        if (TutorialPackRunning(s))
        {
            return "tutorial";
        }

        return _uptime - s.Incidents.LastStoryProgressAt < IncidentStoryQuietSeconds ? "story" : null;
    }

    /// <summary>A scene, an automatic journey or the finale's system — nothing speaks into those (also VEGA's story help,
    /// #4727).</summary>
    private string? StagedMomentRefusal(PlayerSession s)
    {
        if (s.Story.CutsceneQueue.Count > 0 || _uptime - s.Story.CutsceneLastSentAt < IncidentCutsceneQuietSeconds)
        {
            return "cutscene";
        }

        if (s.Transit.AutomaticTransit || s.Transit.PendingTransitBodyId is not null || s.Transit.PendingTransitSystemId is not null)
        {
            return "transit";
        }

        return ResolveLocationBody(s.CurrentLocationId)?.SystemId == GuardianFinaleSystemId ? "finale" : null;
    }

    private string? IncidentFlightRefusal(PlayerSession s)
    {
        if (!_playerInstance.TryGetValue(s.State.PlayerId, out var iid) || !_spaceInstances.TryGetValue(iid, out var instance))
        {
            return null;
        }

        if (instance.Entities.Any(e => e.Hostile))
        {
            return "flight_hostile";
        }

        if (instance.BanditShipId.Length > 0 || instance.HunterShuttleId.Length > 0)
        {
            return "flight_ambush";
        }

        if (SpaceBossBusy(instance))
        {
            return "flight_boss";
        }

        if (instance.EchoCallSince > 0)
        {
            return "echo";
        }

        return s.State.InEva ? "eva" : null;
    }

    // ---------------------------------------------------------------------------------------------
    // Story progress.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Stamps the player's story progress — the quiet check keeps incidents away for
    /// <see cref="IncidentStoryQuietSeconds"/> after it. Called where a player's story moves: a pack step or chapter done,
    /// a story mission handed out or closed, a world-story beat heard, and (through <see cref="NoteStoryProgressEvent"/>) a
    /// mission taken or handed in and a lore text or net fragment read.</summary>
    private void NoteStoryProgress(PlayerSession? s)
    {
        if (s is not null)
        {
            s.Incidents.LastStoryProgressAt = _uptime;
        }
    }

    /// <summary>The game events that are story progress for the quiet check (one line in <c>RaiseGameEvent</c>).</summary>
    private void NoteStoryProgressEvent(PlayerSession? actor, string key)
    {
        if (actor is not null && actor.Joined && !actor.InJoinPlacement && (key == GameEventKeys.MissionAccepted || key == GameEventKeys.MissionTurnedIn
                || key == GameEventKeys.StoryFragment || key == GameEventKeys.LoreRead))
        {
            NoteStoryProgress(actor);
        }
    }

    /// <summary>The world rule from <c>SetWorldRulesIntent.Incidents</c> ("Off"/"Rare"/"Normal", any letter case; empty or
    /// unknown = unchanged). Live: the next due roll reads it; an incident already open runs to its end.</summary>
    private void ApplyIncidentRuleIntent(string? word)
    {
        if (!string.IsNullOrEmpty(word) && !int.TryParse(word, out _)
            && Enum.TryParse<IncidentFrequency>(word, ignoreCase: true, out var frequency) && Enum.IsDefined(typeof(IncidentFrequency), frequency))
        {
            Rules.Incidents = frequency;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The calm-flight hold.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Whether an open incident of this flight holds it calm — <c>TickSpace</c> then skips the bandit, hunter and
    /// boss ticks (nothing arrives, nothing is rolled).</summary>
    private bool IncidentHoldsFlight(SpaceInstance instance)
    {
        foreach (var inc in _incidents)
        {
            if (!inc.Ended && inc.HoldsFlight && inc.Place == IncidentPlaceKind.Flight
                && string.Equals(inc.LocationId, instance.Id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether no bandit ship, hunter shuttle or boss is in the flight (or on its way) — the condition for a hold.</summary>
    internal bool FlightCalmForHold(SpaceInstance instance)
        => instance.BanditShipId.Length == 0 && instance.HunterShuttleId.Length == 0 && !SpaceBossBusy(instance);

    /// <summary>Asks for a calm flight (a flight incident only; false — and no hold — when the flight is not calm, see
    /// <see cref="FlightCalmForHold"/>). The hold ends with the incident or with <see cref="ReleaseIncidentFlight"/>.</summary>
    internal bool HoldIncidentFlight(Incident inc)
    {
        if (inc.Place != IncidentPlaceKind.Flight || !_spaceInstances.TryGetValue(inc.LocationId, out var instance) || !FlightCalmForHold(instance))
        {
            return false;
        }

        inc.HoldsFlight = true;
        return true;
    }

    /// <summary>Ends an incident's hold: an ambush whose arrival was due sooner is pushed to at least
    /// <see cref="IncidentHoldReleaseGrace"/> seconds from now, so nothing jumps the player the moment the hold ends.</summary>
    internal void ReleaseIncidentFlight(Incident inc)
    {
        if (!inc.HoldsFlight)
        {
            return;
        }

        inc.HoldsFlight = false;
        if (!_spaceInstances.TryGetValue(inc.LocationId, out var instance) || IncidentHoldsFlight(instance))
        {
            return;
        }

        double earliest = _uptime + IncidentHoldReleaseGrace;
        if (instance.BanditAmbushAt > 0 && instance.BanditAmbushAt < earliest)
        {
            instance.BanditAmbushAt = earliest;
        }

        if (instance.HunterShuttleAt > 0 && instance.HunterShuttleAt < earliest)
        {
            instance.HunterShuttleAt = earliest;
        }

        if (instance.BossArrivalAt > 0 && instance.BossArrivalAt < earliest)
        {
            instance.BossArrivalAt = earliest;
        }
    }
}

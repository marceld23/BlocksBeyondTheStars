// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Where the next goal sends a player with a finished mission (#4839), by the gates of <see cref="HandleTurnInMission"/>.</summary>
public sealed partial class GameServer
{
    /// <summary>A place to hand a mission in. An empty <paramref name="At"/> is the Missions tab, anywhere;
    /// <paramref name="Here"/> = the player can get there without a flight to another world or a station.</summary>
    private readonly record struct HandInPlace(string At, bool Here = true, Vector3f? Spot = null, string Village = "", bool InShip = false);

    private static readonly HandInPlace InTheMissionsTab = new(string.Empty);

    private string PlaceWord(PlayerSession s, string key) => Localize(s.Locale, NextGoalRules.Prefix + "place." + key);

    /// <summary>Whether the active world is the one this player is at. Not for a pilot over a body whose world is not loaded (after a
    /// hyperjump, until they come near it): the last ticked world stays active then, their old one or another player's.</summary>
    private bool OwnWorldActive(PlayerSession s) => string.Equals(_worlds.Active?.LocationId, s.CurrentLocationId, StringComparison.Ordinal);

    /// <summary>The settlements of the world this player is at, also for a pilot in space over it.</summary>
    private IEnumerable<SettlementInstance> SettlementsAt(PlayerSession s) => OwnWorldActive(s) ? _settlements : Enumerable.Empty<SettlementInstance>();

    private HandInPlace HandInPlaceOf(PlayerSession s, MissionDefinition def, MissionProgress held, bool onWorld)
    {
        if (IsWishMission(def.Id))
        {
            return WishHandInPlace(s, def);
        }

        if (IsChainMission(def))
        {
            return ChainHandInPlace(s, def, held, onWorld);
        }

        if (IsShipBoardMission(def.Id))
        {
            return new HandInPlace(PlaceWord(s, "ship"), InShip: true);
        }

        if (IsBaseMission(def.Id))
        {
            return BaseHandInPlace(s, def.Id);
        }

        if (IsStationMission(def.Id))
        {
            return new HandInPlace(PlaceWord(s, "station"), Here: StationWithBoard(s) is not null);
        }

        // Another world's village job is not bound to its board: the server takes it in the Missions tab.
        return def.Id.StartsWith(SettlementKeyPrefix, StringComparison.Ordinal) && SettlementForBoardMission(def.Id, SettlementsAt(s)) is { } town
            ? VillageHandInPlace(s, town, onWorld)
            : InTheMissionsTab;
    }

    /// <summary>A chain step or a big order goes back to the place it was taken at (<see cref="ChainTurnInAllowed"/>).</summary>
    private HandInPlace ChainHandInPlace(PlayerSession s, MissionDefinition def, MissionProgress held, bool onWorld)
    {
        string surface = MissionChains.SurfaceOf(def);
        string from = held.AcceptedFrom ?? string.Empty;
        if (surface == MissionChains.SurfaceRadio)
        {
            return InTheMissionsTab;
        }

        if (surface == MissionChains.SurfaceDialog)
        {
            return PersonHandInPlace(s, def, held, from);
        }

        if (IsShipBoardPlace(from))
        {
            return new HandInPlace(PlaceWord(s, "ship"), InShip: true);
        }

        if (IsBaseMission(from))
        {
            return BaseHandInPlace(s, from + "_");
        }

        if (from.StartsWith("station_", StringComparison.Ordinal))
        {
            return new HandInPlace(PlaceWord(s, "station_got"), Here: CurrentPlaceKey(s.State) == from);
        }

        if (SettlementsAt(s).FirstOrDefault(x => SettlementPlaceKey(x) == from) is { } town)
        {
            return VillageHandInPlace(s, town, onWorld);
        }

        return WorldNameOf(s, held.AcceptedBodyId) is { Length: > 0 } world && from.Length > 0
            ? new HandInPlace(PlaceWord(s, "village_world").Replace("{0}", world), Here: false)
            : new HandInPlace(PlaceWord(s, "board"), Here: from.Length == 0);
    }

    /// <summary>A step told in a talk goes back to its giver.</summary>
    private HandInPlace PersonHandInPlace(PlayerSession s, MissionDefinition def, MissionProgress held, string from)
    {
        string who = def.GiverName.Length > 0 ? def.GiverName : PlaceWord(s, "person");
        if (from.Length == 0 || (OwnWorldActive(s) && CurrentPlaceKey(s.State) == from))
        {
            return new HandInPlace(who);
        }

        return SettlementsAt(s).FirstOrDefault(x => SettlementPlaceKey(x) == from) is { } town
            ? new HandInPlace(who + ", " + SettlementNameFor(town, s.Locale))
            : new HandInPlace(WithPlace(who, from.StartsWith("station_", StringComparison.Ordinal)
                ? PlaceWord(s, "station_got")
                : WorldNameOf(s, held.AcceptedBodyId)), Here: false);
    }

    private HandInPlace VillageHandInPlace(PlayerSession s, SettlementInstance town, bool onWorld)
    {
        string name = SettlementNameFor(town, s.Locale);
        return new HandInPlace(PlaceWord(s, "village").Replace("{0}", name), Spot: onWorld ? SettlementMiddle(town) : null, Village: onWorld ? name : string.Empty);
    }

    private HandInPlace BaseHandInPlace(PlayerSession s, string missionId)
    {
        var home = _bases.Find(b => missionId.StartsWith(BaseBoardPrefix(b), StringComparison.Ordinal));
        bool here = home is null || home.Planet == s.CurrentLocationId;
        return new HandInPlace(here ? PlaceWord(s, "base") : WithPlace(PlaceWord(s, "base"), WorldNameOf(s, home!.Planet)), Here: here);
    }

    private HandInPlace WishHandInPlace(PlayerSession s, MissionDefinition def)
    {
        var lane = HeldWishLane(s.State, def.Id);
        string body = lane?.VillageLocationId ?? string.Empty;
        bool here = body.Length == 0 || body == s.CurrentLocationId;
        string at = WithPlace(def.GiverName, lane?.Village ?? string.Empty);
        return new HandInPlace(here ? at : WithPlace(at, WorldNameOf(s, body)), Here: here);
    }

    private static string WithPlace(string who, string where) => where.Length > 0 ? who + ", " + where : who;

    private string WorldNameOf(PlayerSession s, string? bodyId)
        => !string.IsNullOrEmpty(bodyId) && _galaxy?.FindBody(bodyId) is { } body ? StarMapBodyName(s, body) : string.Empty;

    /// <summary>The station the player is on, when it has a mission board.</summary>
    private string? StationWithBoard(PlayerSession s)
        => _boardedStation.TryGetValue(s.State.PlayerId, out var id) && _stationsById.TryGetValue(id, out var station)
           && station.Markers.Any(m => m.Type == "mission_board")
            ? id
            : null;
}

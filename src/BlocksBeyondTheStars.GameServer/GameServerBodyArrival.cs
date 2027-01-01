// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// How a player arrives on a body (#4790), in two halves. <b>Entering a world</b> (<see cref="MoveSessionToBody"/>,
/// <see cref="SendWorldSnapshot"/>) makes the body's world the player's own and tells the client what is in it; a pilot who dives into
/// its sky does only this. <b>Booking a landing</b> (<see cref="BookBodyArrival"/>, <see cref="StandAtShip"/>) counts the visit for
/// missions, story and achievements and puts the player beside their parked ship. Travel does both at once
/// (<c>HandleTravel</c>), a landing out of the sky does the second half later (<see cref="LandFromAir"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Makes a body's world the one this player is in; everybody else stays on theirs.
    /// <para>#3139: the destination is built FIRST, then the flight closes. SpaceClosed goes out at once, the WorldReset only after
    /// this; a cold world takes seconds to build, and with the flight closed first the client finished its landing descent and stood
    /// on the OLD world's still-loaded chunks for those seconds. Leaving the flight can send a docked visitor home (another world
    /// load), so the destination is made the active world again afterwards.</para></summary>
    private void MoveSessionToBody(PlayerSession session, CelestialBody body)
    {
        string oldLoc = session.CurrentLocationId;
        LoadWorld(body.PlanetType!, body.Id); // loads/initialises the destination + sets the Active cursor
        if (IsAirborne(session) && !InSpace(session.State.PlayerId))
        {
            EndAtmosphereFlight(session, FlightEnd.WorldChange); // #4790: out of one sky to another place; a dive comes from space
        }

        LeaveSpace(session.State.PlayerId);
        SetActiveWorld(body.Id);
        session.CurrentLocationId = body.Id;
        if (session.Ships.TryGetValue(session.ActiveShipId, out var ship))
        {
            ship.CurrentLocationId = body.Id; // keep the ship's body in sync so a later launch rises off THIS body (B48)
        }

        if (oldLoc != body.Id) // #4790: a dive onto the body below leaves nobody behind
        {
            OnMarkerOwnerLeftWorld(session, oldLoc, disconnected: false); // the players left behind lose this player's pings (#1293)
        }
    }

    /// <summary>Books an arrival on a body in one go, for a landing whose ship stands already. Travel calls the two halves itself: the
    /// ship is placed between them.</summary>
    private void BookBodyArrival(PlayerSession session, CelestialBody body, bool hyperjump, bool silent, string landingContext)
    {
        BookHyperjumpAndVisit(session, body, hyperjump, silent);
        BookLanding(session, body, landingContext);
    }

    /// <summary>The jump between the stars and the visit: achievements, story milestone, quick-travel target, known system. A
    /// <paramref name="silent"/> arrival (an observer's, an admin's <c>/goto</c>) leaves no trace in the shared world.</summary>
    private void BookHyperjumpAndVisit(PlayerSession session, CelestialBody body, bool hyperjump, bool silent)
    {
        if (hyperjump && !silent)
        {
            OnAchievementHyperjump(session);        // "Jump Pilot" (#1102)
            RecordStoryMilestone("hyperjump:first", session); // the save's first jump between stars advances the arc (#1105)
            RaiseGameEvent(session, GameEventKeys.HyperjumpAny, body.SystemId); // #2465
        }

        MarkArrivedOnBody(session, body.Id, silent: silent); // landed here → a quick-travel target + its system now known
    }

    /// <summary>The landing itself: travel missions, story, VEGA and the <c>travel:landed</c> event with
    /// <paramref name="landingContext"/>. From here on the body counts as landed on, however the player came into its world.</summary>
    private void BookLanding(PlayerSession session, CelestialBody body, string landingContext)
    {
        session.Flight.BodyNotBooked = false;
        if (session.Spectating)
        {
            return;
        }

        OnPlayerTravelled(session, body.Id, body.Name); // complete any "travel to a place" mission objective (item 31) — #3502: not by watching

        if (IsGuardianSystemLocation(body.Id))
        {
            TryStartStoryTrack(session); // #2470: never leave a player in the finale without its story
        }

        ShipAiOnTravelled(session); // VEGA onboarding: a landing after the first launch + world-type flavour
        RaiseGameEvent(session, GameEventKeys.TravelLanded, landingContext); // #2465
    }

    /// <summary>Books a touchdown on the body the pilot is at already. Setting down on the body one launched from is a landing too
    /// (#2465: the tutorial's "any landing after a launch" includes it). A body the pilot only flew over so far (#4790) is arrived at
    /// now.</summary>
    private void BookTouchdown(PlayerSession session)
    {
        string context = LandingContext(quickTravel: false, adminBypass: false);
        if (session.Flight.BodyNotBooked && _galaxy?.FindBody(session.CurrentLocationId) is { } body)
        {
            BookBodyArrival(session, body, hyperjump: false, silent: session.Spectating, context);
            return;
        }

        RaiseGameEvent(session, GameEventKeys.TravelLanded, context);
    }

    /// <summary>The body a player is at: the one they stand on or fly at, and aboard a station or inside a ship in space the one the way
    /// out leads to. A walk through either is no arrival (#4790).</summary>
    private string BodyUnder(PlayerSession session)
    {
        string at = session.CurrentLocationId;
        return at.StartsWith(StationLocationIdPrefix, System.StringComparison.Ordinal) && _boardedReturn.TryGetValue(session.State.PlayerId, out var back) ? back.Loc
            : IsShipInteriorLoc(at) && _inShipInterior.TryGetValue(session.State.PlayerId, out var walk) ? walk.ReturnLoc
            : at;
    }

    /// <summary>Puts the player beside (or, with a parked ship, into) their ship at the place they hold, aboard and with the respawn
    /// point there. An observer (#487) gets the position only. Returns where the feet are.</summary>
    private Vector3f StandAtShip(PlayerSession session, bool clearSentChunks)
    {
        var pad = PlayerPad(session); // the pad claimed for this landing (item 38), or the free spot (#4795)
        int surfaceY = PadSurfaceY(pad.CenterX, pad.CenterZ); // the ship placement's height: median, raised over player builds (#1318)
        var feet = _shipPlaced ? _healTank : new Vector3f(pad.CenterX + 0.5f, surfaceY + 2f, pad.CenterZ + 0.5f);
        session.State.Position = feet;
        session.AwaitingSpawnAdopt = true; // #865: the client still streams its pre-landing pose for a beat
        if (clearSentChunks)
        {
            session.Streaming.SentChunks.Clear();
        }

        if (!session.Spectating)
        {
            session.State.RespawnPoint = feet;
            session.State.AboardShip = true;
        }

        return feet;
    }

    /// <summary>The others on the body see this player's ship come down at its place (item 38).</summary>
    private void ShowTouchdownToOthers(PlayerSession session)
    {
        var pad = PlayerPad(session);
        var rec = _worlds.Active.LandedFor(session.State.PlayerId);
        int ground = rec.Placed ? rec.Origin.Y - 1 : PadSurfaceY(pad.CenterX, pad.CenterZ); // where the hull comes down, not where the pad is
        BroadcastShipTransit(session, session.CurrentLocationId, pad.CenterX + 0.5f, ground, pad.CenterZ + 0.5f, landing: true);
    }

    /// <summary>Everything a client needs of the active world after it was told to enter it. <paramref name="airborne"/> (#4790): the
    /// player flies above it — no ground under the feet, no snap to a place, no animals and pets around them, but the map as walked and
    /// as seen from the air.</summary>
    private void SendWorldSnapshot(PlayerSession session, Vector3f feet, bool airborne)
    {
        // The parked ship objects and the ground go out BEFORE the position (#1450): the client settles the
        // moment it knows where it is, and the deck it is meant to stand on has to exist by then — with the
        // ship arriving after the snap, the terrain under the pad answered the ground check and the player
        // sank through the deck. The RespawnNotice puts the landing on the strict "feet on a floor" settle
        // (the same channel the touchdown from flight uses, #971) instead of the loose world-spawn one.
        SendLandedShips(session); // every parked ship object on this world (incl. the player's own)
        if (!airborne)
        {
            StreamFootingNow(session, feet);
        }

        SendPlayerState(session);
        if (!airborne)
        {
            Send(session, new RespawnNotice { X = feet.X, Y = feet.Y, Z = feet.Z, Reason = "@srv.land.touchdown" });
        }

        SendShipCombatStatus(session);
        SendShipPlacement(session);
        SendShipStations(session);
        SendStationsInReach(session); // #1070: the Tab-menu gates start from the server truth, not a guess
        SendPlanetPois(session);
        SendEnvironment(session);
        if (!session.Spectating && !airborne)
        {
            // Observers watch the world as it is: they neither seed fauna around themselves nor bring pets
            // along, both of which would be visible changes made by an invisible person (issue #487).
            QueueFaunaSeed(session); // arrive to a living world, once its ground has streamed in (#2960)
            SpawnCompanionsForSession(session); // re-materialise the player's pets if this is their companions' home world
        }

        SendWorldThings(session);
        if (airborne)
        {
            SendLandingPads(session); // a pilot in the air has claimed nothing — nobody else's map changes
        }
        else
        {
            BroadcastLandingPads(session); // the arrival claimed a pad — everyone's map must show it (#1020)
        }

        SendContainers(session);
        SendStarMap(session);
        SendSystemWeather(session); // #2173: the live weather of the system's bodies (sky bodies, maps)
        SendShipRepairStatus(session); // the repair panel follows the ship, not the last console press (#1561)
        SyncAppearance(session); // faces + body paintings both ways — appearance is per-world state (#982)
        if (_world.LocationId == GuardianCoreBodyId)
        {
            SendDuelNodeTo(session); // #2478: a duel running at the core shows its current node to whoever lands there
        }

        SendFlyingShipDesigns(session);
        if (airborne)
        {
            SendExploredMap(session, _world.LocationId); // a landing sends it with the visit
            SendSeenFromAir(session, _world.LocationId);
        }
    }

    /// <summary>The per-world lists of the active world: its creatures, doors, finds, buildings, markers, machines, rails and bases.
    /// </summary>
    private void SendWorldThings(PlayerSession session)
    {
        SendCreatures(session);
        SendCompanions(session); // the player's full companion roster (for the Companions menu tab)
        SendDoors(session);
        SendDataCubes(session); // minigame download cubes on this body
        SendNetFragments(session); // story net fragments on this body (P2)
        SendVegaObjective(session); // the story objective is per body — "a fragment is HERE" (#1110)
        SendFactories(session); // factories on this body (animated machines + production terminals)
        SendLandmarks(session); // #3494/#3497: the landmark's far silhouette and its sound emitters
        SendBeacons(session);
        SendMarkers(session); // the new body's markers (#1217) — the old world's set is stale now
        SendBeams(session); // placed beam blocks (teleporter pads) on this body
        SendCrystalNet(session); // #2046: the Crystal Net lists of this world
        SendRails(session);      // #2113: the rail lines and trains of this world
        SendBases(session); // player-founded bases on this body (Grundstein markers)
        MigrateSettlementMemory(session); // #2598: this body's old shared villager entries become people (once)
    }

    /// <summary>#4790: the ships that fly over the active world right now, for a newcomer — their poses come with the tick, their
    /// designs only once. Nothing for a client that does not know flying ships.</summary>
    private void SendFlyingShipDesigns(PlayerSession session)
    {
        if (!session.SupportsAtmosphereFlight)
        {
            return;
        }

        var pilots = JoinedInActiveWorld().Where(s => s != session && IsAirborne(s)).ToList();
        if (pilots.Count == 0)
        {
            return;
        }

        foreach (var pilot in pilots)
        {
            SetCurrent(pilot); // a ship is built from the one under the cursor
            SendShipDesign(session, BuildShipStructure(pilot.State.PlayerId), "ship_remote");
        }

        SetCurrent(session);
    }

    /// <summary>#4790: the pilot comes down out of this world's sky, at the place they hold already — a free spot, an old pad or a base
    /// pad. <paramref name="kind"/> is one of the <c>GameEventKeys.AirLanded…</c> arguments. The first landing on a body the pilot dived
    /// into books the arrival.</summary>
    private void LandFromAir(PlayerSession session, string kind)
    {
        EndAtmosphereFlight(session, FlightEnd.Landed);
        RelocateToAssignedPad(session, fromAir: true); // places the ship, sends it, puts the pilot aboard
        BookTouchdown(session);
        RaiseGameEvent(session, GameEventKeys.AirLanded, kind);
        ShipAiOnAirLanded(session, kind);
        MarkWalkedAround(session);
        QueueFaunaSeed(session);
        SpawnCompanionsForSession(session);
        BroadcastCreatures(); // the pets are out again, for everybody here
        CheckpointSave("landed from the air");
    }

    /// <summary>Test seam: makes this player's world and ship the active ones, as the server does before it answers them.</summary>
    internal void ServeForTest(PlayerSession session) => Serve(session);

    /// <summary>Test seam: one half of an arrival alone — the change of world without a landing.</summary>
    internal void EnterWorldForTest(PlayerSession session, string bodyId, Vector3f feet, bool airborne)
    {
        Serve(session);
        var body = _galaxy!.FindBody(bodyId)!;
        MoveSessionToBody(session, body);
        SetCurrent(session);
        Send(session, new WorldReset { PlanetType = body.PlanetType!, LocationId = body.Id });
        SendWorldSnapshot(session, feet, airborne);
    }

    /// <summary>Test seam: the landing out of the sky, at the place the player holds.</summary>
    internal void LandFromAirForTest(PlayerSession session, string kind)
    {
        Serve(session);
        LandFromAir(session, kind);
    }
}

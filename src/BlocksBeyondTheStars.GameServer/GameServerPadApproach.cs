// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Landing on an old pad, a base pad or a city field from the air (#4797): the pad is reserved for the pilot while they fly there.
/// For everybody else — players and traders alike — a reserved pad is a taken one (<see cref="PadOccupiedByOther"/>,
/// <see cref="BasePadHolderName"/>). The place the pilot started from stays theirs until they are down.
/// </summary>
public sealed partial class GameServer
{
    private const string PadLavaText = "@srv.land.pad_lava";
    private const string PadTakenText = "@srv.land.pad_taken";
    private const string PadBuiltOverText = "@srv.land.pad_built_over";
    private const string BasePadLockedText = "@srv.basepad.locked";
    private const string UnknownPortText = "@srv.cityport.unknown";
    private const string PadTooFarText = "@srv.flight.too_far";

    private void HandlePadApproach(PlayerSession session, PadApproachIntent intent)
    {
        if (!IsAirborne(session))
        {
            return;
        }

        Vector3i? cell = intent.HasPadCell ? new Vector3i(intent.PadCellX, intent.PadCellY, intent.PadCellZ) : null;
        switch (intent.Kind)
        {
            case PadApproachKinds.Reserve:
                session.Flight.Search = null; // the pilot chose for themselves
                session.Flight.HeldSpot = null;
                session.Flight.HeldSpotUntil = 0;
                Send(session, ReservePad(session, intent.PadIndex, cell));
                break;

            case PadApproachKinds.TouchDown:
                TouchDownOnPad(session, intent.PadIndex, cell);
                break;

            case PadApproachKinds.Cancel:
                bool reserved = ReservesAPad(session);
                session.Flight.ClearLanding();
                if (reserved)
                {
                    BroadcastLandingPads();
                }

                break;
        }
    }

    /// <summary>Reserves (or renews) a pad for a pilot: the old pad <paramref name="padIndex"/>, or the base pad in
    /// <paramref name="basePad"/>. When it cannot be had, the pilot has no reservation afterwards.</summary>
    private PadReservation ReservePad(PlayerSession session, int padIndex, Vector3i? basePad)
    {
        SetActiveWorld(session.CurrentLocationId);
        SetCurrent(session);
        if (LandingProblem(session, padIndex, basePad) is { } problem)
        {
            DropReservation(session);
            return Answer(padIndex, basePad, problem);
        }

        var flight = session.Flight;
        bool renewed = Reserves(session, padIndex, basePad);
        flight.ReservedPadIndex = basePad is null ? padIndex : -1;
        flight.ReservedBasePad = basePad;
        flight.ReservedUntil = _uptime + AtmosphereFlightRules.ReservationSeconds;
        var rest = RestPoseOn(session, padIndex, basePad);
        flight.StreamTarget = rest.ToBlock();
        if (!renewed)
        {
            BroadcastLandingPads();
        }

        var answer = Answer(padIndex, basePad, string.Empty);
        answer.Ok = true;
        answer.X = rest.X;
        answer.Y = rest.Y;
        answer.Z = rest.Z;
        answer.SecondsLeft = (float)AtmosphereFlightRules.ReservationSeconds;
        return answer;
    }

    /// <summary>The ship is right above the pad and comes down. A reservation that has run out is no hindrance while the pad is
    /// still free.</summary>
    private void TouchDownOnPad(PlayerSession session, int padIndex, Vector3i? basePad)
    {
        if (LandingProblem(session, padIndex, basePad) is { } problem)
        {
            DropReservation(session);
            Send(session, Answer(padIndex, basePad, problem));
            return;
        }

        var rest = RestPoseOn(session, padIndex, basePad);
        var at = session.State.Position;
        const float range = AtmosphereFlightRules.PadTouchdownRange;
        if (at.Y - rest.Y > AtmosphereFlightRules.TouchdownHeight
            || WorldConstants.WrapDistanceSquared(new Vector3f(at.X, 0f, at.Z), new Vector3f(rest.X, 0f, rest.Z), _world.Circumference) > range * range)
        {
            Send(session, Answer(padIndex, basePad, PadTooFarText));
            return;
        }

        if (basePad is { } cell)
        {
            session.HoldBasePad(cell);
        }
        else
        {
            session.HoldPad(padIndex);
        }

        LandFromAir(session, basePad is null ? GameEventKeys.AirLandedPad : GameEventKeys.AirLandedBase);
    }

    /// <summary>Ends the reservations of the active world that have run out.</summary>
    private void TickReservations()
    {
        var late = JoinedInActiveWorld().Where(s => HasReservation(s) && _uptime >= s.Flight.ReservedUntil).ToList();
        foreach (var session in late)
        {
            var lost = Answer(session.Flight.ReservedPadIndex, session.Flight.ReservedBasePad, string.Empty);
            ClearReservation(session);
            Send(session, lost); // without a text: the pilot flies on, and may simply choose again
        }

        if (late.Count > 0)
        {
            BroadcastLandingPads();
        }
    }

    /// <summary>Why a pilot cannot have a pad, or null. What was promised to them holds: neither another free pad nor the owner's new
    /// setting turns away whoever has the pad reserved.</summary>
    private string? LandingProblem(PlayerSession session, int padIndex, Vector3i? basePad)
    {
        string? problem = basePad is { } cell
            ? BasePadProblem(session, session.CurrentLocationId, cell)
            : PadProblem(session, session.CurrentLocationId, _landingPads.Count, padIndex);
        return problem is PadLavaText or BasePadLockedText or UnknownPortText && Reserves(session, padIndex, basePad) ? null : problem;
    }

    // ---------------- the pads the landing ring asks about ----------------

    IEnumerable<PadPlace> ILandingSpotHost.Pads
    {
        get
        {
            if (_landingPads.Count == 0)
            {
                BuildLandingPads();
            }

            return _landingPads.Select(pad => new PadPlace(pad.Index, null, pad.CenterX, pad.CenterY, pad.CenterZ, pad.Radius))
                .Concat(CellPads.Where(pad => pad.Planet == _world.LocationId)
                    .Select(pad => new PadPlace(-1, pad.Cell, pad.Cell.X, pad.Cell.Y, pad.Cell.Z, BasePadRules.HalfSize)));
        }
    }

    PadRefusal ILandingSpotHost.AgainstPad(PlayerSession session, PadPlace pad)
        => LandingProblem(session, pad.Index, pad.Cell) is { } problem ? new PadRefusal(RefusalOf(problem), problem) : PadRefusal.None;

    /// <summary>The short reason of the ring for a pad that cannot be had.</summary>
    private static LandingRefusal RefusalOf(string problem) => problem switch
    {
        PadTakenText => LandingRefusal.Ship,
        PadBuiltOverText => LandingRefusal.Built,
        PadLavaText => LandingRefusal.Lava,
        BasePadLockedText => LandingRefusal.StrangersBase,
        _ => LandingRefusal.Pad,
    };

    LandingGuide? ILandingSpotHost.GuideTo(PlayerSession session, PadPlace pad)
    {
        var kept = ReservePad(session, pad.Index, pad.Cell);
        return !kept.Ok ? null : new LandingGuide
        {
            Kind = LandingGuideKinds.Pad,
            X = kept.X,
            Y = kept.Y,
            Z = kept.Z,
            PadIndex = kept.PadIndex,
            HasPadCell = kept.HasPadCell,
            PadCellX = kept.PadCellX,
            PadCellY = kept.PadCellY,
            PadCellZ = kept.PadCellZ,
        };
    }

    /// <summary>Where the ship of the served player will stand on a pad, as a flight pose: the middle of the hull, at the height of
    /// its underside — the same numbers <see cref="PlaceLandedShip"/> places it with.</summary>
    private Vector3f RestPoseOn(PlayerSession session, int padIndex, Vector3i? basePad)
    {
        var hull = BuildShipStructure(session.State.PlayerId);
        var (cx, cz) = basePad is { } cell ? (cell.X, cell.Z) : (_landingPads[padIndex].CenterX, _landingPads[padIndex].CenterZ);
        return new Vector3f(
            cx - (hull.Width / 2) + (hull.Width / 2f),
            HullFloorY(session, cx, cz, hull),
            cz - (hull.Length / 2) + (hull.Length / 2f));
    }

    private static PadReservation Answer(int padIndex, Vector3i? basePad, string reason)
    {
        var cell = basePad ?? default;
        return new PadReservation
        {
            Reason = reason,
            PadIndex = basePad is null ? padIndex : -1,
            HasPadCell = basePad is not null,
            PadCellX = cell.X,
            PadCellY = cell.Y,
            PadCellZ = cell.Z,
        };
    }

    // ---------------- who has reserved what ----------------

    private bool Reserves(PlayerSession session, int padIndex, Vector3i? basePad)
        => basePad is { } cell ? ReservesBasePad(session, cell) : session.Flight.Reserves(padIndex, _uptime);

    /// <summary>Whether this pilot holds a running reservation on the base pad (or city field) at a cell of the body they fly
    /// over.</summary>
    private bool ReservesBasePad(PlayerSession session, Vector3i cell)
        => session.Flight.ReservedBasePad is { } reserved && reserved == cell && _uptime < session.Flight.ReservedUntil;

    private bool ReservesAPad(PlayerSession session) => HasReservation(session) && _uptime < session.Flight.ReservedUntil;

    private static bool HasReservation(PlayerSession session)
        => session.Flight.ReservedPadIndex >= 0 || session.Flight.ReservedBasePad is not null;

    private static void ClearReservation(PlayerSession session)
    {
        session.Flight.ReservedPadIndex = -1;
        session.Flight.ReservedBasePad = null;
        session.Flight.ReservedUntil = 0;
        session.Flight.StreamTarget = null;
    }

    /// <summary>Gives a reservation back before its time, and shows the others that the pad is free.</summary>
    private void DropReservation(PlayerSession session)
    {
        if (HasReservation(session))
        {
            ClearReservation(session);
            BroadcastLandingPads();
        }
    }

    /// <summary>Sends the pad list of a body to everybody on it, whichever world is being served.</summary>
    private void ShowPadsOf(string bodyId)
    {
        if (_worlds.Find(bodyId) is not { } world)
        {
            return;
        }

        var served = _worlds.Active;
        _worlds.Active = world;
        try
        {
            BroadcastLandingPads();
        }
        finally
        {
            _worlds.Active = served;
        }
    }
}

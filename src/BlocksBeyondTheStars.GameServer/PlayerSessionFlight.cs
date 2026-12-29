// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Where a player is between space and ground: not flying over a planet, still in space while the world below loads, or
/// flying in it.</summary>
public enum AirFlightPhase : byte
{
    None,
    Entering,
    Airborne,
}

/// <summary>A player's flight over a planet (#4790), part of <see cref="PlayerSession"/>. RAM only, except
/// <see cref="BodyNotBooked"/>; that a player flew when they left is in <see cref="PlayerState.InAirFlight"/>. While the ship flies,
/// <see cref="PlayerState.Position"/> is the ship's position.</summary>
public sealed class PlayerSessionFlight
{
    private readonly PlayerState _state;

    /// <param name="state">The player this flight belongs to; a flight without one keeps a state of its own.</param>
    public PlayerSessionFlight(PlayerState? state = null)
    {
        _state = state ?? new PlayerState();
    }

    public AirFlightPhase Phase { get; set; }

    public bool Airborne => Phase == AirFlightPhase.Airborne;

    // --- The dive ---

    public string EntryBodyId { get; set; } = string.Empty;
    public int EntryX { get; set; }
    public int EntryZ { get; set; }
    public float EntryHeading { get; set; }
    public double EntryStartedAt { get; set; }

    /// <summary>The client has said that its clouds are closed, so the change of world cannot be seen.</summary>
    public bool CoverClosed { get; set; }

    /// <summary>The reason the client was last told while it waits; the same one is not sent twice.</summary>
    public string EntryReasonSent { get; set; } = string.Empty;

    /// <summary>The player dived or jumped to the body they are at but has not landed on it: visit, missions and story count at the
    /// first landing. In the save, so that it outlives leaving the server.</summary>
    public bool BodyNotBooked
    {
        get => _state.BodyNotBooked;
        set => _state.BodyNotBooked = value;
    }

    // --- The pose (the position is PlayerState.Position) ---

    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float Roll { get; set; }
    public float Speed { get; set; }
    public float Ceiling { get; set; }

    /// <summary>The highest <c>FlightPoseIntent.Sequence</c> taken so far; an older one is dropped.</summary>
    public int LastSequence { get; set; }

    /// <summary>How far (blocks) the poses to come may move the ship: time fills it up, every pose takes its distance out.</summary>
    public double PoseBudget { get; set; }

    /// <summary>When <see cref="PoseBudget"/> was last filled up.</summary>
    public double PoseBudgetAt { get; set; }

    public double LastCorrectionAt { get; set; }
    public double AirborneSince { get; set; }

    // --- The landing ---

    /// <summary>The spot kept free for this pilot until <see cref="HeldSpotUntil"/>; it blocks others like a parked ship.</summary>
    public FreeLandingSpot? HeldSpot { get; set; }
    public double HeldSpotUntil { get; set; }

    /// <summary>The old pad (or, in <see cref="ReservedBasePad"/>, the base pad's cell) reserved until
    /// <see cref="ReservedUntil"/>.</summary>
    public int ReservedPadIndex { get; set; } = -1;
    public Vector3i? ReservedBasePad { get; set; }
    public double ReservedUntil { get; set; }

    public double RingAt { get; set; }

    /// <summary>The landing ring as the client last heard it.</summary>
    public LandingSpotState? RingSent { get; set; }

    internal LandingSearch? Search { get; set; }

    /// <summary>The place the ship is about to land at: its columns are streamed first.</summary>
    public Vector3i? StreamTarget { get; set; }

    /// <summary>Whether this pilot holds a running reservation on the old pad <paramref name="padIndex"/>.</summary>
    public bool Reserves(int padIndex, double now) => padIndex >= 0 && ReservedPadIndex == padIndex && now < ReservedUntil;

    /// <summary>Drops everything that belongs to a landing: held spot, reservation, search and target. <see cref="RingSent"/> stays,
    /// as the client goes on showing it: the next look at the ground tells what has changed.</summary>
    public void ClearLanding()
    {
        HeldSpot = null;
        HeldSpotUntil = 0;
        ReservedPadIndex = -1;
        ReservedBasePad = null;
        ReservedUntil = 0;
        RingAt = 0;
        Search = null;
        StreamTarget = null;
    }

    /// <summary>Everything back to the start, except <see cref="BodyNotBooked"/> (a climb does not book the body) and
    /// <see cref="LastSequence"/> (the client counts on for the whole connection, so a late pose of the last flight stays old).</summary>
    public void Clear()
    {
        ClearLanding();
        RingSent = null;
        Phase = AirFlightPhase.None;
        EntryBodyId = string.Empty;
        EntryX = 0;
        EntryZ = 0;
        EntryHeading = 0f;
        EntryStartedAt = 0;
        CoverClosed = false;
        EntryReasonSent = string.Empty;
        Yaw = 0f;
        Pitch = 0f;
        Roll = 0f;
        Speed = 0f;
        Ceiling = 0f;
        PoseBudget = 0;
        PoseBudgetAt = 0;
        LastCorrectionAt = 0;
        AirborneSince = 0;
    }
}

/// <summary>What the map from the air owes this client (#4800), part of <see cref="PlayerSession"/>.</summary>
public sealed class PlayerSessionAirMap
{
    /// <summary>A place on the map was found or came closer: the list of places is due.</summary>
    public bool PoisDirty { get; set; }

    public double PoisSentAt { get; set; }

    public double SweepAt { get; set; }

    /// <summary>The map cells seen since the last <c>SeenFromAirData</c>.</summary>
    public List<int> Added { get; } = new();
}

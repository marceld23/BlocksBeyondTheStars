// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// The flight over a planet as the server sent it (#4794): whether the player flies and where the server put the ship last, how
/// a dive stands, the landing ring, and the answers to a landing. Only the message handlers write it; the client never calls
/// itself airborne.
/// </summary>
public sealed class AirborneClientState
{
    /// <summary><see cref="EntryPhase"/> while the server has not said anything about the dive.</summary>
    public const byte NoEntryWord = 255;

    // How far the worlds that the server reported on are loaded, by body: the approach learns it before the dive begins.
    private readonly Dictionary<string, float> _loadShares = new Dictionary<string, float>(StringComparer.Ordinal);

    private string? _stateText;
    private LandingGuide? _guide;
    private PadReservation? _reservation;

    /// <summary>This server knows the flight and allows it (<see cref="JoinAccepted.AtmosphereFlightSupported"/>).</summary>
    public bool CanFlyOver { get; private set; }

    /// <summary>The last <see cref="AirborneState.Active"/>.</summary>
    public bool Airborne { get; private set; }

    /// <summary>Why the last <see cref="AirborneState"/> came (<see cref="AirborneSources"/>).</summary>
    public byte Source { get; private set; }

    public string BodyId { get; private set; } = string.Empty;

    /// <summary>The pose the server set last: the start of the flight or a correction (<see cref="PoseSerial"/>).</summary>
    public float X { get; private set; }

    public float Y { get; private set; }
    public float Z { get; private set; }
    public float Yaw { get; private set; }
    public float Speed { get; private set; }

    /// <summary>The highest the ship flies here (a world height).</summary>
    public float Ceiling { get; private set; }

    /// <summary>What the ship makes of the top speed; 1 before the first flight.</summary>
    public float ShipFactor { get; private set; } = 1f;

    public bool SmallBody { get; private set; }

    /// <summary>Where a ship may land here (<see cref="LandingModes"/>).</summary>
    public byte LandingMode { get; private set; }

    /// <summary>Rises with every pose the server sets: the flight takes that pose over at once.</summary>
    public int PoseSerial { get; private set; }

    /// <summary>Why the last flight ended, or why a lift-off was refused; empty while flying.</summary>
    public string EndReason { get; private set; } = string.Empty;

    /// <summary>The body of the dive that runs, or that led into this flight.</summary>
    public string EntryBodyId { get; private set; } = string.Empty;

    /// <summary>How the dive stands (<see cref="EntryPhases"/>), <see cref="NoEntryWord"/> without a word of the server.</summary>
    public byte EntryPhase { get; private set; } = NoEntryWord;

    public string EntryReason { get; private set; } = string.Empty;

    /// <summary>The server moves the player out of space into the air of a planet, and its word that he flies there has not come yet:
    /// the messages of one tick may be read in two frames.</summary>
    public bool AwaitsFlight => EntryPhase == EntryPhases.Switching && !Airborne;

    /// <summary>How much of the dive's world is loaded, 0 to 1.</summary>
    public float LoadShare => Airborne ? 1f : _loadShares.TryGetValue(EntryBodyId, out float share) ? share : 0f;

    /// <summary>Rises with every word about a dive or a load: the server still answers.</summary>
    public int EntryWords { get; private set; }

    /// <summary>The place under the landing ring, null while the ring is off.</summary>
    public LandingSpotState? Spot { get; private set; }

    /// <summary>The ships over this planet; the server names the own one too.</summary>
    public FlyingShipTracks Ships { get; } = new FlyingShipTracks();

    /// <summary>The text of the last <see cref="AirborneState"/> that had one, whether it began or ended a flight; given once.</summary>
    public string? TakeStateText()
    {
        string? text = _stateText;
        _stateText = null;
        return text;
    }

    /// <summary>The server's answer to "land here"; given once.</summary>
    public LandingGuide? TakeGuide()
    {
        var guide = _guide;
        _guide = null;
        return guide;
    }

    /// <summary>The server's answer to a pad request, or the word that a reservation is lost; given once.</summary>
    public PadReservation? TakeReservation()
    {
        var reservation = _reservation;
        _reservation = null;
        return reservation;
    }

    /// <summary>A dive is about to be asked for: the answers of the last one are forgotten, a load share the approach already
    /// learned stays.</summary>
    public void BeginEntry(string bodyId)
    {
        EntryBodyId = bodyId ?? string.Empty;
        EntryPhase = NoEntryWord;
        EntryReason = string.Empty;
    }

    /// <summary>A new session: nothing of an earlier one counts.</summary>
    public void OnJoin(JoinAccepted m)
    {
        Reset();
        CanFlyOver = m.AtmosphereFlightSupported;
    }

    public void OnEntry(AtmosphereEntryState m)
    {
        if (!string.IsNullOrEmpty(m.BodyId))
        {
            EntryBodyId = m.BodyId; // the empty id a dive may be asked with is answered by its real one
        }

        EntryPhase = m.Phase;
        EntryReason = m.Reason ?? string.Empty;
        EntryWords++;
    }

    /// <summary>The client has called the dive off because the server fell silent: no word about it counts any more. A flight that
    /// begins all the same still does.</summary>
    public void GiveUpEntry()
    {
        if (!Airborne)
        {
            EndEntry();
        }
    }

    public void OnProgress(WorldLoadProgress m)
    {
        _loadShares[m.BodyId ?? string.Empty] = m.Failed || m.Steps <= 0 ? 0f : Math.Clamp(m.Step / (float)m.Steps, 0f, 1f);
        EntryWords++;
    }

    public void OnState(AirborneState m)
    {
        Airborne = m.Active;
        Source = m.Source;
        if (!string.IsNullOrEmpty(m.Reason))
        {
            _stateText = m.Reason;
        }

        if (!m.Active)
        {
            EndReason = m.Reason ?? string.Empty;
            ForgetLanding();
            return;
        }

        EndReason = string.Empty;
        BodyId = m.BodyId ?? string.Empty;
        X = m.X;
        Y = m.Y;
        Z = m.Z;
        Yaw = m.Yaw;
        Speed = m.Speed;
        Ceiling = m.Ceiling;
        ShipFactor = m.ShipFactor;
        SmallBody = m.SmallBody;
        LandingMode = m.LandingMode;
        PoseSerial++;
        EndEntry();
    }

    public void OnSpot(LandingSpotState m) => Spot = m.Grade == LandingGrades.Hidden ? null : m;

    public void OnGuide(LandingGuide m) => _guide = m;

    public void OnReservation(PadReservation m) => _reservation = m;

    public void OnShips(FlyingShips m, double now) => Ships.Take(m, now);

    /// <summary>Another world: what belonged to the old one is gone. Without <paramref name="airborne"/> the player arrives on
    /// the ground, so a flight and a dive are over too.</summary>
    public void OnWorldReset(bool airborne)
    {
        Ships.Clear();
        ForgetLanding();
        if (!airborne)
        {
            Airborne = false;
            EndEntry();
            EntryBodyId = string.Empty;
        }
    }

    /// <summary>The connection is gone. The poses keep counting up, so a later one is never taken for an old one.</summary>
    public void Reset()
    {
        OnWorldReset(false);
        _loadShares.Clear();
        _stateText = null;
        CanFlyOver = false;
        Source = 0;
        BodyId = EndReason = string.Empty;
        X = Y = Z = Yaw = Speed = Ceiling = 0f;
        ShipFactor = 1f;
        SmallBody = false;
        LandingMode = LandingModes.None;
    }

    private void EndEntry()
    {
        _loadShares.Remove(EntryBodyId); // a later dive onto the same body starts from the server's next word
        EntryPhase = NoEntryWord;
        EntryReason = string.Empty;
    }

    private void ForgetLanding()
    {
        Spot = null;
        _guide = null;
        _reservation = null;
    }
}

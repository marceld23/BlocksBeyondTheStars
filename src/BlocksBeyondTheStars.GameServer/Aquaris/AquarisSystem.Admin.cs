// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The administrator's <c>/technician</c> (#4924; verb <c>technician</c>, behind the world's cheat rule): <c>where</c> (also
/// without a word) says who is awake and where, <c>here</c> wakes one beside the administrator — with the cue, so the waking can
/// be looked at again and again —, <c>move</c> brings it over, from another world too, <c>speak</c> gives it a language,
/// <c>reset</c> lets it sleep again and makes the administrator forget it, <c>refill</c> fills the red fluid of the big dwelling
/// on this world. The word "Aquaris" is not in its texts: an administrator plays the story too.
/// </summary>
internal sealed partial class AquarisSystem
{
    internal void Admin(PlayerSession session, string? argument)
    {
        switch ((argument ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "":
            case "where":
                TellWhere(session);
                break;
            case "here":
                AdminHere(session, wake: true);
                break;
            case "move":
                AdminHere(session, wake: false);
                break;
            case "speak":
                AdminSpeak(session);
                break;
            case "reset":
                AdminReset(session);
                break;
            case "refill":
                int cells = _host.RefillTechnicianTanks();
                _host.CheatLog(session.State, $"refilled {cells} cells of red fluid on {_host.World.LocationId}");
                Say(session, "srv.technician.refilled", ("{count}", cells.ToString(CultureInfo.InvariantCulture)));
                break;
            default:
                _host.Reject(session, "admin", "@srv.technician.unknown");
                break;
        }
    }

    private void TellWhere(PlayerSession session)
    {
        if (!AnyoneAwake)
        {
            Say(session, "srv.technician.nobody", ("{planet}", _host.AquarisHomes.Count > 0 ? _host.BodyDisplayName(_host.AquarisHomes[0]) : "–"));
            return;
        }

        var r = _host.AquarisAwake[0];
        string Cell(float v) => ((int)Math.Floor(v)).ToString(CultureInfo.InvariantCulture);
        Say(session, "srv.technician.where", ("{planet}", _host.BodyDisplayName(r.LocationId)),
            ("{x}", Cell(r.X)), ("{y}", Cell(r.Y)), ("{z}", Cell(r.Z)));
    }

    /// <summary>Wakes one beside the administrator, or brings the one awake there.</summary>
    private void AdminHere(PlayerSession session, bool wake)
    {
        if (_host.OffGround(session.State.PlayerId) || session.CurrentLocationId != _host.World.LocationId)
        {
            _host.Reject(session, "admin", "@srv.technician.not_here");
            return;
        }

        if (wake == AnyoneAwake)
        {
            TellWhere(session); // awake already, or nobody there to move
            return;
        }

        var at = session.State.Position;
        var eye = new Vector3f(at.X + 2.5f, at.Y + 1f, at.Z).ToBlock();
        var feet = SpotAt(eye, at);
        if (wake)
        {
            _host.BroadcastToWorld(new SoundFx { SoundId = WakeSound, X = eye.X + 0.5f, Y = eye.Y + 0.5f, Z = eye.Z + 0.5f });
            _host.AquarisAwake.Add(NewRecord(feet, session.State.PlayerId));
        }

        var record = _host.AquarisAwake[0];
        MoveTo(record, feet);
        _host.CheatLog(session.State, FormattableString.Invariant($"{(wake ? "woke" : "moved")} a Grand Technician on {record.LocationId} at ({record.X}, {record.Y}, {record.Z})"));
        TellWhere(session);
    }

    private void AdminSpeak(PlayerSession session)
    {
        if (RecordHere() is not { } record)
        {
            TellWhere(session);
            return;
        }

        record.Speaks = true;
        _host.SaveAquaris(null);
        _host.CheatLog(session.State, "gave the woken Grand Technician a language");
        TellWhere(session);
    }

    /// <summary>It sleeps again (no eye comes back), and the administrator has never met it: every line, talk and mark of it can
    /// be seen once more.</summary>
    private void AdminReset(PlayerSession session)
    {
        _host.AquarisAwake.Clear();
        session.State.Milestones.RemoveWhere(m => m.StartsWith("aquaris:", StringComparison.Ordinal)
            || m.StartsWith(HintMilestone, StringComparison.Ordinal)
            || m.StartsWith("dialog:aquaris_", StringComparison.Ordinal) || m.StartsWith("dialogflag:aquaris_", StringComparison.Ordinal));
        session.State.UnlockedBlueprints.Remove(MemoryItem); // its picture of the plan is part of the first talk
        _host.SaveAquaris(session);
        DropFigures();
        foreach (var s in new List<PlayerSession>(_host.JoinedInActiveWorld()))
        {
            _host.SendPlanetPois(s);
        }

        _host.CheatLog(session.State, "let the Grand Technicians sleep again");
        Say(session, "srv.technician.reset");
    }

    private void Say(PlayerSession session, string key, params (string Token, string Value)[] with)
    {
        string text = _host.Localize(session.Locale, key);
        foreach (var (token, value) in with)
        {
            text = text.Replace(token, value, StringComparison.Ordinal);
        }

        _host.Send(session, new ServerMessage { Text = text });
    }
}

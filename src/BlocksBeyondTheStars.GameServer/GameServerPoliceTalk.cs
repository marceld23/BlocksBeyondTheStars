// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The police officer hands out the wanted poster himself (#4501, Justus: "How do I get the police's jobs?"). The police job
/// (#4482) is coined at the settlement's mission board, but it names the officer as its giver and a child asks the officer.
/// His talk (<c>data/dialogs.json</c>, <c>job: police_officer</c>) has three replies:
/// <list type="bullet">
/// <item><b>"Got a job for me?"</b> (<see cref="PoliceJobConsequence"/>): a caught robber of THIS station is turned in here
/// (as at the board); a robber still at large is named again; otherwise this settlement's "Wanted: …" job — the very id its
/// board offers (<see cref="EnsurePoliceMission"/>), the same rules (one police job at a time) — is taken in conversation,
/// its hideout goes on the map, and the officer says who it is (and that he sells shock cuffs when the player has none).
/// Without bandits (the option off, or Creative/Sandbox) it is quiet here: no robbers, no job.</item>
/// <item><b>"Where is the robber?"</b> (<see cref="PoliceWhereConsequence"/>): the hideout of the robber the player is
/// after goes on the map again. With a job from another city or world the officer says so (#4734).</item>
/// <item>"Bye".</item>
/// </list>
/// His banter line (the bubble beside the panel and the greeting at the counter) points to the wanted poster while a job is on
/// offer for the player here (<see cref="OfficerBanterKey"/>). No state of its own.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The dialogue consequence "give me the police job" (#4501).</summary>
    internal const string PoliceJobConsequence = "policejob";

    /// <summary>The dialogue consequence "where is the robber?" (#4501).</summary>
    internal const string PoliceWhereConsequence = "policewhere";

    /// <summary>The item the officer reminds the player of when they set out without it.</summary>
    private const string ShockCuffsItem = "shock_cuffs";

    /// <summary>"Got a job for me?" — see the class summary. Sets the officer's answer as the dialogue's response.</summary>
    private void ApplyPoliceJobConsequence(PlayerSession session, ServerNpc npc)
    {
        string locale = session.Locale;
        if (OfficerSettlement(npc) is not { } s)
        {
            _dialogResponseOverride = Localize(locale, "dlg.police_officer.r_quiet");
            return;
        }

        string boardKey = SettlementPlaceKey(s);
        var p = session.State;
        if (CaughtPoliceMission(p, boardKey) is { } caught)
        {
            _dialogResponseOverride = Localize(locale, HandleTurnInMission(session, caught.MissionId, fromOfficer: true)
                ? "dlg.police_officer.r_thanks"
                : "dlg.police_officer.r_turnin_later");
            return;
        }

        if (HeldPoliceMission(p) is { } held && PoliceMissionIds.TryParse(held.MissionId, out var heldParts))
        {
            bool atLarge = OpenPoliceMission(p)?.MissionId == held.MissionId;
            _dialogResponseOverride = Localize(locale, atLarge
                    ? RobberAtLargeKey(held.MissionId, heldParts, boardKey, "dlg.police_officer.r_busy")
                    : "dlg.police_officer.r_report_elsewhere")
                .Replace("{name}", Localize(locale, ArrestRules.NicknameKey(heldParts.Nickname)));
            return;
        }

        if (!BanditsActive || OfferedPoliceMission(p, boardKey, s) is not { } offered || !PoliceMissionIds.TryParse(offered, out var parts))
        {
            _dialogResponseOverride = Localize(locale, "dlg.police_officer.r_quiet");
            return;
        }

        HandleAcceptMission(session, offered, fromOfficer: true);
        if (HeldPoliceMission(p)?.MissionId != offered)
        {
            _dialogResponseOverride = Localize(locale, "dlg.police_officer.r_quiet"); // refused (the refusal toast says why)
            return;
        }

        string text = Localize(locale, "dlg.police_officer.r_job").Replace("{name}", Localize(locale, ArrestRules.NicknameKey(parts.Nickname)));
        if (!CarriesItem(session, ShockCuffsItem))
        {
            text += " " + Localize(locale, "dlg.police_officer.r_job_cuffs");
        }

        _dialogResponseOverride = text;
    }

    /// <summary>What the officer says about a robber still at large (#4734): <paramref name="hereKey"/> when he hides near
    /// this officer's own city, else that the job is from another city or another world — the map of this world shows no
    /// marker for the latter — or that nobody can find his hideout right now.</summary>
    private string RobberAtLargeKey(string missionId, PoliceMissionIds.Parsed parts, string boardKey, string hereKey)
    {
        if (PoliceSettlement(parts.Place) is not { } from)
        {
            return "dlg.police_officer.r_other_world";
        }

        if (!TryWantedHideout(from, missionId, out _))
        {
            return "dlg.police_officer.r_hidden";
        }

        return parts.Place == boardKey ? hereKey : "dlg.police_officer.r_other_city";
    }

    /// <summary>"Where is the robber?" — the hideout goes on the map again (the marker list is re-sent), or the officer says
    /// why it is not there (<see cref="RobberAtLargeKey"/>).</summary>
    private void ApplyPoliceWhereConsequence(PlayerSession session, ServerNpc npc)
    {
        if (OpenPoliceMission(session.State) is not { } open || !PoliceMissionIds.TryParse(open.MissionId, out var parts))
        {
            _dialogResponseOverride = Localize(session.Locale, "dlg.police_officer.r_where_none");
            return;
        }

        SendMarkers(session);
        string boardKey = OfficerSettlement(npc) is { } s ? SettlementPlaceKey(s) : string.Empty;
        _dialogResponseOverride = Localize(session.Locale, RobberAtLargeKey(open.MissionId, parts, boardKey, "dlg.police_officer.r_where"))
            .Replace("{name}", Localize(session.Locale, ArrestRules.NicknameKey(parts.Nickname)));
    }

    /// <summary>The officer's banter line on <paramref name="turn"/>: the wanted-poster line while a police job is on offer for
    /// this player at the officer's station, else his own lines in turn.</summary>
    private string OfficerBanterKey(PlayerSession session, ServerNpc npc, int turn)
        => BanditsActive && HeldPoliceMission(session.State) is null && OfficerSettlement(npc) is { } s
           && OfferedPoliceMission(session.State, SettlementPlaceKey(s), s) is not null
            ? "npc.police_officer.line.wanted"
            : KeeperBanter.OfficerKeyFor(turn);

    /// <summary>The intact settlement on the active world whose police station this officer serves, or null.</summary>
    private SettlementInstance? OfficerSettlement(ServerNpc npc)
    {
        foreach (var s in _settlements)
        {
            if (!s.Ruined && !string.IsNullOrEmpty(s.Name) && s.Name == npc.Settlement && HasPoliceStation(s))
            {
                return s;
            }
        }

        return null;
    }

    /// <summary>The police mission the player holds and has not turned in yet (caught or not), or null.</summary>
    private static MissionProgress? HeldPoliceMission(PlayerState player)
    {
        foreach (var m in player.Missions)
        {
            if (m.Status != MissionStatus.TurnedIn && PoliceMissionIds.IsPoliceMission(m.MissionId))
            {
                return m;
            }
        }

        return null;
    }

    /// <summary>The held police mission of this station whose robber is caught (ready to turn in), or null.</summary>
    private static MissionProgress? CaughtPoliceMission(PlayerState player, string boardKey)
    {
        if (HeldPoliceMission(player) is not { } held || !PoliceMissionIds.TryParse(held.MissionId, out var parts)
            || parts.Place != boardKey)
        {
            return null;
        }

        return held.ObjectiveProgress.Count > 0 && held.ObjectiveProgress[0] >= 1 ? held : null;
    }

    /// <summary>The police job this station's board offers the player right now (the board's own coin), or null.</summary>
    private string? OfferedPoliceMission(PlayerState player, string boardKey, SettlementInstance s)
    {
        var offered = new HashSet<string>(StringComparer.Ordinal);
        EnsurePoliceMission(player, boardKey, s, offered);
        foreach (string id in offered)
        {
            if (PoliceMissionIds.IsPoliceMission(id) && !player.Missions.Exists(m => m.MissionId == id))
            {
                return id;
            }
        }

        return null;
    }

    /// <summary>Test seam (#4501): an officer of the first settlement with a police station, standing
    /// <paramref name="offset"/> beside its mission board. Returns the officer's id, or 0 when no settlement has a station.</summary>
    internal int AddPoliceOfficerForTest(float offset = 1.2f)
    {
        foreach (var s in _settlements)
        {
            if (s.Ruined || string.IsNullOrEmpty(s.Name) || !HasPoliceStation(s))
            {
                continue;
            }

            foreach (var (type, pos) in s.Markers)
            {
                if (type == "mission_board")
                {
                    var at = new BlocksBeyondTheStars.Shared.Geometry.Vector3f(pos.X + offset, pos.Y, pos.Z);
                    int id = AddCityPostResidentForTest(at, CityPosts.PoliceOfficer);
                    _npcs.Find(n => n.Id == id)!.Settlement = s.Name;
                    return id;
                }
            }
        }

        return 0;
    }
}

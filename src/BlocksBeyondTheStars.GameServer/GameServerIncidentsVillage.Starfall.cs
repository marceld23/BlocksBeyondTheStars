// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>starfall</c> (#4165): at night near an inhabited village, many shooting stars cross the sky and the villagers gather on
/// the plaza for <see cref="StarfallGatheringSeconds"/> — the ring of the village festival (the festival pass seats, cheers,
/// dances and ends it) under a run key of its own, without the festival's tune and without the place's festival state (it
/// is not a festival). Every player within <see cref="StarfallSkyRange"/> of the plaza sees the sky
/// (<see cref="IncidentEffects.Starfall"/>, also a late arrival; off when they leave that range or the incident ends); one
/// who spends <see cref="StarfallStaySeconds"/> within <see cref="StarfallStayRange"/> of the plaza gets the present and the
/// knowledge once. There is no task; the incident ends with its lifetime.
/// <para>No collision with the village's own gatherings: it does not start while any run of the settlement goes on (the
/// calendar gathering's <c>gathering|…</c>, the village festival's <c>&lt;location&gt;|&lt;name&gt;</c>) or while a
/// village festival waits for its hero there; a festival that starts during the starfall takes the villagers over — the
/// starfall's ring is given up at once.</para>
/// </summary>
public sealed partial class GameServer
{
    internal const string StarfallStartLine = "incident.starfall.start";
    internal const string StarfallGiftLine = "incident.starfall.gift";
    internal const string StarfallMarker = "incident.starfall.marker";
    internal const string StarfallChip = "incident.starfall.chip";

    internal const double StarfallGatheringSeconds = 90.0;
    internal const float StarfallSkyRange = 120f;
    internal const float StarfallStayRange = 40f;
    internal const double StarfallStaySeconds = 30.0;
    private const int StarfallMinPeople = 3;

    /// <summary>The longest stretch one tick may count towards a player's stay (a world that did not tick for a while).</summary>
    private const double StarfallStayStepCap = 2.0;

    /// <summary>Every this many seconds a few villagers who stand in the ring look up.</summary>
    private const double StarfallLookUpGap = 8.0;
    private const int StarfallLookUpPeople = 3;

    /// <summary>The run key of an incident's gathering — its own family, never a calendar gathering's or a festival's.</summary>
    private static string StarfallRunKey(string incidentId) => "incident_starfall|" + incidentId;

    private bool StarfallStart(PlayerSession lead, Incident inc)
    {
        if (lead.State.AboardShip || InSpace(lead.State.PlayerId))
        {
            return false;
        }

        var village = IncidentVillageNear(lead.State.Position, IncidentVillageRange,
            s => IsNightAt(SettlementSquareCentre(s)) && !VillageGatheringBusy(s));
        if (village is null)
        {
            return false;
        }

        var anchor = FestivalAnchorFor(village);
        var attendees = FestivalAttendees(village.Name, anchor);
        if (attendees.Count < StarfallMinPeople)
        {
            return false;
        }

        BeginStarfall(inc, village, anchor, attendees);
        return true;
    }

    /// <summary>Whether the settlement already gathers (any run of it on this world) or a village festival waits for its hero.</summary>
    private bool VillageGatheringBusy(SettlementInstance s)
    {
        string loc = _world.LocationId;
        if (_festivalRuns.Values.Any(r => string.Equals(r.LocationId, loc, StringComparison.Ordinal)
                                          && string.Equals(r.Settlement, s.Name, StringComparison.Ordinal)))
        {
            return true;
        }

        return _meta.Festivals.TryGetValue(FestivalKey(loc, s.Name), out var record)
               && string.Equals(record.State, FestivalRecord.Pending, StringComparison.Ordinal);
    }

    private void BeginStarfall(Incident inc, SettlementInstance village, Vector3f anchor, System.Collections.Generic.List<ServerNpc> attendees)
    {
        string key = StarfallRunKey(inc.Id);
        var run = new FestivalRun(key, _world.LocationId, village.Name, heroId: string.Empty, heroName: string.Empty, anchor,
            _uptime + StarfallGatheringSeconds)
        {
            NextCheerAt = _uptime + FestivalFirstCheerDelay,
            NextJingleAt = double.MaxValue, // no festival tune: the sky is the show
        };
        SeatFestivalRing(run, attendees);
        _festivalRuns[key] = run;
        foreach (var npc in run.Spots.Keys)
        {
            ApplyRoutinePhase(npc, NpcPhase.Festival);
            npc.PhaseCheckedAt = _uptime;
        }

        var plaza = SettlementSquareCentre(village);
        inc.Vars["village"] = village.Name;
        inc.Vars["plaza"] = VillageCellText(new Vector3i((int)Math.Floor(plaza.X), (int)Math.Floor(plaza.Y), (int)Math.Floor(plaza.Z)));
        inc.Vars["look_at"] = (_uptime + StarfallLookUpGap).ToString("R", CultureInfo.InvariantCulture);
        SetIncidentSite(inc, plaza, StarfallMarker);
        SetIncidentObjective(inc, StarfallChip);
        foreach (var s in IncidentPlayersNear(inc, plaza, StarfallSkyRange))
        {
            SetIncidentEffect(inc, s, IncidentEffects.Starfall, active: true);
            IncidentSay(s, inc, StarfallStartLine, new[] { village.Name });
        }

        _log.Info($"Starfall over '{village.Name}': {run.Spots.Count} villagers gather.");
    }

    private void StarfallTick(Incident inc)
    {
        if (!IncidentWorldActive(inc) || !TryParseVillageCell(VillageVar(inc, "plaza"), out var cell))
        {
            return;
        }

        var plaza = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
        double step = Math.Min(StarfallStayStepCap, Math.Max(0.0, _uptime - (inc.Vars.TryGetValue("last", out string? last)
            && double.TryParse(last, NumberStyles.Float, CultureInfo.InvariantCulture, out double at) ? at : _uptime)));
        inc.Vars["last"] = _uptime.ToString("R", CultureInfo.InvariantCulture);
        foreach (var s in IncidentPlayers(inc))
        {
            StarfallTickPlayer(inc, s, plaza, step);
        }

        StepStarfallRing(inc);
    }

    /// <summary>One player, one tick: the sky on within range (off outside it), the time spent near the plaza, the present.</summary>
    private void StarfallTickPlayer(Incident inc, PlayerSession s, Vector3f plaza, double step)
    {
        string pid = s.State.PlayerId;
        double d2 = WrapDistSq(s.State.Position, plaza);
        bool under = d2 <= (double)StarfallSkyRange * StarfallSkyRange && !InSpace(pid);
        bool on = inc.Effects.TryGetValue(pid, out var kinds) && kinds.Contains(IncidentEffects.Starfall);
        if (under != on)
        {
            SetIncidentEffect(inc, s, IncidentEffects.Starfall, under);
        }

        if (!under || d2 > (double)StarfallStayRange * StarfallStayRange || inc.Rewarded.Contains(pid))
        {
            return;
        }

        string key = "stay:" + pid;
        double stayed = (inc.Vars.TryGetValue(key, out string? text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 0.0) + step;
        inc.Vars[key] = stayed.ToString("R", CultureInfo.InvariantCulture);
        if (stayed >= StarfallStaySeconds && IncidentReward(inc, s, inc.Def.Knowledge, inc.Def.Reward))
        {
            IncidentSay(s, inc, StarfallGiftLine);
        }
    }

    /// <summary>The ring: a festival of the settlement started meanwhile → the starfall's run is given up (the villagers are
    /// the festival's now); otherwise now and then a few villagers who stand in the ring look up.</summary>
    private void StepStarfallRing(Incident inc)
    {
        if (!_festivalRuns.TryGetValue(StarfallRunKey(inc.Id), out var run))
        {
            return; // over after its 90 s — the festival pass ended it
        }

        if (_festivalRuns.Values.Any(r => !ReferenceEquals(r, run) && string.Equals(r.LocationId, run.LocationId, StringComparison.Ordinal)
                                          && string.Equals(r.Settlement, run.Settlement, StringComparison.Ordinal)))
        {
            EndFestival(run);
            return;
        }

        if (double.TryParse(VillageVar(inc, "look_at"), NumberStyles.Float, CultureInfo.InvariantCulture, out double due) && _uptime < due)
        {
            return;
        }

        inc.Vars["look_at"] = (_uptime + StarfallLookUpGap).ToString("R", CultureInfo.InvariantCulture);
        foreach (var npc in run.Spots.Keys.Where(n => n.Goal is null && n.Pose != 2).Take(StarfallLookUpPeople).ToList())
        {
            BroadcastNpcEmote(npc, NpcGestures.LookUp);
        }
    }

    /// <summary>The incident is over (its lifetime, or everyone left): a ring still standing is given up — the villagers go
    /// back to their evening at the routine's next check. The sky goes off with the generic cleanup.</summary>
    private void StarfallEnd(Incident inc, bool completed)
    {
        if (_festivalRuns.TryGetValue(StarfallRunKey(inc.Id), out var run))
        {
            EndFestival(run);
        }
    }

    /// <summary>Test seam: whether the gathering of an open (or just ended) <c>starfall</c> incident still runs.</summary>
    internal bool StarfallGatheringForTest(string incidentId) => _festivalRuns.ContainsKey(StarfallRunKey(incidentId));

    /// <summary>Test seam: the villagers seated in the gathering of a <c>starfall</c> incident.</summary>
    internal int StarfallAttendeesForTest(string incidentId)
        => _festivalRuns.TryGetValue(StarfallRunKey(incidentId), out var run) ? run.Spots.Count : 0;
}

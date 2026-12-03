// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>sps_probe</c> (#4160): a small survey probe of the old network lies on the ground, its lamp dark. VEGA marks its weak
/// automatic signal; a player who walks up to it gets the "Repair" button. With the definition's parts (2 cables, 1 energy
/// cell) handed over at once, the lamp turns blue, the probe reads out one of its six records — each player hears them in
/// order before one repeats — the repairer gets the knowledge, and about 90 seconds later the probe is gone.
/// </summary>
public sealed partial class GameServer
{
    internal const string ProbeStartLine = "incident.sps_probe.start";
    internal const string ProbeMarker = "incident.sps_probe.marker";
    internal const string ProbeChip = "incident.sps_probe.chip";
    internal const string ProbeFoundLine = "incident.sps_probe.found";
    internal const string ProbeRepairLabel = "incident.sps_probe.c_repair";
    internal const string ProbeRepairedLine = "incident.sps_probe.repaired";
    internal const string ProbeMissingLine = "incident.sps_probe.missing";
    internal const string ProbeTooFarLine = "incident.sps_probe.too_far";
    internal const string ProbeRecordPrefix = "incident.sps_probe.record_";
    internal const string ProbeObject = "probe";

    /// <summary>How many records the probe holds (<c>incident.sps_probe.record_1</c> … <c>_6</c>).</summary>
    internal const int ProbeRecordCount = 6;

    /// <summary>The probe stays lit this long after the repair, then the incident completes.</summary>
    internal const double ProbeLitSeconds = 90.0;

    internal const string ProbeLampDark = "light_blue_off";
    internal const string ProbeLampLit = "light_blue";

    /// <summary>The faded paint of the probe's body and its grey mast (0xRRGGBB).</summary>
    private const int ProbeBodyDye = 0xC9C2B0;
    private const int ProbeMastDye = 0x8A8F96;

    private const float ProbeFoundRange = 5f;
    private const float ProbeRepairRange = 8f;
    private const int ProbeStageDark = 0;
    private const int ProbeStageLit = 1;
    private const string ProbeLitVar = "lit_until";

    /// <summary>
    /// The probe's seven cells: a 2 × 1 × 2 body of faded metal panels, a mast on one corner with the antenna head (a radio
    /// beacon) on top, and the lamp on the opposite corner of the body — dark (<see cref="ProbeLampDark"/>) or lit.
    /// </summary>
    internal static List<(Vector3i Cell, string BlockKey, int Tint)> SpsProbeCells(bool lit) => new()
    {
        (new Vector3i(0, 0, 0), "metal_panel", ProbeBodyDye),
        (new Vector3i(1, 0, 0), "metal_panel", ProbeBodyDye),
        (new Vector3i(0, 0, 1), "metal_panel", ProbeBodyDye),
        (new Vector3i(1, 0, 1), "metal_panel", ProbeBodyDye),
        (new Vector3i(0, 1, 0), "steel_wall", ProbeMastDye),
        (new Vector3i(0, 2, 0), "radio_beacon", 0),
        (new Vector3i(1, 1, 1), lit ? ProbeLampLit : ProbeLampDark, 0),
    };

    private bool SpsProbeStart(PlayerSession lead, Incident inc)
    {
        if (inc.Def.Needs.Count == 0 || inc.Def.Needs[0].Items.Count == 0
            || !TryFindPlanetSpot(lead.State.Position, 120, 260, 2, 2, inc.Rng, out var origin)
            || !PlaceIncidentObject(inc, ProbeObject, origin, SpsProbeCells(lit: false)))
        {
            return false;
        }

        inc.Vars["origin"] = origin.X.ToString(CultureInfo.InvariantCulture) + "," + origin.Y.ToString(CultureInfo.InvariantCulture)
            + "," + origin.Z.ToString(CultureInfo.InvariantCulture);
        SetIncidentSite(inc, new Vector3f(origin.X + 1f, origin.Y, origin.Z + 1f), ProbeMarker);
        SetIncidentObjective(inc, ProbeChip);
        IncidentSayAll(inc, ProbeStartLine);
        return true;
    }

    private IReadOnlyList<ItemAmount> ProbeParts(Incident inc) => inc.Def.Needs[0].Items;

    private Vector3i ProbeOrigin(Incident inc)
    {
        var p = inc.Vars["origin"].Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3i(p[0], p[1], p[2]);
    }

    /// <summary>1 Hz: a player who first comes near the dark probe gets VEGA's line with the Repair button; once lit, the
    /// incident completes when the light time is over.</summary>
    private void SpsProbeTick(Incident inc)
    {
        if (inc.Stage == ProbeStageLit)
        {
            if (_uptime >= PlanetTime(inc, ProbeLitVar))
            {
                CompleteIncident(inc);
            }

            return;
        }

        foreach (var s in PlanetPlayersNear(inc, inc.Site, ProbeFoundRange))
        {
            if (PlanetOnce(inc, "found", s))
            {
                IncidentSay(s, inc, ProbeFoundLine, new[] { PlanetItemList(s, ProbeParts(inc)) }, (ProbeRepairLabel, "repair"));
            }
        }
    }

    /// <summary>The Repair button: near the probe, with every part — they are taken at once, the lamp turns blue, VEGA reads
    /// the player's next record and the repairer is paid. Missing parts: VEGA names them and nothing is taken.</summary>
    private void SpsProbeChoice(Incident inc, PlayerSession who, string choice)
    {
        if (choice != "repair" || inc.Stage != ProbeStageDark)
        {
            return;
        }

        if (PlanetDistSq(who.State.Position, inc.Site) > ProbeRepairRange * ProbeRepairRange)
        {
            IncidentSay(who, inc, ProbeTooFarLine, null, (ProbeRepairLabel, "repair"));
            return;
        }

        if (!TryTakePlanetNeed(who, ProbeParts(inc), out var missing))
        {
            IncidentSay(who, inc, ProbeMissingLine, new[] { PlanetItemList(who, missing) }, (ProbeRepairLabel, "repair"));
            return;
        }

        inc.Stage = ProbeStageLit;
        PlaceIncidentObject(inc, ProbeObject, ProbeOrigin(inc), SpsProbeCells(lit: true)); // the same name replaces the dark one
        int heard = who.State.StepProgress.TryGetValue(IncidentCounterPrefix + inc.Key, out int n) ? n : 0;
        IncidentSay(who, inc, ProbeRepairedLine);
        IncidentSay(who, inc, ProbeRecordKey(heard));
        IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward); // counts the player's records on
        double litUntil = _uptime + ProbeLitSeconds;
        SetPlanetTime(inc, ProbeLitVar, litUntil);
        KeepPlanetIncidentOpen(inc, litUntil);
        SetIncidentObjective(inc, string.Empty);
    }

    /// <summary>The record a player hears after <paramref name="heard"/> repaired probes: the six in order, then again.</summary>
    internal static string ProbeRecordKey(int heard)
        => ProbeRecordPrefix + ((heard % ProbeRecordCount + ProbeRecordCount) % ProbeRecordCount + 1).ToString(CultureInfo.InvariantCulture);
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The random mini events at home (#4152): <c>vega_hiccup</c> (VEGA has the hiccups, #4166), <c>base_glitch</c> (a glitch in
/// the base core, #4167) and <c>lost_luggage</c> (a lost suitcase aboard a station, #4168).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The client sound of VEGA's hiccup (a client without the clip stays silent).</summary>
    internal const string VegaHiccupSound = "vega_hiccup";

    internal const string VegaHiccupStartLine = "incident.vega_hiccup.start";
    internal const string VegaHiccupBooLabel = "incident.vega_hiccup.c_boo";
    internal const string VegaHiccupBreathLabel = "incident.vega_hiccup.c_breath";
    internal const string VegaHiccupBooReply = "incident.vega_hiccup.r_boo";
    internal const string VegaHiccupBreathReply = "incident.vega_hiccup.r_breath";

    private void RegisterHomeIncidents(Dictionary<string, IncidentHandler> table)
    {
        table["vega_hiccup"] = new IncidentHandler(VegaHiccupStart) { Choice = VegaHiccupChoice };
        table["base_glitch"] = new IncidentHandler(BaseGlitchStart)
        {
            Tick = BaseGlitchTick,
            Choice = BaseGlitchChoice,
            MinigameDone = BaseGlitchMinigameDone,
        };
        table["lost_luggage"] = new IncidentHandler(LostLuggageStart)
        {
            Tick = LostLuggageTick,
            Choice = LostLuggageChoice,
            Talk = LostLuggageTalk,
            End = LostLuggageEnd,
        };
    }

    // ---------------------------------------------------------------------------------------------
    // vega_hiccup (#4166): text and one small sound only — nothing in the world changes.
    // ---------------------------------------------------------------------------------------------

    /// <summary>VEGA hiccups mid-sentence and offers two cures — to the lead player only — with the hiccup sound where they
    /// are. Always feasible (any place).</summary>
    private bool VegaHiccupStart(PlayerSession lead, Incident inc)
    {
        IncidentSay(lead, inc, VegaHiccupStartLine, null, (VegaHiccupBooLabel, "boo"), (VegaHiccupBreathLabel, "breath"));
        var at = lead.State.Position;
        Send(lead, new SoundFx { SoundId = VegaHiccupSound, X = at.X, Y = at.Y, Z = at.Z });
        return true;
    }

    /// <summary>Either cure works: her reply, the reward (the definition's knowledge), done. No answer → it runs out quietly.</summary>
    private void VegaHiccupChoice(Incident inc, PlayerSession who, string choice)
    {
        string? reply = choice switch
        {
            "boo" => VegaHiccupBooReply,
            "breath" => VegaHiccupBreathReply,
            _ => null,
        };
        if (reply is null)
        {
            return;
        }

        IncidentSay(who, inc, reply);
        IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward);
        CompleteIncident(inc);
    }

    // ---------------------------------------------------------------------------------------------
    // base_glitch (#4167): text, two buttons and the Circuit Weaver — nothing in the world changes (no lamp, door or
    // Crystal Net device is touched).
    // ---------------------------------------------------------------------------------------------

    /// <summary>The minigame a base glitch is fixed with (registered on the client as <c>circuit_weaver</c>).</summary>
    internal const string BaseGlitchGame = "circuit_weaver";

    internal const string BaseGlitchStartLine = "incident.base_glitch.start";
    internal const string BaseGlitchFixLabel = "incident.base_glitch.c_fix";
    internal const string BaseGlitchLaterLabel = "incident.base_glitch.c_later";
    internal const string BaseGlitchLaterLine = "incident.base_glitch.later";
    internal const string BaseGlitchDoneLine = "incident.base_glitch.done";
    internal const string BaseGlitchSkipLine = "incident.base_glitch.done_skip";
    internal const string BaseGlitchInZoneLine = "incident.base_glitch.in_zone";
    internal const string BaseGlitchChip = "incident.base_glitch.chip";

    /// <summary>The base's name when it has none (a display string in the player's language).</summary>
    internal const string BaseGlitchBaseFallback = "incident.base_glitch.your_base";

    /// <summary>The lead may stray this many blocks beyond the base zone before answering; further away it ends quietly.</summary>
    internal const int BaseGlitchLeaveMargin = 10;

    private const string BaseGlitchBaseVar = "base";

    /// <summary>The lead stands on foot in the zone of an own or allied base (the nearest core wins): VEGA reports the glitch in
    /// that base's core with the buttons "fix it" and "later", and the objective row appears.</summary>
    private bool BaseGlitchStart(PlayerSession lead, Incident inc)
    {
        if (lead.State.AboardShip || BaseGlitchBaseAround(lead, 0) is not { } home)
        {
            return false;
        }

        inc.Vars[BaseGlitchBaseVar] = home.Id.ToString(CultureInfo.InvariantCulture);
        string name = home.Name.Length > 0 ? BaseNameFor(home, lead.Locale) : IncidentText(lead, BaseGlitchBaseFallback);
        IncidentSay(lead, inc, BaseGlitchStartLine, new[] { name }, (BaseGlitchFixLabel, "fix"), (BaseGlitchLaterLabel, "later"));
        SetIncidentObjective(inc, BaseGlitchChip);
        return true;
    }

    /// <summary>"fix": the Circuit Weaver opens for that player — who must stand in the base's zone (own or allied), else VEGA
    /// asks them to step in first. "later": VEGA's word, and it ends without a trace.</summary>
    private void BaseGlitchChoice(Incident inc, PlayerSession who, string choice)
    {
        var home = BaseGlitchBaseOf(inc);
        if (home is null)
        {
            EndIncident(inc, completed: false);
            return;
        }

        if (choice == "later")
        {
            IncidentSay(who, inc, BaseGlitchLaterLine);
            EndIncident(inc, completed: false);
            return;
        }

        if (choice != "fix")
        {
            return;
        }

        if (!OwnOrAllied(home.OwnerId, who.State.PlayerId) || BaseCoreDistance(home, who.State.Position) > BaseProtectionRadius)
        {
            IncidentSay(who, inc, BaseGlitchInZoneLine);
            return;
        }

        inc.Stage = 1;
        OpenIncidentMinigame(inc, who, BaseGlitchGame);
    }

    /// <summary>Before anyone chose "fix": the lead walked away (more than <see cref="BaseGlitchLeaveMargin"/> blocks beyond the
    /// zone, or off the body) — it ends quietly. A base that is gone (its core mined) ends it at any stage.</summary>
    private void BaseGlitchTick(Incident inc)
    {
        var home = BaseGlitchBaseOf(inc);
        if (home is null)
        {
            EndIncident(inc, completed: false);
            return;
        }

        if (inc.Stage != 0)
        {
            return;
        }

        var lead = FindSessionByPlayerId(inc.LeadPlayerId);
        if (lead is null || !AtIncidentPlace(lead, inc)
            || BaseCoreDistance(home, lead.State.Position) > BaseProtectionRadius + BaseGlitchLeaveMargin)
        {
            EndIncident(inc, completed: false);
        }
    }

    /// <summary>Solved: VEGA's thanks and the knowledge. Skipped after the failed tries: VEGA fixed it herself — no reward.
    /// Either way it is done.</summary>
    private void BaseGlitchMinigameDone(Incident inc, PlayerSession who, bool skipped)
    {
        IncidentSay(who, inc, skipped ? BaseGlitchSkipLine : BaseGlitchDoneLine);
        if (!skipped)
        {
            IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward);
        }

        CompleteIncident(inc);
    }

    /// <summary>The base the incident is about (null once it is gone).</summary>
    private ServerBase? BaseGlitchBaseOf(Incident inc)
    {
        if (!inc.Vars.TryGetValue(BaseGlitchBaseVar, out string? raw)
            || !int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
        {
            return null;
        }

        return _bases.FirstOrDefault(b => b.Id == id && string.Equals(b.Planet, inc.LocationId, StringComparison.Ordinal));
    }

    /// <summary>The own or allied base on the active world whose zone (plus <paramref name="margin"/>) holds the player — the
    /// nearest core when zones overlap.</summary>
    private ServerBase? BaseGlitchBaseAround(PlayerSession s, int margin)
    {
        ServerBase? best = null;
        int bestDistance = int.MaxValue;
        foreach (var b in _bases)
        {
            if (!string.Equals(b.Planet, _world.LocationId, StringComparison.Ordinal) || !OwnOrAllied(b.OwnerId, s.State.PlayerId))
            {
                continue;
            }

            int d = BaseCoreDistance(b, s.State.Position);
            if (d <= BaseProtectionRadius + margin && d < bestDistance)
            {
                best = b;
                bestDistance = d;
            }
        }

        return best;
    }

    /// <summary>The cube (Chebyshev) distance of a position's cell from a base core on the active world — the measure of the
    /// base zone, the short way round both seams.</summary>
    private int BaseCoreDistance(ServerBase b, Vector3f at)
    {
        var cell = at.ToBlock();
        int circ = _world.Circumference;
        int dx = Math.Abs(WorldConstants.WrapDeltaX(cell.X - b.Cell.X, circ));
        int dz = Math.Abs(WorldConstants.WrapDeltaZ(cell.Z - b.Cell.Z, circ));
        return Math.Max(Math.Max(dx, dz), Math.Abs(cell.Y - b.Cell.Y));
    }

    // ---------------------------------------------------------------------------------------------
    // lost_luggage (#4168): a traveller stands by the trade post; the suitcase — a crate block with an empty container —
    // stands by another room of the station. Walking up to it picks it up; bringing it back earns thanks and a present.
    // ---------------------------------------------------------------------------------------------

    internal const string LuggageStartLine = "incident.lost_luggage.start";
    internal const string LuggageMarker = "incident.lost_luggage.marker";
    internal const string LuggageOwnerMarker = "incident.lost_luggage.marker_owner";
    internal const string LuggageChip = "incident.lost_luggage.chip";
    internal const string LuggageOwnerChip = "incident.lost_luggage.chip_owner";
    internal const string LuggageAskLine = "incident.lost_luggage.ask";
    internal const string LuggageLookLabel = "incident.lost_luggage.c_look";
    internal const string LuggageLookReply = "incident.lost_luggage.r_look";
    internal const string LuggageGotLine = "incident.lost_luggage.got";
    internal const string LuggageThanksLine = "incident.lost_luggage.thanks";
    internal const string LuggageWaitLine = "incident.lost_luggage.wait";
    internal const string LuggageByeLine = "incident.lost_luggage.bye";
    internal const string LuggagePlaceOther = "incident.lost_luggage.place_other";

    /// <summary>The nameplate role of the traveller — the base guests' lost traveller's (#2602).</summary>
    internal const string LuggageTravellerRoleKey = "npc.role.traveller";

    /// <summary>The block the suitcase stands as.</summary>
    internal const string LuggageCrateBlock = "crate";

    /// <summary>The container id prefix of a suitcase (never <c>loot_…</c>, which the lore sites read).</summary>
    internal const string LuggageContainerPrefix = "incident_suitcase_";

    /// <summary>A player whose feet come this close to the suitcase cell's floor centre picks it up.</summary>
    internal const float LuggagePickUpRange = 2.5f;

    /// <summary>The marker the suitcase stands by is at least this far from the trade post.</summary>
    internal const float LuggageMinDistance = 8f;

    /// <summary>Seconds the thanked traveller stays before the incident completes and takes them away.</summary>
    internal const double LuggageLeaveDelay = 4.0;

    /// <summary>Incident id → its scene (RAM only; dropped in the incident's End).</summary>
    private readonly Dictionary<string, LuggageScene> _luggage = new(StringComparer.Ordinal);

    /// <summary>The runtime state of one lost-luggage incident: the suitcase's cell and what that cell held before, the
    /// container, the traveller, who carries the suitcase, and who was shown the marker.</summary>
    private sealed class LuggageScene
    {
        public LuggageScene(Vector3i cell, string placeKey, ServerNpc traveller)
        {
            Cell = cell;
            PlaceKey = placeKey;
            Traveller = traveller;
        }

        /// <summary>The suitcase's (canonical) cell.</summary>
        public Vector3i Cell { get; }

        /// <summary>The locale key of where it stands (<c>incident.lost_luggage.place_&lt;marker type&gt;</c>).</summary>
        public string PlaceKey { get; }

        public ServerNpc Traveller { get; }

        public string ContainerId { get; } = LuggageContainerPrefix + Guid.NewGuid().ToString("N");

        /// <summary>The cell before the crate went in: block, dye, glow, shape — and whether it had a stored edit row.</summary>
        public BlockId OriginalBlock { get; set; }

        public int OriginalTint { get; set; }

        public int OriginalGlow { get; set; }

        public int OriginalShape { get; set; }

        public bool HadEditRow { get; set; }

        /// <summary>True while the crate block and its container stand in the cell.</summary>
        public bool CrateStanding { get; set; }

        /// <summary>The player carrying the suitcase ("" = nobody).</summary>
        public string Carrier { get; set; } = string.Empty;

        /// <summary>The uptime the thanked traveller leaves at.</summary>
        public double LeaveAt { get; set; }

        /// <summary>The players already sent the marker and the row (a later boarder gets them in the next tick).</summary>
        public HashSet<string> Seen { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The lead is on foot aboard a station no player built, no derelict or wreck, with blanket air, guarded and
    /// stamped; it has a trade post (<c>vendor</c> marker) with a standable cell two or three cells beside it for the
    /// traveller, and another room marker at least <see cref="LuggageMinDistance"/> away with a free standable floor cell
    /// next to it for the suitcase. Then: the traveller, the crate, VEGA's word (naming the place) to everyone aboard, the
    /// marker on the suitcase and the objective row.</summary>
    private bool LostLuggageStart(PlayerSession lead, Incident inc)
    {
        if (lead.State.AboardShip || !LuggageStationOf(lead, out var station))
        {
            return false;
        }

        int vendorIndex = station.Markers.FindIndex(m => m.Type == "vendor");
        var players = IncidentPlayers(inc);
        if (vendorIndex < 0 || !TryLuggageTravellerFeet(station.Markers[vendorIndex].Pos, out var feet)
            || !TryLuggageCell(station, station.Markers[vendorIndex].Pos, players, inc.Rng, out var cell, out string placeKey))
        {
            return false;
        }

        if (IncidentNpc(inc, "settler", "settlers", feet) is not { } npc)
        {
            return false;
        }

        npc.NameKey = LuggageTravellerRoleKey;
        BroadcastNpcs();
        var scene = new LuggageScene(cell, placeKey, npc);
        if (!PlaceLuggageCrate(inc, scene))
        {
            return false; // the generic cleanup takes the traveller away again
        }

        _luggage[inc.Id] = scene;
        foreach (var s in players)
        {
            scene.Seen.Add(s.State.PlayerId);
            IncidentSay(s, inc, LuggageStartLine, new[] { IncidentText(s, placeKey) });
        }

        SetIncidentSite(inc, LuggageCrateCentre(scene), LuggageMarker);
        SetIncidentObjective(inc, LuggageChip);
        return true;
    }

    /// <summary>1 Hz: a newcomer aboard gets the marker and the row; then the pick-up (stage 0), the carrier (stage 1), or the
    /// thanked traveller's leave (stage 2).</summary>
    private void LostLuggageTick(Incident inc)
    {
        if (!_luggage.TryGetValue(inc.Id, out var scene) || !IncidentWorldActive(inc))
        {
            return;
        }

        LuggageShowToNewcomers(inc, scene);
        if (inc.Stage == 0)
        {
            LuggageWatchPickUp(inc, scene);
        }
        else if (inc.Stage == 1)
        {
            LuggageWatchCarrier(inc, scene);
        }
        else if (_uptime >= scene.LeaveAt)
        {
            CompleteIncident(inc);
        }
    }

    /// <summary>E on the traveller: before the suitcase is found, where it might be (one answer, "I'll look"); the carrier gets
    /// the thanks, the present and the knowledge; anyone else is asked to wait; after the hand-over a goodbye.</summary>
    private bool LostLuggageTalk(Incident inc, PlayerSession who, ServerNpc npc)
    {
        if (!_luggage.TryGetValue(inc.Id, out var scene) || !ReferenceEquals(npc, scene.Traveller))
        {
            return false;
        }

        if (inc.Stage == 0)
        {
            IncidentDialog(who, npc, inc, IncidentText(who, LuggageAskLine, IncidentText(who, scene.PlaceKey)), (LuggageLookLabel, "look"));
        }
        else if (inc.Stage == 1 && string.Equals(who.State.PlayerId, scene.Carrier, StringComparison.Ordinal))
        {
            LuggageHandOver(inc, scene, who, npc);
        }
        else
        {
            IncidentDialog(who, npc, inc, IncidentText(who, inc.Stage == 1 ? LuggageWaitLine : LuggageByeLine));
        }

        return true;
    }

    /// <summary>The dialog answer "I'll look": the traveller's closing line.</summary>
    private void LostLuggageChoice(Incident inc, PlayerSession who, string choice)
    {
        if (choice == "look" && IncidentAnsweringDialog && _luggage.ContainsKey(inc.Id))
        {
            IncidentDialogReply(IncidentText(who, LuggageLookReply));
        }
    }

    /// <summary>Every ending: the crate cell back to exactly what it was (only while it still holds the suitcase's crate) and
    /// the container gone — on the loaded station world directly, on an unloaded one through the stored edits. The traveller
    /// goes with the generic cleanup.</summary>
    private void LostLuggageEnd(Incident inc, bool completed)
    {
        if (!_luggage.TryGetValue(inc.Id, out var scene))
        {
            return;
        }

        _luggage.Remove(inc.Id);
        if (IncidentWorldActive(inc))
        {
            RemoveLuggageCrate(scene);
        }
        else
        {
            RestoreLuggageCellOffline(inc, scene);
        }

        _log.Info($"Incident '{inc.Key}' ({inc.Id}): suitcase cleared ({(completed ? "returned" : "not returned")}).");
    }

    private void LuggageShowToNewcomers(Incident inc, LuggageScene scene)
    {
        bool fresh = false;
        foreach (var s in IncidentPlayers(inc))
        {
            fresh |= scene.Seen.Add(s.State.PlayerId);
        }

        if (!fresh)
        {
            return;
        }

        if (inc.HasSite)
        {
            SetIncidentSite(inc, inc.Site, inc.MarkerLabelKey, inc.MarkerLabelArg);
        }

        SetIncidentObjective(inc, inc.ChipKey, inc.ChipArg);
    }

    private void LuggageWatchPickUp(Incident inc, LuggageScene scene)
    {
        var floor = new Vector3f(scene.Cell.X + 0.5f, scene.Cell.Y, scene.Cell.Z + 0.5f);
        foreach (var s in IncidentPlayers(inc))
        {
            if (s.State.Position.DistanceSquared(floor) <= LuggagePickUpRange * LuggagePickUpRange)
            {
                LuggagePickUp(inc, scene, s);
                return;
            }
        }
    }

    /// <summary>The player takes the suitcase: block and container go, they carry it, VEGA says so, and the marker and the row
    /// move to the traveller.</summary>
    private void LuggagePickUp(Incident inc, LuggageScene scene, PlayerSession who)
    {
        RemoveLuggageCrate(scene);
        scene.Carrier = who.State.PlayerId;
        inc.Stage = 1;
        IncidentSay(who, inc, LuggageGotLine);
        SetIncidentSite(inc, scene.Traveller.Pos, LuggageOwnerMarker);
        SetIncidentObjective(inc, LuggageOwnerChip);
    }

    /// <summary>The carrier left the station: the suitcase stands where it was found again (nothing is lost for the others
    /// aboard). When its cell is taken meanwhile, the incident ends quietly.</summary>
    private void LuggageWatchCarrier(Incident inc, LuggageScene scene)
    {
        if (FindSessionByPlayerId(scene.Carrier) is { } carrier && AtIncidentPlace(carrier, inc))
        {
            return;
        }

        scene.Carrier = string.Empty;
        if (!PlaceLuggageCrate(inc, scene))
        {
            EndIncident(inc, completed: false);
            return;
        }

        inc.Stage = 0;
        SetIncidentSite(inc, LuggageCrateCentre(scene), LuggageMarker);
        SetIncidentObjective(inc, LuggageChip);
    }

    /// <summary>The carrier brings it back: the thanks, the definition's present and knowledge (once), marker and row gone; the
    /// traveller leaves <see cref="LuggageLeaveDelay"/> seconds later, when the incident completes.</summary>
    private void LuggageHandOver(Incident inc, LuggageScene scene, PlayerSession who, ServerNpc npc)
    {
        scene.Carrier = string.Empty;
        inc.Stage = 2;
        scene.LeaveAt = _uptime + LuggageLeaveDelay;
        inc.ExpiresAt = Math.Max(inc.ExpiresAt, scene.LeaveAt + 2.0);
        IncidentDialog(who, npc, inc, IncidentText(who, LuggageThanksLine));
        IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward);
        ClearIncidentSite(inc);
        SetIncidentObjective(inc, string.Empty);
    }

    private static Vector3f LuggageCrateCentre(LuggageScene scene)
        => new(scene.Cell.X + 0.5f, scene.Cell.Y + 0.5f, scene.Cell.Z + 0.5f);

    // ---------------------------------------------------------------------------------------------
    // lost_luggage — the station, the spots, the crate.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The station the player is aboard (its world active) when it may hold a lost suitcase: built by no player, no
    /// derelict or wreck, blanket air (no sealed-pocket air), stamped, and guarded — on an open hull a player could mine the
    /// crate and keep it.</summary>
    private bool LuggageStationOf(PlayerSession s, [NotNullWhen(true)] out BoardableStation? station)
    {
        station = null;
        string loc = s.CurrentLocationId ?? string.Empty;
        if (!_boardedStation.TryGetValue(s.State.PlayerId, out var id) || !_stationsById.TryGetValue(id, out var found)
            || !string.Equals(loc, StationLocationIdPrefix + id, StringComparison.Ordinal)
            || !string.Equals(_world.LocationId, loc, StringComparison.Ordinal)
            || IsPlayerStationId(id) || IsDerelictId(id) || IsShipWreckId(id) || UsesSealedPocketAir(id)
            || !found.Stamped || found.Unguarded)
        {
            return false;
        }

        station = found;
        return true;
    }

    /// <summary>The locale key of the place a suitcase may stand by — the room markers a player can name — or null for a
    /// marker it never stands by (doors, devices, the arrival spot, structural markers). A profession's post reads neutral.</summary>
    private static string? LuggagePlaceKey(string type) => type switch
    {
        "mission_board" => "incident.lost_luggage.place_mission_board",
        "quarters" or "cabin" => "incident.lost_luggage.place_quarters",
        "hangar" => "incident.lost_luggage.place_hangar",
        "greenhouse" => "incident.lost_luggage.place_greenhouse",
        "lounge" => "incident.lost_luggage.place_lounge",
        "heal_tank" => "incident.lost_luggage.place_heal_tank",
        "vendor" => "incident.lost_luggage.place_vendor",
        _ => NpcProfessions.ByMarker(type) is not null ? LuggagePlaceOther : null,
    };

    /// <summary>The traveller's feet: a standable cell two or three cells beside the trade post's marker.</summary>
    private bool TryLuggageTravellerFeet(Vector3f vendor, out Vector3f feet)
    {
        var at = vendor.ToBlock();
        for (int r = 2; r <= 3; r++)
        {
            foreach (int y in new[] { at.Y, at.Y - 1, at.Y + 1 })
            {
                foreach (var (dx, dz) in LuggageRing(r))
                {
                    if (StandableSpot(at.X + dx, y, at.Z + dz) is { } spot)
                    {
                        feet = spot;
                        return true;
                    }
                }
            }
        }

        feet = default;
        return false;
    }

    /// <summary>The suitcase's cell: beside a room marker (in random order) at least <see cref="LuggageMinDistance"/> from the
    /// trade post, on a free standable floor cell (see <see cref="LuggageCellFree"/>). Out: the cell and its place key.</summary>
    private bool TryLuggageCell(BoardableStation station, Vector3f vendor, List<PlayerSession> players, Random rng,
        out Vector3i cell, out string placeKey)
    {
        var candidates = station.Markers
            .Where(m => LuggagePlaceKey(m.Type) is not null && m.Pos.DistanceSquared(vendor) >= LuggageMinDistance * LuggageMinDistance)
            .ToList();
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        foreach (var (type, pos) in candidates)
        {
            if (TryLuggageCellBeside(station, pos, players, out cell))
            {
                placeKey = LuggagePlaceKey(type)!;
                return true;
            }
        }

        cell = default;
        placeKey = string.Empty;
        return false;
    }

    private bool TryLuggageCellBeside(BoardableStation station, Vector3f marker, List<PlayerSession> players, out Vector3i cell)
    {
        var at = marker.ToBlock();
        for (int r = 1; r <= 2; r++)
        {
            foreach (int y in new[] { at.Y, at.Y - 1, at.Y + 1 })
            {
                foreach (var (dx, dz) in LuggageRing(r))
                {
                    var c = WorldConstants.CanonicalBlock(new Vector3i(at.X + dx, y, at.Z + dz), _world.Circumference);
                    if (LuggageCellFree(station, c, players))
                    {
                        cell = c;
                        return true;
                    }
                }
            }
        }

        cell = default;
        return false;
    }

    /// <summary>A cell the suitcase may stand in: pure air over a real floor with room for a body (<see cref="StandableSpot"/>
    /// — so a player can walk up to it), not on the arrival spot, not in a doorway, and not right beside a player.</summary>
    private bool LuggageCellFree(BoardableStation station, Vector3i c, List<PlayerSession> players)
    {
        if (!_world.GetBlock(c).IsAir || StandableSpot(c.X, c.Y, c.Z) is not { } feet || feet.DistanceSquared(station.Spawn) < 9f)
        {
            return false;
        }

        foreach (var (type, pos) in station.Markers)
        {
            if (type.StartsWith("door", StringComparison.Ordinal) && feet.DistanceSquared(pos) < 6.25f)
            {
                return false;
            }
        }

        return players.All(p => p.State.Position.DistanceSquared(feet) >= 16f);
    }

    /// <summary>The cells at Chebyshev distance <paramref name="r"/> around (0, 0).</summary>
    private static IEnumerable<(int Dx, int Dz)> LuggageRing(int r)
    {
        for (int dx = -r; dx <= r; dx++)
        {
            for (int dz = -r; dz <= r; dz++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dz)) == r)
                {
                    yield return (dx, dz);
                }
            }
        }
    }

    /// <summary>Stands the suitcase in its cell on the (active) station world: what the cell holds is remembered (block, dye,
    /// glow, shape, and whether it had a stored edit row), a <c>crate</c> block goes in — a server write, no owner — with an
    /// empty crate container listed as the incident's. False (nothing done) when the cell is not free air.</summary>
    private bool PlaceLuggageCrate(Incident inc, LuggageScene scene)
    {
        var cell = scene.Cell;
        if (_content.GetBlock(LuggageCrateBlock) is not { } crate || !IncidentWorldActive(inc) || !_world.GetBlock(cell).IsAir)
        {
            return false;
        }

        var (tint, glow) = _world.GetModifier(cell);
        scene.OriginalBlock = _world.GetBlock(cell);
        scene.OriginalTint = tint;
        scene.OriginalGlow = glow;
        scene.OriginalShape = _world.GetShape(cell);
        scene.HadEditRow = _repo.GetBlockAttribution(_world.LocationId, cell) is not null;
        _world.SetBlock(cell, crate.NumericId);
        BroadcastToWorld(new BlockChanged { X = cell.X, Y = cell.Y, Z = cell.Z, Block = crate.NumericId.Value });
        if (!_containers.Exists(c => c.Id == scene.ContainerId))
        {
            AddContainer(new StoredContainer { Id = scene.ContainerId, Planet = _world.LocationId, Kind = "crate", Position = cell });
        }

        TrackIncidentContainer(inc, scene.ContainerId);
        scene.CrateStanding = true;
        return true;
    }

    /// <summary>Takes the suitcase out of its cell on the (active) station world: the container goes (record and row); the cell
    /// gets back exactly what it held — only while it still holds a crate — and a stored edit row that was not there before is
    /// deleted again. Anything a player stashed in the crate meanwhile is dropped on the floor there, never lost.</summary>
    private void RemoveLuggageCrate(LuggageScene scene)
    {
        if (!scene.CrateStanding)
        {
            return;
        }

        scene.CrateStanding = false;
        var cell = scene.Cell;
        var stashed = new List<ItemAmount>();
        int index = _containers.FindIndex(c => c.Id == scene.ContainerId);
        if (index >= 0)
        {
            stashed.AddRange(_containers[index].Items.Where(s => !s.IsEmpty).Select(s => new ItemAmount(s.Item, s.Count)));
            _containers.RemoveAt(index);
        }

        _repo.DeleteContainer(scene.ContainerId);
        if (_content.GetBlock(LuggageCrateBlock) is { } crate && _world.GetBlock(cell).Value == crate.NumericId.Value)
        {
            _world.SetBlock(cell, scene.OriginalBlock, scene.OriginalTint, scene.OriginalGlow, scene.OriginalShape);
            if (!scene.HadEditRow)
            {
                _repo.DeleteBlockEdits(_world.LocationId, cell, cell);
            }

            BroadcastToWorld(new BlockChanged
            {
                X = cell.X,
                Y = cell.Y,
                Z = cell.Z,
                Block = scene.OriginalBlock.Value,
                Tint = scene.OriginalTint,
                Glow = scene.OriginalGlow,
                Shape = scene.OriginalShape,
            });
        }

        if (stashed.Count > 0)
        {
            SpillToGround(cell, stashed);
        }

        BroadcastContainers();
    }

    /// <summary>The ending on an unloaded station world (the last player left, and leaving dropped the world first): the stored
    /// edit of the cell is put back — deleted when the cell had none, else rewritten with the old block (the owner is kept) —
    /// only while it still is the suitcase's crate. A crate a player stashed something into stays as their crate (the cleanup
    /// is told to keep its record): nothing is lost.</summary>
    private void RestoreLuggageCellOffline(Incident inc, LuggageScene scene)
    {
        if (!scene.CrateStanding || _content.GetBlock(LuggageCrateBlock) is not { } crate)
        {
            return;
        }

        scene.CrateStanding = false;
        string loc = inc.LocationId;
        var stored = _repo.ListContainers(loc).FirstOrDefault(c => c.Id == scene.ContainerId);
        if (stored is not null && stored.Items.Any(s => !s.IsEmpty))
        {
            inc.ContainerIds.Remove(scene.ContainerId);
            return;
        }

        foreach (var edit in _repo.LoadChunkEdits(loc, WorldConstants.WorldToChunk(scene.Cell)))
        {
            if (!edit.WorldPosition.Equals(scene.Cell) || edit.Block != crate.NumericId.Value)
            {
                continue;
            }

            if (scene.HadEditRow)
            {
                _repo.SetBlock(loc, scene.Cell, scene.OriginalBlock.Value, scene.OriginalTint, scene.OriginalGlow, scene.OriginalShape);
            }
            else
            {
                _repo.DeleteBlockEdits(loc, scene.Cell, scene.Cell);
            }

            return;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Test seams.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Test seam: the suitcase cell of an open lost-luggage incident, its container id and whether the crate stands.</summary>
    internal (Vector3i Cell, string ContainerId, bool Standing, string Carrier)? LuggageSceneForTest(string incidentId)
        => _luggage.TryGetValue(incidentId, out var s) ? (s.Cell, s.ContainerId, s.CrateStanding, s.Carrier) : null;
}

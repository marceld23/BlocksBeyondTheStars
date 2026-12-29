// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The kind of place an open incident lives at (#4152).</summary>
internal enum IncidentPlaceKind : byte
{
    /// <summary>Nowhere an incident may happen (a spacewalk, a derelict, a void world, the Other Side …).</summary>
    None,

    /// <summary>A real planet or moon world (its body id) — the own landed ship on it included.</summary>
    Planet,

    /// <summary>A station no player built (its world id, <c>station:&lt;id&gt;</c>).</summary>
    Station,

    /// <summary>A flight instance (its instance id).</summary>
    Flight,

    /// <summary>The own ship's interior while it floats in space (<c>shipint:&lt;player&gt;</c>).</summary>
    Ship,
}

/// <summary>Where a player is, as the incidents see it (#4152): the kind and id of the place, and whether that spot of a
/// planet is near an inhabited settlement or inside an own or allied base zone.</summary>
internal readonly record struct IncidentPlace(IncidentPlaceKind Kind, string Id, bool Village, bool Base)
{
    /// <summary>Not a place an incident may happen at.</summary>
    public static IncidentPlace Nowhere => new(IncidentPlaceKind.None, string.Empty, false, false);

    /// <summary>A place that is a voxel world of its own (planet, station, ship interior) — not a flight.</summary>
    public bool IsWorld => Kind is IncidentPlaceKind.Planet or IncidentPlaceKind.Station or IncidentPlaceKind.Ship;

    /// <summary>Whether an incident of <paramref name="where"/> (<see cref="IncidentDefinition.Where"/>) fits this place.</summary>
    public bool Fits(string where) => where switch
    {
        IncidentDefinition.WhereFlight => Kind == IncidentPlaceKind.Flight,
        IncidentDefinition.WherePlanet => Kind == IncidentPlaceKind.Planet,
        IncidentDefinition.WhereVillage => Kind == IncidentPlaceKind.Planet && Village,
        IncidentDefinition.WhereBase => Kind == IncidentPlaceKind.Planet && Base,
        IncidentDefinition.WhereStation => Kind == IncidentPlaceKind.Station,
        IncidentDefinition.WhereAny => Kind != IncidentPlaceKind.None,
        _ => false,
    };
}

/// <summary>
/// One open random mini event (#4152). RAM only, shared by everyone at its place, never saved. The handler of its key keeps
/// its own state in <see cref="Stage"/> and <see cref="Vars"/>; what it brought into the world is listed here so the generic
/// cleanup can take it away again (<see cref="Npcs"/>, <see cref="ObjectOwners"/>, <see cref="SpaceEntityIds"/>,
/// <see cref="ContainerIds"/>).
/// </summary>
internal sealed class Incident
{
    public Incident(string id, IncidentDefinition def, IncidentPlaceKind place, string locationId, string leadPlayerId, double startedAt, Random rng)
    {
        Id = id;
        Def = def;
        Place = place;
        LocationId = locationId;
        LeadPlayerId = leadPlayerId;
        StartedAt = startedAt;
        ExpiresAt = startedAt + def.LifetimeSeconds;
        Rng = rng;
    }

    /// <summary>"inc" + a counter — unique while the server runs.</summary>
    public string Id { get; }

    /// <summary>The definition (<c>data/incidents.json</c>).</summary>
    public IncidentDefinition Def { get; }

    /// <summary>The definition's key.</summary>
    public string Key => Def.Key;

    /// <summary>The kind of place it lives at.</summary>
    public IncidentPlaceKind Place { get; }

    /// <summary>The place's id: a body id (planet), a station world id (<c>station:…</c>), a flight instance id, or a ship
    /// interior's world id (<c>shipint:…</c>).</summary>
    public string LocationId { get; }

    /// <summary>The player it started for.</summary>
    public string LeadPlayerId { get; }

    /// <summary>Server uptime of the start.</summary>
    public double StartedAt { get; }

    /// <summary>Server uptime it ends at (quietly, unless completed before). A handler may move it.</summary>
    public double ExpiresAt { get; set; }

    /// <summary>The handler's own stage counter (0 at the start).</summary>
    public int Stage { get; set; }

    /// <summary>Where its map marker points (only while <see cref="HasSite"/>; set through <c>SetIncidentSite</c>).</summary>
    public Vector3f Site { get; internal set; }

    /// <summary>Whether it shows a marker on the map and the compass (planet, station and ship places only).</summary>
    public bool HasSite { get; internal set; }

    /// <summary>The marker's label key (<c>incident.&lt;key&gt;.marker</c> by convention) and the value of its <c>{0}</c>.</summary>
    public string MarkerLabelKey { get; internal set; } = string.Empty;

    public string MarkerLabelArg { get; internal set; } = string.Empty;

    /// <summary>The objective row's key (empty = no row) and the value of its <c>{0}</c> (set through <c>SetIncidentObjective</c>).</summary>
    public string ChipKey { get; internal set; } = string.Empty;

    public string ChipArg { get; internal set; } = string.Empty;

    /// <summary>A flight incident's nav target (#4156, #4157): the id the client's space waypoint resolves — a trader's
    /// pose id. Every VEGA line of the incident carries it (<see cref="ShipAiLine.SpaceWaypointId"/>), so the radar and
    /// the edge arrow lead there for a pilot who has no waypoint of their own. Empty = none.</summary>
    public string SpaceWaypointId { get; set; } = string.Empty;

    /// <summary>Free handler state.</summary>
    public Dictionary<string, string> Vars { get; } = new(StringComparer.Ordinal);

    /// <summary>The NPCs it brought (by reference — NPC ids restart per world). Added by <c>IncidentNpc</c>.</summary>
    public List<GameServer.ServerNpc> Npcs { get; } = new();

    /// <summary>The landed-object owner ids of its world objects (<c>npc:incident:&lt;id&gt;:&lt;name&gt;</c>).</summary>
    public List<string> ObjectOwners { get; } = new();

    /// <summary>The space entities it brought into its flight instance.</summary>
    public List<string> SpaceEntityIds { get; } = new();

    /// <summary>The world containers it brought (their records are deleted by the cleanup; a block they stand in is the
    /// handler's to remove in its End).</summary>
    public List<string> ContainerIds { get; } = new();

    /// <summary>The player ids already paid (<c>IncidentReward</c> pays once per player).</summary>
    public HashSet<string> Rewarded { get; } = new(StringComparer.Ordinal);

    /// <summary>A random source of its own (seeded from the server's incident dice), for the handler's choices.</summary>
    public Random Rng { get; }

    /// <summary>True while it asked for a calm flight (<c>HoldIncidentFlight</c>): no bandit, hunter or boss arrives.</summary>
    public bool HoldsFlight { get; internal set; }

    /// <summary>True once it ended (completed or not) — a late call on it changes nothing.</summary>
    public bool Ended { get; internal set; }

    /// <summary>The uptime of its next 1 Hz handler tick.</summary>
    internal double NextTickAt { get; set; }

    /// <summary>Player id → the client effects (<c>IncidentEffects</c>) switched on for that player.</summary>
    internal Dictionary<string, HashSet<string>> Effects { get; } = new(StringComparer.Ordinal);

    /// <summary>Player id → the minigame the server opened for that player.</summary>
    internal Dictionary<string, IncidentMinigameOffer> MinigameOffers { get; } = new(StringComparer.Ordinal);
}

/// <summary>A minigame the server opened for one player of an incident (#4152) and the failed tries counted so far.</summary>
internal sealed class IncidentMinigameOffer
{
    public IncidentMinigameOffer(string game) => Game = game;

    public string Game { get; }

    public int Failures { get; set; }
}

/// <summary>
/// What an incident key does (#4152) — a set of delegates the director calls. Only <see cref="TryStart"/> is required.
/// <list type="bullet">
/// <item><see cref="TryStart"/>: build the scene for the lead player; false = not feasible here, and nothing may have been
/// said or sent (decide first, then act). The lead's world is active; the incident is already registered (so the helpers
/// work), and a false start is cleaned up generically.</item>
/// <item><see cref="Tick"/>: 1 Hz while open — with the incident's world active for a planet, station or ship place, from
/// the flight tick for a flight (the world of a pilot there is active).</item>
/// <item><see cref="Choice"/>: a VEGA button or a dialog answer of a player at the place.</item>
/// <item><see cref="Talk"/>: E on one of its NPCs; true = handled (else the ordinary talk runs).</item>
/// <item><see cref="MinigameDone"/>: a player finished (or, after the allowed failures, skipped) its minigame.</item>
/// <item><see cref="End"/>: extra cleanup before the generic one; completed = it was completed.</item>
/// </list>
/// </summary>
internal sealed class IncidentHandler
{
    public IncidentHandler(Func<PlayerSession, Incident, bool> tryStart) => TryStart = tryStart;

    public Func<PlayerSession, Incident, bool> TryStart { get; }

    public Action<Incident>? Tick { get; set; }

    public Action<Incident, PlayerSession, string>? Choice { get; set; }

    public Func<Incident, PlayerSession, GameServer.ServerNpc, bool>? Talk { get; set; }

    public Action<Incident, PlayerSession, bool>? MinigameDone { get; set; }

    public Action<Incident, bool>? End { get; set; }
}

/// <summary>
/// The random mini events' director (#4152, docs: the incident table of the epic). Rolls per player on play time — the
/// first roll 8–12 minutes after the join, then every 30–45 minutes (Normal) or 60–90 (Rare) — and, when the player is in a
/// quiet moment (<see cref="IncidentAllowed"/>), starts one incident that fits where they are: one open incident per place,
/// shared by everyone there, RAM only. It ends when its lifetime runs out, when everyone left the place, or when its handler
/// completes it; the generic cleanup takes away everything it brought. The handlers live in the four group files
/// (<c>GameServerIncidentsFlight/Planet/Village/Home.cs</c>), the helpers they call in <c>GameServerIncidentHelpers.cs</c>
/// and <c>GameServerIncidentWorld.cs</c>, the quiet check in <c>GameServerIncidentGate.cs</c>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The first roll after the join comes this many seconds later at the earliest …</summary>
    internal const double IncidentFirstRollMin = 480.0;

    /// <summary>… and at the latest.</summary>
    internal const double IncidentFirstRollMax = 720.0;

    /// <summary>The roll interval on <see cref="IncidentFrequency.Normal"/> (seconds, uniform between).</summary>
    internal const double IncidentNormalMin = 1800.0;

    internal const double IncidentNormalMax = 2700.0;

    /// <summary>The roll interval on <see cref="IncidentFrequency.Rare"/>.</summary>
    internal const double IncidentRareMin = 3600.0;

    internal const double IncidentRareMax = 5400.0;

    /// <summary>A roll the quiet check refused tries again this much later.</summary>
    internal const double IncidentRetrySeconds = 45.0;

    /// <summary>A key that started for a player is not picked again for them for this many full intervals.</summary>
    internal const int IncidentCooldownIntervals = 2;

    private readonly List<Incident> _incidents = new();
    private Dictionary<string, IncidentHandler>? _incidentHandlers;
    private Random? _incidentRandom;
    private int _incidentCounter;
    private double _incidentSweepAt;

    /// <summary>The handler table, built once per server from the four group files.</summary>
    private Dictionary<string, IncidentHandler> IncidentHandlers => _incidentHandlers ??= BuildIncidentHandlers();

    private Dictionary<string, IncidentHandler> BuildIncidentHandlers()
    {
        var table = new Dictionary<string, IncidentHandler>(StringComparer.Ordinal);
        RegisterFlightIncidents(table);
        RegisterPlanetIncidents(table);
        RegisterVillageIncidents(table);
        RegisterHomeIncidents(table);
        return table;
    }

    /// <summary>The server's incident dice — seeded from the world seed, so a test run is repeatable.</summary>
    private Random IncidentRng => _incidentRandom ??= new Random(unchecked((int)(_meta.Seed ^ (_meta.Seed >> 32)) ^ 0x4152));

    private double RollBetween(double min, double max) => min + IncidentRng.NextDouble() * (max - min);

    /// <summary>One full roll interval for the world's rule (Off and Normal use the Normal interval).</summary>
    private double IncidentInterval()
        => Rules.Incidents == IncidentFrequency.Rare ? RollBetween(IncidentRareMin, IncidentRareMax) : RollBetween(IncidentNormalMin, IncidentNormalMax);

    private double IncidentCooldownSeconds()
        => IncidentCooldownIntervals * (Rules.Incidents == IncidentFrequency.Rare ? IncidentRareMax : IncidentNormalMax);

    // ---------------------------------------------------------------------------------------------
    // Ticking.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Per-world step (1 Hz per incident): the handler ticks of the incidents whose place is the active world.</summary>
    private void TickIncidentsHere(double dt)
    {
        if (_incidents.Count == 0 || _worlds.Active is null)
        {
            return;
        }

        string here = _worlds.Active.LocationId;
        foreach (var inc in _incidents.ToArray())
        {
            if (inc.Place != IncidentPlaceKind.Flight && string.Equals(inc.LocationId, here, StringComparison.Ordinal))
            {
                TickOneIncident(inc);
            }
        }
    }

    /// <summary>From the flight tick (<c>TickSpace</c>, per instance): the handler ticks of the instance's flight incidents.</summary>
    private void TickFlightIncidents(SpaceInstance instance)
    {
        if (_incidents.Count == 0)
        {
            return;
        }

        foreach (var inc in _incidents.ToArray())
        {
            if (inc.Place == IncidentPlaceKind.Flight && string.Equals(inc.LocationId, instance.Id, StringComparison.Ordinal))
            {
                TickOneIncident(inc);
            }
        }
    }

    private void TickOneIncident(Incident inc)
    {
        if (inc.Ended || _uptime < inc.NextTickAt)
        {
            return;
        }

        inc.NextTickAt = _uptime + 1.0;
        if (HandlerOf(inc)?.Tick is { } tick)
        {
            RunIncident(inc, "Tick", () => tick(inc));
        }
    }

    /// <summary>Post-world step (1 Hz): ends what ran out or was left, switches off the effects of players who left, then
    /// the per-player roll schedule.</summary>
    private void TickIncidents(double dt)
    {
        if (_uptime < _incidentSweepAt)
        {
            return;
        }

        _incidentSweepAt = _uptime + 1.0;
        SweepIncidents();
        RunIncidentSchedule();
    }

    private void SweepIncidents()
    {
        foreach (var inc in _incidents.ToArray())
        {
            if (inc.Ended)
            {
                continue;
            }

            if (_uptime >= inc.ExpiresAt || IncidentPlayers(inc).Count == 0)
            {
                EndIncident(inc, completed: false);
            }
            else
            {
                SwitchOffEffectsOfLeavers(inc);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The per-player schedule.
    // ---------------------------------------------------------------------------------------------

    private void RunIncidentSchedule()
    {
        foreach (var s in _sessions.Values.ToArray())
        {
            if (!s.Joined || s.Spectating)
            {
                continue;
            }

            var st = s.Incidents;
            if (!st.Armed)
            {
                st.Armed = true;
                st.NextRollAt = _uptime + RollBetween(IncidentFirstRollMin, IncidentFirstRollMax);
                continue;
            }

            if (_uptime >= st.NextRollAt)
            {
                RollIncidentFor(s);
            }
        }
    }

    /// <summary>A due roll: re-armed a full interval on an Off world or for a Creative player, retried in
    /// <see cref="IncidentRetrySeconds"/> when the quiet check refuses, else one fitting incident is started (when the place
    /// is free and one is feasible) and the next roll armed.</summary>
    private void RollIncidentFor(PlayerSession s)
    {
        var st = s.Incidents;
        if (Rules.Incidents == IncidentFrequency.Off || Rules.ModeFor(s.State.ModeOverride) == GameMode.Creative)
        {
            st.LastRefusal = Rules.Incidents == IncidentFrequency.Off ? "rule_off" : "creative";
            st.NextRollAt = _uptime + IncidentInterval();
            return;
        }

        if (!IncidentAllowed(s, out string reason))
        {
            st.LastRefusal = reason;
            st.NextRollAt = _uptime + IncidentRetrySeconds;
            return;
        }

        st.NextRollAt = _uptime + IncidentInterval();
        var place = IncidentPlaceOf(s);
        if (IncidentAt(place.Id) is not null)
        {
            st.LastRefusal = "place_busy";
            return;
        }

        foreach (var def in WeightedIncidentOrder(IncidentCandidates(s, place)))
        {
            if (TryStartIncident(s, def, place) is not null)
            {
                st.CooldownUntil[def.Key] = _uptime + IncidentCooldownSeconds();
                st.LastRefusal = string.Empty;
                return;
            }
        }

        st.LastRefusal = "nothing_feasible";
    }

    /// <summary>The definitions that fit the place and are not on the player's cooldown and have a handler.</summary>
    private List<IncidentDefinition> IncidentCandidates(PlayerSession s, IncidentPlace place)
    {
        var list = new List<IncidentDefinition>();
        foreach (var def in _content.Incidents)
        {
            if (def.Weight > 0 && place.Fits(def.Where) && IncidentHandlers.ContainsKey(def.Key)
                && !(s.Incidents.CooldownUntil.TryGetValue(def.Key, out double until) && _uptime < until))
            {
                list.Add(def);
            }
        }

        return list;
    }

    /// <summary>The candidates in weighted random order (each pick drawn by weight from those left).</summary>
    private List<IncidentDefinition> WeightedIncidentOrder(List<IncidentDefinition> candidates)
    {
        var left = new List<IncidentDefinition>(candidates);
        var order = new List<IncidentDefinition>(left.Count);
        while (left.Count > 0)
        {
            int total = left.Sum(d => d.Weight);
            int roll = IncidentRng.Next(total);
            int i = 0;
            while (roll >= left[i].Weight)
            {
                roll -= left[i].Weight;
                i++;
            }

            order.Add(left[i]);
            left.RemoveAt(i);
        }

        return order;
    }

    // ---------------------------------------------------------------------------------------------
    // Start and end.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Starts <paramref name="def"/> for <paramref name="lead"/> at <paramref name="place"/>: registers the incident,
    /// runs the handler's TryStart with the lead's world active, and on a false start cleans up and forgets it. Null when
    /// it did not start (no handler, the place taken, not feasible). The quiet check is the caller's.</summary>
    private Incident? TryStartIncident(PlayerSession lead, IncidentDefinition def, IncidentPlace place, IncidentHandler? handler = null)
    {
        handler ??= IncidentHandlers.TryGetValue(def.Key, out var h) ? h : null;
        if (handler is null || place.Kind == IncidentPlaceKind.None || IncidentAt(place.Id) is not null)
        {
            return null;
        }

        string id = "inc" + (++_incidentCounter).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var inc = new Incident(id, def, place.Kind, place.Id, lead.State.PlayerId, _uptime, new Random(IncidentRng.Next()));
        inc.NextTickAt = _uptime + 1.0;
        _incidents.Add(inc);
        _runningIncidentHandlers[inc.Id] = handler;
        bool started = false;
        WithWorld(lead.CurrentLocationId, () =>
        {
            SetCurrent(lead);
            try
            {
                started = handler.TryStart(lead, inc);
            }
            catch (Exception ex)
            {
                _log.Error($"Incident '{inc.Key}' ({inc.Id}) failed in TryStart: {ex.Message}"); // optional content: never fatal
                started = false;
            }

            if (!started)
            {
                CleanupIncident(inc);
            }
        });

        if (!started)
        {
            inc.Ended = true;
            _incidents.Remove(inc);
            _runningIncidentHandlers.Remove(inc.Id);
            return null;
        }

        _log.Info($"Incident '{def.Key}' ({inc.Id}) started for '{lead.State.Name}' at {place.Kind} '{place.Id}'.");
        RefreshIncidentViews(inc, IncidentPlayers(inc));
        return inc;
    }

    /// <summary>The incident is done — completed: the generic end with <c>completed: true</c>.</summary>
    private void CompleteIncident(Incident inc) => EndIncident(inc, completed: true);

    /// <summary>Ends an incident (silently when not completed): the handler's End, the generic cleanup (NPCs, world objects,
    /// space entities, containers, the client effects, the minigame offers, a flight hold), then the markers and the
    /// objective row of everyone concerned are refreshed. Safe to call twice.</summary>
    private void EndIncident(Incident inc, bool completed)
    {
        if (inc.Ended)
        {
            return;
        }

        inc.Ended = true;
        var audience = IncidentPlayers(inc);
        foreach (string pid in inc.Effects.Keys)
        {
            if (FindSessionByPlayerId(pid) is { } s && !audience.Contains(s))
            {
                audience.Add(s);
            }
        }

        var handler = HandlerOf(inc);
        WithIncidentWorld(inc, () =>
        {
            try
            {
                handler?.End?.Invoke(inc, completed);
            }
            catch (Exception ex)
            {
                _log.Error($"Incident '{inc.Key}' ({inc.Id}) failed in End: {ex.Message}"); // the generic cleanup still runs
            }

            CleanupIncident(inc);
        });

        _incidents.Remove(inc);
        _runningIncidentHandlers.Remove(inc.Id);
        inc.HasSite = false;
        inc.ChipKey = string.Empty;
        RefreshIncidentViews(inc, audience);
        _log.Info($"Incident '{inc.Key}' ({inc.Id}) ended ({(completed ? "completed" : "not completed")}).");
    }

    /// <summary>Runs one handler callback of an incident with its world active. An incident is optional content: a handler
    /// that throws must never break the tick, a talk or a flight — the fault is logged and the incident ends quietly (its
    /// generic cleanup still runs).</summary>
    private void RunIncident(Incident inc, string what, Action body)
    {
        try
        {
            WithIncidentWorld(inc, body);
        }
        catch (Exception ex)
        {
            _log.Error($"Incident '{inc.Key}' ({inc.Id}) failed in {what}: {ex.Message}");
            try
            {
                EndIncident(inc, completed: false);
            }
            catch (Exception endEx)
            {
                _log.Error($"Incident '{inc.Key}' ({inc.Id}) could not be ended after the fault: {endEx.Message}");
                inc.Ended = true;
                _incidents.Remove(inc);
                _runningIncidentHandlers.Remove(inc.Id);
            }
        }
    }

    /// <summary>Ends every open incident before the server saves and stops (a singleplayer world closing is exactly
    /// that). Incidents live in RAM only, so anything one changed in a world — the suitcase's crate aboard a station — is
    /// taken back first and never reaches the save. A handler that throws must not keep the server from saving.</summary>
    private void EndIncidentsForShutdown()
    {
        foreach (var inc in _incidents.ToArray())
        {
            try
            {
                EndIncident(inc, completed: false);
            }
            catch (Exception ex)
            {
                _log.Error($"Incident '{inc.Key}' ({inc.Id}) could not be ended at shutdown: {ex.Message}");
            }
        }
    }

    /// <summary>The handler an open incident was started with (a test-only handler included), else its key's.</summary>
    private IncidentHandler? HandlerOf(Incident inc)
        => _runningIncidentHandlers.TryGetValue(inc.Id, out var h) ? h
            : IncidentHandlers.TryGetValue(inc.Key, out var real) ? real : null;

    /// <summary>Incident id → the handler it was started with.</summary>
    private readonly Dictionary<string, IncidentHandler> _runningIncidentHandlers = new(StringComparer.Ordinal);

    // ---------------------------------------------------------------------------------------------
    // Which world is active.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The world an incident's callbacks run in: its own for a planet, station or ship place; for a flight the
    /// world under a pilot who is in it (the lead's first), or null when nobody is.</summary>
    private string? IncidentWorldOf(Incident inc)
    {
        if (inc.Place != IncidentPlaceKind.Flight)
        {
            return inc.LocationId;
        }

        var players = IncidentPlayers(inc);
        var pick = players.FirstOrDefault(p => p.State.PlayerId == inc.LeadPlayerId) ?? players.FirstOrDefault();
        return pick?.CurrentLocationId;
    }

    /// <summary>Whether the incident's own world is the active one (false while it is not loaded) — End may run without it.</summary>
    internal bool IncidentWorldActive(Incident inc)
        => IncidentWorldOf(inc) is { } w && string.Equals(_worlds.Active?.LocationId, w, StringComparison.Ordinal);

    /// <summary>Runs <paramref name="action"/> with the incident's world active (when it is loaded) and puts the previous
    /// active world back afterwards.</summary>
    private void WithIncidentWorld(Incident inc, Action action) => WithWorld(IncidentWorldOf(inc), action);

    private void WithWorld(string? locationId, Action action)
    {
        string? previous = _worlds.Active?.LocationId;
        if (!string.IsNullOrEmpty(locationId) && _worlds.IsLoaded(locationId!))
        {
            SetActiveWorld(locationId!);
        }

        try
        {
            action();
        }
        finally
        {
            if (previous is not null && !string.Equals(_worlds.Active?.LocationId, previous, StringComparison.Ordinal))
            {
                SetActiveWorld(previous);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Lookups.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The open incident with this id, or null.</summary>
    private Incident? FindIncident(string? id)
        => string.IsNullOrEmpty(id) ? null : _incidents.FirstOrDefault(i => !i.Ended && string.Equals(i.Id, id, StringComparison.Ordinal));

    /// <summary>The open incident at this place id (a body, station world, flight instance or ship interior), or null.</summary>
    internal Incident? IncidentAt(string? locationId)
        => string.IsNullOrEmpty(locationId) ? null : _incidents.FirstOrDefault(i => !i.Ended && string.Equals(i.LocationId, locationId, StringComparison.Ordinal));

    /// <summary>The open incident at the player's place, or null.</summary>
    internal Incident? IncidentOf(PlayerSession s)
    {
        if (_incidents.Count == 0)
        {
            return null;
        }

        foreach (var inc in _incidents)
        {
            if (!inc.Ended && AtIncidentPlace(s, inc))
            {
                return inc;
            }
        }

        return null;
    }

    /// <summary>Whether a joined, non-observing player is at the incident's place: on its body (not flying above it), aboard
    /// its station or ship interior, or in its flight instance (a spacewalk there counts).</summary>
    internal bool AtIncidentPlace(PlayerSession s, Incident inc)
    {
        if (!s.Joined || s.Watching)
        {
            return false;
        }

        string pid = s.State.PlayerId;
        if (inc.Place == IncidentPlaceKind.Flight)
        {
            return _playerInstance.TryGetValue(pid, out var iid) && string.Equals(iid, inc.LocationId, StringComparison.Ordinal);
        }

        return string.Equals(s.CurrentLocationId, inc.LocationId, StringComparison.Ordinal) && !OffGround(pid);
    }

    /// <summary>The joined, non-observing players at the incident's place.</summary>
    internal List<PlayerSession> IncidentPlayers(Incident inc)
    {
        var list = new List<PlayerSession>();
        foreach (var s in _sessions.Values)
        {
            if (AtIncidentPlace(s, inc))
            {
                list.Add(s);
            }
        }

        return list;
    }

    // ---------------------------------------------------------------------------------------------
    // Test seams.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Test seam: starts the incident of <paramref name="key"/> for the player where they are — no schedule, no quiet
    /// check (the place must fit, be free and the handler agree). Its id, or null.</summary>
    internal string? StartIncidentForTest(PlayerSession s, string key)
    {
        var def = _content.FindIncident(key);
        var place = IncidentPlaceOf(s);
        return def is not null && place.Fits(def.Where) ? TryStartIncident(s, def, place)?.Id : null;
    }

    /// <summary>Test seam: starts a test-only incident with its own definition and handler where the player is (the place
    /// must only be one; <c>Where</c> is not checked).</summary>
    internal Incident? StartTestIncidentForTest(PlayerSession s, IncidentDefinition def, IncidentHandler handler)
        => TryStartIncident(s, def, IncidentPlaceOf(s), handler);

    /// <summary>Test seam: the open incidents.</summary>
    internal IReadOnlyList<Incident> OpenIncidentsForTest => _incidents.Where(i => !i.Ended).ToList();

    /// <summary>Test seam: the uptime of the player's next roll, or null before the schedule was armed.</summary>
    internal double? DueIncidentRollForTest(PlayerSession s) => s.Incidents.Armed ? s.Incidents.NextRollAt : null;

    /// <summary>Test seam: moves the player's next roll (arms the schedule).</summary>
    internal void SetIncidentRollForTest(PlayerSession s, double at)
    {
        s.Incidents.Armed = true;
        s.Incidents.NextRollAt = at;
    }

    /// <summary>Test seam: the quiet check.</summary>
    internal bool IncidentAllowedForTest(PlayerSession s, out string reason) => IncidentAllowed(s, out reason);

    /// <summary>Test seam: one pass now — the 1 Hz sweep and schedule, and every open incident's handler tick.</summary>
    internal void TickIncidentsForTest()
    {
        _incidentSweepAt = 0;
        TickIncidents(0);
        foreach (var inc in _incidents.ToArray())
        {
            inc.NextTickAt = 0;
            TickOneIncident(inc);
        }
    }

    /// <summary>Test seam: ends an open incident as the director would (completed or not).</summary>
    internal void EndIncidentForTest(string id, bool completed)
    {
        if (FindIncident(id) is { } inc)
        {
            EndIncident(inc, completed);
        }
    }

    /// <summary>Test seam: the incident keys a handler is registered for.</summary>
    internal IReadOnlyCollection<string> IncidentHandlerKeysForTest => IncidentHandlers.Keys.ToList();

    /// <summary>Test seam: the flight instance the player is in (null on foot).</summary>
    internal SpaceInstance? FlightInstanceForTest(PlayerSession s)
        => _playerInstance.TryGetValue(s.State.PlayerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance) ? instance : null;

    /// <summary>Test seam: the player's place as the incidents see it.</summary>
    internal IncidentPlace IncidentPlaceForTest(PlayerSession s) => IncidentPlaceOf(s);
}

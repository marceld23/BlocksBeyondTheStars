// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>stowaway</c> (#4158): shortly after a launch from a planet or moon with peaceful walking animals, VEGA finds a young
/// animal of that world in the cargo hold. At the next landing it hops out: on its home world as an ordinary small animal
/// of its species next to the ship (knowledge points), anywhere else it simply runs off (nothing appears, nothing is paid).
/// The species is chosen at the launch, while the launch body's world is still the active one.
/// </summary>
public sealed partial class GameServer
{
    internal const string StowawayKey = "stowaway";

    internal const string StowawayStartLine = "incident.stowaway.start";
    internal const string StowawayChip = "incident.stowaway.chip";
    internal const string StowawayHomeLine = "incident.stowaway.home";
    internal const string StowawayElsewhereLine = "incident.stowaway.elsewhere";

    /// <summary>A stowaway is only found this many seconds after the launch at most.</summary>
    internal const double StowawayLaunchWindow = 300.0;

    /// <summary>The young animal's size (an ordinary animal of its species, half grown).</summary>
    internal const float StowawaySizeScale = 0.5f;

    private const string StowawayBodyVar = "body";
    private const string StowawaySpeciesIdVar = "species_id";
    private const string StowawaySpeciesNameVar = "species_name";
    private const string StowawaySpeciesShownVar = "species_shown";

    /// <summary>Player id → the last launch from a body with an eligible species (RAM only; replaced by every launch).</summary>
    private readonly Dictionary<string, StowawayLaunch> _stowawayLaunches = new(StringComparer.Ordinal);

    private Random? _stowawayRandom;

    /// <summary>One remembered launch: who (the session, so a rejoin starts fresh), from which body, when, and the species
    /// of that world a stowaway would be.</summary>
    private sealed class StowawayLaunch
    {
        public StowawayLaunch(PlayerSession session, string bodyId, double at, CreatureSpecies species)
        {
            Session = session;
            BodyId = bodyId;
            At = at;
            Species = species;
        }

        public PlayerSession Session { get; }

        public string BodyId { get; }

        public double At { get; }

        public CreatureSpecies Species { get; }
    }

    private Random StowawayRng => _stowawayRandom ??= new Random(unchecked((int)(_meta.Seed ^ (_meta.Seed >> 32)) ^ 0x4158));

    /// <summary>A species a stowaway may be: peaceful (passive or skittish, never hostile, never angered by mining), a land
    /// walker (no swimmer, no flyer, no wings) and no giant.</summary>
    internal static bool StowawayEligible(CreatureSpecies sp)
        => sp.Temperament is CreatureTemperament.Passive or CreatureTemperament.Skittish
           && !sp.Hostile && !sp.AngeredByMining
           && sp.Habitat == CreatureHabitat.Land && !sp.HasWings
           && sp.GiantHeight <= 0f;

    /// <summary>From the top of <c>RaiseGameEvent</c>: a launch into flight remembers its body and a species; a landing lets
    /// an open stowaway out.</summary>
    private void NoteFlightIncidentEvent(PlayerSession? actor, string key, string? arg)
    {
        if (actor is null || !actor.Joined || actor.Watching || actor.InJoinPlacement)
        {
            return;
        }

        if (key == GameEventKeys.SpaceEnter)
        {
            if (arg == GameEventKeys.SpaceLaunch)
            {
                NoteStowawayLaunch(actor);
            }
        }
        else if (key == GameEventKeys.TravelLanded && _incidents.Count > 0)
        {
            StowawayLanded(actor);
        }
    }

    /// <summary>A launch from the active world (the body the player rises from, still active in <c>EnterSpace</c>): when it
    /// is a real planet or moon with an eligible species and the ship has a cabin, that body, the time and one such species are remembered.</summary>
    private void NoteStowawayLaunch(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        _stowawayLaunches.Remove(pid);
        string body = s.CurrentLocationId ?? string.Empty;
        if (!string.Equals(_worlds.Active?.LocationId, body, StringComparison.Ordinal) || _world.Planet is null || _world.Planet.Void
            || ResolveLocationBody(body) is not { Kind: CelestialKind.Planet or CelestialKind.Moon }
            || HasOpenCockpit(ShipOf(s))) // #4784: no cabin to hide in
        {
            return;
        }

        var eligible = _speciesRoster.Where(StowawayEligible).ToList();
        if (eligible.Count > 0)
        {
            _stowawayLaunches[pid] = new StowawayLaunch(s, body, _uptime, eligible[StowawayRng.Next(eligible.Count)]);
        }
    }

    /// <summary>In flight within <see cref="StowawayLaunchWindow"/> of a remembered launch: VEGA finds the young animal
    /// (species and home world named), the objective row appears. The launch is used up.</summary>
    private bool StowawayStart(PlayerSession lead, Incident inc)
    {
        string pid = lead.State.PlayerId;
        if (!_stowawayLaunches.TryGetValue(pid, out var launch) || !ReferenceEquals(launch.Session, lead)
            || _uptime - launch.At >= StowawayLaunchWindow || HasOpenCockpit(ShipOf(lead))) // #4784: or swapped since
        {
            return false;
        }

        _stowawayLaunches.Remove(pid);
        inc.Vars[StowawayBodyVar] = launch.BodyId;
        inc.Vars[StowawaySpeciesIdVar] = launch.Species.Id;
        inc.Vars[StowawaySpeciesNameVar] = launch.Species.Name;
        inc.Vars[StowawaySpeciesShownVar] = SpeciesDisplayName(launch.Species, lead.Locale);
        IncidentSay(lead, inc, StowawayStartLine, StowawayArgs(inc));
        SetIncidentObjective(inc, StowawayChip);
        return true;
    }

    /// <summary>1 Hz: the lead left the flight without landing (a station, the ship's interior, a jump) → it ends quietly.</summary>
    private void StowawayTick(Incident inc)
    {
        if (FlightIncidentLead(inc) is null)
        {
            EndIncident(inc, completed: false);
        }
    }

    /// <summary>
    /// The lead landed (<c>travel:landed</c>, the destination world active). On the stowaway's home body a small animal of its
    /// species hops out next to the ship and the knowledge is paid; on any other body it runs off — no animal, no reward.
    /// Either way the incident is done; VEGA's line goes out after the end, so it carries the objective chip without the row.
    /// </summary>
    private void StowawayLanded(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        var inc = _incidents.FirstOrDefault(i => !i.Ended && i.Key == StowawayKey && i.LeadPlayerId == pid);
        if (inc is null)
        {
            return;
        }

        bool home = inc.Vars.TryGetValue(StowawayBodyVar, out var body)
            && string.Equals(s.CurrentLocationId, body, StringComparison.Ordinal)
            && string.Equals(_worlds.Active?.LocationId, body, StringComparison.Ordinal);
        if (home)
        {
            SpawnStowaway(s, inc);
            IncidentReward(inc, s, inc.Def.Knowledge, inc.Def.Reward);
        }

        CompleteIncident(inc);
        IncidentSay(s, inc, home ? StowawayHomeLine : StowawayElsewhereLine, StowawayArgs(inc));
    }

    /// <summary>The young animal on the active (home) world: the species of the remembered id (or, should the roster have
    /// been rolled anew, of the same name), half size, on the first clear spot around the ship. Null when there is no such
    /// species or no clear spot.</summary>
    private CombatEntity? SpawnStowaway(PlayerSession s, Incident inc)
    {
        string id = inc.Vars.TryGetValue(StowawaySpeciesIdVar, out var i) ? i : string.Empty;
        string name = inc.Vars.TryGetValue(StowawaySpeciesNameVar, out var n) ? n : string.Empty;
        var sp = _speciesById.TryGetValue(id, out var byId) && byId.Name == name
            ? byId
            : _speciesRoster.FirstOrDefault(x => x.Name == name);
        if (sp is null || !TryStowawaySpot(s, sp, out var spot))
        {
            _log.Info($"Stowaway ({inc.Id}): no {(sp is null ? "species '" + name + "'" : "clear spot")} on {s.CurrentLocationId}.");
            return null;
        }

        SpawnCreature(sp, spot);
        var animal = _creatures[_creatures.Count - 1];
        animal.SizeScale = StowawaySizeScale;
        BroadcastCreatures();
        return animal;
    }

    /// <summary>
    /// The first spot around the player's pad — rings starting just outside the parked ship's footprint (or the pad centre
    /// when no ship stands there), eight directions each — where the creature spawner itself would place the species: real
    /// ground, the body clear of walls, outside every ship's hull and margin, no base, no town, no rail line, no water on its
    /// feet (<c>SpawnSpotClear</c>).
    /// </summary>
    private bool TryStowawaySpot(PlayerSession s, CreatureSpecies sp, out Vector3f spot)
    {
        spot = default;
        if (_world.Planet is null || _world.Planet.Void)
        {
            return false;
        }

        var pad = PlayerPad(s);
        int start = 3;
        if (_worlds.Active.LandedShips.TryGetValue(s.State.PlayerId, out var rec) && rec.Placed)
        {
            start = (Math.Max(rec.Structure.Width, rec.Structure.Length) / 2) + 2;
        }

        int circ = _world.Circumference;
        for (int r = start; r <= start + 12; r += 2)
        {
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4.0;
                int x = WorldConstants.WrapX(pad.CenterX + (int)Math.Round(Math.Cos(a) * r), circ);
                int z = WorldConstants.WrapZ(pad.CenterZ + (int)Math.Round(Math.Sin(a) * r), circ);
                var cand = new Vector3f(x + 0.5f, HunterGroundFeet(x, z), z + 0.5f);
                if (SpawnSpotClear(sp, cand, x, z, _generator.SurfaceHeight(_world.Planet, x, z)))
                {
                    spot = cand;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The two values of the stowaway's lines: the species (in the lead's language where it has one) and its home
    /// world's name.</summary>
    private string[] StowawayArgs(Incident inc)
    {
        string species = inc.Vars.TryGetValue(StowawaySpeciesShownVar, out var sp) ? sp : string.Empty;
        string body = inc.Vars.TryGetValue(StowawayBodyVar, out var b) ? b : string.Empty;
        return new[] { species, _galaxy.FindBody(body)?.Name ?? body };
    }

    /// <summary>Test seam: the species a launch of the player remembered (null = none remembered).</summary>
    internal CreatureSpecies? StowawayLaunchSpeciesForTest(PlayerSession s)
        => _stowawayLaunches.TryGetValue(s.State.PlayerId, out var launch) ? launch.Species : null;

    /// <summary>Test seam: replaces the active world's species roster (and its id table).</summary>
    internal void SetSpeciesRosterForTest(CreatureSpecies[] roster)
    {
        _speciesRoster = roster;
        _speciesById.Clear();
        foreach (var sp in roster)
        {
            _speciesById[sp.Id] = sp;
        }
    }
}

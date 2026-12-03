// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4163: the marks a <c>lost_young</c> incident puts on an animal (server-only, never sent, never saved).</summary>
public sealed partial class CombatEntity
{
    /// <summary>The id of the open incident that holds this animal — the young one and the adults of its herd — or "" for
    /// every other animal. While set, the animal is never far-pruned, shed by the crowding pass, sent off as a base or town
    /// intruder, hunted by a villager or swallowed by a sandworm.</summary>
    public string IncidentHold { get; set; } = string.Empty;

    /// <summary>The young one of a <c>lost_young</c> incident: no combat target, cannot be hurt, never begs, flees or
    /// attacks — it follows <see cref="IncidentFollows"/> or waits where it is.</summary>
    public bool IncidentYoung { get; set; }

    /// <summary>The player the young one follows ("" = it waits where it stands).</summary>
    public string IncidentFollows { get; set; } = string.Empty;

    /// <summary>True while the young one walks after its player (it stops 2–3 blocks from them).</summary>
    public bool IncidentWalking { get; set; }
}

/// <summary>
/// <c>lost_young</c> (#4163): a young animal of a peaceful herd species of this world stands alone 40–70 blocks from the
/// player and calls. A player who comes within <see cref="LostYoungPickUpRange"/> is followed; the marker then moves to the
/// herd. Walk more than <see cref="LostYoungLoseRange"/> away and it waits where it is until somebody comes close again.
/// Within <see cref="LostYoungHomeRange"/> of an adult of its species it is home: the marks come off (an ordinary small
/// animal from then on) and the player it followed and everyone near is paid. The movement itself is
/// <see cref="TryLostYoungIntent"/>, one hook beside the begging intent in <c>MoveCreatures</c>.
/// </summary>
public sealed partial class GameServer
{
    internal const string LostYoungStartLine = "incident.lost_young.start";
    internal const string LostYoungDoneLine = "incident.lost_young.done";
    internal const string LostYoungMarker = "incident.lost_young.marker";
    internal const string LostYoungHerdMarker = "incident.lost_young.marker_herd";
    internal const string LostYoungChip = "incident.lost_young.chip";
    internal const string LostYoungHerdChip = "incident.lost_young.chip_herd";

    /// <summary>The refusal a player hears when they swing at the young one.</summary>
    internal const string LostYoungNoAttack = "@srv.incident.lost_young.no_attack";

    /// <summary>The young one's drawn size (an adult is about 1).</summary>
    internal const float LostYoungSize = 0.5f;

    private const int LostYoungMinDist = 40, LostYoungMaxDist = 70;
    private const int LostYoungHerdMinDist = 110, LostYoungHerdMaxDist = 180;
    private const float LostYoungHerdSearch = 300f;

    /// <summary>A spot this close to an adult of the species is no lost animal — the young one is put further away.</summary>
    private const float LostYoungAloneRange = 24f;

    internal const float LostYoungPickUpRange = 6f;
    internal const float LostYoungLoseRange = 40f;
    internal const float LostYoungHomeRange = 10f;
    private const float LostYoungPayRange = 24f;

    /// <summary>It walks again when its player is further than this, and stops once it is this close.</summary>
    private const float LostYoungWalkRange = 3f, LostYoungStopRange = 2.2f;

    /// <summary>Further than this behind, it hurries at its sprint speed.</summary>
    private const float LostYoungHurryRange = 8f;

    /// <summary>The marker is moved when its target moved more than this.</summary>
    private const float LostYoungMarkerSlack = 3f;

    private const int LostYoungSpotTries = 24;
    private const int LostYoungMaxHerdMarks = 16;

    /// <summary>Whether a species of this world may lose a young one: peaceful (passive or skittish), a land animal that walks
    /// (no swimmer, flyer or floating grazer), lives in groups, is no giant and none of the story or special animals.</summary>
    internal static bool LostYoungSpeciesFits(CreatureSpecies sp)
        => sp.Habitat == CreatureHabitat.Land
           && sp.Temperament is CreatureTemperament.Passive or CreatureTemperament.Skittish
           && !sp.Hostile && !sp.IsGiant && sp.SocialGroupSize >= 2
           && CreatureMotion.IsGroundBound(CreatureMotion.ClassOf(sp))
           && !sp.DuelTame && !sp.PackDefender && !sp.Travels && !sp.AngeredByMining && !sp.GiftsWhenCalm
           && sp.BodyPlan is not (CreatureBodyPlan.Soundi or CreatureBodyPlan.Soundrak or CreatureBodyPlan.Soundeling
               or CreatureBodyPlan.Sounder or CreatureBodyPlan.Quali or CreatureBodyPlan.Robot or CreatureBodyPlan.Reindeer
               or CreatureBodyPlan.Arachnid);

    /// <summary>Held by an open incident (the young one or its herd) — the pruning passes keep it.</summary>
    internal static bool HeldByIncident(CombatEntity c) => c.IncidentHold.Length > 0;

    /// <summary>The young one of a <c>lost_young</c> incident — nobody may hit, push or burn it.</summary>
    internal static bool IsIncidentYoung(CombatEntity c) => c.IncidentYoung;

    private bool LostYoungStart(PlayerSession lead, Incident inc)
    {
        if (_world.Planet is null || _world.Planet.Void)
        {
            return false;
        }

        var species = _speciesRoster.Where(LostYoungSpeciesFits).OrderBy(_ => inc.Rng.Next()).ToList();
        foreach (var sp in species)
        {
            if (!TryLostYoungSpot(sp, lead.State.Position, LostYoungMinDist, LostYoungMaxDist, inc.Rng, aloneFrom: sp.Id, out var spot))
            {
                continue;
            }

            var herdSpot = default(Vector3f);
            bool herdHere = AdultsNear(sp.Id, spot, LostYoungHerdSearch).Count > 0;
            if (!herdHere && !TryLostYoungSpot(sp, spot, LostYoungHerdMinDist, LostYoungHerdMaxDist, inc.Rng, aloneFrom: null, out herdSpot))
            {
                continue;
            }

            BeginLostYoung(lead, inc, sp, spot, herdHere ? null : herdSpot);
            return true;
        }

        return false;
    }

    /// <summary>A spot where the species may stand (the spawner's full reject list) between <paramref name="minDist"/> and
    /// <paramref name="maxDist"/> blocks from <paramref name="from"/>; with <paramref name="aloneFrom"/> also at least
    /// <see cref="LostYoungAloneRange"/> from every adult of that species.</summary>
    private bool TryLostYoungSpot(CreatureSpecies sp, Vector3f from, int minDist, int maxDist, Random rng, string? aloneFrom, out Vector3f spot)
    {
        int circ = _world.Circumference;
        for (int attempt = 0; attempt < LostYoungSpotTries; attempt++)
        {
            double a = rng.NextDouble() * Math.PI * 2.0;
            double r = minDist + (rng.NextDouble() * (maxDist - minDist));
            int x = WorldConstants.WrapX((int)Math.Floor(from.X + (Math.Cos(a) * r)), circ);
            int z = WorldConstants.WrapZ((int)Math.Floor(from.Z + (Math.Sin(a) * r)), circ);
            int surface = _generator.SurfaceHeight(_world.Planet, x, z);
            LoadSpawnGround(x, z, surface);
            var pos = new Vector3f(x + 0.5f, GroundFeetYAt(x, z, surface + 1, canopyCarries: false), z + 0.5f);
            if (SpawnSpotClear(sp, pos, x, z, surface) && (aloneFrom is null || AdultsNear(aloneFrom, pos, LostYoungAloneRange).Count == 0))
            {
                spot = pos;
                return true;
            }
        }

        spot = default;
        return false;
    }

    /// <summary>The wild adults of a species within <paramref name="range"/> of a point (never a companion, a pet, a clone,
    /// an animal of the other side or a young one of an incident).</summary>
    private List<CombatEntity> AdultsNear(string speciesId, Vector3f at, float range)
    {
        var list = new List<CombatEntity>();
        double r2 = (double)range * range;
        foreach (var c in _creatures)
        {
            if (IsHerdAdult(c, speciesId) && WrapDistSq(c.Position, at) <= r2)
            {
                list.Add(c);
            }
        }

        return list;
    }

    private static bool IsHerdAdult(CombatEntity c, string speciesId)
        => !c.IncidentYoung && !c.IsCompanion && c.CompanionId.Length == 0 && !c.OtherSideOnly && c.CloneOf.Length == 0
           && string.Equals(c.SpeciesId, speciesId, StringComparison.Ordinal);

    /// <summary>Puts the young one down (and its herd, when none lives within reach), marks them and tells the players.</summary>
    private void BeginLostYoung(PlayerSession lead, Incident inc, CreatureSpecies sp, Vector3f spot, Vector3f? herdSpot)
    {
        SpawnCreature(sp, spot);
        var young = _creatures[_creatures.Count - 1];
        young.SizeScale = LostYoungSize;
        young.IncidentHold = inc.Id;
        young.IncidentYoung = true;
        young.AwakeOverrideTimer = CreatureWakeSeconds;
        if (herdSpot is { } h)
        {
            SpawnLostYoungHerd(sp, h);
        }

        MarkLostYoungHerd(inc, sp.Id, young.Position);
        BroadcastCreatures();
        inc.Vars["young"] = young.Id;
        SetIncidentSite(inc, young.Position, LostYoungMarker);
        SetIncidentObjective(inc, LostYoungChip);
        foreach (var s in IncidentPlayersNear(inc, lead.State.Position, IncidentVillageHearRange, lead))
        {
            IncidentSay(s, inc, LostYoungStartLine, new[] { SpeciesDisplayName(sp, s.Locale) });
        }

        _log.Info($"Lost young: a young '{sp.Name}' ({young.Id}) at {spot.X:0},{spot.Y:0},{spot.Z:0}.");
    }

    /// <summary>A herd of the species around a spot: one animal and its group, as the spawner places them — the world's cap
    /// is stretched by one group so a full world still gets its herd.</summary>
    private void SpawnLostYoungHerd(CreatureSpecies sp, Vector3f at)
    {
        SpawnCreature(sp, at);
        int cap = Math.Min(CreatureHardCap, WildCreatureCount + HerdRules.MaxGroupSize);
        SpawnGroupAround(sp, (int)Math.Floor(at.X), (int)Math.Floor(at.Z), cap);
    }

    /// <summary>Holds the adults of the species around the young one for the incident (so no pruning takes the herd away).</summary>
    private void MarkLostYoungHerd(Incident inc, string speciesId, Vector3f near)
    {
        int marked = 0;
        foreach (var c in AdultsNear(speciesId, near, LostYoungHerdSearch).OrderBy(c => WrapDistSq(c.Position, near)))
        {
            if (marked++ >= LostYoungMaxHerdMarks)
            {
                break;
            }

            if (c.IncidentHold.Length == 0)
            {
                c.IncidentHold = inc.Id;
            }
        }
    }

    private CombatEntity? LostYoungOf(Incident inc)
    {
        if (!inc.Vars.TryGetValue("young", out string? id))
        {
            return null;
        }

        foreach (var c in _creatures)
        {
            if (c.IncidentYoung && string.Equals(c.Id, id, StringComparison.Ordinal) && string.Equals(c.IncidentHold, inc.Id, StringComparison.Ordinal))
            {
                return c;
            }
        }

        return null;
    }

    private void LostYoungTick(Incident inc)
    {
        if (!IncidentWorldActive(inc))
        {
            return;
        }

        if (LostYoungOf(inc) is not { } young || !_speciesById.TryGetValue(young.SpeciesId, out var sp))
        {
            EndIncident(inc, completed: false); // tamed, or gone with something we do not hold it against — nothing to lead
            return;
        }

        young.AwakeOverrideTimer = Math.Max(young.AwakeOverrideTimer, CreatureWakeSeconds); // it calls, day or night
        var adult = NearestAdult(young);
        if (adult is not null && WrapDistSq(adult.Position, young.Position) <= (double)LostYoungHomeRange * LostYoungHomeRange)
        {
            FinishLostYoung(inc, young);
            return;
        }

        if (adult is null && !inc.Vars.ContainsKey("herd_again")
            && TryLostYoungSpot(sp, young.Position, LostYoungHerdMinDist, LostYoungHerdMaxDist, inc.Rng, aloneFrom: null, out var herdSpot))
        {
            inc.Vars["herd_again"] = "1"; // the herd it had is gone: once, a new one a little way off
            SpawnLostYoungHerd(sp, herdSpot);
            MarkLostYoungHerd(inc, sp.Id, young.Position);
            BroadcastCreatures();
            adult = NearestAdult(young);
        }

        UpdateLostYoungFollower(inc, young);
        ShowLostYoungWay(inc, young, adult);
    }

    private CombatEntity? NearestAdult(CombatEntity young)
        => AdultsNear(young.SpeciesId, young.Position, LostYoungHerdSearch).OrderBy(c => WrapDistSq(c.Position, young.Position)).FirstOrDefault();

    /// <summary>A player on foot at the place who may lead the young one.</summary>
    private bool MayLeadYoung(Incident inc, PlayerSession s)
        => AtIncidentPlace(s, inc) && !s.State.AboardShip && !s.OtherSide && !InSpace(s.State.PlayerId);

    /// <summary>Its player walked off (or left): it waits. Nobody leads it: the nearest player within
    /// <see cref="LostYoungPickUpRange"/> does from now on.</summary>
    private void UpdateLostYoungFollower(Incident inc, CombatEntity young)
    {
        if (young.IncidentFollows.Length > 0
            && (FindSessionByPlayerId(young.IncidentFollows) is not { } leader || !MayLeadYoung(inc, leader)
                || WrapDistSq(leader.State.Position, young.Position) > (double)LostYoungLoseRange * LostYoungLoseRange))
        {
            young.IncidentFollows = string.Empty;
            young.IncidentWalking = false;
        }

        if (young.IncidentFollows.Length > 0)
        {
            return;
        }

        double best = (double)LostYoungPickUpRange * LostYoungPickUpRange;
        foreach (var s in IncidentPlayers(inc))
        {
            double d = WrapDistSq(s.State.Position, young.Position);
            if (d <= best && MayLeadYoung(inc, s))
            {
                best = d;
                young.IncidentFollows = s.State.PlayerId;
            }
        }
    }

    /// <summary>The marker and the row: on the young one while it waits, on the nearest adult of its herd while it is led.</summary>
    private void ShowLostYoungWay(Incident inc, CombatEntity young, CombatEntity? adult)
    {
        bool led = young.IncidentFollows.Length > 0 && adult is not null;
        var at = led ? adult!.Position : young.Position;
        string label = led ? LostYoungHerdMarker : LostYoungMarker;
        if (!inc.HasSite || !string.Equals(inc.MarkerLabelKey, label, StringComparison.Ordinal)
            || WrapDistSq(inc.Site, at) > (double)LostYoungMarkerSlack * LostYoungMarkerSlack)
        {
            SetIncidentSite(inc, at, label);
        }

        string chip = led ? LostYoungHerdChip : LostYoungChip;
        if (!string.Equals(inc.ChipKey, chip, StringComparison.Ordinal))
        {
            SetIncidentObjective(inc, chip);
        }
    }

    /// <summary>Home: the marks come off, VEGA says so, the player it followed and everyone near are paid, done.</summary>
    private void FinishLostYoung(Incident inc, CombatEntity young)
    {
        var follower = young.IncidentFollows.Length > 0 ? FindSessionByPlayerId(young.IncidentFollows) : null;
        var at = young.Position;
        ClearLostYoungMarks(inc);
        IncidentSayAll(inc, LostYoungDoneLine);
        if (follower is not null && AtIncidentPlace(follower, inc))
        {
            IncidentReward(inc, follower, inc.Def.Knowledge, inc.Def.Reward);
        }

        IncidentRewardNearby(inc, at, LostYoungPayRange, inc.Def.Knowledge);
        CompleteIncident(inc);
    }

    /// <summary>The incident is over (any way): every animal it held is an ordinary animal again — the young one stays.</summary>
    private void LostYoungEnd(Incident inc, bool completed) => ClearLostYoungMarks(inc);

    private void ClearLostYoungMarks(Incident inc)
    {
        if (_worlds.Find(inc.LocationId) is not { } world)
        {
            return;
        }

        foreach (var c in world.Creatures)
        {
            if (string.Equals(c.IncidentHold, inc.Id, StringComparison.Ordinal))
            {
                c.IncidentHold = string.Empty;
                c.IncidentYoung = false;
                c.IncidentFollows = string.Empty;
                c.IncidentWalking = false;
            }
        }
    }

    /// <summary>
    /// The young one's movement (from <c>MoveCreatures</c>, before the begging intent): true for the young one of an open
    /// <c>lost_young</c> incident, so no begging, caller, flight, startle, threat or track-aside intent is ever decided for
    /// it. It seeks its player while they are further than <see cref="LostYoungWalkRange"/> (hurrying when far behind) and
    /// stands still once within <see cref="LostYoungStopRange"/>, or while nobody leads it. The step itself runs through
    /// every barrier of a wild animal (walls, hulls, fences, doors, the terrain gate), so it never walks into a wall, a ship
    /// or a shut base room and never down a cliff or into deep water — it waits there instead.
    /// </summary>
    private bool TryLostYoungIntent(CombatEntity c, ref LocomotionProfile profile, ref MoveMode intent, ref Vector3f? target)
    {
        if (!c.IncidentYoung)
        {
            return false;
        }

        var leader = c.IncidentFollows.Length > 0 ? FindSessionByPlayerId(c.IncidentFollows) : null;
        if (leader is not null && string.Equals(leader.CurrentLocationId, _world.LocationId, StringComparison.Ordinal))
        {
            var to = Unwrapped(c.Position, leader.State.Position);
            float dx = to.X - c.Position.X, dz = to.Z - c.Position.Z;
            float dist = (float)Math.Sqrt((dx * dx) + (dz * dz));
            if (dist > (c.IncidentWalking ? LostYoungStopRange : LostYoungWalkRange))
            {
                c.IncidentWalking = true;
                float sprint = Math.Max(profile.CruiseSpeed, profile.BurstSpeed);
                profile.BurstSpeed = dist > LostYoungHurryRange ? sprint : Math.Min(sprint, profile.CruiseSpeed * 1.3f);
                intent = MoveMode.Seek;
                target = to;
                return true;
            }
        }

        c.IncidentWalking = false;
        if (c.Loco.Initialized)
        {
            c.Loco.Mode = MoveMode.Pause; // stand: the controller's own stand-still, renewed every tick
            c.Loco.ModeTimer = Math.Max(c.Loco.ModeTimer, 0.5f);
            c.Loco.Turning = false;
        }

        intent = MoveMode.Roam;
        target = null;
        return true;
    }

    /// <summary>Test seam: the young animal of an open <c>lost_young</c> incident, or null.</summary>
    internal CombatEntity? LostYoungForTest(string incidentId) => FindIncident(incidentId) is { } inc ? LostYoungOf(inc) : null;
}

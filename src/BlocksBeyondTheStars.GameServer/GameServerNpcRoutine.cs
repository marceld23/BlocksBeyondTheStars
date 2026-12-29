// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The daily routine (#1867, Marcel 2026-09-13): people work by day, sit down in the evening and sleep in a bed at
/// night — base residents, villagers and station crew alike.
/// <list type="bullet">
/// <item><b>By the local sun.</b> The phase follows <see cref="LocalDayFraction"/>, so an NPC sleeps when the sky
/// above it is dark. A station (a void world) has no longitude: the whole crew shares the station clock, and the
/// client dims the deck lights at station night.</item>
/// <item><b>Day</b> (<see cref="RoutineEveningStart"/> > t ≥ <see cref="RoutineNightEnd"/>): at the work spot — a
/// resident's post, workbench, garden or patrol (#1868), a villager's or crew member's own marker.
/// <b>Evening</b>: to a chair or bench nearby and sit down (none → stand at the resting spot). <b>Night</b>: to
/// their bed and lie down (none → rest standing at the resting spot).</item>
/// <item><b>The guard has the night shift</b> (Marcel 2026-09-13): patrols from the evening through the night and
/// sleeps from morning to late afternoon.</item>
/// <item><b>A village festival</b> (#2604, GameServerVillageFestival.cs) overrides all of it for its attendees: the
/// <c>Festival</c> phase walks them into the ring; when the party ends, the next check returns them to their phase.</item>
/// <item><b>A sick day</b> (SickDaySystem.cs): a villager or a child with a cold stays at home from morning to bedtime — the
/// <c>Sick</c> phase, on a chair in its room or in bed.</item>
/// <item><b>The police at night</b> (PoliceNightSystem.cs, #4741): on most nights a city's officer walks the night watch's
/// round, and a repaired Guardian every night — the <c>NightRound</c> phase.</item>
/// <item>Beds and seats belong to someone (#2655, GameServerNpcBeds.cs): kept while the block stands, a broken one sends
/// its owner looking, a new one is taken by whoever has been without one longest. A base resident's come from the base
/// scan; a villager looks around its resting spot (<see cref="FurnitureSearchReach"/>), a station's crew over the whole
/// station — furnished settlement houses (#1828) have a bed in every room.</item>
/// <item>Checked every <see cref="RoutineCheckInterval"/> seconds per NPC inside a player's area of interest; the
/// walking itself is the pathfinding's (#1866). Guardians and visiting traders keep to their posts.</item>
/// <item><b>A talk waits for nobody long</b> (#2616): while a player talks with an NPC the routine and the job pause and
/// the NPC stands still facing them — for at most <c>NpcTalkHoldSeconds</c> (60 s) per talk; then the phase change may
/// walk it on, and walking out of reach ends the conversation.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Local day fraction from which people sleep (to <see cref="RoutineNightEnd"/>).</summary>
    private const double RoutineNightStart = 0.78;

    /// <summary>Local day fraction until which people sleep.</summary>
    private const double RoutineNightEnd = 0.22;

    /// <summary>Local day fraction from which people stop working and sit down.</summary>
    private const double RoutineEveningStart = 0.68;

    /// <summary>Seconds between two looks at one NPC's routine.</summary>
    private const double RoutineCheckInterval = 2.0;

    /// <summary>How far a base resident strolls around its spot (the old 1.6 looked like standing on a stamp).</summary>
    private const float ResidentLeash = 3.0f;

    /// <summary>How far someone at a post or a workbench strays from it.</summary>
    private const float WorkLeash = 1.0f;

    /// <summary>How far someone resting (no bed) strays from its spot.</summary>
    private const float RestLeash = 0.6f;

    /// <summary>Horizontal reach around a villager's resting spot in which it looks for a bed and a seat (−2…+3 up/down);
    /// a generated station's crew looks over the whole station for its bed instead (#2657).</summary>
    private const int FurnitureSearchReach = 8;

    /// <summary>How close to its taken seat an NPC waiting for it (#2122) must still be to sit down once it is free —
    /// the approach spot is beside the seat, the rest leash lets it drift a little.</summary>
    private const float SeatWaitReach = 2.5f;

    /// <summary>Villagers / crew members that may look for their bed and seat in one tick (each look reads ~1700 cells; a
    /// station's bed list is read once per new bed).</summary>
    private const int FurnitureScansPerTick = 6;

    private readonly List<PlayerSession> _routineTargets = new();

    /// <summary>The routine pass (Guard-registered, before the path search and the movement).</summary>
    private void TickNpcRoutine(double dt)
    {
        PruneFurnitureLedgers(); // #2655: the ledgers of worlds that were unloaded go (every world ticks this, NPCs or not)
        if (_npcs.Count == 0)
        {
            return;
        }

        _routineTargets.Clear();
        foreach (var s in JoinedInActiveWorld())
        {
            if ((!_shipPlaced || !s.State.AboardShip) && !InSpace(s.State.PlayerId))
            {
                _routineTargets.Add(s);
            }
        }

        if (_routineTargets.Count == 0)
        {
            return; // nobody here — the world stands still
        }

        float aoi = MaxStreamRadiusBlocks(_routineTargets) + 2 * WorldConstants.ChunkSize;
        float aoiSq = aoi * aoi;

        // #2655: the claims follow the NPCs, then whoever lacks a bed or a seat and has not seen the latest furniture looks
        // around — longest-bedless first, a few per tick (a city full of people arriving at dusk spreads over several).
        RefreshFurnitureClaims();
        RunFurnitureSearches(aoiSq);
        foreach (var npc in _npcs)
        {
            if (!npc.RoutineEnabled || npc.Trip is not null || npc.TrainId.Length > 0 || !InRoutineReach(npc, aoiSq))
            {
                continue; // #3445/#3446: a passenger or a traveller follows its trip, not its day
            }

            if (_uptime < npc.TalkHoldUntil)
            {
                continue; // #2616: talking with a player — the routine waits (at most a minute per talk), the job too
            }

            bool forced = double.IsNegativeInfinity(npc.PhaseCheckedAt);
            if (forced || _uptime >= npc.PhaseCheckedAt + RoutineCheckInterval)
            {
                // Someone who has not looked around yet (generated station crew spawns empty-handed; a broken bed sends its
                // sleeper looking) waits for that look — a later tick of RunFurnitureSearches — before it settles into a
                // phase without its bed.
                bool awaitsLook = npc.BaseId == 0 && npc.FurnitureGen == 0 && (npc.Bed is null || npc.Seat is null);
                if (!awaitsLook)
                {
                    var phase = RoutinePhaseFor(npc);
                    npc.PhaseCheckedAt = _uptime;
                    if (forced || phase != npc.Phase || BenchWeatherTurned(npc, phase))
                    {
                        ApplyRoutinePhase(npc, phase);
                    }
                    else if ((phase != NpcPhase.Sick || !_sickDaySystem.LookAfter(npc)) && npc.SeatWait && npc.Pose == 0 && npc.Goal is null)
                    {
                        TakeFurnitureNowFree(npc, phase);
                    }
                }
            }

            TickNpcJob(npc, dt, _routineTargets); // #1868
        }
    }

    /// <summary>An NPC that rests beside its taken seat (#2122) or, at night or ill, beside its bed with a player in it (#4573):
    /// it sits or lies down once whoever was there got up.</summary>
    private void TakeFurnitureNowFree(ServerNpc npc, NpcPhase phase)
    {
        bool toBed = phase == NpcPhase.Night || (phase == NpcPhase.Sick && npc.SickSeat is null);
        if ((toBed ? npc.Bed : npc.SickSeat ?? npc.Seat) is not { } waitedFor
            || WrapDistSq(npc.Pos, new Vector3f(waitedFor.X + 0.5f, waitedFor.Y, waitedFor.Z + 0.5f)) > SeatWaitReach * SeatWaitReach)
        {
            return;
        }

        if (toBed)
        {
            LieDown(npc, waitedFor);
        }
        else
        {
            SitDown(npc, waitedFor);
        }

        if (npc.Pose != 0)
        {
            BroadcastNpcs();
        }
    }

    /// <summary>The phase an NPC should be in right now (see the class summary; the guard works the night). An attendee of
    /// a running village festival is at the festival (#2604) — when it ends, the next check brings the normal phase back.</summary>
    private NpcPhase RoutinePhaseFor(ServerNpc npc)
    {
        if (_festivalRuns.Count > 0 && FestivalPlaceOf(npc) is not null)
        {
            return NpcPhase.Festival;
        }

        double t = LocalDayFraction(npc.Pos);
        var (eveningStart, nightStart, nightEnd) = RoutineHoursOf(npc);
        if (_policeNightSystem.PhaseFor(npc, eveningStart, nightStart, nightEnd) is { } police)
        {
            return police; // #4741: the officer's nights on the round, and the repaired Guardian
        }

        bool night = t >= nightStart || t < nightEnd;
        bool evening = !night && t >= eveningStart;
        if (npc.Job == "guard")
        {
            return night || evening ? NpcPhase.Day : NpcPhase.Night; // "Day" = on duty, "Night" = asleep
        }

        if (evening && npc.Job == "innkeeper" && npc.BaseId == 0)
        {
            return NpcPhase.Day; // the lively places: the village keeper serves while the guests sit, and goes to bed with them
        }

        if (npc.Job == NightWatchJob)
        {
            // The night watch: on its round from the evening through the night ("Day" = on duty), asleep until noon,
            // off duty and resting in the afternoon.
            return night || evening ? NpcPhase.Day : t < NightWatchSleepsUntil ? NpcPhase.Night : NpcPhase.Evening;
        }

        return night ? NpcPhase.Night : _sickDaySystem.IsIllToday(npc) ? NpcPhase.Sick : evening ? NpcPhase.Evening : NpcPhase.Day;
    }

    /// <summary>The lively places: a villager's and a station crew member's evening begins earlier than a base resident's
    /// and not for everybody at once, and the night comes later — so a place sits together for a good while, the streets
    /// empty one by one, and the morning starts one by one too.</summary>
    private const double PlaceEveningFrom = 0.62;
    private const double PlaceEveningSpread = 0.04;
    private const double PlaceNightFrom = 0.80;
    private const double PlaceNightSpread = 0.06;
    private const double PlaceMorningFrom = 0.20;

    /// <summary>A child's evening and night begin earlier than a grown-up's.</summary>
    private const double ChildEveningFrom = 0.57;
    private const double ChildNightFrom = 0.71;
    private const double PlaceMorningSpread = 0.04;

    /// <summary>When an NPC's evening and night begin and its night ends (local day fractions): a villager's and a station
    /// crew member's own hours (a stable draw per person inside the place's spread), everybody else's the common ones.</summary>
    private static (double EveningStart, double NightStart, double NightEnd) RoutineHoursOf(ServerNpc npc)
    {
        if (npc.BaseId != 0 || (npc.Settlement.Length == 0 && !npc.CabinBed))
        {
            return (RoutineEveningStart, RoutineNightStart, RoutineNightEnd);
        }

        if (npc.IsChild)
        {
            // A child is home before everybody else, in bed earlier and up a little later.
            return (ChildEveningFrom + (StableUnit("routine:evening", npc.Id) * 0.02),
                ChildNightFrom + (StableUnit("routine:night", npc.Id) * 0.03),
                PlaceMorningFrom + PlaceMorningSpread + (StableUnit("routine:morning", npc.Id) * 0.02));
        }

        return (PlaceEveningFrom + (StableUnit("routine:evening", npc.Id) * PlaceEveningSpread),
            PlaceNightFrom + (StableUnit("routine:night", npc.Id) * PlaceNightSpread),
            PlaceMorningFrom + (StableUnit("routine:morning", npc.Id) * PlaceMorningSpread));
    }

    /// <summary>The lively places: whether the weather changed under somebody whose evening seat is a plaza bench — rain
    /// began while it sits there, or stopped while it waits at home. The evening is then thought over once (the bench's
    /// case of <see cref="ApplyRoutinePhase"/> reads the same weather).</summary>
    private bool BenchWeatherTurned(ServerNpc npc, NpcPhase phase)
        => phase == NpcPhase.Evening && npc.BenchSeat && npc.Seat is { } bench && BenchIsWet(bench) != npc.BenchWet;

    /// <summary>The weather at a plaza bench (at the bench, not at whoever asks: one answer for the walk there and back).</summary>
    private bool BenchIsWet(Vector3i bench) => ErrandWeatherIsBad(new Vector3f(bench.X + 0.5f, bench.Y, bench.Z + 0.5f));

    /// <summary>Starts a phase: stands up if needed and walks the NPC to where the phase wants it.</summary>
    private void ApplyRoutinePhase(ServerNpc npc, NpcPhase phase)
    {
        npc.Phase = phase;
        StandUp(npc);
        ClearErrand(npc); // the lively places: an errand ends with the phase it belongs to
        EndNightWatchShift(npc);
        npc.SeatWait = false;
        npc.SickSeat = null;
        npc.SiteUntil = 0;
        npc.BenchWet = npc.BenchSeat && npc.Seat is { } plazaBench && BenchIsWet(plazaBench);
        if (npc.BaseId == 0)
        {
            npc.SiteCursor = 0; // a village gardener's round starts at the greenhouse it walks to now
        }
        switch (phase)
        {
            case NpcPhase.Night when npc.Bed is { } bed && BedStillThere(bed):
                npc.ActivityKey = string.Empty;
                GoTo(npc, BedApproach(npc, bed), NpcArrival.LieInBed, RestLeash);
                break;
            case NpcPhase.Night:
                npc.ActivityKey = "npc.activity.resting";
                GoTo(npc, npc.Rest, NpcArrival.None, RestLeash);
                break;
            case NpcPhase.Evening when npc.Seat is { } seat && SeatStillThere(seat)
                                       && !(npc.BenchSeat && npc.BenchWet): // nobody sits on the plaza in the rain
                npc.ActivityKey = string.Empty;
                GoTo(npc, SeatApproach(npc, seat), NpcArrival.SitOnSeat, RestLeash);
                break;
            case NpcPhase.Evening:
                npc.ActivityKey = "npc.activity.resting";
                GoTo(npc, npc.Rest, NpcArrival.None, npc.BaseId > 0 ? ResidentLeash : NpcWanderLeash);
                break;
            case NpcPhase.Festival when FestivalPlaceOf(npc) is { } festival:
                // #2604: into the festival ring (MoveNpcs turns the attendee to the square once it stands there).
                npc.ActivityKey = FestivalActivityKey;
                GoTo(npc, festival.Spot, NpcArrival.None, RestLeash);
                break;
            case NpcPhase.Sick:
                _sickDaySystem.Begin(npc);
                break;
            case NpcPhase.NightRound:
                npc.ActivityKey = NightWatchActivityKey; // #4741: TickNightWatch leads it from stop to stop
                npc.Arrival = NpcArrival.None; // still on the way to a chair or a bed: it does not sit or lie down there now
                break;
            default:
                npc.ActivityKey = JobActivityKey(npc.Job);
                float leash = IsRepairedGuardian(npc) ? RepairedGuardianLeash
                    : npc.Job is "vendor" or "quartermaster" or "craftsman" or "innkeeper" || IsStandingProfession(npc.Job) ? WorkLeash
                    : npc.BaseId > 0 ? ResidentLeash : NpcWanderLeash;
                GoTo(npc, npc.HasWork ? npc.Work : npc.Rest, NpcArrival.None, leash);
                break;
        }

        BroadcastNpcs();
    }

    /// <summary>Walks to a spot, or — already there — just settles in (lies down / sits down / idles with the leash).</summary>
    private void GoTo(ServerNpc npc, Vector3f spot, NpcArrival arrival, float leash)
    {
        if (WrapDistSq(npc.Pos, spot) <= 0.5 * 0.5 && System.Math.Abs(npc.Pos.Y - spot.Y) < 1f)
        {
            npc.Goal = spot;
            npc.Arrival = arrival;
            npc.GoalLeash = leash;
            ArriveAtGoal(npc);
            return;
        }

        SetNpcGoal(npc, spot, arrival, leash);
    }

    /// <summary>The nameplate activity of someone at work (#1868).</summary>
    private static string JobActivityKey(string job) => job switch
    {
        "vendor" => "npc.activity.trading",
        "quartermaster" => "npc.activity.working",
        "craftsman" => "npc.activity.working",
        "innkeeper" => "npc.activity.working", // #1887: the tavern's keeper behind the counter
        "gardener" => "npc.activity.tending",
        BaseLumberjackJob => "npc.activity.chopping", // #3038
        "guard" => "npc.activity.patrolling",
        NightWatchJob => NightWatchActivityKey,
        RepairedGuardian.Job => "npc.activity.working", // #4741: beside the police station's counter
        _ => NpcProfessions.ByJob(job)?.ActivityKey ?? CityPosts.ByJob(job)?.ActivityKey ?? string.Empty,
    };

    /// <summary>Gets up from a chair or out of bed: back onto the spot it came from.</summary>
    private void StandUp(ServerNpc npc)
    {
        if (npc.Pose == 0)
        {
            return;
        }

        npc.Pose = 0;
        npc.Turn.SeatFacing = null;
        npc.Pos = npc.Home; // the approach spot beside the bed / chair (the goal it arrived at)
        npc.Loco.ModeTimer = 0f;
        if (npc.ActivityKey is "npc.activity.sleeping" or "npc.activity.resting")
        {
            npc.ActivityKey = string.Empty;
        }
    }

    /// <summary>Climbs into bed: the body lies along the bed, the head at the headboard (#1867). Facing points from the
    /// foot to the head, so the client lays the avatar out without knowing the bed's shape.</summary>
    private void LieDown(ServerNpc npc, Vector3i bed)
    {
        if (!BedStillThere(bed))
        {
            SetNpcBed(npc, null); // #2655: gone — bedless from now, and it looks for another at the next pass
            npc.FurnitureGen = 0;
            return;
        }

        int desc = _world.GetShape(bed);
        if (PlayerLiesIn(BedPlace.At(bed, desc)))
        {
            npc.SeatWait = true; // #4573: a player lies in it — rest beside the bed and look again at every routine check
            npc.ActivityKey = RestingKeyOf(npc);
            npc.Path = null;
            return;
        }

        npc.SeatWait = false;
        if (FurnitureShapes.IsBedHalf(ShapeCode.ShapeOf(desc)))
        {
            var place = BedPlace.At(bed, desc);
            npc.Pos = place.Middle;
            npc.Facing = place.HeadYaw;
        }
        else
        {
            npc.Pos = new Vector3f(bed.X + 0.5f, bed.Y, bed.Z + 0.5f); // a legacy one-cell bed
        }

        npc.FaceGoal = null; // #2666: lying down is a snap onto the bed, not a turn
        npc.Pose = 2;
        npc.ActivityKey = npc.Phase == NpcPhase.Sick ? SickDaySystem.ActivityKey : "npc.activity.sleeping";
        npc.Path = null;
    }

    /// <summary>Sits down on a chair or bench, facing away from its backrest (#1867). A seat somebody already sits on —
    /// a player or another NPC (#2122) — is not sat into: the NPC rests standing beside it and the routine check tries
    /// again while the phase lasts (<see cref="ServerNpc.SeatWait"/>).</summary>
    private void SitDown(ServerNpc npc, Vector3i seat)
    {
        if (!SeatStillThere(seat))
        {
            if (npc.SickSeat is not null)
            {
                return; // the next routine check sends it to bed (its evening seat is not the one that is gone)
            }

            SetNpcSeat(npc, null); // #2655: gone — it looks for another at the next pass
            npc.FurnitureGen = 0;
            npc.SeatWait = false;
            return;
        }

        if (SeatTaken(seat, exceptNpc: npc))
        {
            npc.SeatWait = true;
            npc.ActivityKey = RestingKeyOf(npc);
            npc.Path = null;
            return;
        }

        SitOnSeat(npc, seat);
    }

    /// <summary>The body onto a seat that stands and is free, facing away from its backrest.</summary>
    private void SitOnSeat(ServerNpc npc, Vector3i seat)
    {
        npc.SeatWait = false;
        var (bx, bz) = ShapeCode.YawDirection(ShapeCode.OrientationOf(_world.GetShape(seat)));
        npc.Pos = new Vector3f(seat.X + 0.5f, seat.Y, seat.Z + 0.5f);
        npc.Facing = (float)System.Math.Atan2(-bx, -bz);
        npc.Turn.SeatFacing = npc.Facing; // #4780: the body keeps it as long as somebody sits here
        npc.FaceGoal = null; // #2666: sitting down is a snap onto the seat, not a turn
        npc.Pose = 1;
        npc.ActivityKey = RestingKeyOf(npc);
        npc.Path = null;
    }

    private bool BedStillThere(Vector3i bed)
    {
        var id = _world.GetBlockIfLoaded(bed);
        return !id.IsAir && _content.BlockById(id)?.Key == BedBlock;
    }

    private bool SeatStillThere(Vector3i seat)
    {
        var id = _world.GetBlockIfLoaded(seat);
        return !id.IsAir && FurnitureShapes.IsSeat(ShapeCode.ShapeOf(_world.GetShape(seat)));
    }

    /// <summary>Where the NPC stands before climbing into its bed: its resting spot when that is beside the bed, else
    /// any free cell beside the head or foot.</summary>
    private Vector3f BedApproach(ServerNpc npc, Vector3i bed)
    {
        if (WrapDistSq(npc.Rest, new Vector3f(bed.X + 0.5f, bed.Y, bed.Z + 0.5f)) <= 2.3 * 2.3)
        {
            return npc.Rest;
        }

        return BedSideSpot(bed, new HashSet<Vector3i>()) ?? npc.Rest;
    }

    /// <summary>Where the NPC stands before sitting down: a free cell in front of the seat first, then one beside it
    /// (#1895: a chair pulled up to its table has the table in front — the furnisher turns every backrest away from
    /// it), then any cell around it.</summary>
    private Vector3f SeatApproach(ServerNpc npc, Vector3i seat)
    {
        var (bx, bz) = ShapeCode.YawDirection(ShapeCode.OrientationOf(_world.GetShape(seat)));
        foreach (var (dx, dz) in new[] { (-bx, -bz), (bz, -bx), (-bz, bx) })
        {
            if (StandableSpot(seat.X + dx, seat.Y, seat.Z + dz) is { } spot)
            {
                return spot;
            }
        }

        return SpotBeside(seat, new HashSet<Vector3i>()) ?? npc.Rest;
    }

    /// <summary>Test seam (#1867): an NPC's pose (0 stand, 1 sit, 2 lie), activity key and position.</summary>
    public (byte Pose, string Activity, Vector3f Pos, string Held) NpcRoutineForTest(int id)
        => _npcs.FirstOrDefault(n => n.Id == id) is { } n ? (n.Pose, n.ActivityKey, n.Pos, n.Held) : ((byte)0, string.Empty, default, string.Empty);
}

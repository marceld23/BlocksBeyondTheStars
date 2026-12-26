// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="SchoolDaySystem"/> asks of the server (ADR 0019).</summary>
internal interface ISchoolDayHost : IServerHost
{
    /// <summary>The people of the active world.</summary>
    List<GameServer.ServerNpc> Npcs { get; }

    /// <summary>Seconds of one day of the active world.</summary>
    double DayLength { get; }

    double LocalDayFraction(Vector3f pos);

    SettlementInstance? SettlementOfNpc(GameServer.ServerNpc npc);

    bool NpcInPlayerDialog(GameServer.ServerNpc npc);

    Vector3f? StandableSpot(int x, int y, int z);

    bool ErrandSpotTaken(GameServer.ServerNpc? npc, Vector3f spot);

    void SetNpcGoal(GameServer.ServerNpc npc, Vector3f goal, GameServer.NpcArrival arrival, float leashThere);

    /// <summary>Whether a chair or a bench stands in this cell.</summary>
    bool SeatStillThere(Vector3i seat);

    /// <summary>Whether somebody else — a player or another resident — sits there.</summary>
    bool SeatTakenByOthers(Vector3i seat, GameServer.ServerNpc npc);

    void SitOnSeat(GameServer.ServerNpc npc, Vector3i seat);

    void StandUp(GameServer.ServerNpc npc);

    void BroadcastNpcs();
}

/// <summary>A settlement's school as the children need it: the cells behind the chairs and the spots of the yard.</summary>
internal sealed class SchoolPlaces
{
    /// <summary>The cells behind the chairs (feet), front row first — one child each.</summary>
    public List<Vector3i> Pupils { get; } = new();

    /// <summary>The spots of the schoolyard (feet).</summary>
    public List<Vector3i> Yard { get; } = new();
}

/// <summary>One child's school day (<see cref="GameServer.ServerNpc.School"/>, runtime only).</summary>
internal sealed class SchoolChild
{
    /// <summary>The cell behind the child's chair while school has the child (on the way or in class), else null.</summary>
    public Vector3i? Place;

    /// <summary>Whether it has arrived in class.</summary>
    public bool InClass;

    /// <summary>The chair it sits on, or null while it stands behind it.</summary>
    public Vector3i? Seat;

    /// <summary>How often it did not get there this morning.</summary>
    public int Failed;

    /// <summary>Uptime before which it does not look at the clock (or at its chair) again.</summary>
    public double NextLookAt;

    /// <summary>School is out: the next run goes to the yard.</summary>
    public bool YardNext;

    /// <summary>How many answers about school it has given, and how many ordinary ones since the last.</summary>
    public int SchoolLines;
    public int OrdinaryLines;
}

/// <summary>
/// The school day (#4681, #4682; docs/developer/NPC_ROUTINES.md): in a settlement with a school its children go there in the
/// morning. The school is nothing but markers of its module — <see cref="SettlementPlanBaker.PupilMarker"/> behind every
/// chair, <see cref="SettlementPlanBaker.SchoolyardMarker"/> in the yard — so a settlement without them (every settlement of
/// an older world) has no school day and its children play as they always did.
/// <list type="bullet">
/// <item><b>Morning.</b> Class is from <see cref="ClassBegins"/> to <see cref="ClassEnds"/> of the settlement's own clock
/// (about eight to noon). A child sets out early enough for its way, one child per place, and sits down on the chair in front
/// of its place — or stands behind it while somebody else sits there. A child without a free place plays.</item>
/// <item><b>Rain does not matter</b> during school hours: the children stay in the classroom, and they walk there in it.</item>
/// <item><b>Noon.</b> The children get up and run out into the yard; in the afternoon its spots are more places to run to.
/// The evening is home as before.</item>
/// <item><b>Nobody gets stuck.</b> The way is the residents' ordinary route search. After two failed routes the child gives
/// up and plays; it tries again a little later, three times a morning at most. It is never set down at the school.</item>
/// </list>
/// The state is per child and not saved: who is at school follows from the clock.
/// </summary>
internal sealed class SchoolDaySystem
{
    /// <summary>The local day fractions between which there is class: eight o'clock and noon.</summary>
    internal const double ClassBegins = 1.0 / 3.0;
    internal const double ClassEnds = 0.5;

    /// <summary>The most children of a settlement with a school.</summary>
    internal const int SchoolChildCap = 6;

    /// <summary>How far from the school a child may live (the route search covers 64 blocks each way).</summary>
    internal const float SchoolReach = 56f;

    /// <summary>The local day fraction before which no child sets out: they have to get up first.</summary>
    private const double EarliestStart = 0.25;

    /// <summary>What a child covers of the straight line to the school in a second: a walk at about 0.88 blocks a second, and
    /// streets go round corners.</summary>
    private const double WalkPace = 0.62;

    /// <summary>The share of a day within which the children get up from their chairs, not all in one tick.</summary>
    private const double LeaveSpread = 0.008;

    /// <summary>Failed routes after which a child gives up (the unseen fallback would set it down at the third).</summary>
    private const int GiveUpAfter = 2;

    private const int TriesPerMorning = 3;
    private const double RetrySeconds = 12.0;
    private const double LookSeconds = 1.0;

    /// <summary>How far a child standing in class drifts from its place, and how near to it counts as being there.</summary>
    private const float ClassLeash = 0.3f;
    private const float ThereRange = 1.2f;

    /// <summary>A new way starts only while at most this many route searches wait (one runs per tick).</summary>
    private const int QueueSlack = 2;

    /// <summary>How often an afternoon run goes to the yard.</summary>
    private const double YardShare = 0.3;

    internal const string ToSchoolActivityKey = "npc.activity.to_school";
    internal const string InClassActivityKey = "npc.activity.in_class";

    /// <summary>How many answers about school there are per time of day (<c>npc.child.school.&lt;time&gt;.&lt;n&gt;</c>).</summary>
    internal const int LinesPerTime = 2;

    /// <summary>The times of day the answers about school know.</summary>
    internal static readonly IReadOnlyList<string> LineTimes = new[] { "morning", "afternoon", "evening" };

    /// <summary>How many ordinary answers come between two about school.</summary>
    private const int OrdinaryLinesBetween = 2;

    private readonly ISchoolDayHost _host;
    private readonly Random _rng = new(0x5C4001);

    public SchoolDaySystem(ISchoolDayHost host) => _host = host;

    /// <summary>The settlement's school (read from its markers once), or null: no pupil marker, no school.</summary>
    public static SchoolPlaces? SchoolOf(SettlementInstance settlement)
    {
        if (settlement.SchoolBuilt)
        {
            return settlement.School;
        }

        var school = new SchoolPlaces();
        foreach (var (type, pos) in settlement.Markers)
        {
            if (type == SettlementPlanBaker.PupilMarker)
            {
                school.Pupils.Add(pos.ToBlock());
            }
            else if (type == SettlementPlanBaker.SchoolyardMarker)
            {
                school.Yard.Add(pos.ToBlock());
            }
        }

        settlement.SchoolBuilt = true;
        settlement.School = school.Pupils.Count > 0 ? school : null;
        return settlement.School;
    }

    /// <summary>How many children a settlement has room for: up to six with a school, else the cap of its tier.</summary>
    public static int ChildCap(SettlementInstance settlement)
        => SchoolOf(settlement) is null ? GameServer.ChildCap(settlement.Tier) : SchoolChildCap;

    /// <summary>With a school the children live in the beds nearest to it (a way they can walk in a morning); without one the
    /// list is returned as it is.</summary>
    public List<Vector3i> BedsByTheSchool(SettlementInstance settlement, List<Vector3i> childBeds)
    {
        if (SchoolOf(settlement) is not { } school)
        {
            return childBeds;
        }

        var at = FeetOf(school.Pupils[0]);
        var sorted = new List<Vector3i>(childBeds);
        sorted.Sort((a, b) =>
        {
            int byWay = _host.WrapDistSq(FeetOf(a), at).CompareTo(_host.WrapDistSq(FeetOf(b), at));
            return byWay != 0 ? byWay : (a.X, a.Y, a.Z).CompareTo((b.X, b.Y, b.Z));
        });
        return sorted;
    }

    /// <summary>One tick of a child's day phase. True while school has the child — on the way or in class — so it does not
    /// play.</summary>
    public bool Tick(GameServer.ServerNpc npc)
    {
        var child = npc.School ??= new SchoolChild();
        if (child.Place is null)
        {
            if (_host.Uptime < child.NextLookAt)
            {
                return false;
            }

            child.NextLookAt = _host.Uptime + LookSeconds;
            return TrySetOut(npc, child);
        }

        var place = child.Place.Value;
        double t = _host.LocalDayFraction(FeetOf(place));
        if (t >= ClassEnds + (GameServer.StableUnit("school:leave", npc.Id) * LeaveSpread) || t < EarliestStart)
        {
            Leave(npc, child);
            return false;
        }

        if (child.InClass)
        {
            StayInClass(npc, child, place);
            return true;
        }

        return KeepGoing(npc, child, place);
    }

    /// <summary>Whether it is time to go, there is a school in reach and a free place in it: then the child is on its way.</summary>
    private bool TrySetOut(GameServer.ServerNpc npc, SchoolChild child)
    {
        if (_host.SettlementOfNpc(npc) is not { Ruined: false } settlement || SchoolOf(settlement) is not { } school)
        {
            return false;
        }

        var at = FeetOf(school.Pupils[0]);
        double t = _host.LocalDayFraction(at);
        double way = Math.Sqrt(_host.WrapDistSq(npc.Pos, at));
        if (t < EarliestStart || t >= ClassEnds)
        {
            child.Failed = 0; // a new morning, new tries
            return false;
        }

        if (child.Failed >= TriesPerMorning || way > SchoolReach || t < ClassBegins - (way / WalkPace / Math.Max(60.0, _host.DayLength))
            || npc.Pose != 0 || _host.Worlds.Active.NpcPathQueue.Count > QueueSlack
            || (npc.TalkWith is not null && _host.Uptime < npc.TalkUntil) || _host.Uptime < npc.AttendUntil || _host.NpcInPlayerDialog(npc))
        {
            return false;
        }

        if (FreePlace(npc, child, school) is not { } free)
        {
            return false;
        }

        child.Place = free.Cell;
        child.InClass = false;
        child.Seat = null;
        npc.Playing = false;
        npc.ActivityKey = ToSchoolActivityKey;
        _host.SetNpcGoal(npc, free.Spot, GameServer.NpcArrival.None, ClassLeash);
        _host.BroadcastNpcs();
        return true;
    }

    /// <summary>The first place no other child of the settlement has — after a failed try the list is begun one further on, so
    /// a single place that cannot be reached does not cost the child its morning.</summary>
    private (Vector3i Cell, Vector3f Spot)? FreePlace(GameServer.ServerNpc npc, SchoolChild child, SchoolPlaces school)
    {
        for (int i = 0; i < school.Pupils.Count; i++)
        {
            var cell = school.Pupils[(i + child.Failed) % school.Pupils.Count];
            if (!HasPupil(npc, cell) && _host.StandableSpot(cell.X, cell.Y, cell.Z) is { } spot)
            {
                return (cell, spot);
            }
        }

        return null;
    }

    private bool HasPupil(GameServer.ServerNpc npc, Vector3i cell)
    {
        foreach (var other in _host.Npcs)
        {
            if (other.School?.Place is { } theirs && theirs.Equals(cell) && !ReferenceEquals(other, npc))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A child on its way: it arrives, or gives up when there is no way.</summary>
    private bool KeepGoing(GameServer.ServerNpc npc, SchoolChild child, Vector3i place)
    {
        if (npc.Goal is null && _host.WrapDistSq(npc.Pos, FeetOf(place)) <= ThereRange * ThereRange && Math.Abs(npc.Pos.Y - place.Y) < 1.5f)
        {
            child.InClass = true;
            child.NextLookAt = 0;
            npc.ActivityKey = InClassActivityKey;
            StayInClass(npc, child, place);
            _host.BroadcastNpcs();
            return true;
        }

        if (npc.Goal is not null && npc.PathFailures < GiveUpAfter)
        {
            return true;
        }

        // No way there (or something took it off its way): back to playing, from where it stands.
        child.Failed++;
        Forget(npc, child);
        child.NextLookAt = _host.Uptime + RetrySeconds;
        StopHere(npc);
        _host.BroadcastNpcs();
        return false;
    }

    /// <summary>In class: on the chair, or behind it while there is none or somebody else has it.</summary>
    private void StayInClass(GameServer.ServerNpc npc, SchoolChild child, Vector3i place)
    {
        if (_host.Uptime < child.NextLookAt)
        {
            return;
        }

        child.NextLookAt = _host.Uptime + LookSeconds;
        if (child.Seat is { } mine)
        {
            if (npc.Pose == 1 && _host.SeatStillThere(mine))
            {
                return;
            }

            child.Seat = null; // the chair is gone
            _host.StandUp(npc);
            npc.ActivityKey = InClassActivityKey;
            _host.BroadcastNpcs();
        }

        foreach (var (dx, dz) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var seat = new Vector3i(place.X + dx, place.Y, place.Z + dz);
            if (_host.SeatStillThere(seat) && !_host.SeatTakenByOthers(seat, npc))
            {
                _host.SitOnSeat(npc, seat);
                child.Seat = seat;
                npc.ActivityKey = InClassActivityKey;
                _host.BroadcastNpcs();
                return;
            }
        }
    }

    /// <summary>Ends a child's way to school where it stands.</summary>
    private static void StopHere(GameServer.ServerNpc npc)
    {
        npc.Goal = null;
        npc.Path = null;
        npc.PathFailures = 0;
        npc.Home = npc.Pos;
    }

    /// <summary>School is out: up from the chair and out into the yard. A child still on its way turns round here — its goal
    /// must not stay in the classroom, or the unseen fallback could set it down there.</summary>
    private void Leave(GameServer.ServerNpc npc, SchoolChild child)
    {
        if (!child.InClass)
        {
            StopHere(npc);
        }

        _host.StandUp(npc);
        Forget(npc, child);
        child.YardNext = true;
        npc.PlayNextAt = _host.Uptime + 0.5 + (GameServer.StableUnit("school:out", npc.Id) * 3.0);
        _host.BroadcastNpcs();
    }

    /// <summary>School lets go of a child: its place is free, its nameplate is its own again (the caller moves it).</summary>
    private static void Forget(GameServer.ServerNpc npc, SchoolChild child)
    {
        child.Place = null;
        child.Seat = null;
        child.InClass = false;
        if (npc.ActivityKey is ToSchoolActivityKey or InClassActivityKey)
        {
            npc.ActivityKey = string.Empty;
        }
    }

    /// <summary>The routine turned to another phase (the evening, a festival): school lets go of the child.</summary>
    public static void Drop(GameServer.ServerNpc npc)
    {
        if (npc.School is { } child)
        {
            Forget(npc, child);
            child.YardNext = false;
        }
    }

    /// <summary>A free spot of the schoolyard for a child's next run, or null: always on the first run after school, now and
    /// then later.</summary>
    public Vector3f? YardSpot(GameServer.ServerNpc npc, SettlementInstance settlement, Vector3f home)
    {
        if (SchoolOf(settlement) is not { Yard.Count: > 0 } school)
        {
            return null;
        }

        bool first = npc.School is { YardNext: true };
        if (!first && _rng.NextDouble() >= YardShare)
        {
            return null;
        }

        if (first)
        {
            npc.School!.YardNext = false;
        }

        int start = _rng.Next(school.Yard.Count);
        for (int i = 0; i < school.Yard.Count; i++)
        {
            var cell = school.Yard[(start + i) % school.Yard.Count];
            if (_host.StandableSpot(cell.X, cell.Y, cell.Z) is { } spot && _host.WrapDistSq(spot, home) <= SchoolReach * SchoolReach
                && _host.WrapDistSq(spot, npc.Pos) is >= 2.0 * 2.0 and <= SchoolReach * SchoolReach && !_host.ErrandSpotTaken(npc, spot))
            {
                return spot;
            }
        }

        return null;
    }

    /// <summary>The locale key of a child's next answer when it is one about school — in a settlement with a school one after
    /// every two ordinary ones, by the time of day — else null. The morning ones are said in class only: a child that plays in
    /// the morning (no free place, no way, too early) goes on with its ordinary answers.</summary>
    public string? NextSchoolLineKey(GameServer.ServerNpc npc)
    {
        if (_host.SettlementOfNpc(npc) is not { } settlement || SchoolOf(settlement) is null)
        {
            return null;
        }

        var child = npc.School ??= new SchoolChild();
        double t = _host.LocalDayFraction(npc.Pos);
        if (child.OrdinaryLines < OrdinaryLinesBetween || (t < ClassEnds && !child.InClass))
        {
            child.OrdinaryLines++;
            return null;
        }

        child.OrdinaryLines = 0;
        string time = t < ClassEnds ? LineTimes[0] : npc.Phase == GameServer.NpcPhase.Day ? LineTimes[1] : LineTimes[2];
        int line = (child.SchoolLines++ % LinesPerTime) + 1;
        return "npc.child.school." + time + "." + line.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Vector3f FeetOf(Vector3i cell) => new(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
}

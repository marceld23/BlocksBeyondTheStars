// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="SickDaySystem"/> asks of the server (ADR 0019).</summary>
internal interface ISickDayHost : IServerHost
{
    /// <summary>The people of the active world.</summary>
    List<GameServer.ServerNpc> Npcs { get; }

    long WorldSeed { get; }

    /// <summary>The shared clock in seconds plus the nights slept through on this world (#4848); it never jumps back.</summary>
    double CalendarSeconds { get; }

    /// <summary>Seconds of one day of the active world.</summary>
    double DayLength { get; }

    double LocalDayFraction(Vector3f pos);

    bool BedStillThere(Vector3i bed);

    /// <summary>Whether a chair or a bench stands in this cell of the world.</summary>
    bool SeatStillThere(Vector3i seat);

    /// <summary>Whether the chunk of this cell is loaded: in one that is not, a chair and a bed read as gone.</summary>
    bool CellLoaded(Vector3i cell);

    /// <summary>Whether the room around a bed is loaded, so that its chairs and walls can be read.</summary>
    bool RoomLoaded(Vector3i bed);

    /// <summary>Whether another resident has this seat as its evening seat.</summary>
    bool SeatClaimedByOthers(Vector3i seat, GameServer.ServerNpc npc);

    bool InSameClosedRoom(Vector3f a, Vector3f b);

    /// <summary>Walks somebody to a seat to sit down — or, already there, just sits down.</summary>
    void GoToSeat(GameServer.ServerNpc npc, Vector3i seat);

    /// <summary>Walks somebody to its bed to lie down — or, already there, just lies down.</summary>
    void GoToBed(GameServer.ServerNpc npc, Vector3i bed);

    /// <summary>Walks somebody to the spot it rests at, to stand there.</summary>
    void GoToRest(GameServer.ServerNpc npc);

    void StandUp(GameServer.ServerNpc npc);

    void BroadcastNpcs();
}

/// <summary>
/// Sick days (docs/developer/NPC_ROUTINES.md): now and then one of a settlement's plain residents or children has a harmless
/// cold for one day and spends it at home, on a chair in its own room or in its bed. Nothing follows from it: nobody catches
/// it, there is no medicine and nothing to do for the player.
/// <list type="bullet">
/// <item><b>Who.</b> A child or a villager without a post, with a bed of its own. Somebody with a job, a story face, a guest,
/// a base resident, a station's crew and an android are never ill.</item>
/// <item><b>When.</b> One draw per person and local day, worked out from the world's seed and the clocks — nothing is saved, and
/// it changes only at local midnight, while everybody sleeps.</item>
/// <item><b>Where.</b> The routine's phase <see cref="GameServer.NpcPhase.Sick"/> lasts from the morning to bedtime. A chair must
/// stand in the world, in the bed's own closed room, and be nobody else's; without one it is the bed, and a chair that goes away
/// sends the person to bed for the rest of the day. The routine reaches further than the loaded chunks: until the room is
/// loaded the person waits at its resting spot.</item>
/// </list>
/// </summary>
internal sealed class SickDaySystem
{
    /// <summary>How far from the bed a chair is looked for.</summary>
    private const int ChairReach = 6;

    internal const string ActivityKey = "npc.activity.sick";

    /// <summary>How many lines an ill person has (<c>npc.sick.&lt;n&gt;</c>), for grown-ups and children alike.</summary>
    internal const int Lines = 3;

    private readonly ISickDayHost _host;

    public SickDaySystem(ISickDayHost host) => _host = host;

    /// <summary>The share of the people who may be ill that are ill on a day. Tests set 0 or 1.</summary>
    internal double Share { get; set; } = 1.0 / 12.0;

    /// <summary>The share of the sick days that are spent on a chair — where one stands in the room — and not in bed.</summary>
    internal double ChairShare { get; set; } = 0.5;

    /// <summary>Whether this is somebody who can be ill at all.</summary>
    internal static bool MayFallIll(GameServer.ServerNpc npc)
        => npc.Bed is not null && !npc.IsRobot && (npc.IsChild || GameServer.GoesOnErrands(npc));

    /// <summary>Whether this person is ill on the local day it is now (at night: on the day the clock already counts).</summary>
    public bool IsIllToday(GameServer.ServerNpc npc) => MayFallIll(npc) && Draw("sick", npc) < Share;

    /// <summary>A draw per person and day. Through <see cref="StableHashing"/>: neighbouring ids need unrelated numbers, or a whole
    /// place would fall ill together.</summary>
    private double Draw(string purpose, GameServer.ServerNpc npc)
        => StableHashing.Unit(FormattableString.Invariant($"{purpose}:{_host.World.LocationId}:{LocalDay(npc)}:{npc.Id}"), _host.WorldSeed);

    /// <summary>The number of the local day at the person's bed. That clock counted in days of this world runs level with the
    /// local hour, so their difference stands still all day and steps by one at local midnight.</summary>
    internal long LocalDay(GameServer.ServerNpc npc)
        => (long)Math.Floor((_host.CalendarSeconds / Math.Max(60.0, _host.DayLength)) - _host.LocalDayFraction(FeetOf(npc.Bed!.Value)));

    /// <summary>The sick day begins (or goes on after a festival): to a chair in the own room, or to bed.</summary>
    public void Begin(GameServer.ServerNpc npc)
    {
        npc.ActivityKey = ActivityKey;
        npc.SickSeat = null;
        bool wantsChair = WantsChair(npc);
        if (wantsChair && !_host.RoomLoaded(npc.Bed!.Value))
        {
            _host.GoToRest(npc); // no telling yet whether a chair stands there: LookAfter begins again once the room is loaded
            return;
        }

        npc.SickSeat = wantsChair ? ChairInTheRoom(npc) : null;
        if (npc.SickSeat is { } chair)
        {
            _host.GoToSeat(npc, chair);
        }
        else
        {
            GoToBed(npc);
        }
    }

    /// <summary>The look of every routine check while somebody is ill: a chair that is gone means bed for the rest of the day, and
    /// somebody left standing, because its room was not loaded, gets its place now. True when the person was sent somewhere.</summary>
    public bool LookAfter(GameServer.ServerNpc npc)
    {
        if (npc.SickSeat is { } chair && _host.CellLoaded(chair) && !_host.SeatStillThere(chair))
        {
            npc.SickSeat = null;
            npc.SeatWait = false;
            _host.StandUp(npc);
            GoToBed(npc);
        }
        else if (npc.Pose == 0 && npc.Goal is null && !npc.SeatWait && npc.Bed is { } bed && _host.BedStillThere(bed)
                 && (!WantsChair(npc) || _host.RoomLoaded(bed)))
        {
            Begin(npc);
        }
        else
        {
            return false;
        }

        _host.BroadcastNpcs();
        return true;
    }

    private bool WantsChair(GameServer.ServerNpc npc) => Draw("sicksit", npc) < ChairShare;

    private void GoToBed(GameServer.ServerNpc npc)
    {
        if (npc.Bed is { } bed && _host.BedStillThere(bed))
        {
            _host.GoToBed(npc, bed);
        }
        else
        {
            _host.GoToRest(npc);
        }
    }

    /// <summary>The nearest chair to the bed that stands in its closed room and is nobody else's, or null. Read from the world, not
    /// from the settlement's layout: a chair a player took away is no chair.</summary>
    private Vector3i? ChairInTheRoom(GameServer.ServerNpc npc)
    {
        var bed = npc.Bed!.Value;
        var chairs = new List<(int Distance, Vector3i Cell)>();
        for (int dx = -ChairReach; dx <= ChairReach; dx++)
        {
            for (int dz = -ChairReach; dz <= ChairReach; dz++)
            {
                var cell = new Vector3i(bed.X + dx, bed.Y, bed.Z + dz);
                if (_host.SeatStillThere(cell) && !_host.SeatClaimedByOthers(cell, npc) && !HasAnotherPatient(cell, npc))
                {
                    chairs.Add(((dx * dx) + (dz * dz), cell));
                }
            }
        }

        chairs.Sort((a, b) => (a.Distance, a.Cell.X, a.Cell.Z).CompareTo((b.Distance, b.Cell.X, b.Cell.Z)));
        foreach (var (_, cell) in chairs)
        {
            if (_host.InSameClosedRoom(FeetOf(bed), FeetOf(cell)))
            {
                return cell;
            }
        }

        return null;
    }

    private bool HasAnotherPatient(Vector3i chair, GameServer.ServerNpc npc)
    {
        foreach (var other in _host.Npcs)
        {
            if (!ReferenceEquals(other, npc) && other.SickSeat is { } theirs && _host.WrapDistSq(FeetOf(theirs), FeetOf(chair)) < 0.25)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The locale key of an ill person's next answer.</summary>
    public static string NextLineKey(GameServer.ServerNpc npc)
        => "npc.sick." + ((npc.SickLine++ % Lines) + 1).ToString(CultureInfo.InvariantCulture);

    private static Vector3f FeetOf(Vector3i cell) => new(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
}

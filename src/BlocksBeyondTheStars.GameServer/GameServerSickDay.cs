// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The sick days of a settlement's people on the server: the explicit <see cref="ISickDayHost"/> implementation of
/// <see cref="SickDaySystem"/> (ADR 0019), what an ill person says, and the test seams. The routine
/// (GameServerNpcRoutine.cs) asks the system for the phase and lets it place the person.
/// </summary>
public sealed partial class GameServer : ISickDayHost
{
    // ISickDayHost: each member delegates to the server's own member (never to the interface member, which would recurse).
    List<ServerNpc> ISickDayHost.Npcs => _npcs;

    long ISickDayHost.WorldSeed => _meta.Seed;

    double ISickDayHost.SystemSeconds => _systemTimeDays * SystemDaySeconds;

    double ISickDayHost.DayLength => _dayLength;

    double ISickDayHost.LocalDayFraction(Vector3f pos) => LocalDayFraction(pos);

    bool ISickDayHost.BedStillThere(Vector3i bed) => BedStillThere(bed);

    bool ISickDayHost.SeatStillThere(Vector3i seat) => SeatStillThere(seat);

    bool ISickDayHost.CellLoaded(Vector3i cell) => _world.IsChunkLoaded(WorldConstants.WorldToChunk(cell));

    // One chunk to every side: a room that ends behind an unloaded one would read as open air.
    bool ISickDayHost.RoomLoaded(Vector3i bed) => RailAreaLoaded(bed, WorldConstants.ChunkSize, up: 4, down: 1);

    bool ISickDayHost.SeatClaimedByOthers(Vector3i seat, ServerNpc npc) => SeatClaimed(seat, npc);

    bool ISickDayHost.InSameClosedRoom(Vector3f a, Vector3f b) => InSameClosedRoom(a, b);

    void ISickDayHost.GoToSeat(ServerNpc npc, Vector3i seat) => GoTo(npc, SeatApproach(npc, seat), NpcArrival.SitOnSeat, RestLeash);

    void ISickDayHost.GoToBed(ServerNpc npc, Vector3i bed) => GoTo(npc, BedApproach(npc, bed), NpcArrival.LieInBed, RestLeash);

    void ISickDayHost.GoToRest(ServerNpc npc) => GoTo(npc, npc.Rest, NpcArrival.None, RestLeash);

    void ISickDayHost.StandUp(ServerNpc npc) => StandUp(npc);

    void ISickDayHost.BroadcastNpcs() => BroadcastNpcs();

    /// <summary>What the nameplate says of somebody who sits or waits for its place: ill all day long, else resting.</summary>
    private static string RestingKeyOf(ServerNpc npc) => npc.Phase == NpcPhase.Sick ? SickDaySystem.ActivityKey : "npc.activity.resting";

    /// <summary>A player spoke to a grown-up who is ill: one of the written lines in turn — no dialogue, no wish, no AI. (A child
    /// says its line the way it says all of them, <see cref="SayChildLine"/>.)</summary>
    private void SaySickLine(PlayerSession session, ServerNpc npc)
    {
        Send(session, new NpcGreeting
        {
            NpcId = npc.Id,
            Name = npc.Name,
            Role = npc.Role,
            Text = Localize(session.Locale, SickDaySystem.NextLineKey(npc)),
            GreetingId = NextGreetingId(),
        });
        npc.AttendUntil = _uptime + PassingAttendSeconds;
        npc.AttendPos = session.State.Position;
    }

    /// <summary>Test seam: the share of the people who may be ill that are ill on a day (0 = nobody, 1 = everybody), and the share
    /// of the sick days spent on a chair.</summary>
    internal void SetSickShareForTest(double share, double chairShare = 0.5) => (_sickDaySystem.Share, _sickDaySystem.ChairShare) = (share, chairShare);

    /// <summary>Test seam: whether somebody is ill today, whether it is having its sick day right now, and its chair for it.</summary>
    internal (bool IllToday, bool SickPhase, Vector3i? Chair) SickForTest(int npcId)
        => _npcs.FirstOrDefault(n => n.Id == npcId) is { } n ? (_sickDaySystem.IsIllToday(n), n.Phase == NpcPhase.Sick, n.SickSeat) : (false, false, null);

    /// <summary>Test seam: gives somebody a bed, as the spawner does.</summary>
    internal void GiveBedForTest(int npcId, Vector3i bed) => SetNpcBed(_npcs.First(n => n.Id == npcId), bed);
}

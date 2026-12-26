// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The school day of a settlement's children (#4681, #4682) on the server: the explicit <see cref="ISchoolDayHost"/>
/// implementation of <see cref="SchoolDaySystem"/> (ADR 0019) and its test seams. GameServerChildren.cs asks the system before
/// a child plays; <c>ClearErrand</c> lets go of the child when its day phase ends.
/// </summary>
public sealed partial class GameServer : ISchoolDayHost
{
    // ISchoolDayHost: each member delegates to the server's own member of the same name (never to the interface member,
    // which would recurse).
    List<ServerNpc> ISchoolDayHost.Npcs => _npcs;

    double ISchoolDayHost.DayLength => _dayLength;

    double ISchoolDayHost.LocalDayFraction(Vector3f pos) => LocalDayFraction(pos);

    SettlementInstance? ISchoolDayHost.SettlementOfNpc(ServerNpc npc) => SettlementOfNpc(npc);

    bool ISchoolDayHost.NpcInPlayerDialog(ServerNpc npc) => NpcInPlayerDialog(npc);

    Vector3f? ISchoolDayHost.StandableSpot(int x, int y, int z) => StandableSpot(x, y, z);

    bool ISchoolDayHost.ErrandSpotTaken(ServerNpc? npc, Vector3f spot) => ErrandSpotTaken(npc, spot);

    void ISchoolDayHost.SetNpcGoal(ServerNpc npc, Vector3f goal, NpcArrival arrival, float leashThere) => SetNpcGoal(npc, goal, arrival, leashThere);

    bool ISchoolDayHost.SeatStillThere(Vector3i seat) => SeatStillThere(seat);

    bool ISchoolDayHost.SeatTakenByOthers(Vector3i seat, ServerNpc npc) => SeatTaken(seat, exceptNpc: npc);

    void ISchoolDayHost.SitOnSeat(ServerNpc npc, Vector3i seat) => SitOnSeat(npc, seat);

    void ISchoolDayHost.StandUp(ServerNpc npc) => StandUp(npc);

    void ISchoolDayHost.BroadcastNpcs() => BroadcastNpcs();

    /// <summary>Test seam: a child's school day — whether school has it, whether it is in class, its place, its chair and its
    /// failed tries of this morning.</summary>
    internal (bool HasPlace, bool InClass, Vector3i? Place, Vector3i? Seat, int Failed) SchoolChildForTest(int npcId)
        => _npcs.FirstOrDefault(n => n.Id == npcId)?.School is { } s ? (s.Place.HasValue, s.InClass, s.Place, s.Seat, s.Failed) : (false, false, null, null, 0);

    /// <summary>Test seam: the most children the settlement of this name has room for, whatever its beds.</summary>
    internal int ChildCapForTest(string settlementName) => SchoolDaySystem.ChildCap(_settlements.First(s => s.Name == settlementName));
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The police at night on the server (#4741): the explicit <see cref="IPoliceNightHost"/> implementation of
/// <see cref="PoliceNightSystem"/> (ADR 0019), the repaired Guardian's place and words, and which stops of a round lie clear
/// of the doors. The Guardian is one of the settlement's people, never a combat entity: nothing can aim at it, no codex and
/// no kill counts it, and it has role <c>guardian</c> like the machines of the G.D.S., so festivals, chats and startles leave
/// it out.
/// </summary>
public sealed partial class GameServer : IPoliceNightHost
{
    /// <summary>The first id of the repaired Guardians: out of the row of the people's ids, on which stable draws (faces,
    /// hours, sick days) are built.</summary>
    private const int RepairedGuardianFirstId = 1_000_000;

    /// <summary>How close to the counter a player with a caught robber keeps the officer there.</summary>
    private const float ReportWaitRange = 12f;

    /// <summary>How far a repaired Guardian strays from its place beside the counter.</summary>
    private const float RepairedGuardianLeash = 0.3f;

    /// <summary>How far a stop keeps off a door, across the wall and past its jambs: more than a watch strolls while it
    /// waits there.</summary>
    private const float RoundDoorAcross = 3f;
    private const float RoundDoorAlong = 1.7f;

    long IPoliceNightHost.WorldSeed => _meta.Seed;

    double IPoliceNightHost.SystemSeconds => _systemTimeDays * SystemDaySeconds;

    double IPoliceNightHost.DayLength => _dayLength;

    double IPoliceNightHost.LocalDayFraction(Vector3f pos) => LocalDayFraction(pos);

    string? IPoliceNightHost.RoundPlace(ServerNpc npc)
        => SettlementOfNpc(npc) is { } s && PoliceWalksHere(s) ? SettlementPlaceKey(s) : null;

    bool IPoliceNightHost.ReportWaits(ServerNpc npc)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            if (!InSpace(s.State.PlayerId) && Math.Abs(s.State.Position.Y - npc.Work.Y) <= 3f
                && WrapDistSq(s.State.Position, npc.Work) <= ReportWaitRange * (double)ReportWaitRange
                && CaughtPoliceMission(s.State) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the police of a settlement walk the round: a station in a place with a night watch (Earth's big cities
    /// have none).</summary>
    private static bool PoliceWalksHere(SettlementInstance s) => !s.Ruined && NightWatchCount(s.Tier) > 0 && HasPoliceStation(s);

    /// <summary>Where on its round an officer or a repaired Guardian begins: one before the stop that is farthest from where
    /// everybody else of the place is on the round right now — the residents have been walking since the evening. A resident who
    /// has yet to set out counts with the first stop he will walk to.</summary>
    private int PoliceRoundStart(ServerNpc npc, List<Vector3f> round)
    {
        if (round.Count < 2)
        {
            return 0;
        }

        var taken = new List<int>();
        foreach (var other in _npcs)
        {
            if (ReferenceEquals(other, npc) || other.Settlement != npc.Settlement)
            {
                continue;
            }

            if (other.Patrol is { Count: > 0 } theirs && (other.Job == NightWatchJob || other.Phase == NpcPhase.NightRound))
            {
                taken.Add(NearestStop(round, theirs[other.PatrolIndex % theirs.Count]));
            }
            else if (other.Job == NightWatchJob)
            {
                taken.Add((NightWatchStart(other, round.Count) + 1) % round.Count);
            }
        }

        return (PoliceNightSystem.FarthestStart(taken, round.Count) + round.Count - 1) % round.Count;
    }

    /// <summary>The stop of a round nearest a spot: two rounds of one place may differ by a lantern or a door.</summary>
    private int NearestStop(List<Vector3f> round, Vector3f spot)
    {
        int best = 0;
        for (int i = 1; i < round.Count; i++)
        {
            best = WrapDistSq(round[i], spot) < WrapDistSq(round[best], spot) ? i : best;
        }

        return best;
    }

    // ---------------- the repaired Guardian ----------------

    /// <summary>Whether somebody is a repaired Guardian of a police station.</summary>
    private static bool IsRepairedGuardian(ServerNpc npc) => npc.Job == RepairedGuardian.Job;

    /// <summary>Puts the repaired Guardians into their stations, after everybody else and with a generator and ids of their
    /// own, so nobody else of the world changes. Derived again at every start: existing worlds have them too.</summary>
    private void SpawnRepairedGuardians()
    {
        int next = _nextNpcId;
        for (int i = 0; i < _settlements.Count; i++)
        {
            var s = _settlements[i];
            if (s.Ruined || !HasPoliceStation(s) || !_policeNightSystem.HasGuardian(SettlementPlaceKey(s))
                || GuardianSpot(s, s.Markers.First(m => m.Type == CityPosts.PoliceOfficer).Pos) is not { } spot)
            {
                continue;
            }

            var rng = new System.Random(unchecked((int)(_meta.Seed ^ WorldGenerator.StableHash("police_guardian:" + s.Name))));
            _nextNpcId = RepairedGuardianFirstId + i;
            _npcs.Add(DressRepairedGuardian(MakeNpc("guardian", "settlers", robotic: true, spot, rng), s.Name));
        }

        _nextNpcId = next;
    }

    private static ServerNpc DressRepairedGuardian(ServerNpc npc, string settlement)
    {
        npc.Settlement = settlement;
        npc.Job = RepairedGuardian.Job;
        npc.Look = RepairedGuardian.Look;
        npc.NameKey = RepairedGuardian.NameKey;
        npc.SkinRgb = npc.OutfitRgb = RepairedGuardian.Chassis;
        npc.LegsRgb = RepairedGuardian.Legs;
        npc.Size = 1f;
        npc.HasWork = true;
        npc.Work = npc.Home;
        npc.Leash = RepairedGuardianLeash;
        npc.FurnitureGen = long.MaxValue; // a machine looks for no bed and no chair
        npc.RoutineEnabled = true;
        return npc;
    }

    /// <summary>Where the machine stands by day: the free cell of the stamped building nearest the officer that can be walked
    /// to from there, on the same floor and out of every door's way; null when there is none.</summary>
    private static Vector3f? GuardianSpot(SettlementInstance s, Vector3f officer)
    {
        if (s.Layout is not { } layout)
        {
            return null;
        }

        int y = (int)Math.Floor(officer.Y) - s.GroundY;
        bool Free(int x, int z) => layout.InBounds(x, y - 1, z) && layout.InBounds(x, y + 1, z)
            && layout.Get(x, y, z) == 0 && layout.Get(x, y + 1, z) == 0 && layout.Get(x, y - 1, z) != 0;
        var from = (X: (int)Math.Floor(officer.X) - s.Min.X, Z: (int)Math.Floor(officer.Z) - s.Min.Z);
        var seen = new HashSet<(int X, int Z)> { from };
        var open = new Queue<(int X, int Z)>(seen);
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            foreach (var cell in new[] { (X: at.X - 1, at.Z), (X: at.X + 1, at.Z), (at.X, Z: at.Z + 1), (at.X, Z: at.Z - 1) })
            {
                if (Math.Abs(cell.X - from.X) + Math.Abs(cell.Z - from.Z) > 3 || !Free(cell.X, cell.Z) || !seen.Add(cell))
                {
                    continue;
                }

                if (!InALayoutDoorway(layout, cell.X, y, cell.Z))
                {
                    return new Vector3f(s.Min.X + cell.X + 0.5f, s.GroundY + y, s.Min.Z + cell.Z + 0.5f);
                }

                open.Enqueue(cell);
            }
        }

        return null;
    }

    /// <summary>Whether a cell of a stamped layout lies in a doorway or right before one.</summary>
    private static bool InALayoutDoorway(SettlementStructure layout, int x, int y, int z)
        => layout.Markers.Any(m => RoomFurnisher.IsDoorMarker(m.Type) && Math.Abs(m.LocalPos.Y - y) <= 1
            && Math.Abs(m.LocalPos.X - x) <= 1 && Math.Abs(m.LocalPos.Z - z) <= 1);

    /// <summary>A player spoke to a repaired Guardian: its next written line, with a nod — no dialogue, no memory, no AI. Where it
    /// walks no round it does not speak of one.</summary>
    private void SayRepairedGuardianLine(PlayerSession session, ServerNpc npc)
    {
        if (npc.GuardianLine == RepairedGuardian.RoundLine && ((IPoliceNightHost)this).RoundPlace(npc) is null)
        {
            npc.GuardianLine = (npc.GuardianLine + 1) % RepairedGuardian.Lines;
        }

        Send(session, new NpcGreeting
        {
            NpcId = npc.Id,
            Name = npc.Name,
            Role = npc.Role,
            Text = Localize(session.Locale, RepairedGuardian.LineKey(npc.GuardianLine)),
            GreetingId = NextGreetingId(),
            Gesture = NpcGestures.Nod,
        });
        npc.GuardianLine = (npc.GuardianLine + 1) % RepairedGuardian.Lines;
        npc.AttendUntil = npc.TalkHoldUntil = _uptime + PassingAttendSeconds; // it stops on its round for an answer
        npc.AttendPos = session.State.Position;
    }

    // ---------------- the stops of a round and the doors ----------------

    /// <summary>A stop of the night round that blocks nobody: the spot itself when it lies clear of every door, else the
    /// nearest clear one beside it that can be seen from there, else null — the round goes without it.</summary>
    private Vector3f? ClearRoundStop(Vector3f spot)
    {
        if (ClearOfDoorways(spot))
        {
            return spot;
        }

        int x = (int)Math.Floor(spot.X), y = (int)Math.Floor(spot.Y), z = (int)Math.Floor(spot.Z);
        Vector3f? best = null;
        double bestSq = RoundDoorAcross * (double)RoundDoorAcross; // nearer than a door's own zone is deep: never through the door
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                double d = (dx * dx) + (dz * dz);
                if (d < bestSq && StandableSpot(x + dx, y, z + dz) is { } beside && ClearOfDoorways(beside) && !PathBlockedByWorld(spot, beside))
                {
                    (best, bestSq) = (beside, d);
                }
            }
        }

        return best;
    }

    /// <summary>Whether somebody waiting at a spot stands in nobody's way: before no door — a settlement's or a player's — and
    /// not in a passage one block wide.</summary>
    private bool ClearOfDoorways(Vector3f spot)
    {
        foreach (var door in _doors)
        {
            double dx = Math.Abs(WorldConstants.WrapDeltaX((double)spot.X - door.Pos.X, _world.Circumference));
            double dz = Math.Abs(spot.Z - door.Pos.Z);
            double along = door.AxisX ? dx : dz, across = door.AxisX ? dz : dx;
            if (across < RoundDoorAcross && along < (door.Width * 0.5f) + RoundDoorAlong && Math.Abs(spot.Y - door.Pos.Y) < 3f)
            {
                return false;
            }
        }

        int x = (int)Math.Floor(spot.X), y = (int)Math.Floor(spot.Y), z = (int)Math.Floor(spot.Z);
        return !(NpcBodyBlockedAt(x - 1, y, z) && NpcBodyBlockedAt(x + 1, y, z)) && !(NpcBodyBlockedAt(x, y, z - 1) && NpcBodyBlockedAt(x, y, z + 1));
    }

    // ---------------- test seams ----------------

    /// <summary>Test seam: the share of the nights an officer walks and of the stations with a repaired Guardian.</summary>
    internal void SetPoliceNightForTest(double nightShare, double guardianShare)
        => (_policeNightSystem.NightShare, _policeNightSystem.GuardianShare) = (nightShare, guardianShare);

    /// <summary>Test seam: puts a repaired Guardian of a settlement on a spot.</summary>
    internal int AddRepairedGuardianForTest(string settlement, Vector3f pos)
    {
        var npc = DressRepairedGuardian(MakeNpc("guardian", "settlers", robotic: true, pos, new System.Random(1)), settlement);
        _npcs.Add(npc);
        return npc.Id;
    }

    /// <summary>Test seam: the repaired Guardians of the active world.</summary>
    internal IReadOnlyList<(int Id, string Settlement, Vector3f Spot)> RepairedGuardiansForTest
        => _npcs.Where(IsRepairedGuardian).Select(n => (n.Id, n.Settlement, n.Work)).ToList();

    /// <summary>Test seam: somebody's phase of the day by name, the round it walks and its present stop there.</summary>
    internal (string Phase, IReadOnlyList<Vector3f> Round, int Stop) NightRoundForTest(int npcId)
    {
        var npc = _npcs.First(n => n.Id == npcId);
        return (npc.Phase.ToString(), npc.Patrol?.ToList() ?? new List<Vector3f>(), npc.PatrolIndex);
    }

    /// <summary>Test seam: whether the officer walks in the night it is now at his counter.</summary>
    internal bool OfficerWalksTonightForTest(int npcId)
        => _npcs.Find(n => n.Id == npcId) is { } npc && ((IPoliceNightHost)this).RoundPlace(npc) is { } place
           && _policeNightSystem.WalksIn(place, _policeNightSystem.NightAt(npc.Work));
}

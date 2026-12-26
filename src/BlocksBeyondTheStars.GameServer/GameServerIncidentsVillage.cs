// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The random mini events at a village (#4152): <c>lost_young</c> (a lost young animal, #4163 — where: planet; in
/// <c>GameServerIncidentsVillage.LostYoung.cs</c>), <c>kite_tree</c> (a kite stuck in a tree, #4164 — this file) and
/// <c>starfall</c> (a night of shooting stars, #4165 — <c>GameServerIncidentsVillage.Starfall.cs</c>).
/// <para><b>kite_tree.</b> Near a village with a child at home, a kite hangs just above the top of a real tree 15–70 blocks
/// from the plaza (a small voxel object, never blocks). A player within <see cref="KitePickUpRange"/> of it — they climb,
/// build up or fly — takes it down and carries it; the marker moves to the child. The carrier within
/// <see cref="KiteHandOverRange"/> of the child (awake and at home): the child cheers, the carrier gets the present and the
/// knowledge, and standing with the village's quartermaster rises as for an accepted mission. The child is the village's
/// own NPC — the incident never removes it; while it sleeps or is away, the incident waits. A carrier who leaves the place
/// puts the kite back into the tree (nothing is lost).</para>
/// </summary>
public sealed partial class GameServer
{
    internal const string KiteStartLine = "incident.kite_tree.start";
    internal const string KiteGotLine = "incident.kite_tree.got";
    internal const string KiteDoneLine = "incident.kite_tree.done";
    internal const string KiteChildThanks = "incident.kite_tree.child_thanks";
    internal const string KiteMarker = "incident.kite_tree.marker";
    internal const string KiteChildMarker = "incident.kite_tree.marker_child";
    internal const string KiteChip = "incident.kite_tree.chip";
    internal const string KiteChildChip = "incident.kite_tree.chip_child";

    /// <summary>The world object's name (owner <c>npc:incident:&lt;id&gt;:kite</c>).</summary>
    internal const string KiteObjectName = "kite";

    /// <summary>Players this close to the lead hear an incident's opening line (the rest see the marker and the row).</summary>
    private const float IncidentVillageHearRange = 120f;

    private const float KiteVillageRange = 150f;
    private const int KiteTreeMinDist = 15, KiteTreeMaxDist = 70;
    private const int KiteTreeCandidates = 12;
    internal const float KitePickUpRange = 3.5f;
    internal const float KiteHandOverRange = 4f;
    private const float KiteThanksRange = 16f;
    private const float KiteMarkerSlack = 2f;

    /// <summary>A crown sits at most this many cells above the trunk's top log.</summary>
    private const int KiteCrownHeight = 8;

    /// <summary>The kite: a diamond of four coloured cells round a fifth and a tail cell off its foot (local cells, tinted
    /// plain concrete). Its bottom row — the tail — sits one cell above the tree top.</summary>
    private static readonly (Vector3i Cell, string BlockKey, int Tint)[] KiteCells =
    {
        (new Vector3i(2, 0, 0), "concrete", 0x43A047), // the tail
        (new Vector3i(1, 1, 0), "concrete", 0xE53935),
        (new Vector3i(0, 2, 0), "concrete", 0xFDD835),
        (new Vector3i(1, 2, 0), "concrete", 0xFB8C00),
        (new Vector3i(2, 2, 0), "concrete", 0x1E88E5),
        (new Vector3i(1, 3, 0), "concrete", 0xE53935),
    };

    private void RegisterVillageIncidents(Dictionary<string, IncidentHandler> table)
    {
        table["lost_young"] = new IncidentHandler(LostYoungStart) { Tick = LostYoungTick, End = LostYoungEnd };
        table["kite_tree"] = new IncidentHandler(KiteTreeStart) { Tick = KiteTreeTick };
        table["starfall"] = new IncidentHandler(StarfallStart) { Tick = StarfallTick, End = StarfallEnd };
    }

    // ---------------------------------------------------------------------------------------------
    // Shared by the village incidents.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The players at the incident's place within <paramref name="range"/> of a point, plus
    /// <paramref name="always"/> (when at the place) — who hears an opening line.</summary>
    private List<PlayerSession> IncidentPlayersNear(Incident inc, Vector3f at, float range, PlayerSession? always = null)
    {
        var list = new List<PlayerSession>();
        double r2 = (double)range * range;
        foreach (var s in IncidentPlayers(inc))
        {
            if (ReferenceEquals(s, always) || WrapDistSq(s.State.Position, at) <= r2)
            {
                list.Add(s);
            }
        }

        return list;
    }

    /// <summary>The nearest inhabited settlement whose plaza is within <paramref name="range"/> of a point and that passes
    /// <paramref name="fits"/>, or null.</summary>
    private SettlementInstance? IncidentVillageNear(Vector3f at, float range, Func<SettlementInstance, bool> fits)
    {
        SettlementInstance? best = null;
        double bestSq = (double)range * range;
        foreach (var s in _settlements)
        {
            if (s.Ruined || string.IsNullOrEmpty(s.Name))
            {
                continue;
            }

            double d = WrapDistSq(at, SettlementSquareCentre(s));
            if (d <= bestSq && fits(s))
            {
                bestSq = d;
                best = s;
            }
        }

        return best;
    }

    private SettlementInstance? IncidentVillageNamed(string? name)
    {
        foreach (var s in _settlements)
        {
            if (!s.Ruined && string.Equals(s.Name, name, StringComparison.Ordinal))
            {
                return s;
            }
        }

        return null;
    }

    private static string VillageCellText(Vector3i c)
        => string.Join(",", c.X.ToString(CultureInfo.InvariantCulture), c.Y.ToString(CultureInfo.InvariantCulture), c.Z.ToString(CultureInfo.InvariantCulture));

    private static bool TryParseVillageCell(string? text, out Vector3i cell)
    {
        cell = default;
        string[] p = (text ?? string.Empty).Split(',');
        if (p.Length != 3 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
            || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
            || !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int z))
        {
            return false;
        }

        cell = new Vector3i(x, y, z);
        return true;
    }

    private static string? VillageVar(Incident inc, string key) => inc.Vars.TryGetValue(key, out string? v) ? v : null;

    // ---------------------------------------------------------------------------------------------
    // kite_tree (#4164).
    // ---------------------------------------------------------------------------------------------

    /// <summary>A child who is at home right now: awake, not away visiting, not on a train trip.</summary>
    private static bool ChildAtHome(ServerNpc npc)
        => npc.IsChild && npc.Pose != 2 && !npc.VisitingAway && npc.Trip is null && npc.TrainId.Length == 0;

    /// <summary>The child whose kite it is: one that is well (nobody flies a kite with a cold).</summary>
    private ServerNpc? ChildAtHomeOf(SettlementInstance s)
    {
        foreach (var npc in _npcs)
        {
            if (ChildAtHome(npc) && !_sickDaySystem.IsIllToday(npc) && string.Equals(npc.Settlement, s.Name, StringComparison.Ordinal))
            {
                return npc;
            }
        }

        return null;
    }

    private bool KiteTreeStart(PlayerSession lead, Incident inc)
    {
        var village = IncidentVillageNear(lead.State.Position, KiteVillageRange, s => ChildAtHomeOf(s) is not null);
        if (village is null || ChildAtHomeOf(village) is not { } child
            || !TryFindKiteTreeTop(SettlementSquareCentre(village), inc.Rng, out var top, out var origin)
            || !PlaceIncidentObject(inc, KiteObjectName, origin, KiteCells))
        {
            return false;
        }

        inc.Vars["village"] = village.Name;
        inc.Vars["child"] = child.Id.ToString(CultureInfo.InvariantCulture);
        inc.Vars["top"] = VillageCellText(top);
        inc.Vars["origin"] = VillageCellText(origin);
        SetIncidentSite(inc, KiteCentre(origin), KiteMarker);
        SetIncidentObjective(inc, KiteChip);
        BroadcastNpcEmote(child, NpcGestures.Point);
        foreach (var s in IncidentPlayersNear(inc, lead.State.Position, IncidentVillageHearRange, lead))
        {
            IncidentSay(s, inc, KiteStartLine, new[] { village.Name });
        }

        return true;
    }

    private static Vector3f KiteCentre(Vector3i origin) => new(origin.X + 1.5f, origin.Y + 2f, origin.Z + 0.5f);

    /// <summary>
    /// A tree top for the kite: the columns between <see cref="KiteTreeMinDist"/> and <see cref="KiteTreeMaxDist"/> blocks
    /// from the plaza, nearest square ring first, in loaded chunks only (no chunk is loaded for the search). A column
    /// counts when a natural log of this world's trees stands on its generated ground (a trunk whose foot no player
    /// placed); its top is the highest tree block (log or leaf) in the trunk's column above the top log. Up to
    /// <see cref="KiteTreeCandidates"/> trees are collected and one is drawn; the kite's cells above it must all be air.
    /// </summary>
    private bool TryFindKiteTreeTop(Vector3f plaza, Random rng, out Vector3i top, out Vector3i origin)
    {
        var found = new List<(Vector3i Top, Vector3i Origin)>();
        int cx = (int)Math.Floor(plaza.X), cz = (int)Math.Floor(plaza.Z);
        int inner = (int)Math.Floor(KiteTreeMinDist / Math.Sqrt(2.0));
        const int Min2 = KiteTreeMinDist * KiteTreeMinDist, Max2 = KiteTreeMaxDist * KiteTreeMaxDist;
        for (int r = inner; r <= KiteTreeMaxDist && found.Count < KiteTreeCandidates; r++)
        {
            for (int dx = -r; dx <= r && found.Count < KiteTreeCandidates; dx++)
            {
                int step = Math.Abs(dx) == r ? 1 : 2 * r; // inside the ring's edge only its two end cells
                for (int dz = -r; dz <= r; dz += step)
                {
                    int d2 = (dx * dx) + (dz * dz);
                    if (d2 >= Min2 && d2 <= Max2 && TryTreeTopAt(cx + dx, cz + dz, out var t) && TryKiteOrigin(t, out var o))
                    {
                        found.Add((t, o));
                    }
                }
            }
        }

        var pick = found.Count == 0 ? default : found[rng.Next(found.Count)];
        top = pick.Top;
        origin = pick.Origin;
        return found.Count > 0;
    }

    /// <summary>The top cell of the tree whose trunk stands in this column, or false (no natural trunk on the ground here).</summary>
    private bool TryTreeTopAt(int x, int z, out Vector3i top)
    {
        top = default;
        int circ = _world.Circumference;
        x = WorldConstants.WrapX(x, circ);
        z = WorldConstants.WrapZ(z, circ);
        int ground = _generator.SurfaceHeight(_world.Planet, x, z);
        for (int y = ground - 1; y <= ground + 3; y++)
        {
            var cell = new Vector3i(x, y, z);
            if (!IsTreeLog(cell))
            {
                continue;
            }

            if (NpcCellPlayerEdited(WalkTrunk(cell, -1)))
            {
                return false; // a trunk a player set up is no tree
            }

            top = WalkTrunk(cell, +1);
            for (int up = 1; up <= KiteCrownHeight && IsTreeBlock(new Vector3i(x, top.Y + 1, z)); up++)
            {
                top = new Vector3i(x, top.Y + 1, z);
            }

            return true;
        }

        return false;
    }

    /// <summary>A block of this world's trees (a log or a leaf) in a loaded chunk.</summary>
    private bool IsTreeBlock(Vector3i cell)
    {
        var id = _world.GetBlockIfLoaded(cell);
        return id.Value != 0 && _content.BlockById(id) is { } def && TreeSpeciesForBlock(def.Key) is not null;
    }

    /// <summary>Where the kite's local origin goes above a tree top: the tail one cell above the top (the tail column is the
    /// trunk's), lifted a cell or two when a neighbouring leaf is in the way. False when no lift frees every cell.</summary>
    private bool TryKiteOrigin(Vector3i top, out Vector3i origin)
    {
        for (int lift = 0; lift <= 2; lift++)
        {
            origin = new Vector3i(top.X - 2, top.Y + 1 + lift, top.Z);
            if (KiteCellsFree(origin))
            {
                return true;
            }
        }

        origin = default;
        return false;
    }

    private bool KiteCellsFree(Vector3i origin)
    {
        foreach (var (cell, _, _) in KiteCells)
        {
            var at = new Vector3i(origin.X + cell.X, origin.Y + cell.Y, origin.Z + cell.Z);
            if (!_world.IsChunkLoaded(WorldConstants.WorldToChunk(at)) || !_world.GetBlockIfLoaded(at).IsAir)
            {
                return false;
            }
        }

        return true;
    }

    private void KiteTreeTick(Incident inc)
    {
        if (!IncidentWorldActive(inc))
        {
            return;
        }

        if (inc.Stage == 0)
        {
            TryTakeKiteDown(inc);
            return;
        }

        if (FindSessionByPlayerId(VillageVar(inc, "carrier") ?? string.Empty) is not { } carrier || !AtIncidentPlace(carrier, inc))
        {
            PutKiteBack(inc); // the carrier left: the kite hangs in the tree again — nothing is lost
            return;
        }

        if (KiteChildOf(inc) is not { } child)
        {
            return; // the village's people were made anew (a world reload): the incident runs out
        }

        if (!inc.HasSite || WrapDistSq(inc.Site, child.Pos) > (double)KiteMarkerSlack * KiteMarkerSlack)
        {
            SetIncidentSite(inc, child.Pos, KiteChildMarker);
        }

        // A child that fell ill meanwhile takes its kite too, in bed as well — the event outlasts a day.
        if ((ChildAtHome(child) || child.Phase == NpcPhase.Sick) && WrapDistSq(carrier.State.Position, child.Pos) <= (double)KiteHandOverRange * KiteHandOverRange)
        {
            HandKiteOver(inc, carrier, child);
        }
    }

    /// <summary>A player close enough to the kite (measured from the chest to its box) takes it down.</summary>
    private void TryTakeKiteDown(Incident inc)
    {
        if (!TryParseVillageCell(VillageVar(inc, "origin"), out var origin))
        {
            return;
        }

        foreach (var s in IncidentPlayers(inc))
        {
            if (InSpace(s.State.PlayerId) || !NearKite(s.State.Position, origin))
            {
                continue;
            }

            RemoveIncidentObject(inc, KiteObjectName);
            inc.Stage = 1;
            inc.Vars["carrier"] = s.State.PlayerId;
            IncidentSay(s, inc, KiteGotLine);
            if (KiteChildOf(inc) is { } child)
            {
                SetIncidentSite(inc, child.Pos, KiteChildMarker);
            }

            SetIncidentObjective(inc, KiteChildChip);
            return;
        }
    }

    private bool NearKite(Vector3f player, Vector3i origin)
    {
        var centre = KiteCentre(origin);
        var chest = Unwrapped(centre, new Vector3f(player.X, player.Y + 1f, player.Z));
        float dx = Math.Max(0f, Math.Abs(chest.X - centre.X) - 1.5f);
        float dy = Math.Max(0f, Math.Abs(chest.Y - centre.Y) - 2f);
        float dz = Math.Max(0f, Math.Abs(chest.Z - centre.Z) - 0.5f);
        return (dx * dx) + (dy * dy) + (dz * dz) <= KitePickUpRange * KitePickUpRange;
    }

    private void PutKiteBack(Incident inc)
    {
        inc.Stage = 0;
        inc.Vars.Remove("carrier");
        if (TryParseVillageCell(VillageVar(inc, "origin"), out var origin) && PlaceIncidentObject(inc, KiteObjectName, origin, KiteCells))
        {
            SetIncidentSite(inc, KiteCentre(origin), KiteMarker);
        }

        SetIncidentObjective(inc, KiteChip);
    }

    private ServerNpc? KiteChildOf(Incident inc)
    {
        if (!int.TryParse(VillageVar(inc, "child"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
        {
            return null;
        }

        string? village = VillageVar(inc, "village");
        foreach (var npc in _npcs)
        {
            if (npc.Id == id && npc.IsChild && string.Equals(npc.Settlement, village, StringComparison.Ordinal))
            {
                return npc;
            }
        }

        return null;
    }

    /// <summary>The hand-over: the child cheers, the quartermaster's standing rises (a village with a board only), the
    /// carrier gets the present and the knowledge, VEGA says so, done.</summary>
    private void HandKiteOver(Incident inc, PlayerSession carrier, ServerNpc child)
    {
        ChildCheersForKite(carrier, child);
        if (IncidentVillageNamed(VillageVar(inc, "village")) is { } village
            && village.Markers.Exists(m => string.Equals(m.Type, "mission_board", StringComparison.Ordinal)))
        {
            RecordNpcInteraction(carrier.State, NpcKey(SettlementLocationKey(village.Name), "quartermaster"), SettlementGiverName(village),
                "quartermaster", NpcInteractionKind.MissionAccepted, village.Name);
            SendNpcStandings(carrier);
        }

        IncidentReward(inc, carrier, inc.Def.Knowledge, inc.Def.Reward);
        IncidentSay(carrier, inc, KiteDoneLine);
        CompleteIncident(inc);
    }

    /// <summary>The child's happy line with a cheer, to the carrier and every player on foot near it (each in their
    /// language) — the way a child speaks: an <see cref="NpcGreeting"/> of its own, no dialogue.</summary>
    private void ChildCheersForKite(PlayerSession carrier, ServerNpc child)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            if (!ReferenceEquals(s, carrier) && (!OnFootHere(s) || WrapDistSq(s.State.Position, child.Pos) > (double)KiteThanksRange * KiteThanksRange))
            {
                continue;
            }

            Send(s, new NpcGreeting
            {
                NpcId = child.Id,
                Name = child.Name,
                Role = child.Role,
                Text = Localize(s.Locale, KiteChildThanks),
                GreetingId = NextGreetingId(),
                Kind = ReferenceEquals(s, carrier) ? NpcGreetingKinds.Addressed : NpcGreetingKinds.Passing,
                Gesture = NpcGestures.Cheer,
            });
        }

        child.AttendUntil = _uptime + PassingAttendSeconds;
        child.AttendPos = carrier.State.Position;
    }

    /// <summary>Test seam: the tree top the kite of an open <c>kite_tree</c> incident hangs over, or null.</summary>
    internal Vector3i? KiteTreeTopForTest(string incidentId)
        => FindIncident(incidentId) is { } inc && TryParseVillageCell(VillageVar(inc, "top"), out var top) ? top : null;

    /// <summary>Test seam: the kite's origin (the world cell of its local 0,0,0), or null.</summary>
    internal Vector3i? KiteOriginForTest(string incidentId)
        => FindIncident(incidentId) is { } inc && TryParseVillageCell(VillageVar(inc, "origin"), out var origin) ? origin : null;

    /// <summary>Test seam: the player carrying the kite ("" while it hangs in the tree).</summary>
    internal string KiteCarrierForTest(string incidentId)
        => FindIncident(incidentId) is { } inc ? VillageVar(inc, "carrier") ?? string.Empty : string.Empty;
}

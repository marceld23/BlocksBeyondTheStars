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
/// NPC pathfinding (#1866). Until now an NPC knew one point (its home) and a straight line to it: a goal behind a
/// wall was unreachable, and a closed door was a wall. A walking NPC now gets a route from <see cref="NpcGridPath"/>:
/// <list type="bullet">
/// <item><b>Budgeted:</b> a goal queues a search; <see cref="TickNpcPaths"/> runs at most one per tick, on
/// <see cref="ServerWorld.GetBlockIfLoaded"/> reads (a search never generates a chunk).</item>
/// <item><b>Doors:</b> slide and energy doors open for an NPC walking a route (<see cref="TickDoors"/>); a hinge or
/// wooden door in its way is swung open by the NPC and closes behind it — a door a player opened is left alone.</item>
/// <item><b>Stuck + fallback:</b> no progress for <see cref="NpcStuckSeconds"/> re-routes; after
/// <see cref="NpcPathMaxFailures"/> failed routes the NPC is set down at its goal — but never in front of anyone
/// (Marcel 2026-09-13: pathfinding first, teleport as the emergency exit): a player within
/// <see cref="NpcTeleportUnseenRange"/> blocks of the NPC or the goal who can see either of them stops it (#2680 — a
/// player on another floor or behind walls no longer does). A watched NPC waits and tries again.</item>
/// <item><b>Base residents</b> search a bigger box (<see cref="BasePathLimitsFor"/>) — a bed two or three storeys above the
/// core is a normal home (#2678), and since #3210 the box holds the base's whole index box (its walls reach, up to ±192)
/// from wherever the resident stands, with an expansion budget that grows with the reach. Residents take stairs, not
/// ladders.</item>
/// <item>Routes are dropped when a block changes next to them (<see cref="MarkNpcPathsDirty"/>).</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Failed routes before the unobserved teleport fallback.</summary>
    private const int NpcPathMaxFailures = 3;

    /// <summary>Seconds without progress before a walking NPC re-routes.</summary>
    private const double NpcStuckSeconds = 4.0;

    /// <summary>Seconds before a failed search is tried again.</summary>
    private const double NpcPathRetrySeconds = 6.0;

    /// <summary>No player within this many blocks → the fallback may set an NPC down at its goal.</summary>
    private const float NpcTeleportUnseenRange = 24f;

    /// <summary>A waypoint counts as passed within this horizontal distance.</summary>
    private const float NpcWaypointRadius = 0.45f;

    /// <summary>The goal counts as reached within this horizontal distance.</summary>
    private const float NpcGoalRadius = 0.4f;

    /// <summary>Seconds a hinge/wooden door an NPC opened stays open before it swings shut behind them.</summary>
    private const double NpcDoorHoldSeconds = 2.5;

    /// <summary>#1874: a kit station spans up to 128 blocks and two decks, and a crew member's cabin may sit far
    /// from its post — the search reaches twice as far (and two decks) there than on a planet's surface.</summary>
    private static readonly NpcGridPath.Limits StationPathLimits = new(96, 16, 8000);

    /// <summary>#2678: a base resident's smallest search box — a base stacks storeys: a bed 12 blocks above the core was out
    /// of the planet default's ±8. The station's limits; only base residents pay for them, every other planet NPC keeps
    /// <see cref="NpcGridPath.Limits.Default"/>. <see cref="BasePathLimitsFor"/> widens it to the resident's base.</summary>
    private static readonly NpcGridPath.Limits BasePathLimits = StationPathLimits;

    /// <summary>
    /// #3210: a base resident's search box. The base index counts beds and posts within the base's walls reach (up to ±192
    /// around the core, ±<see cref="BaseIndexHalfY"/> in height) while the search box stopped at ±96 around the resident —
    /// a bed 150 blocks out was a home nobody could walk to. The box (around the start) now reaches the far side of the
    /// index box from wherever the resident stands: the reach plus the start's distance from the core, never less than
    /// <see cref="BasePathLimits"/>. The box only bounds where a search may go; its cost is bounded by the expansion budget,
    /// which grows with the reach: 8000 per 96 blocks, so at most 16 000 at the cap — one search per tick at most.
    /// </summary>
    private NpcGridPath.Limits BasePathLimitsFor(ServerNpc npc, Vector3i start)
    {
        var home = _bases.FirstOrDefault(b => b.Id == npc.BaseId && b.Planet == _world.LocationId);
        if (home is null)
        {
            return BasePathLimits;
        }

        int circ = _world.Circumference;
        int reach = BaseWallReach(home);
        int fromCore = System.Math.Max(System.Math.Abs(WorldConstants.WrapDeltaX(start.X - home.Cell.X, circ)),
            System.Math.Abs(WorldConstants.WrapDeltaZ(start.Z - home.Cell.Z, circ)));
        int halfXZ = System.Math.Max(BasePathLimits.HalfXZ, System.Math.Min(reach + fromCore, 2 * WalledReachCap));
        int halfY = System.Math.Max(BasePathLimits.HalfY,
            System.Math.Min(BaseIndexHalfY + System.Math.Abs(start.Y - home.Cell.Y), 2 * BaseIndexHalfY));
        int expansions = System.Math.Max(BasePathLimits.MaxExpansions, BasePathLimits.MaxExpansions * reach / BasePathLimits.HalfXZ);
        return new NpcGridPath.Limits(halfXZ, halfY, expansions);
    }

    /// <summary>Test seam (#3210): the search limits a resident's route search from where it stands would use.</summary>
    internal (int HalfXZ, int HalfY, int MaxExpansions) NpcPathLimitsForTest(int id)
    {
        var npc = _npcs.First(n => n.Id == id);
        var limits = npc.BaseId > 0 ? BasePathLimitsFor(npc, npc.Pos.ToBlock()) : NpcGridPath.Limits.Default;
        return (limits.HalfXZ, limits.HalfY, limits.MaxExpansions);
    }

    /// <summary>Test seam (#3210): runs the NPC's route search to its goal right now; true when a route was found.</summary>
    internal bool SearchNpcPathForTest(int id)
    {
        var npc = _npcs.First(n => n.Id == id);
        if (npc.Goal is not { } goal)
        {
            return false;
        }

        SearchNpcPath(npc, goal);
        return npc.Path is not null;
    }

    /// <summary>Search statistics for the tests.</summary>
    public int NpcPathSearchesForTest { get; private set; }

    /// <summary>How often the unseen fallback set an NPC down at its goal (test seam: a walk that must be a walk).</summary>
    public int NpcUnseenMovesForTest { get; private set; }

    /// <summary>Sends an NPC walking to <paramref name="goal"/>; <paramref name="arrival"/> says what it does there.</summary>
    private void SetNpcGoal(ServerNpc npc, Vector3f goal, NpcArrival arrival, float leashThere)
    {
        if (npc.Goal is { } current && current.Equals(goal) && npc.Arrival == arrival)
        {
            npc.GoalLeash = leashThere;
            return; // already on the way
        }

        npc.Goal = goal;
        npc.Arrival = arrival;
        npc.GoalLeash = leashThere;
        npc.Path = null;
        npc.PathIndex = 0;
        npc.PathFailures = 0;
        npc.PathRetryAt = 0;
        npc.LastProgressPos = npc.Pos;
        npc.LastProgressAt = _uptime;
    }

    /// <summary>Queues a route search for an NPC (once).</summary>
    private void RequestNpcPath(ServerNpc npc)
    {
        if (npc.PathQueued)
        {
            return;
        }

        npc.PathQueued = true;
        _worlds.Active.NpcPathQueue.Enqueue(npc.Id);
    }

    /// <summary>Runs at most one queued route search (Guard-registered, before <see cref="TickNpcs"/>).</summary>
    private void TickNpcPaths(double dt)
    {
        var queue = _worlds.Active.NpcPathQueue;
        while (queue.Count > 0)
        {
            int id = queue.Dequeue();
            var npc = _npcs.FirstOrDefault(n => n.Id == id);
            if (npc is null)
            {
                continue;
            }

            npc.PathQueued = false;
            if (npc.Goal is not { } goal)
            {
                continue;
            }

            SearchNpcPath(npc, goal);
            return; // one search per tick
        }
    }

    /// <summary>Finds and stores a route for an NPC to its goal (or counts a failure).</summary>
    private void SearchNpcPath(ServerNpc npc, Vector3f goal)
    {
        NpcPathSearchesForTest++;
        int circ = _world.Circumference;
        var start = npc.Pos.ToBlock();
        var g = goal.ToBlock();
        var goalCell = new Vector3i(start.X + WorldConstants.WrapDeltaX(g.X - start.X, circ), g.Y, g.Z);
        var doorCells = DoorCellsWhere(_ => true);
        var lockedCells = DoorCellsWhere(DoorLockSystem.KeepsNpcsOut); // #4620: a wall to them, so they look for another way
        var crewStation = ActivePlayerStation();

        bool Door(Vector3i c) => doorCells.Contains(WorldConstants.CanonicalBlock(c, circ));

        bool Standable(Vector3i c)
        {
            if (lockedCells.Contains(WorldConstants.CanonicalBlock(c, circ)) || !NpcStandableAt(c.X, c.Y, c.Z)) // #1895: never on a table, a crate or a fence; through a rug
            {
                return false;
            }

            if (_shipPlaced && EntityBlockedByShip(new Vector3f(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f)))
            {
                return false; // never through a parked ship
            }

            // #1775: on a player station the crew walks only where there is air — its rooms and their doors.
            return crewStation == null || Door(c) || InSealedStationPocket(crewStation, c);
        }

        bool Free(Vector3i c) => !NpcBodyBlocked(_world.GetBlockIfLoaded(c), c);

        var limits = _world.Planet?.Void == true ? StationPathLimits : npc.BaseId > 0 ? BasePathLimitsFor(npc, start) : NpcGridPath.Limits.Default;
        var cells = NpcGridPath.Find(start, goalCell, Standable, Free, Door, limits, out _);
        if (cells is null)
        {
            npc.Path = null;
            npc.PathFailures++;
            npc.PathRetryAt = _uptime + NpcPathRetrySeconds;
            return;
        }

        // #2669: straight lines across open ground instead of a staircase of corners. After a route got stuck, the next one
        // keeps the plain grid route — the safe fallback should a smoothed line ever disagree with the step checks.
        var waypoints = npc.PathFailures == 0 ? NpcGridPath.Smooth(cells, start, Standable, Door) : NpcGridPath.Simplify(cells, start);
        npc.Path = waypoints.Select(c => new Vector3f(c.X + 0.5f, c.Y, c.Z + 0.5f)).ToList();
        npc.PathIndex = 0;
        npc.LastProgressPos = npc.Pos;
        npc.LastProgressAt = _uptime;
    }

    /// <summary>
    /// One movement step for an NPC with a goal (#1866): follows its route, opens doors in the way, detects being
    /// stuck and falls back to the unobserved teleport. Returns the locomotion intent and target for this tick, or
    /// null when the NPC stands still this tick (waiting for a route, or it just arrived).
    /// </summary>
    private (MoveMode Intent, Vector3f Target)? GoalStep(ServerNpc npc, Vector3f goal, List<PlayerSession> targets)
    {
        int circ = _world.Circumference;
        float gdx = (float)WorldConstants.WrapDeltaX((double)goal.X - npc.Pos.X, circ), gdz = goal.Z - npc.Pos.Z;
        float gdy = goal.Y - npc.Pos.Y;
        if (gdx * gdx + gdz * gdz <= NpcGoalRadius * NpcGoalRadius && System.Math.Abs(gdy) <= 1.5f)
        {
            ArriveAtGoal(npc);
            return null;
        }

        if (npc.Path != null)
        {
            // Stuck: a wall appeared, a crowd stands in the doorway, a door will not open — re-route.
            if (WrapDistSq(npc.Pos, npc.LastProgressPos) > 0.5 * 0.5)
            {
                npc.LastProgressPos = npc.Pos;
                npc.LastProgressAt = _uptime;
            }
            else if (_uptime - npc.LastProgressAt > NpcStuckSeconds)
            {
                npc.Path = null;
                npc.PathFailures++;
                npc.PathRetryAt = _uptime + 1.0;
                npc.LastProgressAt = _uptime;
                return null;
            }

            while (npc.PathIndex < npc.Path.Count)
            {
                var wp = npc.Path[npc.PathIndex];
                float wdx = (float)WorldConstants.WrapDeltaX((double)wp.X - npc.Pos.X, circ), wdz = wp.Z - npc.Pos.Z;
                if (wdx * wdx + wdz * wdz > NpcWaypointRadius * NpcWaypointRadius || System.Math.Abs(wp.Y - npc.Pos.Y) > 1.2f)
                {
                    return (MoveMode.Seek, Unwrapped(npc.Pos, wp));
                }

                npc.PathIndex++;
            }

            return (MoveMode.Seek, Unwrapped(npc.Pos, goal)); // the last stretch beside the route's end
        }

        if (npc.PathQueued || _uptime < npc.PathRetryAt)
        {
            return null; // waiting for a route
        }

        if (npc.PathFailures >= NpcPathMaxFailures)
        {
            TeleportNpcToGoalIfUnseen(npc, goal, targets);
            return null;
        }

        // A short hop in the open needs no search.
        if (gdx * gdx + gdz * gdz <= 1.5f * 1.5f && System.Math.Abs(gdy) < 0.5f && !PathBlockedByWorld(npc.Pos, goal))
        {
            npc.Path = new List<Vector3f>();
            npc.PathIndex = 0;
            npc.LastProgressPos = npc.Pos;
            npc.LastProgressAt = _uptime;
            return (MoveMode.Seek, Unwrapped(npc.Pos, goal));
        }

        RequestNpcPath(npc);
        return null;
    }

    /// <summary>The emergency exit (#1866): no route after several tries — put the NPC at its goal, but never in front
    /// of anyone. A player within <see cref="NpcTeleportUnseenRange"/> of the NPC or the goal stops it while they can
    /// see either of them (#2680, <see cref="PlayerSeesUnseenMove"/>): standing in the same open room still does, standing
    /// on the floor above or behind walls no longer keeps a resident downstairs forever. A watched NPC tries again later.</summary>
    private void TeleportNpcToGoalIfUnseen(ServerNpc npc, Vector3f goal, List<PlayerSession> targets)
    {
        foreach (var t in targets)
        {
            if ((WrapDistSq(t.State.Position, npc.Pos) <= NpcTeleportUnseenRange * NpcTeleportUnseenRange
                    || WrapDistSq(t.State.Position, goal) <= NpcTeleportUnseenRange * NpcTeleportUnseenRange)
                && PlayerSeesUnseenMove(t.State.Position, npc.Pos, goal))
            {
                npc.PathFailures = NpcPathMaxFailures - 1; // one more honest try before the next check
                npc.PathRetryAt = _uptime + NpcPathRetrySeconds * 2;
                return;
            }
        }

        npc.Pos = goal;
        npc.Loco.ModeTimer = 0f;
        NpcUnseenMovesForTest++;
        ArriveAtGoal(npc);
        BroadcastNpcs();
    }

    /// <summary>Heights above the feet the fallback's sight test looks at on a body: the chest and the head.</summary>
    private static readonly float[] UnseenMoveBodyHeights = { 0.9f, 1.6f };

    /// <summary>
    /// #2680: whether a player at <paramref name="player"/> (feet) could see the NPC at <paramref name="npc"/> vanish or
    /// appear at <paramref name="goal"/> — a voxel line from the player's eyes (<see cref="SightEyeHeight"/>) to the chest
    /// or the head of either body that no sight-blocking cell interrupts (<see cref="BlocksUnseenSight"/>). Which way the
    /// player looks does not matter: "could see" is enough to wait.
    /// </summary>
    private bool PlayerSeesUnseenMove(Vector3f player, Vector3f npc, Vector3f goal)
    {
        var eye = new Vector3f(player.X, player.Y + SightEyeHeight, player.Z);
        foreach (var body in new[] { npc, goal })
        {
            foreach (float h in UnseenMoveBodyHeights)
            {
                if (UnseenMoveSightClear(eye, new Vector3f(body.X, body.Y + h, body.Z)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The sight line of <see cref="PlayerSeesUnseenMove"/>: sampled every 0.2 blocks between the two points
    /// (the end points' own cells skipped — the bodies are no cover), in the eye's unwrapped frame, on no-load reads.</summary>
    private bool UnseenMoveSightClear(Vector3f eye, Vector3f target)
    {
        var to = Unwrapped(eye, target);
        float dx = to.X - eye.X, dy = to.Y - eye.Y, dz = to.Z - eye.Z;
        float dist = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dist / 0.2f));
        var first = eye.ToBlock();
        var last = to.ToBlock();
        var prev = first;
        for (int s = 1; s < steps; s++)
        {
            float f = s / (float)steps;
            var c = new Vector3i((int)System.Math.Floor(eye.X + dx * f), (int)System.Math.Floor(eye.Y + dy * f), (int)System.Math.Floor(eye.Z + dz * f));
            if (c.Equals(prev) || c.Equals(first) || c.Equals(last))
            {
                continue;
            }

            prev = c;
            if (BlocksUnseenSight(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Blocks the client draws see-through (mirrors <c>ChunkMesher.IsTransparentSlow</c>): windows and energy
    /// fields hide nothing from the unseen fallback (#2680).</summary>
    private static readonly HashSet<string> UnseenMoveSeeThroughKeys = new(System.StringComparer.Ordinal)
    {
        "glass", "glass_clear", "force_field", "force_field_off", "water", "gas", "gas_dense", "fire", "energy_fence",
        "energy_gate", "phase_block_open", "lift_gate", "lift_gate_open", // #3174: the lift gate's grid is cut out like the fence's
    };

    /// <summary>
    /// #2680: whether a cell hides what lies behind it from the unseen fallback. Only an opaque full block does — a wall,
    /// a floor, a ceiling, terrain. Erring towards "seen" keeps the rule's promise (never move someone in front of the
    /// player's eyes), so everything a player might look through or past is no cover: air and unloaded chunks, glass and
    /// energy fields (<see cref="UnseenMoveSeeThroughKeys"/>), fluids, what the player walks through (flora, leaves, a
    /// torch, a ladder), every shaped block (a slab, a stair, a fence, a table leaves a gap) and a doorway — a door stands
    /// in the block grid as air, open or shut.
    /// </summary>
    private bool BlocksUnseenSight(Vector3i cell)
    {
        var id = _world.GetBlockIfLoaded(cell);
        if (id.IsAir || IsFluid(id.Value))
        {
            return false;
        }

        var def = _content.BlockById(id);
        if (def is null || !def.Solid || def.Liquid || UnseenMoveSeeThroughKeys.Contains(def.Key)
            || Shared.Definitions.WalkThroughBlocks.IsWalkThrough(def.Key))
        {
            return false;
        }

        return ShapeCode.IsCube(_world.GetShapeIfLoaded(cell));
    }

    /// <summary>Test seam (#2680): whether a player standing at <paramref name="player"/> would stop the unseen fallback
    /// moving an NPC from <paramref name="npc"/> to <paramref name="goal"/> by sight (the range is not checked here).</summary>
    public bool PlayerSeesUnseenMoveForTest(Vector3f player, Vector3f npc, Vector3f goal) => PlayerSeesUnseenMove(player, npc, goal);

    /// <summary>The NPC reached its goal: it idles there (or climbs into bed / sits down).</summary>
    private void ArriveAtGoal(ServerNpc npc)
    {
        if (npc.Goal is { } goal)
        {
            npc.Home = goal;
        }

        npc.Goal = null;
        npc.Path = null;
        npc.PathIndex = 0;
        npc.PathFailures = 0;
        npc.Leash = npc.GoalLeash;
        switch (npc.Arrival)
        {
            case NpcArrival.LieInBed when npc.Bed is { } bed:
                LieDown(npc, bed);
                break;
            case NpcArrival.SitOnSeat when (npc.SickSeat ?? npc.Seat) is { } seat:
                SitDown(npc, seat);
                break;
        }

        npc.Arrival = NpcArrival.None;
        BroadcastNpcs();
    }

    /// <summary>A closed door covering <paramref name="pos"/>, or null (the entity behind <see cref="ClosedDoorBlocks"/>).</summary>
    private ServerDoor? ClosedDoorAt(Vector3f pos)
    {
        int y = (int)System.Math.Floor(pos.Y);
        int circ = _world.Circumference;
        foreach (var d in _doors)
        {
            int floor = (int)System.Math.Floor(d.Pos.Y);
            if (d.Open || y < floor || y > floor + 2)
            {
                continue;
            }

            float cx = (float)(circ > 0 ? WorldConstants.WrapDeltaX((double)pos.X - d.Pos.X, circ) : pos.X - d.Pos.X);
            float cz = pos.Z - d.Pos.Z;
            float along = d.AxisX ? cx : cz, across = d.AxisX ? cz : cx;
            if (System.Math.Abs(across) < 0.5f && System.Math.Abs(along) < d.Width / 2f)
            {
                return d;
            }
        }

        return null;
    }

    /// <summary>The first closed door on the straight step from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private ServerDoor? ClosedDoorOnStep(Vector3f from, Vector3f to)
    {
        float dx = to.X - from.X, dz = to.Z - from.Z;
        float dist = (float)System.Math.Sqrt(dx * dx + dz * dz);
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dist / 0.25f));
        for (int s = 1; s <= steps; s++)
        {
            float f = s / (float)steps;
            if (ClosedDoorAt(new Vector3f(from.X + dx * f, to.Y, from.Z + dz * f)) is { } door)
            {
                return door;
            }
        }

        return null;
    }

    /// <summary>An NPC on its way swings a hinge or wooden door open (#1866, Marcel 2026-09-13: "yes, they open
    /// doors"); the door closes again behind them (<see cref="TickDoors"/>). Both leaves of a double door follow.</summary>
    private void OpenDoorForNpc(ServerDoor door)
    {
        if (door.Open || !DoorBlocks.IsHandOperated(door.Kind) || DoorLockSystem.KeepsNpcsOut(door))
        {
            return;
        }

        door.Open = true;
        door.NpcHeldUntil = _uptime + NpcDoorHoldSeconds;
        MarkBaseWallsDirty(_world, door.Pos.ToBlock());
        foreach (var other in _doors)
        {
            if (!other.Open && other.LockId == door.LockId && DoorPairing.IsPartner(door, other))
            {
                other.Open = true;
                other.NpcHeldUntil = door.NpcHeldUntil;
                MarkBaseWallsDirty(_world, other.Pos.ToBlock());
            }
        }

        BroadcastDoors();
    }

    /// <summary>A block changed on a resident world: routes that pass next to it are recomputed.</summary>
    private void MarkNpcPathsDirty(LoadedWorld world, Vector3i cell)
    {
        foreach (var npc in world.Npcs)
        {
            if (npc.Path is not { Count: > 0 } path)
            {
                continue;
            }

            for (int i = npc.PathIndex; i < path.Count; i++)
            {
                var a = i == npc.PathIndex ? npc.Pos : path[i - 1];
                var b = path[i];
                int minX = (int)System.Math.Floor(System.Math.Min(a.X, b.X)) - 1, maxX = (int)System.Math.Floor(System.Math.Max(a.X, b.X)) + 1;
                int minZ = (int)System.Math.Floor(System.Math.Min(a.Z, b.Z)) - 1, maxZ = (int)System.Math.Floor(System.Math.Max(a.Z, b.Z)) + 1;
                int minY = (int)System.Math.Floor(System.Math.Min(a.Y, b.Y)) - 1, maxY = (int)System.Math.Floor(System.Math.Max(a.Y, b.Y)) + 2;
                if (cell.X >= minX && cell.X <= maxX && cell.Z >= minZ && cell.Z <= maxZ && cell.Y >= minY && cell.Y <= maxY)
                {
                    npc.Path = null;
                    npc.PathRetryAt = 0;
                    break;
                }
            }
        }
    }

    /// <summary>Test seam (#1866): send an NPC walking to a spot.</summary>
    public void SetNpcGoalForTest(int id, Vector3f goal)
    {
        if (_npcs.FirstOrDefault(n => n.Id == id) is { } npc)
        {
            npc.RoutineEnabled = false; // the test owns this NPC's goals now
            SetNpcGoal(npc, goal, NpcArrival.None, NpcWanderLeash);
        }
    }

    /// <summary>Test seam (#1866): whether the NPC still walks toward a goal.</summary>
    public bool NpcHasGoalForTest(int id) => _npcs.FirstOrDefault(n => n.Id == id)?.Goal is not null;
}

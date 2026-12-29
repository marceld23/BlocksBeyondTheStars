// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Bandit ships in space: in seeded "pirate" systems a raider may warp in mid-flight, close on the
/// player's ship and hail it with a cargo demand (the same protocol as the lone robbers on foot,
/// drawn from inventory + cargo hold). Comply and it warps out for good; refuse, stall, or open fire
/// and it fights with the normal hostile AI. Spawns are hard-gated on rules that let the player shoot
/// back — an unkillable extortionist would repeat the old UFO-kill bug, so no fight the player can't
/// win is ever started.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Structure id prefix of a raider's voxel hull (#2357): <c>ship:bandit:&lt;entityId&gt;</c>. Kind "ship"
    /// and ownerless like a trader's, so the join-time cross-send hands it to late pilots; the client looks it up as
    /// <c>RemoteShipDesignFor("bandit:&lt;entityId&gt;")</c>.</summary>
    private const string RaiderStructurePrefix = "ship:bandit:";

    private static string RaiderStructureId(string entityId) => RaiderStructurePrefix + entityId;

    /// <summary>The raider livery (#2357), applied as per-cell dye so no client paint rule is needed: near-black
    /// plating with a rust-red band along the upper flanks.</summary>
    private const int RaiderHullDye = 0x33313A;
    private const int RaiderTrimDye = 0x8C3828;
    private const float BanditHailRange = 60f;       // it closes to conversation range before demanding
    private const float BanditShipApproachSpeed = 9f;
    private const float BanditShipLeaveSpeed = 12f;
    private const float BanditWarpInDistance = 220f; // warps in well outside engage range — the approach is the warning
    private const float BanditWarpOutDistance = 320f;
    private const double BanditAmbushDelayMin = 30.0; // seconds after entry before the ambush can drop in
    private const double BanditAmbushDelayMax = 90.0;

    /// <summary>Whether bandit ships may operate at all: bandits on, survival, space combat live, ship
    /// weapons usable against NPCs. Every leg of this keeps the player ABLE to fight back — the hard lesson
    /// from the unkillable-UFO bug. The Guardian's defeat no longer switches raiders off galaxy-wide
    /// (that also killed the raider bounty for good, #1206) — see <see cref="BanditShipsAllowedIn"/>.</summary>
    private bool BanditShipsAllowed => BanditsActive
        && Rules.SpaceCombat is SpaceCombatMode.PvE or SpaceCombatMode.Both
        && Rules.ShipWeapons is not (ShipWeaponMode.Off or ShipWeaponMode.MiningOnly);

    /// <summary>Whether bandit ships may operate in the given star system: the rules above AND the system
    /// rolls as pirate space — AND, once the galaxy is pacified (Remnant Protocol, #1206), only a genuine
    /// pirate haven still harbours raiders, so the post-game keeps one place where the raider bounty can
    /// be earned without the whole galaxy staying hostile.</summary>
    private bool BanditShipsAllowedIn(string systemId)
        => BanditShipsAllowed
           && BanditSystem(systemId)
           && (!_storyState.GuardianDefeated || SystemArchetypeOf(systemId) == SystemArchetype.PirateHaven);

    /// <summary>Deterministic "pirate space" flag per star system (trader-traffic pattern): roughly a
    /// quarter of all systems, always the same ones for a given save. With system variance (#547) the
    /// archetype tilts the odds — a Pirate Haven IS pirate space, patrolled hub space almost never is;
    /// Standard keeps the classic 25 so pre-variance saves are untouched.</summary>
    private bool BanditSystem(string systemId)
    {
        if (string.IsNullOrEmpty(systemId))
        {
            return false;
        }

        int threshold = SystemArchetypeOf(systemId) switch
        {
            SystemArchetype.PirateHaven => 100,
            SystemArchetype.Belt => 35, // good ambush cover between the rocks
            SystemArchetype.Hub => 5,
            SystemArchetype.Desolate => 15,
            SystemArchetype.LoneGiant => 20,
            _ => 25,
        };
        return (int)(((ulong)(_meta.Seed ^ WorldGenerator.StableHash("banditspace:" + systemId))) % 100) < threshold;
    }

    private string SystemIdOfInstance(SpaceInstance instance)
    {
        string locationId = instance.Id.StartsWith("space:", System.StringComparison.Ordinal)
            ? instance.Id.Substring(6)
            : instance.Id;
        return _galaxy.FindBody(locationId)?.SystemId ?? string.Empty;
    }

    private void TickBanditShips(SpaceInstance instance, double dt)
    {
        // Roll the ambush dice exactly once per instance (i.e. per flight from this body).
        if (!instance.BanditRolled)
        {
            instance.BanditRolled = true;
            instance.BanditAmbushAt = 0;
            if (BanditShipsAllowedIn(SystemIdOfInstance(instance)))
            {
                double chance = Rules.Bandits switch
                {
                    AlienActivity.Rare => 0.15,
                    AlienActivity.Normal => 0.30,
                    AlienActivity.Frequent => 0.50,
                    AlienActivity.Extreme => 0.70,
                    _ => 0.0,
                };
                // #547: the world's Danger option scales the ambush odds on top of the rule slider
                // (Normal = ×1.0, i.e. exactly the old chance; Off disables ambushes entirely).
                chance = System.Math.Min(0.9, chance * _meta.Description.Danger.DangerFactor());
                if (chance > 0 && AnyPilotHoldsShipBounty(instance))
                {
                    chance = 1.0; // #731: an accepted raider bounty guarantees the encounter it asks for
                }

                if (_banditRng.NextDouble() < chance)
                {
                    instance.BanditAmbushAt = _uptime + BanditAmbushDelayMin
                        + _banditRng.NextDouble() * (BanditAmbushDelayMax - BanditAmbushDelayMin);
                }
            }
        }

        // The delayed warp-in: reads as an ambush, and leaves room for VEGA's sector warning to land first.
        if (instance.BanditAmbushAt > 0 && _uptime >= instance.BanditAmbushAt && instance.BanditShipId.Length == 0)
        {
            instance.BanditAmbushAt = 0;
            if (BanditShipsAllowedIn(SystemIdOfInstance(instance)))
            {
                SpawnBanditShip(instance);
            }
        }

        if (instance.BanditShipId.Length == 0)
        {
            return;
        }

        var raider = instance.Entities.FirstOrDefault(e => e.Id == instance.BanditShipId);
        if (raider is null)
        {
            instance.Structures.Remove(RaiderStructureId(instance.BanditShipId)); // #2357: no orphaned hull for late joiners
            instance.BanditShipId = string.Empty;
            return;
        }

        var mark = FirstPilotIn(instance);

        switch (raider.BanditPhase)
        {
            case BanditPhase.Approach:
                {
                    if (mark is null)
                    {
                        BeginBanditShipLeave(instance, raider);
                        break;
                    }

                    float distSq = raider.Position.DistanceSquared(instance.ShipPosition);
                    if (distSq <= BanditHailRange * BanditHailRange)
                    {
                        BeginBanditShipDemand(instance, raider, mark);
                        break;
                    }

                    StepToward(raider, instance.ShipPosition, BanditShipApproachSpeed, dt, stopAt: BanditHailRange * 0.9f);
                    break;
                }

            case BanditPhase.Demanding:
                {
                    if (mark is null || mark.Bandit.BanditDemandId == 0 || !mark.Bandit.BanditDemandFromShip)
                    {
                        // The pilot vanished (landed/disconnected) mid-hail — call it off.
                        BeginBanditShipLeave(instance, raider);
                        break;
                    }

                    if (_uptime > mark.Bandit.BanditDemandDeadline)
                    {
                        ResolveBanditShipDemand(mark, comply: false, outcome: "expired");
                    }

                    break; // holds position while the ultimatum runs
                }

            case BanditPhase.Fighting:
                // MoveSpaceHostiles + the engage-range damage aura handle a hostile raider like any UFO.
                break;

            case BanditPhase.Leaving:
                {
                    var away = AwayFrom(instance.ShipPosition, raider.Position);
                    raider.Position = new Vector3f(
                        raider.Position.X + away.X * (float)(BanditShipLeaveSpeed * dt),
                        raider.Position.Y + away.Y * (float)(BanditShipLeaveSpeed * dt),
                        raider.Position.Z + away.Z * (float)(BanditShipLeaveSpeed * dt));
                    FaceCourse(raider, away.X, away.Z);
                    if (raider.Position.DistanceSquared(instance.ShipPosition) >= BanditWarpOutDistance * BanditWarpOutDistance)
                    {
                        BroadcastWarpFx(instance, raider.Position, arriving: false);
                        instance.Entities.Remove(raider);
                        instance.Structures.Remove(RaiderStructureId(raider.Id)); // #2357: its hull leaves with it
                        instance.BanditShipId = string.Empty;
                        BroadcastToInstance(instance, new SpaceEntityDestroyed { Id = raider.Id });
                        BroadcastSpaceState(instance);
                    }

                    break;
                }
        }

        // Stream the raider's own movement (#756): Approach/Leaving run OUTSIDE MoveSpaceHostiles (the
        // raider isn't hostile in those phases), so its motion never triggered the hostile sync — clients
        // saw it frozen at the warp-in point, then teleporting to the hail distance. Same cadence as the
        // hostile/trader throttles. The warp-out above clears BanditShipId, which also stops this.
        if (instance.BanditShipId.Length > 0 && raider.BanditPhase is BanditPhase.Approach or BanditPhase.Leaving)
        {
            instance.BanditSyncTimer += dt;
            if (instance.BanditSyncTimer >= 0.2)
            {
                instance.BanditSyncTimer = 0;
                BroadcastSpaceState(instance);
            }
        }
    }

    /// <summary>The pilot a raider hails: the first one present it may threaten — never a Sandbox (or god-mode) pilot
    /// (<see cref="SpaceQuarry"/>, #2712), whom "comply" would rob as surely as a refusal is harmless.</summary>
    private PlayerSession? FirstPilotIn(SpaceInstance instance)
    {
        foreach (var playerId in instance.Players)
        {
            if (FindSessionByPlayerId(playerId) is { } s && SpaceQuarry(playerId))
            {
                return s;
            }
        }

        return null;
    }

    private void SpawnBanditShip(SpaceInstance instance)
    {
        // Warp in on a random bearing well outside engage range, roughly at ship height.
        double ang = _banditRng.NextDouble() * System.Math.PI * 2.0;
        var pos = new Vector3f(
            instance.ShipPosition.X + (float)System.Math.Cos(ang) * BanditWarpInDistance,
            instance.ShipPosition.Y + (float)(_banditRng.NextDouble() * 20.0 - 10.0),
            instance.ShipPosition.Z + (float)System.Math.Sin(ang) * BanditWarpInDistance);

        var raider = NewEnemy(EnemyCatalog.BanditShip, EnemyTiers.Normal, CombatEntityKind.BanditShip, pos); // #2971: data/enemies.json
        raider.Name = NameGenerator.Person(_banditRng);
        raider.Hostile = false; // it talks first
        raider.BanditPhase = BanditPhase.Approach;
        FaceCourse(raider, instance.ShipPosition.X - pos.X, instance.ShipPosition.Z - pos.Z);

        // #2357: a REAL hull from the content ship designs (the trader path), in raider livery; its hull points grow
        // with the design, so a hammerhead raider is a longer fight than a scout — never a wall, though.
        SpaceStructure? hull = null;
        if (PickRaiderDesign() is { } design)
        {
            hull = BuildNpcShipStructure(RaiderStructureId(raider.Id), design.Key);
            if (hull.Cells.Count > 0)
            {
                ApplyRaiderLivery(hull);
                hull.Position = pos;
                var tier = _content.Enemy(EnemyCatalog.BanditShip).Tier(EnemyTiers.Normal);
                raider.Hull = raider.HullMax = System.Math.Clamp(40f + hull.HullCellCount / 6f, tier.Hull, System.Math.Max(tier.Hull, tier.HullMax));
            }
            else
            {
                hull = null; // no hull block in content → the client keeps its built model
            }
        }

        instance.Entities.Add(raider);
        instance.BanditShipId = raider.Id;
        if (hull is not null)
        {
            instance.Structures[hull.Id] = hull;
            foreach (var pid in instance.Players)
            {
                if (FindSessionByPlayerId(pid) is { } s)
                {
                    SendShipDesign(s, hull, "ship_remote");
                }
            }
        }

        BroadcastWarpFx(instance, pos, arriving: true, raider: true);
        BroadcastSpaceState(instance);
    }

    private void BeginBanditShipDemand(SpaceInstance instance, CombatEntity raider, PlayerSession mark)
    {
        if (mark.Bandit.BanditDemandId != 0)
        {
            return; // some other hold-up is already on this player's screen — wait a tick
        }

        SetCurrent(mark); // pin the ship cursor so the demand sees THIS pilot's cargo hold
        var demand = BuildBanditDemand(mark.State, includeCargo: true);
        if (demand.Count == 0)
        {
            // Empty hold, empty pockets: not worth the fuel. It scans you and warps off.
            BeginBanditShipLeave(instance, raider);
            return;
        }

        raider.BanditPhase = BanditPhase.Demanding;
        raider.BanditTargetId = mark.State.PlayerId;
        StartBanditDemand(mark, raider.Id, demand, fromShip: true, banditName: raider.Name,
            lineKey: "bandit.line.hail" + (StableHashing.Index(raider.Id, 3) + 1)); // #2687: well-mixed, no 1-2-3 cycle over spawns
        SendVegaLine(mark, "vega.sys.bandit_hail", 3);
    }

    /// <summary>Resolves the pending SHIP demand for this player (comply/refuse/expired).</summary>
    private void ResolveBanditShipDemand(PlayerSession session, bool comply, string? outcome = null)
    {
        if (!_playerInstance.TryGetValue(session.State.PlayerId, out var instanceId)
            || !_spaceInstances.TryGetValue(instanceId, out var instance))
        {
            ClearBanditDemand(session);
            return;
        }

        var raider = instance.Entities.FirstOrDefault(e => e.Id == session.Bandit.BanditDemandBanditId);
        if (raider is null)
        {
            ClearBanditDemand(session);
            return;
        }

        if (comply)
        {
            SetCurrent(session); // the payment comes out of THIS pilot's inventory + cargo
            TakeBanditPayment(session, raider, includeCargo: true);
            BeginBanditShipLeave(instance, raider);
        }
        else
        {
            raider.Hostile = true;
            raider.BanditPhase = BanditPhase.Fighting;
        }

        SendBanditResult(session, outcome ?? (comply ? "paid" : "refused"));
        ClearBanditDemand(session);
        BroadcastSpaceState(instance);
    }

    private void BeginBanditShipLeave(SpaceInstance instance, CombatEntity raider)
    {
        raider.BanditPhase = BanditPhase.Leaving;
        raider.Hostile = false;
        BroadcastSpaceState(instance);
    }

    /// <summary>Shooting the hailing raider IS an answer: the hold-up resolves as refused, the fight is on.</summary>
    private void OnBanditShipAttacked(SpaceInstance instance, CombatEntity raider)
    {
        var mark = raider.BanditTargetId.Length > 0 ? FindSessionByPlayerId(raider.BanditTargetId) : FirstPilotIn(instance);
        if (mark is not null && mark.Bandit.BanditDemandId != 0 && mark.Bandit.BanditDemandBanditId == raider.Id)
        {
            SendBanditResult(mark, "refused");
            ClearBanditDemand(mark);
        }

        raider.Hostile = true;
        raider.BanditPhase = BanditPhase.Fighting;
    }

    /// <summary>The raider blew up: close any open hold-up UI (the ship broke apart — "destroyed", not "fled"; the
    /// raider explodes by decision), drop its hull structure and free the instance slot.</summary>
    private void OnBanditShipKilled(SpaceInstance instance, CombatEntity raider)
    {
        var mark = raider.BanditTargetId.Length > 0 ? FindSessionByPlayerId(raider.BanditTargetId) : FirstPilotIn(instance);
        if (mark is not null && mark.Bandit.BanditDemandId != 0 && mark.Bandit.BanditDemandBanditId == raider.Id)
        {
            SendBanditResult(mark, "destroyed");
            ClearBanditDemand(mark);
        }

        instance.Structures.Remove(RaiderStructureId(raider.Id)); // #2357 (the combat debris was cut from it already)
        if (instance.BanditShipId == raider.Id)
        {
            instance.BanditShipId = string.Empty;
        }
    }

    private static void StepToward(CombatEntity e, Vector3f target, float speed, double dt, float stopAt)
    {
        float dx = target.X - e.Position.X;
        float dy = target.Y - e.Position.Y;
        float dz = target.Z - e.Position.Z;
        float dist = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (dist <= stopAt || dist < 0.001f)
        {
            return;
        }

        float step = System.Math.Min((float)(speed * dt), dist - stopAt);
        e.Position = new Vector3f(e.Position.X + dx / dist * step, e.Position.Y + dy / dist * step, e.Position.Z + dz / dist * step);
        FaceCourse(e, dx, dz);
    }

    /// <summary>#2357: turns an entity's heading toward a horizontal course (degrees about Y, the client's Euler Y —
    /// the same convention as a trader's <c>Yaw</c>). A zero course leaves the heading alone.</summary>
    internal static void FaceCourse(CombatEntity e, float dx, float dz)
    {
        if (dx * dx + dz * dz > 1e-6f)
        {
            e.Yaw = (float)(System.Math.Atan2(dx, dz) * (180.0 / System.Math.PI));
        }
    }

    /// <summary>The raider's hull design (#2357): any content ship with a layout except the starter, weighted toward
    /// the smaller hulls — a scout raider is the common sight, a hammerhead pirate a rare one.</summary>
    private ShipDefinition? PickRaiderDesign()
    {
        var pool = RaiderDesignPool();
        if (pool.Count == 0)
        {
            return null;
        }

        int Weight(ShipDefinition d) => System.Math.Max(1, 600 - (_content.GetShipLayout(d.Layout)?.Cells.Count ?? 0)) * UserShipWeight(d);
        int roll = _banditRng.Next(pool.Sum(Weight));
        foreach (var d in pool)
        {
            roll -= Weight(d);
            if (roll < 0)
            {
                return d;
            }
        }

        return pool[pool.Count - 1];
    }

    /// <summary>The raider candidates: the shipped designs with a layout but the starter (key order), then the user ships with
    /// the <c>npc</c> use (#3520) — appended, so a server without user ships draws exactly as before. A wreck-only ship
    /// (#4433: the Guardian drone, the Guardian UFO) is never a raider's, nor is one with an open cockpit (#4784).</summary>
    private List<ShipDefinition> RaiderDesignPool()
    {
        var pool = _content.Ships.Values
            .Where(s => s.Key != "starter" && s.InSharedPools && _content.GetShipLayout(s.Layout) is { Cells.Count: > 0 })
            .OrderBy(s => s.Key, System.StringComparer.Ordinal)
            .ToList();
        pool.AddRange(NpcUserShipDesigns(landing: false));
        return pool;
    }

    /// <summary>Dyes a hull in raider colours (#2357): every tintable plating cell near-black, the outermost cells of
    /// each upper row rust-red — a band along the flanks. Dye rides the design message the client already meshes, so
    /// no client paint rule is needed; glass, lights and nozzles keep their look.</summary>
    private void ApplyRaiderLivery(SpaceStructure hull)
    {
        if (hull.Cells.Count == 0)
        {
            return;
        }

        int maxY = hull.Cells.Keys.Max(c => c.Y);
        int bandFrom = (maxY + 1) / 2;
        var rows = new Dictionary<(int Y, int Z), (int MinX, int MaxX)>();
        foreach (var c in hull.Cells.Keys)
        {
            if (hull.Trim?.IsPart(c) == true)
            {
                continue; // #4762: the outline is the hull's, not that of a pipe on it
            }

            rows[(c.Y, c.Z)] = rows.TryGetValue((c.Y, c.Z), out var r)
                ? (System.Math.Min(r.MinX, c.X), System.Math.Max(r.MaxX, c.X))
                : (c.X, c.X);
        }

        foreach (var kv in hull.Cells.ToList())
        {
            if (_content.BlockById(kv.Value) is not { Tintable: true })
            {
                continue;
            }

            var row = rows.TryGetValue((kv.Key.Y, kv.Key.Z), out var span) ? span : (MinX: int.MinValue, MaxX: int.MinValue);
            bool trim = kv.Key.Y >= bandFrom && (kv.Key.X == row.MinX || kv.Key.X == row.MaxX);
            int glow = hull.Mods.TryGetValue(kv.Key, out var m) ? m.Glow : 0;
            hull.Mods[kv.Key] = (trim ? RaiderTrimDye : RaiderHullDye, glow);
        }
    }

    private static Vector3f AwayFrom(Vector3f from, Vector3f pos)
    {
        float dx = pos.X - from.X;
        float dy = pos.Y - from.Y;
        float dz = pos.Z - from.Z;
        float len = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        return len < 0.001f ? new Vector3f(1f, 0f, 0f) : new Vector3f(dx / len, dy / len, dz / len);
    }

    // ---------------- VEGA pre-briefing (education BEFORE the first encounter) ----------------

    private const string BanditBriefMilestone = "vega:hint:bandit_brief";

    /// <summary>Called on entering space: VEGA warns about pirate space BEFORE any raider appears — the
    /// very first time with a full briefing (what bandits want, that paying is a safe option), afterwards
    /// with a short per-entry sector warning. Never fires where bandit ships can't spawn anyway.</summary>
    private void ShipAiBanditSectorWarning(PlayerSession session, SpaceInstance instance)
    {
        if (!BanditShipsAllowedIn(SystemIdOfInstance(instance)))
        {
            return;
        }

        var p = session.State;
        // The briefing is an advisor line: with the hints muted it waits for a later sector (#2462, B31) instead of
        // burning unseen — the short system warning still goes out.
        if (!p.Milestones.Contains(BanditBriefMilestone) && !HintMutedFor(session, 1))
        {
            p.Milestones.Add(BanditBriefMilestone);
            SendVegaLine(session, "vega.brief.bandits", 1);
        }
        else
        {
            SendVegaLine(session, "vega.sys.bandit_sector", 3);
        }
    }

    /// <summary>Called from the ground tick, once per world per session: VEGA warns a landing player that
    /// this world has bandit activity (camp scans / robber reports) BEFORE anyone walks up to them. The
    /// first-ever warning uses the full briefing so the child knows the rules of a hold-up in advance.</summary>
    private void ShipAiBanditGroundWarning(PlayerSession session, bool hasCamps)
    {
        if (!session.Bandit.BanditBriefedWorlds.Add(_world.LocationId))
        {
            return; // this world was already announced this session
        }

        var p = session.State;
        if (!p.Milestones.Contains(BanditBriefMilestone) && !HintMutedFor(session, 1)) // #2462 (B31): never burned unseen
        {
            p.Milestones.Add(BanditBriefMilestone);
            SendVegaLine(session, "vega.brief.bandits", 1);
        }
        else
        {
            SendVegaLine(session, hasCamps ? "vega.sys.bandit_camp_near" : "vega.sys.bandit_region", 1);
        }
    }

    // ---------------- Test hooks ----------------

    /// <summary>Test/util: whether a system id rolls as pirate space for this save.</summary>
    public bool BanditSystemForTest(string systemId) => BanditSystem(systemId);

    public bool BanditShipsAllowedInForTest(string systemId) => BanditShipsAllowedIn(systemId);

    public SystemArchetype SystemArchetypeForTest(string systemId) => SystemArchetypeOf(systemId);

    /// <summary>Test/util: force-spawn the bandit ship ambush in the player's current instance.</summary>
    public void SpawnBanditShipForTest(string playerId)
    {
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance))
        {
            SpawnBanditShip(instance);
        }
    }

    /// <summary>Test/util: the live bandit-ship entity in the player's instance (null = none).</summary>
    public CombatEntity? BanditShipForTest(string playerId)
        => _playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance)
            ? instance.Entities.FirstOrDefault(e => e.Kind == CombatEntityKind.BanditShip)
            : null;

    /// <summary>Test/util: advance only the bandit-ship logic of the player's instance.</summary>
    public void TickBanditShipsForTest(string playerId, double dt)
    {
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance))
        {
            TickBanditShips(instance, dt);
        }
    }
}

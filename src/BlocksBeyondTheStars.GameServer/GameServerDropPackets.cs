// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Ground drop packets (#853): the small block bundles a full inventory leaves lying in the world.
/// <para>
/// Mining used to be <b>refused</b> outright once the backpack (and the cargo hold, when aboard) was full —
/// <c>BreakBlockAt</c> checked <see cref="MaterialPool.CanFit"/> and left the block standing, because there
/// was nowhere in the world to put the overflow without destroying it (#600/#607, "Items futsch"). This file
/// is that missing place: the block always breaks, whatever does not fit spills onto the ground, and the
/// player walks back over it later to get it back.
/// </para>
/// <para>
/// Two rules make it bearable rather than a carpet of litter: packets <b>stack</b> (a nearby packet absorbs
/// further overflow instead of a new one spawning per mined block), and they are collected
/// <b>automatically</b> by <see cref="TickDropPackets"/> as soon as a player with room walks near.
/// </para>
/// <para>
/// A packet is a <see cref="StoredContainer"/> with <see cref="DropPacketKind"/> — the container store is
/// already generic over its kind in all three repositories, so packets persist across a reload with no
/// schema change and no save migration. They are kept OUT of <c>ContainerList</c> (see
/// <c>BroadcastContainers</c>) so they never hijack the crate/capsule loot prompt, and travel on their own
/// <see cref="DropPacketList"/> message instead.
/// </para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Container kind that marks a ground drop packet (vs. "crate" / "salvage_capsule").</summary>
    internal const string DropPacketKind = "drop";

    /// <summary>How far a spill looks for an existing packet to merge into. Generous enough that a whole
    /// tunnel section's overflow lands in one bundle rather than one per cell.</summary>
    private const float DropMergeRadius = 3.5f;

    /// <summary>How close a player has to be for a packet to flow back into their inventory by itself.</summary>
    private const float DropPickupRadius = 2.5f;

    /// <summary>Distinct item keys one packet holds before a spill starts a new packet. Counts within a stack
    /// are unbounded — that IS the stacking requirement.</summary>
    private const int MaxStacksPerDropPacket = 12;

    /// <summary>Packets a single body may carry. At the cap a spill merges into the nearest packet whatever
    /// the distance, so the count stays bounded and nothing is ever destroyed.</summary>
    private const int MaxDropPacketsPerWorld = 64;

    /// <summary>Seconds between auto-pickup sweeps (4 Hz). Fast enough to feel instant when walking over a
    /// packet, cheap enough that a full inventory standing on one costs nothing.</summary>
    private const double DropPacketSweepInterval = 0.25;

    /// <summary>How long a CREATURE-LOOT packet lies around (#1312), in seconds of uptime with a player on the
    /// world. Maintainer decision: only creature kills expire — the meat-and-gland carpet around a base is
    /// renewable; mining overflow keeps the #853 promise that nothing is ever destroyed.</summary>
    private const double LootPacketLifetime = 300.0;

    /// <summary>How often a loot packet's remaining lifetime is written back to the store. Per tick would be
    /// one SQLite write per packet per tick; a restart mid-lifetime resumes within this much.</summary>
    private const double LootLifetimeCheckpoint = 30.0;

    /// <summary>Lifetime of a creature-loot packet that hovers over lava or sits in fire (#1753). A trench
    /// kill leaves its bundle one cell above the melt where nobody can reach it without stepping in; letting
    /// it lie the full five minutes only litters the moat. Mining overflow keeps its immortality even there.</summary>
    private const double LootOverFireLifetime = 60.0;

    /// <summary>Seconds between footing checks (#1752): a packet whose support was mined, blasted, burnt or
    /// drained away falls the next second instead of hanging in the air forever. One block read per packet.</summary>
    private const double DropResettleInterval = 1.0;

    /// <summary>Only packets this close to a joined player re-check their footing — their chunks are resident
    /// anyway, so the read costs nothing, while a bundle on the far side of the planet must not drag its chunk
    /// into memory once a second. A legacy floater heals the moment somebody comes near it.</summary>
    private const float DropResettleRadius = 64f;

    /// <summary>How far below a spill origin a packet falls looking for support (#1311): an air kill used to
    /// leave the bundle hanging at the flier's altitude.</summary>
    private const int DropFallScan = 32;

    // Per world (#1367): a server-global counter let one world's checkpoint tick reset another's, so a packet
    // could go a whole lifetime between writes.
    private double _sinceLootCheckpoint { get => _worlds.Active.SinceLootCheckpoint; set => _worlds.Active.SinceLootCheckpoint = value; }

    /// <summary>A creature-loot packet (expires) vs. a mining/other packet (never does). The two kinds never
    /// merge, so a loot spill can never drag mining overflow to its grave.</summary>
    private static bool IsLootPacket(StoredContainer c) => c.LifetimeLeft > 0;

    /// <summary>Ground drop packets on the active world (tests + inspection).</summary>
    public IReadOnlyList<StoredContainer> DropPackets
        => _containers.Where(c => c.Kind == DropPacketKind).ToList();

    /// <summary>
    /// Puts items that found no room anywhere onto the ground at <paramref name="origin"/>: merged into a
    /// nearby packet when there is one, otherwise as a new packet. Merging is by <b>exact item key</b>, so a
    /// dyed/glowing/shaped variant (composite <c>ItemKey</c>) keeps its own stack instead of dissolving into
    /// the plain material.
    /// </summary>
    private void SpillToGround(Vector3i origin, IEnumerable<ItemAmount> items, bool creatureLoot = false)
    {
        var pending = items.Where(i => i.Count > 0 && !string.IsNullOrEmpty(i.Item)).ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var cell = SettleDropCell(origin);
        bool changed = false;
        foreach (var amount in pending)
        {
            var packet = FindOrCreatePacket(cell, amount.Item, creatureLoot);
            if (creatureLoot)
            {
                // #1350: fresh loot merged into an aging packet used to inherit ITS timer — a kill next to a
                // 4:50-old bundle vanished with it ten seconds later. The merge restarts the clock instead.
                packet.LifetimeLeft = System.Math.Max(packet.LifetimeLeft, LootPacketLifetime);
                CapLootOverFire(packet);
            }

            var stack = packet.Items.FirstOrDefault(s => s.Item == amount.Item);
            if (stack is null)
            {
                packet.Items.Add(new ItemStack(amount.Item, amount.Count));
            }
            else
            {
                stack.Count += amount.Count;
            }

            _repo.SaveContainer(packet);
            changed = true;
        }

        if (changed)
        {
            BroadcastDropPackets();
        }
    }

    /// <summary>Convenience overload for the single-item spill sites.</summary>
    private void SpillToGround(Vector3i origin, string item, int count)
        => SpillToGround(origin, new[] { new ItemAmount(item, count) });

    /// <summary>
    /// Spills whatever a pool could not store since its last spill — the overflow-aware companion to
    /// <see cref="WarnIfPoolOverflowed"/> for events that cannot be refused after the fact (a creature is
    /// already dead, a wreck already burst). Nothing is lost; the player is still told where it went.
    /// </summary>
    private void SpillPoolOverflow(PlayerSession session, MaterialPool pool, Vector3i origin, bool creatureLoot = false)
    {
        var leftovers = pool.TakeLeftovers();
        if (leftovers.Count == 0)
        {
            return;
        }

        SpillToGround(origin, leftovers, creatureLoot);
        NotifyDropped(session);
    }

    /// <summary>The throttled "it is on the ground, come back for it" toast — same cadence and channel as the
    /// old "backpack full" hint it replaces (#600), because one drill swing can overflow on a dozen blocks.</summary>
    private void NotifyDropped(PlayerSession session)
    {
        if (_uptime < session.Throttles.NextInventoryFullHintAt)
        {
            return;
        }

        session.Throttles.NextInventoryFullHintAt = _uptime + InventoryFullHintCooldown;
        Send(session, new ServerMessage { Text = "@dropped_on_ground" });
    }

    /// <summary>The packet a spill of <paramref name="item"/> at <paramref name="cell"/> belongs in: the
    /// nearest one OF THE SAME KIND (loot vs. mining — #1312, the kinds never mix) within
    /// <see cref="DropMergeRadius"/> that already carries the key or still has a free stack slot. Falls back
    /// to a new packet — or, at that kind's cap, to the nearest packet of the kind at ANY distance (a bounded
    /// pile beats destroying the items).</summary>
    private StoredContainer FindOrCreatePacket(Vector3i cell, string item, bool creatureLoot)
    {
        var center = Center(cell);
        StoredContainer? best = null;
        double bestSq = DropMergeRadius * DropMergeRadius;
        int count = 0;

        foreach (var c in _containers)
        {
            if (c.Kind != DropPacketKind || IsLootPacket(c) != creatureLoot)
            {
                continue;
            }

            count++;
            if (!HasRoomFor(c, item))
            {
                continue;
            }

            double sq = WrapDistSq(center, Center(c.Position));
            if (sq <= bestSq)
            {
                bestSq = sq;
                best = c;
            }
        }

        if (best is not null)
        {
            return best;
        }

        if (count < MaxDropPacketsPerWorld)
        {
            var packet = new StoredContainer
            {
                Id = "drop_" + System.Guid.NewGuid().ToString("N"),
                Planet = _world.LocationId,
                Kind = DropPacketKind,
                Position = cell,
                Items = new List<ItemStack>(),
                LifetimeLeft = creatureLoot ? LootPacketLifetime : 0,
            };

            _containers.Add(packet);
            return packet;
        }

        // At the cap: pour into the nearest packet of the kind regardless of distance and stack budget. Items
        // are never destroyed — the world just stops growing new bundles.
        return _containers
            .Where(c => c.Kind == DropPacketKind && IsLootPacket(c) == creatureLoot)
            .OrderBy(c => WrapDistSq(center, Center(c.Position)))
            .First();
    }

    private static bool HasRoomFor(StoredContainer packet, string item)
        => packet.Items.Count < MaxStacksPerDropPacket || packet.Items.Any(s => s.Item == item);

    /// <summary>Where a packet actually comes to rest: the mined cell itself when it is free, otherwise the
    /// first free cell above it (a spill from a block broken under water/inside a wall must not end up
    /// entombed). Falls back to the origin — a packet is collected by proximity, not by line of sight.
    /// A free cell then FALLS (#1311): down through air to the first cell with something under it — solid or
    /// fluid, so a kill over a lake leaves the bundle on the surface, not on the seabed. An air kill used to
    /// leave the packet hanging at the flier's altitude ("Blöcke hängen überall im Himmel"). "Free" and
    /// "something under it" follow the colliding rule (#1367): grass, a torch or a ladder is neither a wall nor
    /// a floor, so a kill over a meadow leaves the bundle IN the grass on the ground, not a cell above it.</summary>
    private Vector3i SettleDropCell(Vector3i origin)
    {
        for (int dy = 0; dy <= 2; dy++)
        {
            var cell = new Vector3i(origin.X, origin.Y + dy, origin.Z);
            if (!WithinBuildHeight(cell.Y))
            {
                break;
            }

            if (DropCellFree(cell))
            {
                return Fall(cell);
            }
        }

        return origin;
    }

    /// <summary>A cell a packet may lie in: air or a walk-through prop (small flora, torch, lantern, ladder);
    /// fluids and real blocks are not (<see cref="IsCollidingBlock"/>, the walking body's rule).</summary>
    private bool DropCellFree(Vector3i cell) => !IsCollidingBlock(_world.GetBlock(cell), fluidsPass: false, foliagePasses: false);

    /// <summary>The lowest free cell in the column at or below <paramref name="cell"/> within
    /// <see cref="DropFallScan"/> whose cell below is a real block or a fluid. Runs out of scan → stays.</summary>
    private Vector3i Fall(Vector3i cell)
    {
        var at = cell;
        for (int i = 0; i < DropFallScan; i++)
        {
            var below = new Vector3i(at.X, at.Y - 1, at.Z);
            if (!WithinBuildHeight(below.Y) || !DropCellFree(below))
            {
                return at;
            }

            at = below;
        }

        return at;
    }

    private static Vector3f Center(Vector3i cell) => new(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);

    /// <summary>
    /// Pours nearby packets back into the players standing over them (4 Hz). Personal inventory first, cargo
    /// hold when aboard; a packet keeps whatever still does not fit and only disappears once empty. A player
    /// whose inventory is full is a pure no-op — no inventory push, no broadcast — so mining on with a full
    /// pack costs nothing extra.
    /// </summary>
    private void TickDropPackets(double dt)
    {
        _worlds.Active.SinceDropSweep += dt;
        if (_worlds.Active.SinceDropSweep < DropPacketSweepInterval)
        {
            return;
        }

        double elapsed = _worlds.Active.SinceDropSweep;
        _worlds.Active.SinceDropSweep = 0;
        if (!_containers.Any(c => c.Kind == DropPacketKind))
        {
            return;
        }

        bool anyRemoved = AgeLootPackets(elapsed);
        anyRemoved |= ResettleDropPackets(elapsed);
        foreach (var session in JoinedInActiveWorld())
        {
            if (session.Watching || session.OtherSide || OffGround(session)) // #3905: nor does a player over there; #4790: nor a pilot overhead
            {
                continue; // a watcher's flying camera picks nothing up — an observing admin's as little as a fallen player's (#3765)
            }

            SetCurrent(session); // per-player ship cursor: the cargo hold we spill into must be THEIR ship's
            bool tookAnything = false;
            bool fetched = false;

            foreach (var packet in _containers.Where(c => c.Kind == DropPacketKind).ToList())
            {
                if (ThrownFoodBlocksPickup(session, packet))
                {
                    continue; // #2018: the piece you just threw to the herd is theirs for a few seconds — not yours, nor your pet's
                }

                // #1210: a packet in the player's own reach — or in reach of one of THEIR present companions
                // (fetch: the pet carries it over; owner-only, owner within leash range) — pours into their pool.
                bool ownReach = WrapDistSq(session.State.Position, Center(packet.Position)) <= DropPickupRadius * DropPickupRadius;
                if (!ownReach && !CompanionFetches(session, Center(packet.Position)))
                {
                    continue;
                }

                var pool = new MaterialPool(_content, session.State, _ship);
                var kept = new List<ItemStack>();
                bool took = false;
                foreach (var stack in packet.Items)
                {
                    if (stack.IsEmpty)
                    {
                        continue;
                    }

                    int leftover = pool.Add(stack.Item, stack.Count);
                    if (leftover < stack.Count)
                    {
                        took = true;
                    }

                    if (leftover > 0)
                    {
                        kept.Add(new ItemStack(stack.Item, leftover));
                    }
                }

                if (!took)
                {
                    continue; // full pack standing on a packet — leave it exactly as it was
                }

                tookAnything = true;
                fetched |= !ownReach;
                packet.Items = kept;
                if (packet.Items.Count == 0)
                {
                    _containers.Remove(packet);
                    _repo.DeleteContainer(packet.Id);
                }
                else
                {
                    _repo.SaveContainer(packet);
                }

                anyRemoved = true;
            }

            if (tookAnything)
            {
                SendInventory(session);
                if (fetched)
                {
                    ShipAiHintOnce(session, "companion_fetch"); // #1210: VEGA explains the pet's new trick once
                }
            }
        }

        if (anyRemoved)
        {
            BroadcastDropPackets();
        }
    }

    /// <summary>Burns <paramref name="elapsed"/> seconds off every creature-loot packet on the active world
    /// (#1312) — only while a player is actually on it, so a world nobody visits keeps its packets — removing
    /// the ones that ran out and checkpointing the rest every <see cref="LootLifetimeCheckpoint"/>. Returns
    /// true if any packet was removed (caller re-broadcasts).</summary>
    private bool AgeLootPackets(double elapsed)
    {
        if (elapsed <= 0 || !JoinedInActiveWorld().Any())
        {
            return false;
        }

        _sinceLootCheckpoint += elapsed;
        bool checkpoint = _sinceLootCheckpoint >= LootLifetimeCheckpoint;
        if (checkpoint)
        {
            _sinceLootCheckpoint = 0;
        }

        bool removed = false;
        foreach (var packet in _containers.Where(c => c.Kind == DropPacketKind && IsLootPacket(c)).ToList())
        {
            packet.LifetimeLeft -= elapsed;
            if (packet.LifetimeLeft <= 0)
            {
                _containers.Remove(packet);
                _repo.DeleteContainer(packet.Id);
                removed = true;
            }
            else if (checkpoint)
            {
                _repo.SaveContainer(packet);
            }
        }

        return removed;
    }

    /// <summary>Whether a packet lying in <paramref name="cell"/> hovers over lava or sits in / over fire —
    /// the spot nobody can pick it up from (#1753).</summary>
    private bool OverLavaOrFire(Vector3i cell)
    {
        ushort here = _world.GetBlock(cell).Value;
        ushort below = _world.GetBlock(new Vector3i(cell.X, cell.Y - 1, cell.Z)).Value;
        return (_lavaId != 0 && below == _lavaId) || (_fireId != 0 && (here == _fireId || below == _fireId));
    }

    /// <summary>#1753: a creature-loot packet over lava / in fire burns away in <see cref="LootOverFireLifetime"/>
    /// instead of the full lifetime. Never touches an overflow packet (<c>LifetimeLeft == 0</c> stays 0).</summary>
    private void CapLootOverFire(StoredContainer packet)
    {
        if (IsLootPacket(packet) && packet.LifetimeLeft > LootOverFireLifetime && OverLavaOrFire(packet.Position))
        {
            packet.LifetimeLeft = LootOverFireLifetime;
        }
    }

    /// <summary>
    /// #1752: once a second, every packet within <see cref="DropResettleRadius"/> of a joined player re-runs
    /// the settle it got at spill time. Until now <see cref="SettleDropCell"/> ran exactly once: mine the wall
    /// top a bundle landed on, blast the ground under it, let the tongue of water it rested on dry up — and it
    /// hung in the air for good, as did every packet spilled before #1311 taught fresh ones to fall. A packet
    /// that lands on one of the same kind merges into it (the loot/overflow kinds never mix, #1312); one that
    /// lands over lava or fire takes the short lifetime (#1753). Returns true when anything moved.
    /// </summary>
    private bool ResettleDropPackets(double elapsed)
    {
        _worlds.Active.SinceDropResettle += elapsed;
        if (_worlds.Active.SinceDropResettle < DropResettleInterval)
        {
            return false;
        }

        _worlds.Active.SinceDropResettle = 0;
        var anchors = JoinedInActiveWorld().Select(s => s.State.Position).ToList();
        if (anchors.Count == 0)
        {
            return false;
        }

        bool changed = false;
        double radiusSq = DropResettleRadius * DropResettleRadius;
        foreach (var packet in _containers.Where(c => c.Kind == DropPacketKind).ToList())
        {
            if (!_containers.Contains(packet))
            {
                continue; // merged away by an earlier packet of this pass
            }

            var centre = Center(packet.Position);
            if (!anchors.Any(a => WrapDistSq(a, centre) <= radiusSq))
            {
                continue;
            }

            var landing = SettleDropCell(packet.Position);
            if (landing == packet.Position)
            {
                continue;
            }

            bool loot = IsLootPacket(packet);
            var host = _containers.FirstOrDefault(c => c != packet && c.Kind == DropPacketKind && c.Position == landing && IsLootPacket(c) == loot);
            if (host is null)
            {
                packet.Position = landing;
                CapLootOverFire(packet);
                _repo.SaveContainer(packet);
            }
            else
            {
                foreach (var stack in packet.Items.Where(s => !s.IsEmpty))
                {
                    var existing = host.Items.FirstOrDefault(s => s.Item == stack.Item);
                    if (existing is null)
                    {
                        host.Items.Add(new ItemStack(stack.Item, stack.Count));
                    }
                    else
                    {
                        existing.Count += stack.Count;
                    }
                }

                if (loot)
                {
                    host.LifetimeLeft = System.Math.Max(host.LifetimeLeft, packet.LifetimeLeft); // the fresher clock wins (#1350)
                    CapLootOverFire(host);
                }

                _containers.Remove(packet);
                _repo.DeleteContainer(packet.Id);
                _repo.SaveContainer(host);
            }

            changed = true;
        }

        return changed;
    }

    /// <summary>Writes every creature-loot packet's remaining lifetime on every resident world (#1367) — the
    /// shutdown/checkpoint save used to leave up to one <see cref="LootLifetimeCheckpoint"/> of ageing behind.
    /// Called inside <c>SaveAll</c>'s transaction.</summary>
    private void CheckpointLootPackets()
    {
        foreach (var world in _worlds.Loaded)
        {
            foreach (var packet in world.Containers)
            {
                if (packet.Kind == DropPacketKind && IsLootPacket(packet))
                {
                    _repo.SaveContainer(packet);
                }
            }
        }
    }

    private static NetDropPacket ToNetDropPacket(StoredContainer c)
    {
        var top = c.Items.OrderByDescending(s => s.Count).FirstOrDefault();
        return new NetDropPacket
        {
            Id = c.Id,
            X = c.Position.X,
            Y = c.Position.Y,
            Z = c.Position.Z,
            TopItem = top?.Item ?? string.Empty,
            StackCount = c.Items.Count,
            TotalCount = c.Items.Sum(s => s.Count),
        };
    }

    private DropPacketList DropPacketMessage()
        => new() { Packets = _containers.Where(c => c.Kind == DropPacketKind).Select(ToNetDropPacket).ToArray() };

    private void BroadcastDropPackets() => BroadcastToWorld(DropPacketMessage());

    private void SendDropPackets(PlayerSession session) => Send(session, DropPacketMessage());

    // ---------------- Test hooks ----------------

    /// <summary>Test hook: run one auto-pickup sweep on the active world without waiting out the 4 Hz
    /// throttle (the sweep is otherwise only reachable through a timed <see cref="Tick"/>).</summary>
    public void SweepDropPacketsForTest() => TickDropPackets(DropPacketSweepInterval);

    /// <summary>Test hook: drop items on the ground exactly as a full-inventory mine would — or, with
    /// <paramref name="creatureLoot"/>, as a creature kill with a full pack (an expiring packet, #1312).</summary>
    public void SpillToGroundForTest(Vector3i origin, string item, int count, bool creatureLoot = false)
        => SpillToGround(origin, new[] { new ItemAmount(item, count) }, creatureLoot);
}

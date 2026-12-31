// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The space side of the player as the server sent it (#4320): the flight state and its combat status, the ship designs of
    /// the own and the other pilots' ships, the traders' warp flashes, the owned ships, wreck and ship repair, the trade and
    /// docking with another player, a ship visit and the refusal counters the flight view watches. Unity-free, so the rules
    /// run in the headless client tests (the <see cref="StoryClientState"/> precedent); GameBootstrap holds one instance per
    /// world session and forwards its members here under their old names. The flight's poses (Unity vectors), the parked
    /// ships and the events stay in the rig.
    /// </summary>
    public sealed class SpaceClientState
    {
        /// <summary>The most trader warp flashes that wait for the flight view — never let a backlog grow.</summary>
        public const int WarpFxCap = 24;

        // OTHER players' voxel ship designs (Kind "ship_remote", Id "ship:<playerId>"), cached per pilot.
        private readonly Dictionary<string, SpaceShipDesign> _remoteShipDesigns = new Dictionary<string, SpaceShipDesign>();

        /// <summary>#4794: the flight over a planet. It is no space flight, but it begins and ends in one, and it lives as long.</summary>
        public AirborneClientState Air { get; } = new AirborneClientState();

        public ShipCombatStatus? ShipCombat { get; private set; }

        /// <summary>The current space instance (null when not flying).</summary>
        public SpaceState? Space { get; private set; }

        /// <summary>The own ship as a voxel structure (flight view).</summary>
        public SpaceShipDesign? ShipDesign { get; private set; }

        /// <summary>Pending NPC-trader warp flashes, drained by the flight view each frame.</summary>
        public List<SpaceWarpFx> PendingWarpFx { get; } = new List<SpaceWarpFx>();

        public bool InSpace { get; private set; }

        /// <summary>Entered space already airborne (helm) → no take-off animation. Latched on entry only.</summary>
        public bool SpaceSkipLaunch { get; private set; }

        /// <summary>#4798: the ship climbed out of the sky of a planet. Latched on entry only.</summary>
        public bool SpaceFromAir { get; private set; }

        /// <summary>#1614: this flight is an automatic landed-ship transit (not latched — it ends in flight when refused).</summary>
        public bool SpaceAutomaticTransit { get; private set; }

        /// <summary>#1614: …the body it lands on (empty: it ends in flight).</summary>
        public string SpaceTransitDestination { get; private set; } = string.Empty;

        public NetOwnedShip[] OwnedShips { get; private set; } = Array.Empty<NetOwnedShip>();

        /// <summary>Repair progress of the wreck the player is standing in — or, #4438, of the claimable wreck in space the pilot
        /// is at; null once claimed (or flown off / out of space).</summary>
        public WreckRepairStatus? Wreck { get; private set; }

        /// <summary>Own-ship repair readout; null when the ship is fully intact.</summary>
        public ShipRepairStatus? ShipRepair { get; private set; }

        public TradeUpdate? Trade { get; private set; }
        public bool TradeActive { get; private set; }

        /// <summary>A player who has asked to dock with us (awaiting our accept/decline), or empty.</summary>
        public string PendingDockFrom { get; set; } = string.Empty;

        /// <summary>A player who has asked to trade with us (awaiting our accept/decline), or empty (#981).</summary>
        public string PendingTradeFrom { get; set; } = string.Empty;

        public DockStatus? Dock { get; private set; }

        /// <summary>True while docked with another player.</summary>
        public bool Docked => Dock != null && Dock.Docked;

        /// <summary>#2724: docked with a server that can do docking visits — an older server never says so.</summary>
        public bool VisitsSupported => Dock != null && Dock.Docked && Dock.CanVisit;

        /// <summary>#4897: who is in docking range while we walk in our own floating ship; null or without an id = nobody. The
        /// server clears it when we leave, so a world reset does not.</summary>
        public ShipNeighbour? Neighbour { get; private set; }

        /// <summary>#2725: the player whose ship interior we walk in as a guest; empty in our own and on every other world.</summary>
        public string VisitingHost { get; private set; } = string.Empty;

        /// <summary>#2725: true while we are a guest in a docked friend's ship.</summary>
        public bool Visiting => VisitingHost.Length > 0;

        /// <summary>#2724: bumped on every refused ship visit.</summary>
        public int VisitRefusals { get; private set; }

        /// <summary>#3152: bumped on every refused landing.</summary>
        public int LandRefusals { get; private set; }

        /// <summary>The cached voxel design of another player's ship, or null when none arrived yet.</summary>
        public SpaceShipDesign? RemoteShipDesignFor(string playerId)
            => !string.IsNullOrEmpty(playerId) && _remoteShipDesigns.TryGetValue(playerId, out var d) ? d : null;

        public void OnShipCombat(ShipCombatStatus m) => ShipCombat = m;

        /// <summary>The first half of a flight state: true when it enters space (not in space yet) — then the launch flag is
        /// latched here, and the rig latches its poses and plays the hyperjump or rift arrival. Later updates latch nothing.</summary>
        public bool LatchEntry(SpaceState m)
        {
            if (InSpace)
            {
                return false;
            }

            SpaceSkipLaunch = m.SkipLaunch; // latched on entry only (later updates don't re-trigger Enter)
            SpaceFromAir = m.FromAir;
            return true;
        }

        /// <summary>The second half of a flight state: the transit (#1614: not latched — a refused landing ends it in
        /// flight), the state itself, and in space from now on.</summary>
        public void OnSpaceState(SpaceState m)
        {
            SpaceAutomaticTransit = m.AutomaticTransit;
            SpaceTransitDestination = m.TransitDestinationBodyId ?? string.Empty;
        }

        /// <summary>The flight state is current: we are in space.</summary>
        public void EnterSpace(SpaceState m)
        {
            Space = m;
            InSpace = true;
        }

        /// <summary>The flight ended. The hulls of the flight's hostile ships (raiders, hunter shuttles, #4435 every drone and
        /// UFO — keyed <see cref="NpcHullPrefix"/> + entity id) go with it: each machine has its own, the next flight's arrive
        /// anew, and the cache must not grow with every drone of a long session. #4438: the card of a wreck in space goes too
        /// (a planet wreck's card stays).</summary>
        public void OnSpaceClosed()
        {
            InSpace = false;
            Space = null;
            if (Wreck != null && !string.IsNullOrEmpty(Wreck.WreckId))
            {
                Wreck = null;
            }

            List<string>? gone = null;
            foreach (var id in _remoteShipDesigns.Keys)
            {
                if (id.StartsWith(NpcHullPrefix, StringComparison.Ordinal))
                {
                    (gone ??= new List<string>()).Add(id);
                }
            }

            if (gone != null)
            {
                foreach (var id in gone)
                {
                    _remoteShipDesigns.Remove(id);
                }
            }
        }

        /// <summary>The cache key prefix of a hostile ship's hull (the server's <c>ship:bandit:&lt;entity id&gt;</c>).</summary>
        public const string NpcHullPrefix = "bandit:";

        /// <summary>#3612: a whole design arrived — the own ship ("ship" or no kind), or another pilot's ("ship_remote",
        /// keyed by the owner after <c>ship:</c>, NPC traders included). Asteroids and stations are the flight view's.</summary>
        public void OnDesignReady(SpaceShipDesign m)
        {
            if (m.Kind == "ship" || string.IsNullOrEmpty(m.Kind))
            {
                ShipDesign = m;
            }
            else if (m.Kind == "ship_remote" && m.Id.StartsWith("ship:", StringComparison.Ordinal))
            {
                _remoteShipDesigns[m.Id.Substring(5)] = m;
            }
        }

        /// <summary>A trader warped in or out: queued for the flight view while in space, the oldest dropped past the cap.</summary>
        public void OnSpaceWarp(SpaceWarpFx m)
        {
            if (!InSpace)
            {
                return;
            }

            PendingWarpFx.Add(m);
            if (PendingWarpFx.Count > WarpFxCap)
            {
                PendingWarpFx.RemoveAt(0); // safety cap — never let a backlog grow
            }
        }

        public void OnOwnedShips(OwnedShips m) => OwnedShips = m.Ships;

        /// <summary>A claimed wreck has no repair progress left to show. #4438: a wreck in space the pilot flew off closes its
        /// card — only that wreck's card (<see cref="WreckRepairStatus.WreckId"/>), never another one.</summary>
        public void OnWreckRepair(WreckRepairStatus m)
        {
            if (m.Closed)
            {
                if (Wreck != null && Wreck.WreckId == m.WreckId)
                {
                    Wreck = null;
                }

                return;
            }

            Wreck = m.Claimed ? null : m;
        }

        /// <summary>#4438: whether a wreck card shows a wreck in space that is repaired — the spacewalk's claim key
        /// (<c>RepairWreck</c>) then claims it. False for a planet wreck's card and for none.</summary>
        public static bool ReadyToClaimInSpace(WreckRepairStatus? card)
            => card != null && !string.IsNullOrEmpty(card.WreckId) && card.Claimable;

        /// <summary>An intact ship has no repair readout.</summary>
        public void OnShipRepair(ShipRepairStatus m) => ShipRepair = m.NeedsRepair ? m : null;

        /// <summary>#981: an incoming trade invitation is held until it is answered or the trade opens.</summary>
        public void OnTradeRequested(TradeRequestNotice m) => PendingTradeFrom = m.Requester;

        /// <summary>The trade is open (or changed): the invitation is answered.</summary>
        public void OnTradeUpdated(TradeUpdate m)
        {
            Trade = m;
            TradeActive = true;
            PendingTradeFrom = string.Empty;
        }

        public void OnTradeClosed()
        {
            TradeActive = false;
            Trade = null;
            PendingTradeFrom = string.Empty;
        }

        public void OnDockRequested(DockRequestNotice m) => PendingDockFrom = m.Requester;

        public void OnDockStatus(DockStatus m) => Dock = m;

        public void OnNeighbour(ShipNeighbour m) => Neighbour = m;

        /// <summary>#2725: every world reset names the ship interior's owner when it is a docked friend's, else clears it.
        /// #4438: a wreck in space is no card of the new world (stepping inside the own ship leaves the flight without a
        /// <c>SpaceClosed</c>).</summary>
        public void OnWorldReset(string? shipOwnerId)
        {
            VisitingHost = shipOwnerId ?? string.Empty;
            if (Wreck != null && !string.IsNullOrEmpty(Wreck.WreckId))
            {
                Wreck = null;
            }
        }

        public void OnVisitRefused() => VisitRefusals++;

        public void OnLandRefused() => LandRefusals++;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What a player walking inside their own floating ship was last told about the ship beside it (#4897). RAM only.</summary>
internal sealed class ShipNeighbourMemory
{
    /// <summary>Server uptime of the next look.</summary>
    public double LookAt { get; set; }

    public ShipNeighbour Sent { get; set; } = new();
}

/// <summary>
/// #4897: inside the own floating ship there is no flight view, so the client cannot see who is in docking range. The server
/// says so once a second, when it changes: the docked partner, else the nearest pilot one could dock with. The rules of
/// docking and visiting stay where they are (<see cref="RequestDock"/>, <see cref="VisitShip"/>); this only names the pilot.
/// </summary>
public sealed partial class GameServer
{
    private const double NeighbourLookSeconds = 1.0;

    private void TickShipNeighbours()
    {
        foreach (var session in _sessions.Values)
        {
            var memory = session.Neighbour;
            bool inside = InOwnFloatingShip(session);
            if (!session.Joined || (!inside && memory.Sent.PlayerId.Length == 0) || (inside && _uptime < memory.LookAt))
            {
                continue;
            }

            memory.LookAt = _uptime + NeighbourLookSeconds;
            var now = inside ? NeighbourOf(session) : new ShipNeighbour();
            if (now.PlayerId != memory.Sent.PlayerId || now.Name != memory.Sent.Name || now.Ship != memory.Sent.Ship)
            {
                memory.Sent = now;
                Send(session, now);
            }
        }
    }

    private bool InOwnFloatingShip(PlayerSession session)
        => _inShipInterior.ContainsKey(session.State.PlayerId) && !IsVisitingShip(session.State.PlayerId)
           && session.CurrentLocationId == ShipInteriorLoc(session.State.PlayerId);

    private ShipNeighbour NeighbourOf(PlayerSession session)
    {
        string id = session.State.PlayerId;
        if (Rules.ShipDocking == DockingMode.Off || !SpacePositionOf(session, out string instance, out var from))
        {
            return new ShipNeighbour();
        }

        bool docked = _docked.TryGetValue(id, out var partner);
        PlayerSession? best = null;
        float bestSq = DockRange * DockRange;
        foreach (var other in _sessions.Values)
        {
            string otherId = other.State.PlayerId;
            if (!other.Joined || otherId == id || other.Spectating || HiddenFrom(session, other)
                || (docked ? otherId != partner : _docked.ContainsKey(otherId)) // a taken port takes nobody else
                || !SpacePositionOf(other, out string where, out var pos) || where != instance)
            {
                continue;
            }

            float sq = pos.DistanceSquared(from);
            if (sq <= bestSq)
            {
                bestSq = sq;
                best = other;
            }
        }

        return best is null
            ? new ShipNeighbour()
            : new ShipNeighbour { PlayerId = best.State.PlayerId, Name = best.State.Name, Ship = NeighbourShipOf(best) };
    }

    private string NeighbourShipOf(PlayerSession host)
        => HasOpenCockpit(ShipOf(host)) ? NeighbourShips.OneSeat
            : HostShipPose(host, out _, out _, out bool atHelm) && !atHelm ? NeighbourShips.Parked
            : NeighbourShips.Flying;

    /// <summary>Test seam: what the player was last told about the ship beside theirs.</summary>
    internal ShipNeighbour NeighbourForTest(PlayerSession session) => session.Neighbour.Sent;
}

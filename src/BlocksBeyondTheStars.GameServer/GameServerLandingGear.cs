// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the gear of each parked ship was worked out from, so an edit of the hull is noticed. Forgets a ship with its record.
/// </summary>
internal sealed class LandingGearBook
{
    private readonly ConditionalWeakTable<LandedShip, Entry> _entries = new();

    internal sealed class Entry
    {
        public SpaceStructure? Hull { get; set; }
        public Vector3i Origin { get; set; }
        public int Revision { get; set; }

        /// <summary>The revision seen last, and when it came up.</summary>
        public int SeenRevision { get; set; }
        public double SeenAt { get; set; }
    }

    public Entry Of(LandedShip rec) => _entries.GetOrCreateValue(rec);
}

/// <summary>The struts and the ramp of a parked ship (#4796): worked out when the ship is placed and sent with it. They are never
/// saved and are no part of the hull.</summary>
public sealed partial class GameServer
{
    /// <summary>So far under a hull its ground is looked for.</summary>
    private const int GearGroundDepth = LandingGearLayout.MaxLadderLength + 1;

    /// <summary>The owner is done with a change of the hull when nothing changed for this long; then the gear follows.</summary>
    private const double GearSettleSeconds = 1.0;

    /// <summary>Works the gear of a placed ship out anew.</summary>
    private void RefreshLandingGear(string key, LandedShip rec)
    {
        var entry = _landingSpotSystem.GearBook.Of(rec);
        (entry.Hull, entry.Origin, entry.Revision) = (rec.Structure, rec.Origin, rec.Structure.Revision);
        rec.Gear = LandingGearFor(key, rec);
    }

    /// <summary>The gear of a parked ship as it is sent: a hull that just came here (a finished building site) has none yet.</summary>
    private LandingGear GearToSend(string key, LandedShip rec)
    {
        var entry = _landingSpotSystem.GearBook.Of(rec);
        if (rec.Gear is null || entry.Hull != rec.Structure || entry.Origin != rec.Origin)
        {
            RefreshLandingGear(key, rec);
        }

        return rec.Gear!;
    }

    /// <summary>The gear of a ship that stands on the active world. On open ground every leg reaches its ground; elsewhere a ship longer
    /// than its pad has none over a drop.</summary>
    private LandingGear LandingGearFor(string key, LandedShip rec)
    {
        var hull = rec.Structure;
        if (hull.Cells.Count == 0 || IsNpcShipKey(key) || IsConstructionKey(key) || IsIncidentObjectKey(key) || IsShipInteriorLoc(_world.LocationId))
        {
            return LandingGear.Empty;
        }

        var site = new HullSite(this, hull, rec.Origin);
        bool onOpenGround = FindSessionByPlayerId(key) is { } owner && HeldFreeSpot(owner) is not null;
        return LandingGearLayout.Compute(hull.Width, hull.Length, site.Bottom, site.Ground, site.Hatch,
            local => site.Filled(local) || HullOrSiteAt(site.WorldCell(local), exceptShipKey: key, exceptSiteKey: null),
            onOpenGround ? int.MinValue : LandingGearLayout.DeepestOnPad);
    }

    /// <summary>Whether a block of the world carries a leg and stops a ramp. Plants, fluids and weather snow do not.</summary>
    private bool CarriesGear(Vector3i cell)
    {
        ushort id = _world.GetBlock(cell).Value;
        var kinds = _landingSpotSystem.CellKinds;
        return (id < kinds.Length ? kinds[id] : LandingCell.Solid) is LandingCell.Solid or LandingCell.Trunk && !IsTransientDeposit(cell);
    }

    /// <summary>A hull at a place of the active world where it stands or may stand, as its gear sees it: in ship-local cells.</summary>
    private sealed class HullSite
    {
        private readonly GameServer _server;
        private readonly SpaceStructure _hull;
        private readonly Vector3i _origin;
        private readonly Dictionary<(int X, int Z), int> _bottoms = new();
        private readonly int _doorstep;

        public HullSite(GameServer server, SpaceStructure hull, Vector3i origin)
        {
            _server = server;
            _hull = hull;
            _origin = origin;
            foreach (var cell in hull.Cells.Keys)
            {
                _bottoms[(cell.X, cell.Z)] = _bottoms.TryGetValue((cell.X, cell.Z), out int y) ? System.Math.Min(y, cell.Y) : cell.Y;
            }

            Hatch = ShipHatchCells(hull);
            if (Hatch.Count == 0)
            {
                Hatch = DoorOpeningCells(hull).ToList(); // a ship without a hatch goes out by its own doors
            }

            _doorstep = Hatch.Count == 0 ? 0 : System.Math.Max(0, Hatch.Min(c => c.Y) - 1);
        }

        public IReadOnlyList<Vector3i> Hatch { get; }

        public Vector3i WorldCell(Vector3i local) => WorldConstants.CanonicalBlock(
            new Vector3i(_origin.X + local.X, _origin.Y + local.Y, _origin.Z + local.Z), _server._world.Circumference);

        public int Bottom(int x, int z) => _bottoms.TryGetValue((x, z), out int y) ? y : int.MaxValue;

        public int Ground(int x, int z)
        {
            bool under = x >= 0 && x < _hull.Width && z >= 0 && z < _hull.Length;
            int from = _bottoms.TryGetValue((x, z), out int bottom) ? under ? bottom - 1 : System.Math.Min(bottom - 1, _doorstep) : _doorstep;
            for (int y = from; y >= from - GearGroundDepth; y--)
            {
                if (_server.CarriesGear(WorldCell(new Vector3i(x, y, z))))
                {
                    return y;
                }
            }

            return int.MinValue;
        }

        /// <summary>A block of the ship or of the world is there.</summary>
        public bool Filled(Vector3i local) => _hull.Cells.ContainsKey(local) || _server.CarriesGear(WorldCell(local));

        /// <summary>How many cells of the hull lie in blocks of the world.</summary>
        public int CellsInBlocks() => _hull.Cells.Keys.Count(local => _server.CarriesGear(WorldCell(local)));

        /// <summary>Whether the hull at this height has a way out on foot, whatever other ships stand near by just now.</summary>
        public bool WalksOut() => LandingGearLayout.WalksOut(_hull.Width, _hull.Length, Ground, Hatch, Filled);
    }

    /// <summary>The ships of the active world whose owner built on them: the gear follows once they stopped, and everybody hears of it.
    /// </summary>
    private void TickLandingGear()
    {
        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            if (!rec.Placed || rec.Gear is not { } old)
            {
                continue;
            }

            var entry = _landingSpotSystem.GearBook.Of(rec);
            int revision = rec.Structure.Revision;
            if (entry.Hull != rec.Structure || entry.Revision == revision)
            {
                continue;
            }

            if (entry.SeenRevision != revision)
            {
                (entry.SeenRevision, entry.SeenAt) = (revision, _uptime);
            }
            else if (_uptime - entry.SeenAt >= GearSettleSeconds)
            {
                RefreshLandingGear(key, rec);
                if (!SameGear(old, rec.Gear))
                {
                    BroadcastToWorld(LandedShipMessage(key, rec, removed: false));
                    QueueShipPostersToWorld(key); // the ship is drawn anew
                }
            }
        }
    }

    private static bool SameGear(LandingGear a, LandingGear b)
        => a.IsLadder == b.IsLadder && a.Legs.SequenceEqual(b.Legs) && a.Ramp.SequenceEqual(b.Ramp);

    /// <summary>Puts the gear into the message about a parked ship.</summary>
    private void WriteGear(LandedShipState msg, LandingGear gear)
    {
        msg.GearLegs = gear.Legs.SelectMany(l => new[] { l.X, l.Z, l.TopY, l.Length }).ToArray();
        msg.GearCells = gear.Ramp.SelectMany(c => new[] { c.X, c.Y, c.Z, c.Shape, c.Yaw }).ToArray();
        msg.GearLadder = gear.IsLadder;
    }

    /// <summary>The cells over a step of the ramp that somebody walking on it needs.</summary>
    private const int RampHeadroom = 2;

    /// <summary>Whether a leg, the ramp or the ladder of a parked ship stands in this cell of the active world.
    /// <paramref name="exceptShipKey"/> leaves one ship out: a hull is not in the way of its own gear.</summary>
    private bool IsGearCell(Vector3i pos, string? exceptShipKey = null) => GearHolds(pos, exceptShipKey, headroom: 0);

    /// <summary>What everything that puts a block into the world by itself asks first — growing trees and plants, flowing and falling
    /// blocks, weather, animals, workers and devices: whether the cell belongs to the legs or the way out of a parked ship. On the ramp
    /// and the ladder that is the room to walk as well, or a crown over it would shut the ship in.</summary>
    private bool GearKeepsFree(Vector3i pos) => GearHolds(pos, exceptShipKey: null, RampHeadroom);

    private bool GearHolds(Vector3i pos, string? exceptShipKey, int headroom)
    {
        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            if (!rec.Placed || rec.Gear is not { } gear || key == exceptShipKey)
            {
                continue;
            }

            int x = WorldConstants.WrapDeltaX(pos.X - rec.Origin.X, _world.Circumference), y = pos.Y - rec.Origin.Y;
            int z = WorldConstants.WrapDeltaZ(pos.Z - rec.Origin.Z, _world.Circumference);
            for (int i = 0; i < gear.Ramp.Count; i++) // plain loops: flowing water asks this very often
            {
                var step = gear.Ramp[i];
                if (step.X == x && step.Z == z && y >= step.Y && y <= step.Y + headroom)
                {
                    return true;
                }
            }

            for (int i = 0; i < gear.Legs.Count; i++)
            {
                var leg = gear.Legs[i];
                if (leg.X == x && leg.Z == z && y <= leg.TopY && y > leg.TopY - leg.Length)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Test seams: the gear of a player's parked ship, and whether a cell belongs to one.</summary>
    internal LandingGear? LandingGearForTest(string playerId) => _worlds.Active.LandedFor(playerId).Gear;

    internal bool IsGearCellForTest(Vector3i cell) => IsGearCell(cell);

    internal bool GearKeepsFreeForTest(Vector3i cell) => GearKeepsFree(cell);

    /// <summary>Test seam: a wall in a structure-local cell of a player's parked ship, as an edit of its owner leaves it.</summary>
    internal void TouchShipForTest(string playerId, Vector3i local)
        => _worlds.Active.LandedFor(playerId).Structure.Set(local, _content.GetBlock("iron_wall")!.NumericId);
}

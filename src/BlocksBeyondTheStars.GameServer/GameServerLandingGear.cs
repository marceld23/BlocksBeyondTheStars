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

    /// <summary>The gear of a ship that stands on the active world; without a free spot of its owner there are no legs.</summary>
    private LandingGear LandingGearFor(string key, LandedShip rec)
    {
        var hull = rec.Structure;
        if (hull.Cells.Count == 0 || IsNpcShipKey(key) || IsConstructionKey(key) || IsIncidentObjectKey(key) || IsShipInteriorLoc(_world.LocationId))
        {
            return LandingGear.Empty;
        }

        var bottoms = new Dictionary<(int X, int Z), int>();
        foreach (var cell in hull.Cells.Keys)
        {
            bottoms[(cell.X, cell.Z)] = bottoms.TryGetValue((cell.X, cell.Z), out int y) ? System.Math.Min(y, cell.Y) : cell.Y;
        }

        IReadOnlyList<Vector3i> hatch = ShipHatchCells(hull);
        if (hatch.Count == 0)
        {
            hatch = DoorOpeningCells(hull).ToList(); // a ship without a hatch goes out by its own doors
        }

        int doorstep = hatch.Count == 0 ? 0 : System.Math.Max(0, hatch.Min(c => c.Y) - 1);
        bool onPad = FindSessionByPlayerId(key) is not { } owner || HeldFreeSpot(owner) is null;
        return LandingGearLayout.Compute(hull.Width, hull.Length, Bottom, Ground, hatch, Blocked, onPad);

        int Bottom(int x, int z) => bottoms.TryGetValue((x, z), out int y) ? y : int.MaxValue;

        int Ground(int x, int z)
        {
            bool under = x >= 0 && x < hull.Width && z >= 0 && z < hull.Length;
            int from = bottoms.TryGetValue((x, z), out int bottom) ? under ? bottom - 1 : System.Math.Min(bottom - 1, doorstep) : doorstep;
            for (int y = from; y >= from - GearGroundDepth; y--)
            {
                if (Fills(HullWorldCell(rec, new Vector3i(x, y, z))))
                {
                    return y;
                }
            }

            return int.MinValue;
        }

        bool Blocked(Vector3i local)
        {
            var cell = HullWorldCell(rec, local);
            return hull.Cells.ContainsKey(local) || Fills(cell) || HullOrSiteAt(cell, exceptShipKey: key, exceptSiteKey: null);
        }

        // Plants and fluids do not carry a leg and do not stop a ramp.
        bool Fills(Vector3i cell)
        {
            ushort id = _world.GetBlock(cell).Value;
            var kinds = _landingSpotSystem.CellKinds;
            return (id < kinds.Length ? kinds[id] : LandingCell.Solid) is LandingCell.Solid or LandingCell.Trunk && !IsTransientDeposit(cell);
        }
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

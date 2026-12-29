// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>How high a player's ship stands on a landing pad (#4797): on its legs, one block over the ground, like on open ground — or
/// flat on the pad. And who is in or on it when that changes from one placement to the next.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// The height of the lowest cell layer of a parked hull. The one answer for the reservation, the landing and the parked ship.
    /// It stays flat on the ground (<see cref="HullSurfaceY"/>)
    /// <list type="bullet">
    /// <item>for a pilot whose client knows no ramp: two blocks are too high to step;</item>
    /// <item>where the raised hull would lie in more blocks than the flat one: a roof, a hangar;</item>
    /// <item>where nobody could walk out of the raised hull: no door, or the ramp has no room.</item>
    /// </list>
    /// All of that comes from the hull and the blocks around it, so the same place gives the same height every time.
    /// </summary>
    private int HullFloorY(PlayerSession owner, int cx, int cz, SpaceStructure hull)
    {
        int flat = HullSurfaceY(cx, cz, hull.Width, hull.Length) + 1;
        int? basePad = BasePadGroundAt(cx, cz);
        if (!owner.SupportsAtmosphereFlight || IsShipInteriorLoc(_world.LocationId)
            || (basePad is null && FreeSpotGroundAt(cx, cz) is not null)) // the deck of a free spot is over its ground already
        {
            return flat;
        }

        int raised = System.Math.Max(flat, (basePad ?? MiddleGroundY(cx, cz, hull.Width, hull.Length)) + 1 + LandingSpotRules.StrutClearance);
        if (raised == flat)
        {
            return flat;
        }

        var site = At(raised);
        return site.WalksOut() && site.CellsInBlocks() <= At(flat).CellsInBlocks() ? raised : flat;

        HullSite At(int y) => new(this, hull, new Vector3i(cx - (hull.Width / 2), y, cz - (hull.Length / 2)));
    }

    /// <summary>The height of the ground under most of a hull. A yard that is paved all over is ground; a single block under the belly is
    /// not, or it would raise the ship a second time.</summary>
    private int MiddleGroundY(int cx, int cz, int width, int length)
    {
        int ground = PadGroundY(cx, cz), x0 = cx - (width / 2), z0 = cz - (length / 2);
        var tops = new List<int>(width * length);
        for (int dx = 0; dx < width; dx++)
        {
            for (int dz = 0; dz < length; dz++)
            {
                tops.Add(BuiltColumnTop(x0 + dx, z0 + dz, ground));
            }
        }

        tops.Sort();
        return tops[tops.Count / 2];
    }

    // ---------------- Who is in it ----------------

    /// <summary>Where a player who was saved in or on their ship stands now. A ship may stand a block higher or lower than when they left
    /// (an older save, another client, a new roof); then they come along with it. Everybody else stays.</summary>
    private Vector3f OnTheSameDeck(LandedShip rec, PlayerState player)
    {
        var at = player.Position;
        var feet = rec.ToLocal(new Vector3f(at.X, at.Y + 0.1f, at.Z).ToBlock(), _world.Circumference);
        if (!player.AboardShip && !HullCellEnclosesBody(rec, feet))
        {
            return at;
        }

        foreach (int up in new[] { 0, LandingSpotRules.StrutClearance, -LandingSpotRules.StrutClearance })
        {
            if (StandsInHull(rec, new Vector3i(feet.X, feet.Y + up, feet.Z)))
            {
                return new Vector3f(at.X, at.Y + up, at.Z);
            }
        }

        return HasRoomInHull(rec, feet) ? at : rec.HealTank;
    }

    /// <summary>Whether somebody was in or on a ship that now stands <paramref name="up"/> blocks higher: a part of it was under their
    /// feet. Who only stood under a wing was not.</summary>
    private bool StoodInHull(LandedShip rec, Vector3f at, int up)
    {
        EnsureShipAir(rec.Structure);
        var now = rec.ToLocal(at.ToBlock(), _world.Circumference);
        int feet = now.Y + up;
        for (int y = rec.Structure.ExtentMin.Y; y <= feet && feet <= rec.Structure.ExtentMax.Y + 1; y++)
        {
            if (rec.Structure.Cells.ContainsKey(new Vector3i(now.X, y, now.Z)))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasRoomInHull(LandedShip rec, Vector3i feet)
        => !HullCellEnclosesBody(rec, feet) && !HullCellEnclosesBody(rec, new Vector3i(feet.X, feet.Y + 1, feet.Z));

    /// <summary>Whether a body has room in this ship-local cell and something of the ship under the feet.</summary>
    private bool StandsInHull(LandedShip rec, Vector3i feet)
        => HasRoomInHull(rec, feet) && (ShipArrival.Carries(rec.Structure, _content, feet)
            || ShipArrival.Carries(rec.Structure, _content, new Vector3i(feet.X, feet.Y - 1, feet.Z)));

    /// <summary>Where somebody in the room of a ship's ramp stands on it, or null when they are not in it.</summary>
    private Vector3f? OntoRamp(LandedShip rec, Vector3f at)
    {
        const float body = 1.8f;
        if (rec.Gear is not { IsLadder: false } gear)
        {
            return null;
        }

        double x = WorldConstants.WrapDeltaX(at.X - rec.Origin.X, _world.Circumference);
        double z = WorldConstants.WrapDeltaZ(at.Z - rec.Origin.Z, _world.Circumference);
        foreach (var step in gear.Ramp)
        {
            if (step.X != (int)System.Math.Floor(x) || step.Z != (int)System.Math.Floor(z))
            {
                continue;
            }

            var (hx, hz) = ShapeCode.YawDirection(step.Yaw);
            float surface = rec.Origin.Y + step.Y + 0.5f + (float)((hx * (x - step.X - 0.5)) + (hz * (z - step.Z - 0.5)));
            return at.Y < surface - 0.05f && at.Y > surface - body ? new Vector3f(at.X, surface + 0.05f, at.Z) : null;
        }

        return null;
    }

    /// <summary>Whether a cell lies in the room under a parked ship, where its legs stand: the hull keeps the weather off.</summary>
    private bool UnderParkedShip(Vector3i cell)
    {
        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            if (!rec.Placed || IsNpcShipKey(key) || IsConstructionKey(key) || cell.Y >= rec.Origin.Y || cell.Y < rec.Origin.Y + LandingGearLayout.DeepestOnPad)
            {
                continue;
            }

            var s = rec.Structure;
            EnsureShipAir(s);
            int x = WorldConstants.WrapDeltaX(cell.X - rec.Origin.X, _world.Circumference);
            int z = WorldConstants.WrapDeltaZ(cell.Z - rec.Origin.Z, _world.Circumference);
            if (x >= s.ExtentMin.X && x <= s.ExtentMax.X && z >= s.ExtentMin.Z && z <= s.ExtentMax.Z)
            {
                return true;
            }
        }

        return false;
    }
}

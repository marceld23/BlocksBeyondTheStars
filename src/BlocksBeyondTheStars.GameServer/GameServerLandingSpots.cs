// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Landing anywhere (#4795): the facade of <see cref="LandingSpotSystem"/> (ADR 0019) and the free spot as a third kind of
/// place for a parked ship, beside the old pads and the base pads.</summary>
public sealed partial class GameServer : ILandingSpotHost
{
    /// <summary>The free spot a session holds on the active world, as a <see cref="LandingPad"/> for the placement code, or null. The
    /// spot names its body itself, so only the active world is asked, not where the session is: a respawn and the way back from a
    /// station place the ship before the player has moved.</summary>
    private LandingPad? HeldFreeSpot(PlayerSession session)
        => session.AssignedFreeSpot is { } spot && IsActiveWorld(spot.BodyId)
            ? new LandingPad { Index = -1, CenterX = spot.X, CenterY = spot.DeckY, CenterZ = spot.Z, FreeSpot = true }
            : null;

    /// <summary>The session's free spot lies on another body and is waiting for its ship: the ship is only shown in a world that is no
    /// body to land on (its own interior in orbit). When the ship moves to another body for good — a respawn at a home there — the spot
    /// is given up, and it gets a pad like every arrival.</summary>
    private bool KeepsFreeSpotElsewhere(PlayerSession session)
        => session.AssignedFreeSpot is { } spot && !IsActiveWorld(spot.BodyId)
            && _galaxy?.FindBody(_world.LocationId)?.Kind is not (CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField);

    /// <summary>The deck height of the free spot centred on a column of the active world, or null when nobody holds one there. The
    /// player being served answers first.</summary>
    private int? FreeSpotGroundAt(int cx, int cz)
    {
        if (_current is { } served && FreeSpotDeck(served, cx, cz) is { } own)
        {
            return own;
        }

        foreach (var session in _sessions.Values)
        {
            if (FreeSpotDeck(session, cx, cz) is { } deck)
            {
                return deck;
            }
        }

        return null;
    }

    private int? FreeSpotDeck(PlayerSession session, int cx, int cz)
        => session.AssignedFreeSpot is { } spot && spot.Z == cz && IsActiveWorld(spot.BodyId)
            && WorldConstants.WrapX(spot.X, _world.Circumference) == WorldConstants.WrapX(cx, _world.Circumference)
            ? spot.DeckY
            : null;

    private bool IsActiveWorld(string bodyId) => string.Equals(bodyId, _world.LocationId, System.StringComparison.Ordinal);

    // ---------------- A ship is placed ----------------

    /// <summary>Checks a held free spot again before the ship is placed on it: it stays, moves to a better one close by, or the ship
    /// goes to an old pad. Any other pad comes back unchanged.</summary>
    private LandingPad SettleFreeSpot(PlayerSession session, LandingPad pad, SpaceStructure ship)
    {
        if (!pad.FreeSpot || session.AssignedFreeSpot is not { } spot || _landingSpotSystem.StillStands(spot, ship, session.State.PlayerId))
        {
            return pad;
        }

        string text = "@srv.flight.spot_moved";
        if (_landingSpotSystem.BestNear(session, LandingSpotSystem.SizeOf(ship), spot.X, spot.Z, LandingSpotRules.FarRadius, session.State.PlayerId) is { } better)
        {
            session.HoldFreeSpot(better);
        }
        else
        {
            text = "@srv.flight.spot_gone_pad";
            session.HoldPad(System.Math.Max(0, PreferredFreePadIndex(_world.LocationId, _landingPads, session.State.PlayerId)));
        }

        _log.Info($"The ship of '{session.State.Name}' cannot stand at ({spot.X}, {spot.DeckY}, {spot.Z}) on '{_world.LocationId}' any more: {text}.");
        _landingSpotSystem.TellAboutTheMove(session, text);
        var place = PlayerPad(session);
        if (session.InJoinPlacement && session.State.AboardShip)
        {
            // Saved aboard: who wakes up does so in the ship, not where it stood. Everywhere else the placing code moves the player.
            var origin = new Vector3i(place.CenterX - (ship.Width / 2), HullFloorY(session, place.CenterX, place.CenterZ, ship),
                place.CenterZ - (ship.Length / 2));
            session.State.Position = ShipArrival.PointOf(ship, origin, _content);
        }

        return place;
    }

    /// <summary>What follows after a ship was placed: its owner hears that it had to move, and its gear follows its hull.</summary>
    private void TickParkedShips()
    {
        foreach (var session in JoinedInActiveWorld())
        {
            _landingSpotSystem.TellWhatWaits(session);
        }

        TickLandingGear();
    }

    /// <summary>The ship stands: its legs and ramp come out, and nobody stays under it.</summary>
    private void PutOutGear(LandedShip rec, string ownerId, LandingBox before)
    {
        RefreshLandingGear(ownerId, rec);
        PushPeopleFromUnderShip(rec, ownerId, before);
    }

    /// <summary>People and empty vehicles where a ship was just put down are set to its edge, so nobody is stuck under or inside it.
    /// <paramref name="before"/> = where it stood until now: a ship that only is placed again moves nobody, and one that stands higher or
    /// lower than before takes everybody in it along. Who stands where the ramp comes out is on it afterwards.</summary>
    private void PushPeopleFromUnderShip(LandedShip rec, string ownerId, LandingBox before)
    {
        var hull = LandingSpotSystem.BoxOf(rec);
        if (hull == before || IsShipInteriorLoc(_world.LocationId))
        {
            return;
        }

        int up = hull.MinY - before.MinY;
        bool raised = before != default && hull == before with { MinY = hull.MinY, MaxY = before.MaxY + up };
        foreach (var session in JoinedInActiveWorld().ToList())
        {
            var at = session.State.Position;
            bool owner = session.State.PlayerId == ownerId;
            if (session.Spectating || OffGround(session) || (owner && session.State.AboardShip))
            {
                continue; // the owner aboard is seated by the code that placed the ship
            }

            if (raised && StoodInHull(rec, at, up))
            {
                PutPerson(session, new Vector3f(at.X, at.Y + up, at.Z));
            }
            else if (OntoRamp(rec, at) is { } onIt)
            {
                PutPerson(session, onIt);
            }
            else if (!(owner && at.Y >= hull.MinY) && !(raised && HasRoomInHull(rec, rec.ToLocal(at.ToBlock(), _world.Circumference)))
                && InTheWay(hull, at))
            {
                PutPerson(session, BesideHull(hull, at));
            }
        }

        bool moved = false;
        foreach (var vehicle in _speeders)
        {
            var at = new Vector3f(vehicle.Rec.X, vehicle.Rec.Y, vehicle.Rec.Z);
            if (vehicle.DriverId.Length == 0 && InTheWay(hull, at))
            {
                var beside = BesideHull(hull, at);
                (vehicle.Rec.X, vehicle.Rec.Y, vehicle.Rec.Z) = (beside.X, beside.Y, beside.Z);
                moved = true;
            }
        }

        if (moved)
        {
            BroadcastSpeeders();
        }
    }

    /// <summary>Moves somebody out of the way of a ship.</summary>
    private void PutPerson(PlayerSession session, Vector3f to)
    {
        if (session.InJoinPlacement)
        {
            session.State.Position = to; // their client hears where they are with the join
            return;
        }

        session.AwaitingSpawnAdopt = true; // the client's last steps under the ship do not count any more
        SnapPlayerTo(session, to, string.Empty);
    }

    /// <summary>Whether somebody at this position is in a hull or right under it. Who is in a cellar, with ground over the head, is not.
    /// </summary>
    private bool InTheWay(LandingBox hull, Vector3f at)
    {
        if (!InBox(hull with { MinY = hull.MinY - 1 - LandingSpotRules.StrutClearance - LandingSpotRules.MaxStep }, at))
        {
            return false;
        }

        var cell = at.ToBlock();
        for (int y = cell.Y + 1; y < hull.MinY; y++)
        {
            if (SolidWorldBlockAt(WorldConstants.CanonicalBlock(new Vector3i(cell.X, y, cell.Z), _world.Circumference)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether somebody at this position touches the box, half a block around it included. Both seams wrap.</summary>
    private bool InBox(LandingBox box, Vector3f at)
    {
        const float body = 0.5f;
        double dx = WorldConstants.WrapDeltaX(at.X - ((box.MinX + box.MaxX + 1) / 2.0), _world.Circumference);
        double dz = WorldConstants.WrapDeltaZ(at.Z - ((box.MinZ + box.MaxZ + 1) / 2.0), _world.Circumference);
        return System.Math.Abs(dx) < ((box.MaxX - box.MinX + 1) / 2.0) + body && System.Math.Abs(dz) < ((box.MaxZ - box.MinZ + 1) / 2.0) + body
            && at.Y >= box.MinY && at.Y <= box.MaxY + 1;
    }

    /// <summary>The nearest place to stand around a hull; on its roof when there is none (an island no wider than the ship).</summary>
    private Vector3f BesideHull(LandingBox hull, Vector3f from)
    {
        const int reach = 8, up = 3;
        for (int ring = 1; ring <= reach; ring++)
        {
            Vector3f? best = null;
            var around = hull.Grown(ring);
            for (int x = around.MinX; x <= around.MaxX; x++)
            {
                bool side = x == around.MinX || x == around.MaxX;
                for (int z = around.MinZ; z <= around.MaxZ; z += side ? 1 : around.MaxZ - around.MinZ)
                {
                    if (StandingIn(x, z) is { } spot && (best is not { } b || WrapDistSq(from, spot) < WrapDistSq(from, b)))
                    {
                        best = spot;
                    }
                }
            }

            if (best is { } found)
            {
                return found;
            }
        }

        return new Vector3f(from.X, hull.MaxY + 1, from.Z);

        Vector3f? StandingIn(int x, int z)
        {
            var cell = WorldConstants.CanonicalBlock(new Vector3i(x, 0, z), _world.Circumference);
            for (int y = hull.MinY + up; y >= hull.MinY - LandingSpotRules.MaxStep - up; y--)
            {
                if (StandableSpot(cell.X, y, cell.Z) is { } spot && !GearKeepsFree(spot.ToBlock())
                    && !IsGearCell(new Vector3f(spot.X, spot.Y + 1, spot.Z).ToBlock()))
                {
                    return spot;
                }
            }

            return null;
        }
    }

    // ---------------- What the landing asks of the world ----------------

    ILandingGroundReader ILandingSpotHost.ReadGround(LandingCell[] kinds, bool load) => new LandingGroundReader(this, kinds, load);

    LandingShip ILandingSpotHost.MeasureShip(PlayerSession session)
    {
        var served = _current;
        SetCurrent(session); // a ship is built from the one under the cursor
        var size = LandingSpotSystem.SizeOf(BuildShipStructure(session.State.PlayerId));
        if (served is not null)
        {
            SetCurrent(served);
        }

        return size;
    }

    int? ILandingSpotHost.GuessGround(int x, int z)
    {
        int surface = _generator.SurfaceHeight(_world.Planet, x, z), island = _generator.FloatingIslandTop(_world.Planet, x, z);
        return island > surface ? island : surface < _generator.SeaLevel(_world.Planet) ? null : surface;
    }

    StructureFootprints ILandingSpotHost.Footprints => Footprints;

    bool ILandingSpotHost.NearCity(LandingBox box, int margin)
        => _world.Planet.CityWorld.Length > 0
            && _worlds.Active.CityFootprints.Any(city => box.Near(city.MinX, city.MinZ, city.MaxX, city.MaxZ, margin, _world.Circumference));

    bool ILandingSpotHost.NearPad(LandingBox box, int margin)
    {
        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        return _landingPads.Any(pad => Near(pad.CenterX, pad.CenterZ, pad.Radius))
            || CellPads.Any(pad => pad.Planet == _world.LocationId && Near(pad.Cell.X, pad.Cell.Z, BasePadRules.HalfSize));

        bool Near(int x, int z, int half) => box.Near(x - half, z - half, x + half, z + half, margin, _world.Circumference);
    }

    string? ILandingSpotHost.ProtectedCell(PlayerSession session, Vector3i cell) => ProtectedCellRefusal(session, cell, padCounts: false);

    bool ILandingSpotHost.BuiltByOthers(PlayerSession session, LandingBox box)
    {
        var own = new HashSet<string>(StarChartAllyIds(session.State.PlayerId), System.StringComparer.Ordinal) { session.State.PlayerId };
        var passable = HullPassableIds();
        return AnyCanonicalBox(new Vector3i(box.MinX, box.MinY, box.MinZ), new Vector3i(box.MaxX, box.MaxY, box.MaxZ),
            (min, max) => _repo.HasBlocksBuiltByOthers(_world.LocationId, min, max, passable, own));
    }

    bool ILandingSpotHost.SomebodyIn(PlayerSession session, LandingBox box)
        => JoinedInActiveWorld().Any(other => other != session && !other.Spectating && !OffGround(other) && InBox(box, other.State.Position))
            || _speeders.Any(v => v.OwnerId != session.State.PlayerId && InBox(box, new Vector3f(v.Rec.X, v.Rec.Y, v.Rec.Z)));

    /// <summary>The nearest free old pad, one in lava last. A pad this pilot has reserved already stays the one.</summary>
    LandingGuide? ILandingSpotHost.GuideToPad(PlayerSession session, LandingShip ship)
    {
        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        string id = session.State.PlayerId;
        var order = _landingPads.OrderBy(pad => session.Flight.Reserves(pad.Index, _uptime) ? 0 : pad.Molten ? 2 : 1)
            .ThenBy(pad => WrapDistSq(session.State.Position, new Vector3f(pad.CenterX, session.State.Position.Y, pad.CenterZ)))
            .ToList();
        foreach (var pad in order)
        {
            if (PadOccupiedByOther(_world.LocationId, pad.Index, id) || CommunalPadClosed(_world.LocationId, pad, id))
            {
                continue;
            }

            var reservation = ReservePad(session, pad.Index, basePad: null);
            if (reservation.Ok)
            {
                return new LandingGuide { Kind = LandingGuideKinds.Pad, PadIndex = pad.Index, X = reservation.X, Y = reservation.Y, Z = reservation.Z };
            }

            if (reservation.Reason.Length == 0)
            {
                // Nobody keeps reservations: the way there all the same.
                var rest = RestPoseOn(session, pad.Index, basePad: null);
                return new LandingGuide { Kind = LandingGuideKinds.Pad, PadIndex = pad.Index, X = rest.X, Y = rest.Y, Z = rest.Z };
            }
        }

        return null;
    }

    void ILandingSpotHost.BroadcastLandingPads() => BroadcastLandingPads();

    void ILandingSpotHost.LandOnSpot(PlayerSession session, FreeLandingSpot spot)
    {
        session.HoldFreeSpot(spot);
        LandFromAir(session, GameEventKeys.AirLandedFree);
    }

    /// <summary>Test seam: the ship has left the ground and hangs over this world.</summary>
    internal void HoverForTest(PlayerSession session, Vector3f at, float speed = 0f)
    {
        Serve(session);
        RemoveLandedShip(session);
        session.Flight.Phase = AirFlightPhase.Airborne;
        session.Flight.Speed = speed;
        session.State.AboardShip = true;
        session.State.Position = at;
    }

    /// <summary>Test seam: places the player's ship on this world as a join, a respawn or a change of ship does.</summary>
    internal void ReparkForTest(PlayerSession session)
    {
        Serve(session);
        session.Flight.Phase = AirFlightPhase.None;
        PlaceLandedShip();
    }

    /// <summary>Test seam: the system itself, for its checks and what they cost.</summary>
    internal LandingSpotSystem LandingSpotsForTest => _landingSpotSystem;
}

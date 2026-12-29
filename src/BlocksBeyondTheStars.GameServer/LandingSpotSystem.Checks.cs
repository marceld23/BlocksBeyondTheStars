// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Whether a ship can stand somewhere (#4795): the ground by <see cref="LandingSpotRules"/>, then everything that belongs to
/// somebody or something.</summary>
internal sealed partial class LandingSpotSystem
{
    /// <summary>A parked ship keeps its place while every column under it has ground at most this far below its deck.</summary>
    private const int DeepestLeg = 9;

    /// <summary>Whether the player's ship may stand with its middle over this column of the active world. Loads nothing: ground that is
    /// not in memory is <see cref="LandingRefusal.NoGround"/>.</summary>
    /// <param name="session">The pilot.</param>
    /// <param name="cx">The centre column, as for a pad.</param>
    /// <param name="cz">The centre column, as for a pad.</param>
    /// <param name="exceptShipKey">A parked ship that does not count as an obstacle (the pilot's own).</param>
    public LandingVerdict Check(PlayerSession session, int cx, int cz, string? exceptShipKey = null)
    {
        var ground = _host.ReadGround(CellKinds, load: false);
        var verdict = Judge(session, ground, ShipOf(session), cx, cz, exceptShipKey);
        return ground.Missed ? new LandingVerdict(LandingRefusal.NoGround, 0, 0) : verdict;
    }

    /// <summary>The whole check of one spot; the first thing against it is the answer. With <paramref name="forRing"/> people under the
    /// ship count too: at the landing itself they are set to its edge.</summary>
    private LandingVerdict Judge(PlayerSession session, ILandingGroundReader ground, LandingShip ship, int cx, int cz, string? exceptShipKey, bool forRing = false)
    {
        if (_host.World.Planet.IsGasWorld)
        {
            return new LandingVerdict(LandingRefusal.DecksOnly, 0, 0);
        }

        var verdict = LandingSpotRules.CheckGround(ground, ship, cx, cz);
        return verdict.Ok ? JudgeRest(session, ship, cx, cz, verdict, exceptShipKey, forRing) : verdict;
    }

    /// <summary>The check of a spot whose ground is good.</summary>
    private LandingVerdict JudgeRest(PlayerSession session, LandingShip ship, int cx, int cz, LandingVerdict verdict, string? exceptShipKey, bool forRing)
    {
        var box = BoxAt(ship, cx, cz, verdict.DeckY);
        var refusal = AroundIt(session, box, exceptShipKey);
        refusal = refusal == LandingRefusal.None ? OwnedBySomebody(session, ship, cx, cz, verdict.DeckY) : refusal;
        refusal = refusal == LandingRefusal.None && BuiltByOthers(session, box, cx, cz, verdict.DeckY, forRing) ? LandingRefusal.Built : refusal;
        refusal = refusal == LandingRefusal.None && forRing && _host.SomebodyIn(session, box with { MinY = verdict.DeckY - LandingSpotRules.MaxStep })
            ? LandingRefusal.People
            : refusal;
        return verdict with { Refusal = refusal };
    }

    /// <summary>What needs no look at the ground: the pole, cities, buildings, rails, pads, other ships and the spots kept for them.
    /// </summary>
    private LandingRefusal AroundIt(PlayerSession session, LandingBox box, string? exceptShipKey)
    {
        int circumference = _host.World.Circumference, period = WorldConstants.LatitudePeriodFor(circumference);
        int half = (box.MaxZ - box.MinZ) / 2;
        if ((period / 2) - Math.Abs(WorldConstants.WrapZ(box.MinZ + half, circumference)) - half < LandingSpotRules.SeamMargin)
        {
            return LandingRefusal.Pole;
        }

        if (_host.NearCity(box, LandingSpotRules.StructureMargin))
        {
            return LandingRefusal.City;
        }

        var structure = _host.Footprints.FirstNear((box.MinX + box.MaxX) / 2, (box.MinZ + box.MaxZ) / 2,
            ((box.MaxX - box.MinX + 1) / 2) + 1, ((box.MaxZ - box.MinZ + 1) / 2) + 1, period, MarginFrom);
        if (structure is { } near)
        {
            return near.Kind is StructureTypeRules.Intercity or StructureTypeRules.GuardianRail ? LandingRefusal.Rail : LandingRefusal.Structure;
        }

        return _host.NearPad(box, LandingSpotRules.PadMargin) ? LandingRefusal.Pad
            : NearShip(session, box, LandingSpotRules.ShipMargin, exceptShipKey) ? LandingRefusal.Ship
            : LandingRefusal.None;

        // What lies in the ground carries a ship; the pads are asked one by one, with the base pads.
        static int MarginFrom(string kind)
            => kind is StructureTypeRules.Underground or StructureTypeRules.WreckSite or StructureTypeRules.Pad ? -1 : LandingSpotRules.StructureMargin;
    }

    /// <summary>Whether a parked ship, a building site, or a spot kept for somebody else's ship comes too close.</summary>
    private bool NearShip(PlayerSession session, LandingBox box, int margin, string? exceptShipKey)
    {
        int circumference = _host.World.Circumference;
        var parked = _host.Worlds.Active.LandedShips;
        foreach (var (key, rec) in parked)
        {
            if (rec.Placed && key != exceptShipKey && Close(BoxOf(rec)))
            {
                return true;
            }
        }

        foreach (var other in _host.Sessions.Values)
        {
            if (other == session || !other.Joined || other.Spectating)
            {
                continue;
            }

            if (HeldHere(other.Flight, _host.Uptime) is { } held && Close(SpotBox(other, held)))
            {
                return true;
            }

            bool stands = parked.TryGetValue(other.State.PlayerId, out var own) && own.Placed;
            if (!stands && other.AssignedFreeSpot is { } kept && kept.BodyId == _host.World.LocationId && Close(SpotBox(other, kept)))
            {
                return true; // up in space or in the air: the place on the ground stays theirs, as a pad does
            }
        }

        return false;

        bool Close(LandingBox at) => box.Near(at.MinX, at.MinZ, at.MaxX, at.MaxZ, margin, circumference);

        LandingBox SpotBox(PlayerSession other, FreeLandingSpot spot) => BoxAt(ShipOf(other), spot.X, spot.Z, spot.DeckY);
    }

    /// <summary>Somebody else's base, or a building no player may touch, at the corners, the middles of the sides and the middle of the
    /// design box — its floor and its roof. A base's zone is wider than the steps between them.</summary>
    private LandingRefusal OwnedBySomebody(PlayerSession session, LandingShip ship, int cx, int cz, int deckY)
    {
        int x0 = cx - (ship.Width / 2), z0 = cz - (ship.Length / 2);
        foreach (int y in new[] { deckY + 1, deckY + 1 + ship.MaxY })
        {
            foreach (int x in new[] { x0, x0 + (ship.Width / 2), x0 + ship.Width - 1 })
            {
                foreach (int z in new[] { z0, z0 + (ship.Length / 2), z0 + ship.Length - 1 })
                {
                    var cell = WorldConstants.CanonicalBlock(new Vector3i(x, y, z), _host.World.Circumference);
                    if (_host.ProtectedCell(session, cell) is { } refusal)
                    {
                        return refusal == "@srv.protect.base" ? LandingRefusal.StrangersBase : LandingRefusal.Structure;
                    }
                }
            }
        }

        return LandingRefusal.None;
    }

    /// <summary>Whether strangers built at this spot. The save is asked last, and while the ring stays on one spot only every other
    /// second: its answer costs the most of all.</summary>
    private bool BuiltByOthers(PlayerSession session, LandingBox box, int cx, int cz, int deckY, bool forRing)
    {
        var memory = MemoryOf(session);
        var at = (_host.World.LocationId, cx, deckY, cz);
        if (forRing && memory.BuiltAt == at && _host.Uptime - memory.BuiltAskedAt < BuiltAskSeconds)
        {
            return memory.Built;
        }

        var around = box.Grown(LandingSpotRules.StrangerMargin) with { MinY = deckY - LandingSpotRules.StrangerMargin };
        memory.Built = _host.BuiltByOthers(session, around);
        memory.BuiltAt = at;
        memory.BuiltAskedAt = _host.Uptime;
        return memory.Built;
    }

    /// <summary>The best spot within <see cref="LandingSpotRules.NearRadius"/> on ground that is in memory: the candidates by their real
    /// heights under corners and middle, then their whole ground, and everything else for the first <paramref name="checks"/> of them.
    /// </summary>
    private (int X, int Z, LandingVerdict Verdict)? BestAround(PlayerSession session, ILandingGroundReader ground, LandingShip ship, int cx, int cz,
        int checks, bool forRing)
    {
        var ranked = new List<(int X, int Z, int Score)>();
        foreach (var offset in LandingSpotRules.SearchOrder)
        {
            int distance = Length(offset);
            if (distance > LandingSpotRules.NearRadius)
            {
                break;
            }

            var (x, z) = Canonical(cx + offset.Dx, cz + offset.Dz);
            if (distance > 0 && RealStep(ground, ship, x, z) is { } step)
            {
                ranked.Add((x, z, distance + (step * StepPenalty)));
            }
        }

        ranked.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
        foreach (var (x, z, _) in ranked)
        {
            ground.Forget();
            var verdict = LandingSpotRules.CheckGround(ground, ship, x, z);
            if (!verdict.Ok || ground.Missed || AroundIt(session, BoxAt(ship, x, z, 0), null) != LandingRefusal.None)
            {
                continue;
            }

            if (checks-- == 0)
            {
                break;
            }

            verdict = JudgeRest(session, ship, x, z, verdict, null, forRing);
            if (verdict.Ok)
            {
                return (x, z, verdict);
            }
        }

        return null;
    }

    /// <summary>The height difference of the real ground under corners and middle, null when no ship could stand there or the ground is
    /// not in memory.</summary>
    private static int? RealStep(ILandingGroundReader ground, LandingShip ship, int cx, int cz)
    {
        ground.Forget();
        int min = int.MaxValue, max = int.MinValue;
        foreach (var (x, z) in Corners(ship, cx, cz))
        {
            int y = LandingSpotRules.GroundOf(ground, x, z, out var kind);
            if (ground.Missed || kind is not (LandingCell.Solid or LandingCell.Built))
            {
                return null;
            }

            min = Math.Min(min, y);
            max = Math.Max(max, y);
        }

        return max - min <= LandingSpotRules.MaxStep ? max - min : null;
    }

    /// <summary>
    /// Whether a ship that stood on its spot before can stand there again as it is. This asks less than a landing does: what came up
    /// around a parked ship — a hangar over it, a wall beside it, a neighbour's fence, a flood — is no reason to move it. Only something
    /// in the hull itself is, or ground that is gone, or another ship or a landing pad in its place. The spot keeps its height: the
    /// legs reach the ground as it is now.
    /// </summary>
    internal bool StillStands(FreeLandingSpot spot, SpaceStructure hull, string ownerId)
    {
        var ship = SizeOf(hull);
        int x0 = spot.X - (hull.Width / 2), z0 = spot.Z - (hull.Length / 2), y0 = spot.DeckY + 1;
        if (IntoAnotherShip(hull, new Vector3i(x0, y0, z0), ownerId) || _host.NearPad(BoxAt(ship, spot.X, spot.Z, spot.DeckY), 0))
        {
            return false;
        }

        var ground = _host.ReadGround(CellKinds, load: true);
        for (int x = x0; x < x0 + hull.Width; x++)
        {
            for (int z = z0; z < z0 + hull.Length; z++)
            {
                if (!HasGroundUnder(ground, x, spot.DeckY + ship.MinY, z) || !IsClear(ground, x, z, y0, y0 + hull.Height - 1))
                {
                    return false;
                }
            }
        }

        foreach (var cell in hull.Cells.Keys)
        {
            bool inBox = cell.X >= 0 && cell.X < hull.Width && cell.Z >= 0 && cell.Z < hull.Length && cell.Y >= 0 && cell.Y < hull.Height;
            if (!inBox && Fills(ground.CellAt(x0 + cell.X, y0 + cell.Y, z0 + cell.Z)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasGroundUnder(ILandingGroundReader ground, int x, int from, int z)
    {
        for (int y = from; y >= from - DeepestLeg; y--)
        {
            var kind = ground.CellAt(x, y, z);
            if (kind is not (LandingCell.Air or LandingCell.Soft or LandingCell.Water))
            {
                return kind != LandingCell.Lava;
            }
        }

        return false;
    }

    private static bool IsClear(ILandingGroundReader ground, int x, int z, int fromY, int toY)
    {
        for (int y = fromY; y <= Math.Min(ground.TopY(x, z), toY); y++)
        {
            if (Fills(ground.CellAt(x, y, z)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Fills(LandingCell kind) => kind is not (LandingCell.Air or LandingCell.Soft or LandingCell.Water);

    /// <summary>Whether another parked ship or a building site stands in this hull: a cell of the one in the room of the other. Wings
    /// side by side are no reason to move a ship.</summary>
    private bool IntoAnotherShip(SpaceStructure hull, Vector3i origin, string ownerId)
    {
        int circumference = _host.World.Circumference;
        foreach (var (key, rec) in _host.Worlds.Active.LandedShips)
        {
            if (rec.Placed && key != ownerId && (Meets(hull, origin, rec.Structure, rec.Origin) || Meets(rec.Structure, rec.Origin, hull, origin)))
            {
                return true;
            }
        }

        return false;

        bool Meets(SpaceStructure cells, Vector3i at, SpaceStructure room, Vector3i roomAt)
        {
            int dx = WorldConstants.WrapDeltaX(at.X - roomAt.X, circumference), dz = WorldConstants.WrapDeltaZ(at.Z - roomAt.Z, circumference);
            foreach (var cell in cells.Cells.Keys)
            {
                var local = new Vector3i(cell.X + dx, cell.Y + at.Y - roomAt.Y, cell.Z + dz);
                if ((local.X >= 0 && local.X < room.Width && local.Y >= 0 && local.Y < room.Height && local.Z >= 0 && local.Z < room.Length)
                    || room.Cells.ContainsKey(local))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // ---------------- Sizes and distances ----------------

    private Pilot MemoryOf(PlayerSession session) => _pilots.GetOrCreateValue(session);

    /// <summary>The size of the ship a player flies. In the air no hull changes, so it is built from its design only now and then.</summary>
    private LandingShip ShipOf(PlayerSession session)
    {
        var memory = MemoryOf(session);
        double now = _host.Uptime;
        if (memory.Ship is null || memory.ShipId != session.ActiveShipId || now - memory.ShipMeasuredAt >= ShipMeasureSeconds
            || memory.ShipMeasuredAt < session.Flight.AirborneSince)
        {
            memory.Ship = _host.MeasureShip(session);
            memory.ShipId = session.ActiveShipId;
            memory.ShipMeasuredAt = now;
        }

        return memory.Ship;
    }

    /// <summary>A hull as the rules see it.</summary>
    internal static LandingShip SizeOf(SpaceStructure hull)
    {
        var (min, max) = hull.Cells.Count > 0 ? hull.CellBox() : (default, default);
        return new LandingShip(hull.Width, hull.Length,
            Math.Min(0, min.X), Math.Max(hull.Width - 1, max.X), Math.Min(0, min.Z), Math.Max(hull.Length - 1, max.Z),
            Math.Max(hull.Height - 1, max.Y), Math.Min(0, min.Y));
    }

    /// <summary>The cells of a parked hull, wings and design box included.</summary>
    internal static LandingBox BoxOf(LandedShip rec)
    {
        var ship = SizeOf(rec.Structure);
        return new LandingBox(rec.Origin.X + ship.MinX, rec.Origin.Y + ship.MinY, rec.Origin.Z + ship.MinZ,
            rec.Origin.X + ship.MaxX, rec.Origin.Y + ship.MaxY, rec.Origin.Z + ship.MaxZ);
    }

    private static LandingBox BoxAt(LandingShip ship, int cx, int cz, int deckY)
    {
        int x0 = cx - (ship.Width / 2), z0 = cz - (ship.Length / 2);
        return new LandingBox(x0 + ship.MinX, deckY + 1 + ship.MinY, z0 + ship.MinZ, x0 + ship.MaxX, deckY + 1 + ship.MaxY, z0 + ship.MaxZ);
    }

    private static (int X, int Z)[] Corners(LandingShip ship, int cx, int cz)
    {
        int x0 = cx - (ship.Width / 2), z0 = cz - (ship.Length / 2), x1 = x0 + ship.Width - 1, z1 = z0 + ship.Length - 1;
        return new[] { (cx, cz), (x0, z0), (x1, z0), (x0, z1), (x1, z1) };
    }

    private static bool LoadOne(ILandingGroundReader ground, LandingShip ship, int cx, int cz)
    {
        var box = BoxAt(ship, cx, cz, 0);
        return ground.LoadOne(box.MinX, box.MinZ, box.MaxX, box.MaxZ);
    }

    /// <summary>The spot a pilot holds on the active world, while it is theirs.</summary>
    private FreeLandingSpot? HeldHere(PlayerSessionFlight flight, double now)
        => flight.HeldSpot is { } held && now < flight.HeldSpotUntil && held.BodyId == _host.World.LocationId ? held : null;

    private (int X, int Z) ColumnOf(Vector3f at) => Canonical((int)Math.Floor(at.X), (int)Math.Floor(at.Z));

    private (int X, int Z) Canonical(int x, int z)
    {
        int circumference = _host.World.Circumference;
        return (WorldConstants.WrapX(x, circumference), WorldConstants.WrapZ(z, circumference));
    }

    private double Distance(int ax, int az, int bx, int bz)
    {
        double dx = WorldConstants.WrapDeltaX(ax - bx, _host.World.Circumference), dz = WorldConstants.WrapDeltaZ(az - bz, _host.World.Circumference);
        return Math.Sqrt((dx * dx) + (dz * dz));
    }

    private static int Length((int Dx, int Dz) offset) => (int)Math.Ceiling(Math.Sqrt((offset.Dx * offset.Dx) + (offset.Dz * offset.Dz)));

    /// <summary>The text of a refusal.</summary>
    internal static string TextOf(LandingRefusal refusal) => "@srv.flight.reason." + refusal.ToString().ToLower(CultureInfo.InvariantCulture);
}

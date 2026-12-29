// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The ground under a high ship (#4791): which chunks a pilot gets, and what is known about a column without loading it. A walker's
/// chunks lie around his own height; a pilot 100 blocks up would get air. So every column of a pilot's view is asked for its GROUND
/// LAYER instead: the terrain, the water above it, islands, tall trees and landmarks, and whatever somebody built there, to its top.
/// The chunks at the ship's own height come after that. The view is measured on the map (<see cref="ChunkKeepRules"/>), so nothing the
/// pilot flies over is dropped because the ship climbs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>What a player's height over the ground means for the chunks: on foot, near the ground (as on foot, plus the ground
    /// layer), higher (ground layer and the ship's level), or so high that the far land alone shows the ground.</summary>
    private enum FlightBand
    {
        OnFoot,
        Low,
        Middle,
        High,
    }

    /// <summary>What decides the streaming order besides the distance: the look direction and the look-ahead shift in chunks.</summary>
    private readonly record struct StreamAim(float ForwardX, float ForwardZ, float AheadDx, float AheadDz);

    /// <summary>The chunk-Y span of a column's ground layer, and the chunk of its visible ground (a sea's surface).</summary>
    private readonly record struct GroundLayer(int LoCy, int HiCy, int GroundCy);

    /// <summary>A ship is faster than anybody on foot, so the order looks further ahead than <see cref="StreamLookAheadSeconds"/>.</summary>
    private const float FlyerLookAheadSeconds = 2.5f;

    /// <summary>A landing target counts from this moment on: the client has heard of it by then, even when the server chose it.</summary>
    private const double TargetDelaySeconds = 1.0;

    /// <summary>In the air a column streams up to its top however high that is: more chunks than the build height has.</summary>
    private const int FlyerLiftChunks = 128;

    /// <summary>Chunks at the ship's level wait behind the ground at the same distance.</summary>
    private const int ShipLevelPenalty = 4;

    /// <summary>Tiles of <see cref="FarTerrainSystem.TryBuiltTop"/> one pass reads for one pilot, and the time (ms) after which it
    /// leaves the second to the next pass.</summary>
    private const int BuiltTopTilesPerPass = 2;
    private const double BuiltTopBudgetMs = 4.0;

    // ---------------- Who sees what ----------------

    /// <summary>Where this player looks from, for <see cref="ChunkKeepRules"/>.</summary>
    private ChunkViewer ViewerOf(PlayerSession session) => ViewerAt(session, session.State.Position, EffectiveViewRadius(session));

    private ChunkViewer ViewerAt(PlayerSession session, Vector3f position, int viewRadius)
        => new(WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(position.ToBlock()), _world.Circumference), viewRadius,
            session.Flight.Airborne, StreamTargetOf(session));

    /// <summary>The players on the active world for the server's memory: all with the widest view among them, so the one shared answer
    /// keeps more than any of them needs, never less.</summary>
    private void CollectChunkViewers(List<ChunkViewer> into)
    {
        int widest = 1;
        foreach (var session in JoinedInActiveWorld())
        {
            widest = Math.Max(widest, EffectiveViewRadius(session));
        }

        foreach (var session in JoinedInActiveWorld())
        {
            into.Add(ViewerAt(session, session.State.Position, widest));
        }
    }

    /// <summary>The column this pilot is about to land at, once it counts.</summary>
    private ChunkCoord? StreamTargetOf(PlayerSession session)
        => session.Flight.Airborne && session.Streaming.TargetChunk is { } target && _uptime - session.Streaming.TargetSince >= TargetDelaySeconds
            ? target
            : null;

    private FlightBand FlightBandOf(PlayerSession session)
    {
        if (!session.Flight.Airborne)
        {
            return FlightBand.OnFoot;
        }

        var cell = session.State.Position.ToBlock();
        float clearance = session.State.Position.Y - Math.Max(_generator.SurfaceHeight(_world.Planet, cell.X, cell.Z), _generator.SeaLevel(_world.Planet));
        return clearance <= ChunkKeepRules.LowFlightBlocks ? FlightBand.Low
            : clearance <= ChunkKeepRules.HighFlightBlocks ? FlightBand.Middle
            : FlightBand.High;
    }

    /// <summary>A fast ship gets half the view: what the budget cannot carry in time stays far land.</summary>
    private static int FlyerStreamRadius(PlayerSession session, int streamRadius)
        => session.Flight.Speed > ChunkKeepRules.FastFlightSpeed
            ? Math.Min(streamRadius, Math.Max(3, (streamRadius + 1) / 2))
            : streamRadius;

    // ---------------- What the server believes to be sent ----------------

    /// <summary>
    /// Keeps a pilot's sent chunks in step with what the client keeps, before anything is sent. On foot the sweep every ten seconds is
    /// enough; a ship crosses a whole view in that time and may come back, and by then the client has long dropped what the list still
    /// holds. So the list is measured anew with every chunk column the ship moves, when a flight begins or ends, and when the landing
    /// target changes. The server forgets first, the client later (<see cref="ChunkKeepRules.MeasureGraceSeconds"/>).
    /// </summary>
    private void SyncStreamMeasure(PlayerSession session)
    {
        var streaming = session.Streaming;
        bool flying = session.Flight.Airborne;
        if (!flying && !streaming.WasFlying)
        {
            return;
        }

        ChunkCoord? target = flying && session.Flight.StreamTarget is { } cell ? ColumnOf(cell) : null;
        ChunkCoord? from = flying ? ColumnOf(session.State.Position.ToBlock()) : null;
        if (flying == streaming.WasFlying && target == streaming.TargetChunk && from == streaming.MeasuredFrom)
        {
            return;
        }

        if (target != streaming.TargetChunk)
        {
            streaming.TargetChunk = target;
            streaming.TargetSince = _uptime;
        }

        streaming.WasFlying = flying;
        streaming.MeasuredFrom = from;
        streaming.StreamSettled = false;
        PruneSentChunks(session, ViewerOf(session));
    }

    /// <summary>Forgets every sent chunk that <see cref="ChunkKeepRules"/> does not keep for <paramref name="viewer"/>, so it is sent
    /// again when it is needed again.</summary>
    private void PruneSentChunks(PlayerSession session, ChunkViewer viewer)
    {
        int circumference = _world.Circumference;
        session.Streaming.SentChunks.RemoveWhere(c => !ChunkKeepRules.Keeps(c, viewer, circumference));
    }

    private ChunkCoord ColumnOf(Vector3i cell)
    {
        var chunk = WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(cell), _world.Circumference);
        return new ChunkCoord(chunk.X, 0, chunk.Z);
    }

    // ---------------- What a pilot gets ----------------

    /// <summary>The unsent chunks of a pilot's view, with their streaming order. False while it is not known for every column how high
    /// something was built there: its terrain goes out at once, the rest when the save was read.</summary>
    private bool CollectFlyerChunks(PlayerSession session, FlightBand band, ChunkCoord center, int streamRadius, StreamAim aim,
        List<(ChunkCoord Coord, int Key)> pending)
    {
        int nearRadius = NearFullColumnRadius;
        var unread = new List<(int DistanceSq, ChunkCoord Column)>();
        for (int dx = -streamRadius; dx <= streamRadius; dx++)
        {
            for (int dz = -streamRadius; dz <= streamRadius; dz++)
            {
                if (!IsColumnInStreamDisc(dx, dz, streamRadius))
                {
                    continue;
                }

                bool near = IsNearFullColumn(dx, dz, nearRadius);
                var column = new ChunkCoord(center.X + dx, 0, center.Z + dz);
                if (band != FlightBand.High)
                {
                    var ground = GroundLayerOf(column, buildNow: false, out bool topKnown);
                    AddGroundLayer(session, column, ground, dx, dz, aim, pending);
                    if (!topKnown)
                    {
                        unread.Add(((dx * dx) + (dz * dz), column));
                    }

                    if (near)
                    {
                        AddShipLevel(session, band, center, column, ground, dx, dz, aim, pending);
                    }
                }
                else if (near)
                {
                    AddShipLevel(session, band, center, column, null, dx, dz, aim, pending);
                }
            }
        }

        AddLandingTarget(session, unread, pending);
        ReadBuiltTops(unread);
        return unread.Count == 0;
    }

    /// <summary>A ground chunk is as far away as its column: its height counts from the column's own ground, so the ground under the
    /// ship comes first, whatever the height.</summary>
    private void AddGroundLayer(PlayerSession session, ChunkCoord column, GroundLayer ground, int dx, int dz, StreamAim aim,
        List<(ChunkCoord Coord, int Key)> pending)
    {
        for (int cy = ground.LoCy; cy <= ground.HiCy; cy++)
        {
            AddFlyerChunk(session, column, cy, StreamPriorityKey(dx, cy - ground.GroundCy, dz, aim.ForwardX, aim.ForwardZ, aim.AheadDx, aim.AheadDz), pending);
        }
    }

    /// <summary>The chunks at the ship's own height, without those of the ground layer: a walker's whole near column down to the ground
    /// while the ship is low, one chunk up and down else.</summary>
    private void AddShipLevel(PlayerSession session, FlightBand band, ChunkCoord center, ChunkCoord column, GroundLayer? ground, int dx, int dz,
        StreamAim aim, List<(ChunkCoord Coord, int Key)> pending)
    {
        int lo = center.Y - 1, hi = center.Y + 1;
        if (band == FlightBand.Low && ground is { } below)
        {
            lo = Math.Min(center.Y - NearColumnChunksDown, below.HiCy + 1);
            hi = Math.Max(center.Y + NearColumnChunksUp, below.LoCy - 1);
        }

        for (int cy = lo; cy <= hi; cy++)
        {
            if (ground is { } g && cy >= g.LoCy && cy <= g.HiCy)
            {
                continue;
            }

            int dy = Math.Abs(cy - center.Y) + ShipLevelPenalty;
            AddFlyerChunk(session, column, cy, StreamPriorityKey(dx, dy, dz, aim.ForwardX, aim.ForwardZ, aim.AheadDx, aim.AheadDz), pending);
        }
    }

    /// <summary>The ground around the landing target, by its distance to the TARGET: it comes along with the chunks nearest the ship, so
    /// it stands there when the ship arrives.</summary>
    private void AddLandingTarget(PlayerSession session, List<(int DistanceSq, ChunkCoord Column)> unread, List<(ChunkCoord Coord, int Key)> pending)
    {
        if (StreamTargetOf(session) is not { } target)
        {
            return;
        }

        const int radius = ChunkKeepRules.TargetSendRadius;
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dz = -radius; dz <= radius; dz++)
            {
                int distanceSq = (dx * dx) + (dz * dz);
                if (distanceSq > radius * radius)
                {
                    continue;
                }

                var column = new ChunkCoord(target.X + dx, 0, target.Z + dz);
                var ground = GroundLayerOf(column, buildNow: false, out bool topKnown);
                AddGroundLayer(session, column, ground, dx, dz, default, pending);
                if (!topKnown)
                {
                    unread.Add((distanceSq, column));
                }
            }
        }
    }

    private void AddFlyerChunk(PlayerSession session, ChunkCoord column, int cy, int key, List<(ChunkCoord Coord, int Key)> pending)
    {
        if (cy < WorldConstants.WorldToChunk(MinBuildY) || cy > WorldConstants.WorldToChunk(MaxBuildY))
        {
            return;
        }

        var coord = WorldConstants.CanonicalChunk(new ChunkCoord(column.X, cy, column.Z), _world.Circumference);
        if (!session.Streaming.SentChunks.Contains(coord))
        {
            pending.Add((coord, key));
        }
    }

    /// <summary>Reads how high the nearest unread columns are built, a few tiles per pass; the next pass sends what they add.</summary>
    private void ReadBuiltTops(List<(int DistanceSq, ChunkCoord Column)> unread)
    {
        if (unread.Count == 0)
        {
            return;
        }

        unread.Sort((a, b) => a.DistanceSq.CompareTo(b.DistanceSq));
        long started = Stopwatch.GetTimestamp();
        int read = 0;
        foreach (var (_, column) in unread)
        {
            var canonical = WorldConstants.CanonicalChunk(column, _world.Circumference);
            if (_farTerrainSystem.TryBuiltTop(_worlds.Active, canonical.X, canonical.Z, buildNow: false, out int _))
            {
                continue; // the tile of a nearer column
            }

            _farTerrainSystem.TryBuiltTop(_worlds.Active, canonical.X, canonical.Z, buildNow: true, out int _);
            if (++read >= BuiltTopTilesPerPass || (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency >= BuiltTopBudgetMs)
            {
                return;
            }
        }
    }

    // ---------------- What is known about a column ----------------

    /// <summary>
    /// The ground layer of a chunk column. It starts from the far column's band a walker gets (the terrain one chunk down and up, the
    /// sea to its level, islands, tall trees, landmarks) and closes the two gaps only somebody above sees: the terrain at the column's
    /// corners counts too, so a cliff inside one column has no slit, and the terrain stays when an island hangs high over it. On top
    /// comes what was built.
    /// </summary>
    private GroundLayer GroundLayerOf(ChunkCoord column, bool buildNow, out bool topKnown)
    {
        column = WorldConstants.CanonicalChunk(new ChunkCoord(column.X, 0, column.Z), _world.Circumference);
        var planet = _world.Planet;
        int seaLevel = _generator.SeaLevel(planet);
        var (lo, hi) = StreamColumnSpan(column, 0, 0, nearRadius: -1, seaLevel, FlyerLiftChunks, FlyerLiftChunks); // from height 0: chunk heights
        int x = column.X * WorldConstants.ChunkSize, z = column.Z * WorldConstants.ChunkSize;
        const int last = WorldConstants.ChunkSize - 1, half = WorldConstants.ChunkSize / 2;
        int middle = Sample(x + half, z + half);
        Sample(x, z);
        Sample(x + last, z);
        Sample(x, z + last);
        Sample(x + last, z + last);

        topKnown = _farTerrainSystem.TryBuiltTop(_worlds.Active, column.X, column.Z, buildNow, out int builtTop);
        if (builtTop != int.MinValue)
        {
            hi = Math.Max(hi, WorldConstants.WorldToChunk(builtTop));
        }

        return new GroundLayer(lo, hi, WorldConstants.WorldToChunk(Math.Max(middle, seaLevel)));

        int Sample(int worldX, int worldZ)
        {
            int surface = _generator.SurfaceHeight(planet, worldX, worldZ);
            var (bandLo, bandHi) = FarColumnBand(surface, seaLevel);
            lo = Math.Min(lo, bandLo);
            hi = Math.Max(hi, bandHi);
            return surface;
        }
    }

    /// <summary>The highest block of a column of the active world, generated or built, water included;
    /// <see cref="int.MinValue"/> when there is none or the column is not loaded. Never loads a chunk.</summary>
    private int ColumnTopY(int x, int z) => TryColumnTop(x, z, out int top) ? top : int.MinValue;

    /// <summary>Whether every chunk of a column that can hold its ground is in memory.</summary>
    private bool ColumnLoaded(int x, int z) => TryColumnTop(x, z, out _);

    /// <summary>Test seams: the two questions above, and the walked map of a touchdown.</summary>
    internal int ColumnTopYForTest(int x, int z) => ColumnTopY(x, z);

    internal bool ColumnLoadedForTest(int x, int z) => ColumnLoaded(x, z);

    internal void MarkWalkedAroundForTest(PlayerSession session) => MarkWalkedAround(session);

    private bool TryColumnTop(int x, int z, out int top)
    {
        top = int.MinValue;
        var cell = WorldConstants.CanonicalBlock(new Vector3i(x, 0, z), _world.Circumference);
        var column = WorldConstants.WorldToChunk(cell);
        var local = WorldConstants.WorldToLocal(cell);
        var ground = GroundLayerOf(column, buildNow: true, out _);
        for (int cy = ground.HiCy; cy >= ground.LoCy; cy--)
        {
            if (_world.LoadedChunkOrNull(new ChunkCoord(column.X, cy, column.Z)) is not { } chunk)
            {
                return false;
            }

            top = top == int.MinValue ? TopIn(chunk, cy) : top;
        }

        // Rock up to the last row of the layer: a needle between the samples goes on above it.
        for (int cy = ground.HiCy + 1; top == (cy * WorldConstants.ChunkSize) - 1; cy++)
        {
            if (_world.LoadedChunkOrNull(new ChunkCoord(column.X, cy, column.Z)) is not { } chunk)
            {
                return false;
            }

            top = Math.Max(top, TopIn(chunk, cy));
        }

        return true;

        int TopIn(ChunkData chunk, int cy)
        {
            for (int y = WorldConstants.ChunkSize - 1; y >= 0; y--)
            {
                if (!chunk.Get(local.X, y, local.Z).IsAir)
                {
                    return (cy * WorldConstants.ChunkSize) + y;
                }
            }

            return int.MinValue;
        }
    }
}

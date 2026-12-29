// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The real blocks of the active world as <see cref="LandingSpotRules"/> reads them, for the length of one question. It
/// remembers what it found out about a chunk column, so one reader serves all the spots of a search.</summary>
internal interface ILandingGroundReader : ILandingGround
{
    /// <summary>Whether a chunk the answer needs was not in memory since the last <see cref="Forget"/>; the answer is worth nothing
    /// then.</summary>
    bool Missed { get; }

    void Forget();

    /// <summary>Loads one missing chunk of the ground in this box of columns; false when all of it is there.</summary>
    bool LoadOne(int minX, int minZ, int maxX, int maxZ);

    /// <summary>How many chunks of ground this reader has read, whether they were in memory or not: a limit by it ends a search at the
    /// same place on every machine.</summary>
    int ChunksRead { get; }

    /// <summary>Whether all the ground in this box of columns is among them.</summary>
    bool HasRead(int minX, int minZ, int maxX, int maxZ);
}

/// <summary>What the blocks of this content are to a landing ship, by numeric id.</summary>
internal static class LandingCells
{
    public static LandingCell[] KindsOf(GameContent content)
    {
        int highest = 0;
        foreach (var block in content.Blocks.Values)
        {
            highest = System.Math.Max(highest, block.NumericId.Value);
        }

        var kinds = new LandingCell[highest + 1];
        foreach (var block in content.Blocks.Values)
        {
            if (!block.NumericId.IsAir)
            {
                kinds[block.NumericId.Value] = KindOf(block);
            }
        }

        return kinds;
    }

    private static LandingCell KindOf(BlockDefinition block)
    {
        if (block.Key == "lava")
        {
            return LandingCell.Lava;
        }

        if (block.Key == "water" || block.Liquid)
        {
            return LandingCell.Water;
        }

        if (TreeWood.IsKey(block.Key) || block.Key is FifiPlant.StemKey or WorldGenerator.SaguaroKey)
        {
            return LandingCell.Trunk;
        }

        // The rule of the landing pads: a hull may stand in open props and plants, never in something door-like.
        bool open = WalkThroughBlocks.IsWalkThrough(block.Key) || !block.Solid;
        return open && block.Category != "door" ? LandingCell.Soft : LandingCell.Solid;
    }
}

public sealed partial class GameServer
{
    /// <summary>Reads the active world by its ground layers (<see cref="GroundLayerOf"/>). With <c>load</c> it brings in every chunk it
    /// asks for — for a ship that has to be placed now; without, it never does.</summary>
    private sealed class LandingGroundReader : ILandingGroundReader
    {
        private readonly GameServer _server;
        private readonly ServerWorld _world;
        private readonly LandingCell[] _kinds;
        private readonly bool _load;
        private readonly Dictionary<(int X, int Z), Column> _columns = new();
        private Column? _last;

        public LandingGroundReader(GameServer server, LandingCell[] kinds, bool load)
        {
            _server = server;
            _world = server._world;
            _kinds = kinds;
            _load = load;
        }

        /// <summary>One chunk column: its ground layer and the heights of its block columns once they were asked for.</summary>
        private sealed class Column
        {
            public int X { get; set; }
            public int Z { get; set; }
            public GroundLayer Layer { get; set; }
            public bool Complete { get; set; }
            public int?[] Tops { get; } = new int?[WorldConstants.ChunkSize * WorldConstants.ChunkSize];
        }

        public bool Missed { get; private set; }

        public void Forget() => Missed = false;

        public int ChunksRead { get; private set; }

        public bool HasRead(int minX, int minZ, int maxX, int maxZ)
        {
            for (int cx = WorldConstants.WorldToChunk(minX); cx <= WorldConstants.WorldToChunk(maxX); cx++)
            {
                for (int cz = WorldConstants.WorldToChunk(minZ); cz <= WorldConstants.WorldToChunk(maxZ); cz++)
                {
                    var at = WorldConstants.CanonicalChunk(new ChunkCoord(cx, 0, cz), _world.Circumference);
                    if (!_columns.TryGetValue((at.X, at.Z), out var column) || !column.Complete)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public int TopY(int x, int z)
        {
            var column = ColumnAt(x, z, out var cell);
            if (!Complete(column))
            {
                Missed = true;
                return int.MinValue;
            }

            int index = (WorldConstants.WorldToLocal(cell.Z) * WorldConstants.ChunkSize) + WorldConstants.WorldToLocal(cell.X);
            if (column.Tops[index] is not { } top)
            {
                if (!TryFindTop(column, cell, out top))
                {
                    Missed = true;
                    return int.MinValue;
                }

                column.Tops[index] = top;
            }

            return top;
        }

        public LandingCell CellAt(int x, int y, int z)
        {
            var column = ColumnAt(x, z, out var cell);
            int cy = WorldConstants.WorldToChunk(y);
            if (ChunkAt(column, cy) is not { } chunk)
            {
                if (cy > column.Layer.HiCy)
                {
                    return LandingCell.Air; // over everything that is known to stand here
                }

                Missed = true;
                return LandingCell.Solid;
            }

            int lx = WorldConstants.WorldToLocal(cell.X), ly = WorldConstants.WorldToLocal(y), lz = WorldConstants.WorldToLocal(cell.Z);
            ushort id = chunk.Get(lx, ly, lz).Value;
            var kind = id < _kinds.Length ? _kinds[id] : LandingCell.Solid;
            return kind switch
            {
                LandingCell.Solid when _server.IsTransientDeposit(new Vector3i(cell.X, y, cell.Z)) => LandingCell.Soft, // snow, blown sand
                LandingCell.Trunk when chunk.IsEditedLocal(WorldConstants.LocalIndex(lx, ly, lz)) => LandingCell.Built, // a floor of logs
                _ => kind,
            };
        }

        public bool LoadOne(int minX, int minZ, int maxX, int maxZ)
        {
            int circumference = _world.Circumference;
            for (int cx = WorldConstants.WorldToChunk(minX); cx <= WorldConstants.WorldToChunk(maxX); cx++)
            {
                for (int cz = WorldConstants.WorldToChunk(minZ); cz <= WorldConstants.WorldToChunk(maxZ); cz++)
                {
                    var at = WorldConstants.CanonicalChunk(new ChunkCoord(cx, 0, cz), circumference);
                    var column = Known(at.X, at.Z);
                    for (int cy = column.Layer.LoCy; !column.Complete && cy <= column.Layer.HiCy; cy++)
                    {
                        var coord = new ChunkCoord(at.X, cy, at.Z);
                        if (_world.LoadedChunkOrNull(coord) is null)
                        {
                            _world.GetOrLoadChunk(coord);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private Column ColumnAt(int x, int z, out Vector3i cell)
        {
            cell = WorldConstants.CanonicalBlock(new Vector3i(x, 0, z), _world.Circumference);
            int cx = WorldConstants.WorldToChunk(cell.X), cz = WorldConstants.WorldToChunk(cell.Z);
            return _last is { } last && last.X == cx && last.Z == cz ? last : _last = Known(cx, cz);
        }

        private Column Known(int cx, int cz)
        {
            if (!_columns.TryGetValue((cx, cz), out var column))
            {
                var layer = _server.GroundLayerOf(new ChunkCoord(cx, 0, cz), buildNow: true, out _);
                _columns[(cx, cz)] = column = new Column { X = cx, Z = cz, Layer = layer };
            }

            return column;
        }

        /// <summary>Whether the whole ground layer is in memory — or was brought in.</summary>
        private bool Complete(Column column)
        {
            if (column.Complete)
            {
                return true;
            }

            for (int cy = column.Layer.LoCy; cy <= column.Layer.HiCy; cy++)
            {
                if (ChunkAt(column, cy) is null)
                {
                    return false;
                }
            }

            column.Complete = true;
            ChunksRead += System.Math.Max(0, column.Layer.HiCy - column.Layer.LoCy + 1);
            return true;
        }

        /// <summary>A chunk of the column. Over the ground layer nothing is ever brought in: there is only air.</summary>
        private ChunkData? ChunkAt(Column column, int cy)
        {
            var coord = new ChunkCoord(column.X, cy, column.Z);
            return _world.LoadedChunkOrNull(coord) ?? (_load && cy <= column.Layer.HiCy ? _world.GetOrLoadChunk(coord) : null);
        }

        /// <summary>The highest cell of a block column that is not air. False when rock goes on above the layer and the next chunk is
        /// not there.</summary>
        private bool TryFindTop(Column column, Vector3i cell, out int top)
        {
            int lx = WorldConstants.WorldToLocal(cell.X), lz = WorldConstants.WorldToLocal(cell.Z);
            top = int.MinValue;
            for (int cy = column.Layer.HiCy; cy >= column.Layer.LoCy && top == int.MinValue; cy--)
            {
                top = ChunkAt(column, cy) is { } chunk ? TopIn(chunk, cy) : top;
            }

            for (int cy = column.Layer.HiCy + 1; top == (cy * WorldConstants.ChunkSize) - 1; cy++)
            {
                var coord = new ChunkCoord(column.X, cy, column.Z);
                if ((_world.LoadedChunkOrNull(coord) ?? (_load ? _world.GetOrLoadChunk(coord) : null)) is not { } chunk)
                {
                    return false;
                }

                top = System.Math.Max(top, TopIn(chunk, cy));
            }

            return true;

            int TopIn(ChunkData chunk, int cy)
            {
                for (int y = WorldConstants.ChunkSize - 1; y >= 0; y--)
                {
                    if (!chunk.Get(lx, y, lz).IsAir)
                    {
                        return (cy * WorldConstants.ChunkSize) + y;
                    }
                }

                return int.MinValue;
            }
        }
    }
}

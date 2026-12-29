// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>What a cell of a film set is in the picture.</summary>
public enum FilmCellKind : byte
{
    Air,
    Water,

    /// <summary>Grass, flowers and other small growth one can walk through.</summary>
    Plant,

    /// <summary>The crown of a tree.</summary>
    Leaves,
    Ground,

    /// <summary>A cell of the town.</summary>
    Town,

    /// <summary>Not in the set: here the far land goes on.</summary>
    Outside,
}

/// <summary>
/// A <see cref="FilmSet"/> in the block ids of the running game. A block that no longer exists is replaced by one of its sort, so an
/// old set still builds: a crown stays a crown, a trunk a trunk, water water, small growth is left out, anything else is stone.
/// </summary>
public sealed class FilmSetBlocks
{
    private const int Cells = WorldConstants.ChunkSize * WorldConstants.ChunkSize * WorldConstants.ChunkSize;

    private readonly ushort[] _ids;
    private readonly FilmCellKind[] _kinds;
    private readonly bool _small;
    private readonly Dictionary<(int X, int Z), (int Low, int High)> _columns = new Dictionary<(int, int), (int, int)>();
    private readonly Dictionary<ChunkCoord, FilmChunk> _chunks = new Dictionary<ChunkCoord, FilmChunk>();
    private readonly Dictionary<ChunkCoord, List<FilmTownCell>> _town = new Dictionary<ChunkCoord, List<FilmTownCell>>();
    private readonly ChunkData _ground, _air;

    /// <param name="set">The set.</param>
    /// <param name="content">The game's blocks.</param>
    /// <param name="small">The small set (Low) instead of the full one.</param>
    public FilmSetBlocks(FilmSet set, GameContent content, bool small = false)
    {
        Set = set;
        _small = small;
        _ids = new ushort[set.Keys.Count];
        _kinds = new FilmCellKind[set.Keys.Count];
        var missing = new List<string>();
        for (int i = 1; i < _ids.Length; i++)
        {
            string key = set.Keys[i];
            if (content.GetBlock(key) == null)
            {
                missing.Add(key);
                key = Replacement(key);
            }

            var block = key.Length == 0 ? null : content.GetBlock(key);
            _ids[i] = block?.NumericId.Value ?? 0;
            _kinds[i] = block == null ? FilmCellKind.Air : KindOf(key, block.Liquid);
        }

        Missing = missing;
        foreach (var chunk in set.Chunks)
        {
            if (Holds(chunk.Use))
            {
                Add(chunk);
            }
        }

        foreach (var cell in set.Town)
        {
            var coord = WorldConstants.WorldToChunk(cell.At);
            if (!_town.TryGetValue(coord, out var cells))
            {
                _town[coord] = cells = new List<FilmTownCell>();
            }

            cells.Add(cell);
        }

        var stone = new ushort[Cells];
        Array.Fill(stone, content.GetBlock("stone")?.NumericId.Value ?? (ushort)1);
        _ground = ChunkData.FromRaw(new ChunkCoord(0, 0, 0), stone);
        _air = new ChunkData(new ChunkCoord(0, 0, 0));
    }

    public FilmSet Set { get; }

    /// <summary>The names in the set this content does not have; they were replaced.</summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>The chunks the town stands in.</summary>
    public IReadOnlyCollection<ChunkCoord> TownChunks => _town.Keys;

    /// <summary>The block that stands in for one that no longer exists; empty = nothing.</summary>
    public static string Replacement(string key)
    {
        if (IsCrown(key))
        {
            return "tree_leaves";
        }

        if (key.IndexOf("log", StringComparison.Ordinal) >= 0 || key.IndexOf("trunk", StringComparison.Ordinal) >= 0
            || key.IndexOf("wood", StringComparison.Ordinal) >= 0 || key.IndexOf("plank", StringComparison.Ordinal) >= 0)
        {
            return "wood_log";
        }

        return key.IndexOf("water", StringComparison.Ordinal) >= 0 ? "water"
            : IsPlant(key) ? string.Empty
            : "stone";
    }

    /// <summary>Puts the set's chunks into a client world, without the town.</summary>
    public void Fill(ClientWorld world)
    {
        foreach (var chunk in _chunks.Values)
        {
            Store(world, chunk.Coord, null);
        }
    }

    /// <summary>For <see cref="FillTown"/>: the bare land again.</summary>
    public const int NoTown = -1;

    /// <summary>Puts one chunk of the town into a client world, with the lights of the first <paramref name="step"/> steps on. The chunk
    /// is a new one: whoever still reads the old one may go on.</summary>
    public void FillTown(ClientWorld world, ChunkCoord coord, int step) => Store(world, coord, step == NoTown ? (int?)null : step);

    /// <summary>The chunks in which a light goes on at this step.</summary>
    public List<ChunkCoord> LightsOf(int step)
    {
        var at = new List<ChunkCoord>();
        foreach (var (coord, cells) in _town)
        {
            if (cells.Exists(c => c.Step == step))
            {
                at.Add(coord);
            }
        }

        return at;
    }

    /// <summary>Whether a chunk belongs to the picture (and is not only a neighbour the mesher reads).</summary>
    public bool Drawn(ChunkCoord coord) => _chunks.TryGetValue(coord, out var chunk) && Draws(chunk.Use);

    /// <summary>The chunks to mesh.</summary>
    public IEnumerable<ChunkCoord> DrawnChunks()
    {
        foreach (var chunk in _chunks.Values)
        {
            if (Draws(chunk.Use))
            {
                yield return chunk.Coord;
            }
        }
    }

    /// <summary>What the mesher reads at a place: the world's chunk, solid ground below a column of the set, air above it, and null
    /// outside.</summary>
    public ChunkData? Around(ClientWorld world, ChunkCoord coord)
    {
        if (world.TryGetChunk(coord, out var chunk))
        {
            return chunk;
        }

        return !_columns.TryGetValue((coord.X, coord.Z), out var column) ? null : coord.Y < column.Low ? _ground : _air;
    }

    /// <summary>The kind of the cell at a place of the world.</summary>
    /// <param name="x">Block.</param>
    /// <param name="y">Block.</param>
    /// <param name="z">Block.</param>
    /// <param name="town">With the town standing.</param>
    public FilmCellKind KindAt(int x, int y, int z, bool town)
    {
        var coord = new ChunkCoord(x >> 4, y >> 4, z >> 4);
        int cell = WorldConstants.LocalIndex(x & 15, y & 15, z & 15);
        if (town && TownKinds(coord) is { } kinds && kinds[cell] != 0)
        {
            return (FilmCellKind)(kinds[cell] - 1);
        }

        if (_chunks.TryGetValue(coord, out var chunk))
        {
            return Draws(chunk.Use) ? _kinds[chunk.Cells[cell]] : FilmCellKind.Outside;
        }

        return !_columns.TryGetValue((coord.X, coord.Z), out var column) || !column.Equals(DrawnColumn(coord, column)) ? FilmCellKind.Outside
            : coord.Y < column.Low ? FilmCellKind.Ground : FilmCellKind.Air;
    }

    private readonly ConcurrentDictionary<ChunkCoord, byte[]> _townKinds = new ConcurrentDictionary<ChunkCoord, byte[]>(); // filled on the first look, by any thread

    /// <summary>The key of the generated block in a cell, without the town; empty for air and outside the set.</summary>
    public string KeyAt(int x, int y, int z)
        => _chunks.TryGetValue(new ChunkCoord(x >> 4, y >> 4, z >> 4), out var chunk) ? Set.Keys[chunk.Cells[WorldConstants.LocalIndex(x & 15, y & 15, z & 15)]] : string.Empty;

    private static bool IsCrown(string key) => key.IndexOf("leaves", StringComparison.Ordinal) >= 0 || key.IndexOf("leaf", StringComparison.Ordinal) >= 0
        || key.IndexOf("petals", StringComparison.Ordinal) >= 0;

    private static bool IsPlant(string key) => key.StartsWith("flora_", StringComparison.Ordinal) || key.StartsWith("crop_", StringComparison.Ordinal);

    private static FilmCellKind KindOf(string key, bool liquid)
        => liquid || key == "water" ? FilmCellKind.Water : IsPlant(key) ? FilmCellKind.Plant : IsCrown(key) ? FilmCellKind.Leaves : FilmCellKind.Ground;

    private bool Holds(FilmChunkUse use) => !_small || (use & (FilmChunkUse.Small | FilmChunkUse.SmallMargin)) != 0;

    private bool Draws(FilmChunkUse use) => (use & (_small ? FilmChunkUse.Small : FilmChunkUse.Full)) != 0;

    private void Add(FilmChunk chunk)
    {
        _chunks[chunk.Coord] = chunk;
        var at = (chunk.Coord.X, chunk.Coord.Z);
        _columns[at] = _columns.TryGetValue(at, out var column)
            ? (Math.Min(column.Low, chunk.Coord.Y), Math.Max(column.High, chunk.Coord.Y))
            : (chunk.Coord.Y, chunk.Coord.Y);
    }

    /// <summary>The column if its chunks are drawn, an impossible one if it is only a neighbour.</summary>
    private (int Low, int High) DrawnColumn(ChunkCoord coord, (int Low, int High) column)
        => Drawn(new ChunkCoord(coord.X, column.Low, coord.Z)) ? column : (int.MaxValue, int.MinValue);

    private byte[]? TownKinds(ChunkCoord coord)
    {
        if (_townKinds.TryGetValue(coord, out var kinds) || !_town.TryGetValue(coord, out var cells))
        {
            return kinds;
        }

        kinds = new byte[Cells];
        foreach (var cell in cells)
        {
            var kind = cell.Key == 0 ? FilmCellKind.Air : _kinds[cell.Key] == FilmCellKind.Ground ? FilmCellKind.Town : _kinds[cell.Key];
            kinds[Local(cell.At)] = (byte)(kind + 1);
        }

        return _townKinds[coord] = kinds;
    }

    private static int Local(Vector3i at) => WorldConstants.LocalIndex(at.X & 15, at.Y & 15, at.Z & 15);

    private void Store(ClientWorld world, ChunkCoord coord, int? townStep)
    {
        var blocks = new ushort[Cells];
        var looks = new SortedDictionary<int, FilmCellLook>();
        if (_chunks.TryGetValue(coord, out var chunk))
        {
            for (int i = 0; i < Cells; i++)
            {
                blocks[i] = _ids[chunk.Cells[i]];
            }

            foreach (var (index, look) in chunk.Looks)
            {
                looks[index] = look;
            }
        }
        else if (_columns.TryGetValue((coord.X, coord.Z), out var column) && coord.Y < column.Low)
        {
            _ground.RawBlocks.CopyTo(blocks);
        }

        var built = new List<int>();
        if (townStep is { } step && _town.TryGetValue(coord, out var cells))
        {
            foreach (var cell in cells)
            {
                int index = Local(cell.At);
                bool lit = cell.Step == 0 || cell.Step <= step;
                blocks[index] = _ids[lit ? cell.Key : cell.Dark];
                looks[index] = lit ? cell.Look : new FilmCellLook(cell.Look.Shape, cell.Look.Glow != 0 ? 0 : cell.Look.Tint, 0);
                built.Add(index);
            }
        }

        StoreCells(world, coord, blocks, looks, built);
    }

    private static void StoreCells(ClientWorld world, ChunkCoord coord, ushort[] blocks, SortedDictionary<int, FilmCellLook> looks, List<int> built)
    {
        var modifiers = new List<int>();
        var tints = new List<int>();
        var glows = new List<int>();
        var shapeAt = new List<int>();
        var shapes = new List<int>();
        foreach (var (index, look) in looks)
        {
            if (blocks[index] == 0)
            {
                continue;
            }

            if (look.Tint != 0 || look.Glow != 0)
            {
                modifiers.Add(index);
                tints.Add(look.Tint);
                glows.Add(look.Glow);
            }

            if (look.Shape != 0)
            {
                shapeAt.Add(index);
                shapes.Add(look.Shape);
            }
        }

        world.StoreChunk(coord, blocks, modifiers.ToArray(), tints.ToArray(), glows.ToArray(), shapeAt.ToArray(), shapes.ToArray(),
            built.Count == 0 ? null : RunsOf(built));
    }

    /// <summary>The town's cells as the "somebody built here" runs of a chunk: wild growth stays off them.</summary>
    private static ushort[] RunsOf(List<int> cells)
    {
        var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
        foreach (int cell in cells)
        {
            chunk.MarkEditedLocal(cell);
        }

        return chunk.EditedRuns();
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The look for a builder that writes cell by cell (<see cref="IStructureCellSink"/>). Every write goes through unchanged; at the end
/// <see cref="Finish(string, GameContent, long, int?)"/> plans the look over the cells the builder wrote and writes what changes.
/// A neighbour the builder did not write is asked: air is open, anything else is closed and never touched.
/// </summary>
public sealed class StructureLookSink : IStructureCellSink
{
    private readonly IStructureCellSink _inner;
    private readonly Dictionary<Vector3i, (ushort Block, int Tint, int Glow, int Shape)> _own = new();
    private readonly List<SettlementMarker> _markers = new();

    public StructureLookSink(IStructureCellSink inner) => _inner = inner;

    /// <summary>The sink a builder writes to: with the look in a world of <paramref name="terrainGeneration"/> that has it, else
    /// <paramref name="inner"/> itself.</summary>
    public static IStructureCellSink For(IStructureCellSink inner, int terrainGeneration)
        => StructureLook.For(terrainGeneration) ? new StructureLookSink(inner) : inner;

    public void Set(int x, int y, int z, BlockId block, int tint, int glow, int shape)
    {
        _own[new Vector3i(x, y, z)] = (block.Value, tint, glow, shape);
        _inner.Set(x, y, z, block, tint, glow, shape);
    }

    public BlockId Get(int x, int y, int z) => _inner.Get(x, y, z);

    public void Mark(string type, int x, int y, int z, string data)
    {
        _markers.Add(new SettlementMarker(type, new Vector3i(x, y, z), DoorWall.Unknown, data));
        _inner.Mark(type, x, y, z, data);
    }

    /// <summary>Lays the look of a family (<c>"story"</c>, …). <paramref name="floorRow"/> is the world row of the ground a visitor
    /// walks on; null = nothing lies below, or rock does, which the sink sees for itself. Returns how many cells changed.</summary>
    public int Finish(string profile, GameContent content, long seed, int? floorRow = null)
        => LookProfiles.ByName(profile) is { } look ? Finish(look, content, seed, floorRow)
            : throw new ArgumentException($"no look is named '{profile}'", nameof(profile));

    internal int Finish(LookProfile profile, GameContent content, long seed, int? floorRow = null)
    {
        if (_own.Count == 0 || new LookRegion(0, 0, 0, 0, 0, 0, profile, seed).ChangesNothing)
        {
            return 0;
        }

        var (grid, corner) = ToGrid();
        var markers = _markers.ConvertAll(m => new SettlementMarker(m.Type,
            new Vector3i(m.LocalPos.X - corner.X, m.LocalPos.Y - corner.Y, m.LocalPos.Z - corner.Z), m.DoorAxis, m.Data));
        var ground = floorRow is { } row ? LookGround.Row(row - corner.Y) : LookGround.Free;
        var plan = StructureLook.Plan(grid, markers, content, profile, ground, seed);
        plan.Lay(grid);

        int written = 0;
        foreach (var c in plan.Cells)
        {
            var at = new Vector3i((c.Index / (grid.H * grid.L)) + corner.X, (c.Index / grid.L % grid.H) + corner.Y, (c.Index % grid.L) + corner.Z);
            var (tint, glow) = grid.Mods.TryGetValue(c.Index, out var mods) ? mods : (0, 0);
            var now = (grid.Blocks[c.Index], tint, glow, grid.Shapes.TryGetValue(c.Index, out int shape) ? shape : 0);
            bool mine = _own.TryGetValue(at, out var was);
            if (now == (mine ? was : default) || (!mine && _inner.Get(at.X, at.Y, at.Z).Value != 0))
            {
                continue;
            }

            Set(at.X, at.Y, at.Z, new BlockId(now.Item1), tint, glow, shape);
            written++;
        }

        return written;
    }

    /// <summary>The builder's cells in a box one cell wider all round, with the foreign blocks beside them kept.</summary>
    private (VoxelGrid Grid, Vector3i Corner) ToGrid()
    {
        var (x0, y0, z0, x1, y1, z1) = (int.MaxValue, int.MaxValue, int.MaxValue, int.MinValue, int.MinValue, int.MinValue);
        foreach (var p in _own.Keys)
        {
            (x0, y0, z0) = (Math.Min(x0, p.X), Math.Min(y0, p.Y), Math.Min(z0, p.Z));
            (x1, y1, z1) = (Math.Max(x1, p.X), Math.Max(y1, p.Y), Math.Max(z1, p.Z));
        }

        var corner = new Vector3i(x0 - 1, y0 - 1, z0 - 1);
        var grid = new VoxelGrid(x1 - x0 + 3, y1 - y0 + 3, z1 - z0 + 3);
        foreach (var cell in _own)
        {
            var (block, tint, glow, shape) = cell.Value;
            grid.Set(cell.Key.X - corner.X, cell.Key.Y - corner.Y, cell.Key.Z - corner.Z, block, tint, glow, shape);
        }

        foreach (var cell in _own)
        {
            foreach (var d in HullEdgeForms.Sides)
            {
                var at = new Vector3i(cell.Key.X + d.X, cell.Key.Y + d.Y, cell.Key.Z + d.Z);
                if (cell.Value.Block == 0 || _own.ContainsKey(at) || _inner.Get(at.X, at.Y, at.Z).Value is var block && block == 0)
                {
                    continue;
                }

                grid.Set(at.X - corner.X, at.Y - corner.Y, at.Z - corner.Z, block);
                grid.Keep[grid.Index(at.X - corner.X, at.Y - corner.Y, at.Z - corner.Z)] = true;
            }
        }

        return (grid, corner);
    }
}

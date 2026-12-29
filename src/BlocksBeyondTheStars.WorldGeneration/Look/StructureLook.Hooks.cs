// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look as a generator's last step: each takes the finished structure and gives it back with the look, or as it is when
/// <c>look</c> is off. A structure that falls plans before its ruin pass and lays after it instead (<see cref="LookPlan.LayRuin"/>).</summary>
public static partial class StructureLook
{
    /// <summary>The ground a structure stands on: its column map, else row 0.</summary>
    internal static LookGround GroundOf(SettlementStructure s)
        => s.ColumnFloors is { } floors ? LookGround.Columns(floors, s.Width, s.Length) : LookGround.Row(0);

    internal static SettlementStructure Dress(SettlementStructure s, bool look, LookProfile profile, GameContent content, long seed,
        LookMask? mask = null)
    {
        if (!look)
        {
            return s;
        }

        var grid = s.ToGrid();
        return Apply(grid, s.Markers, content, profile, GroundOf(s), seed, mask) > 0 ? s.WithCells(grid) : s;
    }

    /// <summary>A station: nothing lies below it.</summary>
    internal static StationStructure Dress(StationStructure s, bool look, LookProfile profile, GameContent content, long seed,
        LookMask? mask = null)
    {
        if (!look)
        {
            return s;
        }

        var markers = new List<SettlementMarker>(s.Markers.Count);
        foreach (var m in s.Markers)
        {
            markers.Add(new SettlementMarker(m.Type, m.LocalPos, DoorWall.Unknown, m.Data));
        }

        var grid = s.ToGrid();
        return Apply(grid, markers, content, profile, LookGround.Free, seed, mask) > 0 ? s.WithCells(grid) : s;
    }

    /// <summary>A structure of a source, in its own arrays.</summary>
    internal static BuiltStructure Dress(BuiltStructure b, bool look, LookProfile profile, GameContent content, long seed, LookMask? mask = null)
    {
        if (!look)
        {
            return b;
        }

        var grid = VoxelGrid.Over(b.Width, b.Height, b.Length, b.Blocks, b.Mods, b.Shapes);
        foreach (int i in b.Keep)
        {
            grid.Keep[i] = true;
        }

        foreach (int i in b.Cavity)
        {
            grid.Cavity[i] = true;
        }

        var markers = b.Markers.ConvertAll(m => new SettlementMarker(m.Type, new(m.X, m.Y, m.Z), m.DoorAxis, m.Data));
        Apply(grid, markers, content, profile, LookGround.Row(b.GroundRow), seed, mask);
        return b;
    }
}

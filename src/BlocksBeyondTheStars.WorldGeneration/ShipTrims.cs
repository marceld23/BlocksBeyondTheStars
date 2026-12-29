// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What one hull cell shows: its block, dye, glow and packed form.</summary>
public readonly struct HullLook : IEquatable<HullLook>
{
    public HullLook(ushort block, int tint, int glow, int shape)
    {
        Block = block;
        Tint = tint;
        Glow = glow;
        Shape = shape;
    }

    public ushort Block { get; }

    public int Tint { get; }

    public int Glow { get; }

    public int Shape { get; }

    public bool IsAir => Block == BlockId.AirValue;

    public static bool operator ==(HullLook left, HullLook right) => left.Equals(right);

    public static bool operator !=(HullLook left, HullLook right) => !left.Equals(right);

    public bool Equals(HullLook other) => Block == other.Block && Tint == other.Tint && Glow == other.Glow && Shape == other.Shape;

    public override bool Equals(object? obj) => obj is HullLook other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Block, Tint, Glow, Shape);

    public override string ToString() => $"block {Block} dye {Tint:X6} glow {Glow:X6} form {ShapeCode.ShapeOf(Shape)}";
}

/// <summary>One cell a trim changes in a hull: how the plain hull has it, and how it looks trimmed.</summary>
public sealed class ShipTrimChange
{
    public ShipTrimChange(Vector3i cell, HullLook plain, HullLook trimmed, bool part, Vector3i support)
    {
        Cell = cell;
        Plain = plain;
        Trimmed = trimmed;
        Part = part;
        Support = support;
    }

    public Vector3i Cell { get; }

    public HullLook Plain { get; }

    public HullLook Trimmed { get; }

    /// <summary>A small part on a cell the plain hull leaves empty (<see cref="ShipTrimCell.Part"/>).</summary>
    public bool Part { get; }

    /// <summary>The hull cell that holds a part: without it the part hangs in the air. The cell itself when this is no part.</summary>
    public Vector3i Support { get; }

    /// <summary>Whether <paramref name="cell"/> lies straight in front of a part, seen from the cell that holds it: whoever
    /// builds there puts a wall or a ceiling before it, so the part would be inside their room.</summary>
    public bool Faces(Vector3i cell)
    {
        int dx = Cell.X - Support.X, dy = Cell.Y - Support.Y, dz = Cell.Z - Support.Z;
        int n = ((cell.X - Cell.X) * dx) + ((cell.Y - Cell.Y) * dy) + ((cell.Z - Cell.Z) * dz);
        return Part && n > 0 && cell == new Vector3i(Cell.X + (dx * n), Cell.Y + (dy * n), Cell.Z + (dz * n));
    }

    /// <summary>The cell while a neighbour needs its full side: the plain form in the trimmed colour; a part is gone.</summary>
    public HullLook Yielded => Part ? Plain : new HullLook(Trimmed.Block, Trimmed.Tint, Trimmed.Glow, Plain.Shape);

    /// <summary>Whether <paramref name="look"/> is one the design itself gives this cell, with or without its trim.</summary>
    public bool IsDesignLook(HullLook look) => look == Plain || look == Trimmed || look == Yielded;
}

/// <summary>
/// #4762: the one rule that lays a hull's trim (<see cref="ShipTrim"/>) over its plain cells. The server's flight hull, the
/// menu's ship, the Codex portraits, the wreck of a ship and the ship editor all ask this class, so they cannot show
/// different ships. A trim cell that does not fit the hull it is laid over (a form on an empty cell, a part on a used one)
/// is left out.
/// </summary>
public static class ShipTrims
{
    /// <summary>The changes of <paramref name="trim"/> on a hull whose cells <paramref name="at"/> reads (air for an empty
    /// cell). Null or an empty trim changes nothing.</summary>
    public static List<ShipTrimChange> Resolve(ShipTrim? trim, GameContent content, Func<Vector3i, HullLook> at)
    {
        var changes = new List<ShipTrimChange>(trim?.Cells.Count ?? 0);
        foreach (var cell in trim?.Cells ?? new List<ShipTrimCell>())
        {
            var p = new Vector3i(cell.X, cell.Y, cell.Z);
            var plain = at(p);
            ushort block = plain.Block;
            if (cell.Block != null)
            {
                if (content.GetBlock(cell.Block) is not { } named)
                {
                    continue; // a content without this block keeps the plain hull
                }

                block = named.NumericId.Value;
            }

            if (plain.IsAir != cell.Part)
            {
                continue;
            }

            var trimmed = new HullLook(block, cell.Tint ?? plain.Tint, cell.Glow ?? plain.Glow, cell.PackedShape() ?? plain.Shape);
            if (trimmed != plain)
            {
                changes.Add(new ShipTrimChange(p, plain, trimmed, cell.Part, cell.Part ? SupportOf(p, trimmed, at) : p));
            }
        }

        return changes;
    }

    /// <summary>What holds a part: the cell it stands on, away from its up side. A part with nothing under it (a piece of a
    /// wing) is held by a cell beside it, by one of its own block if there is one.</summary>
    private static Vector3i SupportOf(Vector3i cell, HullLook part, Func<Vector3i, HullLook> at)
    {
        var (dx, dy, dz) = ShapeCode.FaceDirection(ShapeCode.UpFaceOf(part.Shape));
        var below = new Vector3i(cell.X - dx, cell.Y - dy, cell.Z - dz);
        if (!at(below).IsAir)
        {
            return below;
        }

        var beside = Enumerable.Range(0, 6).Select(ShapeCode.FaceDirection)
            .Select(d => new Vector3i(cell.X + d.X, cell.Y + d.Y, cell.Z + d.Z)).Where(c => !at(c).IsAir).ToList();
        return beside.Where(c => at(c).Block == part.Block).Concat(beside).Append(below).First();
    }

    /// <summary>
    /// The layout with its trim written into the cells, as the ship editor loads it: the cells in their order, then the floor
    /// cells the trim colours that the layout leaves to the builder, then the parts. The rows under a station's room pad that
    /// the trim sets back to hull are hull in the layout already.
    /// </summary>
    public static List<ShipLayoutCell> TrimmedCells(ShipLayout layout, ShipTrim? trim)
    {
        var cells = new List<ShipLayoutCell>(layout.Cells.Count + (trim?.Cells.Count ?? 0));
        var byPlace = new Dictionary<(int X, int Y, int Z), int>();
        foreach (var c in layout.Cells)
        {
            byPlace[(c.X, c.Y, c.Z)] = cells.Count;
            cells.Add(c);
        }

        foreach (var t in trim?.Cells ?? new List<ShipTrimCell>())
        {
            if (byPlace.TryGetValue((t.X, t.Y, t.Z), out int i))
            {
                var c = cells[i];
                if (!t.Part && c.Kind != "station")
                {
                    cells[i] = With(t, c.Kind, t.Block ?? c.Id, c.Tint, c.Glow, c.Shape);
                }
            }
            else
            {
                cells.Add(With(t, "block", t.Block ?? "iron_wall", 0, 0, 0));
            }
        }

        return cells;
    }

    private static ShipLayoutCell With(ShipTrimCell t, string kind, string id, int tint, int glow, int shape) => new()
    {
        X = t.X,
        Y = t.Y,
        Z = t.Z,
        Kind = t.Block != null ? "block" : kind,
        Id = id,
        Tint = t.Tint ?? tint,
        Glow = t.Glow ?? glow,
        Shape = t.PackedShape() ?? shape,
    };
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>A template's hand list (<see cref="StructureTrim"/>) as the building lies in the world: boxes no rule touches, box sides
/// where another part joins, and the cells set one by one. Coordinates count from the building's corner.</summary>
internal sealed class LookMask
{
    private readonly List<(int X0, int Y0, int Z0, int X1, int Y1, int Z1)> _boxes = new();

    /// <summary>A cell set by hand. <c>Expect</c> null = any block, 0 = a free cell; <c>Block</c> null keeps the block, <c>Tint</c>
    /// null the dye.</summary>
    internal readonly struct HandCell
    {
        public HandCell(int x, int y, int z, ushort? expect, int shape, ushort? block, int? tint)
            => (X, Y, Z, Expect, Shape, Block, Tint) = (x, y, z, expect, shape, block, tint);

        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public ushort? Expect { get; }

        public int Shape { get; }

        public ushort? Block { get; }

        public int? Tint { get; }
    }

    public List<HandCell> Cells { get; } = new();

    /// <summary>Closed box sides, bits in the order of <see cref="HullEdgeForms.Sides"/>.</summary>
    public int Joints { get; private set; }

    /// <summary>No rules, only the cells of the list.</summary>
    public bool Off { get; private set; }

    /// <summary>The list of a place that stays plain.</summary>
    public static LookMask Nothing => new() { Off = true };

    /// <summary>The profile the list names, empty = none.</summary>
    public string Profile { get; private set; } = string.Empty;

    /// <summary>
    /// The hand list of <paramref name="t"/>, null when it has none. <paramref name="t"/> is the template as the file has it; the
    /// building lies <paramref name="turns"/> quarter turns round (<see cref="TemplateTransform.RotateY"/>), and before that mirrored
    /// left to right when <paramref name="mirrored"/>.
    /// </summary>
    public static LookMask? For(StructureTemplate t, int turns, GameContent content, bool mirrored = false)
        => For(t.Key, t.Width, t.Length, turns, content, mirrored);

    /// <summary>The same by the template's key and its unturned width and length.</summary>
    public static LookMask? For(string key, int width, int length, int turns, GameContent content, bool mirrored = false)
        => content.GetStructureTrim(key) is { } trim ? From(trim, width, length, turns, content, mirrored) : null;

    internal static LookMask From(StructureTrim trim, int width, int length, int turns, GameContent content, bool mirrored = false)
    {
        turns = ((turns % 4) + 4) % 4;
        var mask = new LookMask { Off = trim.Off, Profile = trim.Profile };
        foreach (string joint in trim.Joints)
        {
            int side = Array.IndexOf(StructureTrim.SideNames, joint);
            mask.Joints |= side < 0 ? 0 : 1 << TurnSide(side, turns, mirrored);
        }

        foreach (var box in trim.Masks)
        {
            var a = Place(box[0], box[2], width, length, turns, mirrored);
            var b = Place(box[3], box[5], width, length, turns, mirrored);
            mask._boxes.Add((Math.Min(a.X, b.X), Math.Min(box[1], box[4]), Math.Min(a.Z, b.Z),
                Math.Max(a.X, b.X), Math.Max(box[1], box[4]), Math.Max(a.Z, b.Z)));
        }

        foreach (var c in trim.Cells)
        {
            var (x, z) = Place(c.X, c.Z, width, length, turns, mirrored);
            int shape = c.PackedShape();
            mask.Cells.Add(new HandCell(x, c.Y, z, c.Expect.Length == 0 ? null : c.Expect == StructureTrim.FreeCell ? (ushort)0 : Id(content, c.Expect),
                LookTurns.Turn(mirrored ? LookTurns.MirrorX(shape) : shape, turns), c.Block is null ? null : Id(content, c.Block), c.Tint));
        }

        return mask;
    }

    /// <summary>A side of the box after the mirror and the turns.</summary>
    internal static int TurnSide(int side, int turns, bool mirrored)
    {
        side = mirrored && side is 2 or 3 ? side ^ 1 : side;
        for (int n = 0; n < turns; n++)
        {
            side = TemplateTransform.TurnUpFace(side);
        }

        return side;
    }

    /// <summary>Whether no rule may touch a cell (counted from the building's corner).</summary>
    public bool Covers(int x, int y, int z)
    {
        foreach (var b in _boxes)
        {
            if (x >= b.X0 && x <= b.X1 && y >= b.Y0 && y <= b.Y1 && z >= b.Z0 && z <= b.Z1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds a box no rule touches — for a generator that knows such a place itself (a gap, a lane).</summary>
    public LookMask Cover(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        _boxes.Add((x0, y0, z0, x1, y1, z1));
        return this;
    }

    /// <summary>Takes in the list of a part (a module of a station) whose box begins at a cell of this building; null = it has none. A
    /// part without rules is covered whole.</summary>
    public LookMask Merge(LookMask? part, int x, int y, int z, int width, int height, int length)
    {
        if (part is null)
        {
            return this;
        }

        foreach (var b in part._boxes)
        {
            Cover(x + b.X0, y + b.Y0, z + b.Z0, x + b.X1, y + b.Y1, z + b.Z1);
        }

        if (part.Off)
        {
            Cover(x, y, z, x + width - 1, y + height - 1, z + length - 1);
        }

        foreach (var c in part.Cells)
        {
            Cells.Add(new HandCell(x + c.X, y + c.Y, z + c.Z, c.Expect, c.Shape, c.Block, c.Tint));
        }

        return this;
    }

    private static (int X, int Z) Place(int x, int z, int width, int length, int turns, bool mirrored)
    {
        x = mirrored ? width - 1 - x : x;
        for (int n = 0; n < turns; n++)
        {
            (x, z) = (length - 1 - z, x);
            (width, length) = (length, width);
        }

        return (x, z);
    }

    // An unknown key is a content error the load names; here it matches nothing.
    private static ushort Id(GameContent content, string key) => content.GetBlock(key)?.NumericId.Value ?? ushort.MaxValue;
}

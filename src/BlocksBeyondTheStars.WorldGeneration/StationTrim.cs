// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4811: what a station gets beside the cut edges of its hull (<see cref="LookProfiles.Station"/>), collected while the generator
/// builds and laid as its last step (<see cref="Dress"/>): the forms of the pieces it sets outside — a stepped dome becomes smooth, a
/// mast slim, a dish round, a hopper a funnel — a small group of pipes and vents on some roofs, and the dark line round the belly of a
/// station without a colour of its own. The pieces themselves, their places and every random draw are those of a plain station. Null
/// stands for "no look" wherever one is handed on.
/// </summary>
public sealed class StationTrim
{
    /// <summary>The dark line round the belly, the one the ships wear.</summary>
    internal const int BellyDye = 0x5A646F;

    /// <summary>Of a hundred modules with a bare roof so many carry a group.</summary>
    private const int GroupShare = 55;

    /// <summary>A group keeps this far from the edge of its roof.</summary>
    private const int RoofRim = 2;

    private const int Up = 0;
    private const int Down = 1;

    /// <summary>The groups: cells along and across the roof's long side. A pipe always ends at a vent.</summary>
    private static readonly (int Along, int Across, BlockShape Form)[][] Groups =
    {
        new[] { (0, 0, BlockShape.PipeRun), (1, 0, BlockShape.PipeRun), (2, 0, BlockShape.PipeRun), (3, 0, BlockShape.HullVent) },
        new[] { (0, 0, BlockShape.HullVent), (1, 0, BlockShape.HullVent), (0, 1, BlockShape.PipeRun), (1, 1, BlockShape.PipeRun) },
        new[] { (0, 0, BlockShape.HullVent), (1, 0, BlockShape.PipeRun), (2, 0, BlockShape.PipeRun), (0, 1, BlockShape.Antenna) },
    };

    private readonly GameContent _content;
    private readonly LookMask _mask;
    private readonly List<(Vector3i Min, Vector3i Max)> _modules = new();
    private readonly List<List<LookMask.HandCell>> _pieces = new(); // laid whole or not at all

    internal StationTrim(GameContent content, LookMask? mask = null) => (_content, _mask) = (content, mask ?? new LookMask());

    /// <summary>A trim when the station gets a look, else null.</summary>
    internal static StationTrim? For(bool look, GameContent content, Func<LookMask?>? mask = null) => look ? new StationTrim(content, mask?.Invoke()) : null;

    /// <summary>Notes the box of a module (inclusive), whose roof may carry a group of parts.</summary>
    internal void Module(Vector3i min, Vector3i max) => _modules.Add((min, max));

    // ---------------------------------------------------------------- the pieces outside

    /// <summary>One ring of a stepped dome, on its row: the rings one block in and one up of each other make one smooth face.
    /// <paramref name="shell"/> is what it is made of: where the wing of a floor above reaches into it, the ring stays square.</summary>
    internal void Ring(int x0, int x1, int z0, int z1, int y, ushort shell)
    {
        Piece().Cover(x0, y, z0, x1, y, z1);
        if (x1 - x0 < 2 || z1 - z0 < 2)
        {
            return; // too small for a corner on both sides
        }

        Rim(x0, x1, z0, z1, y, Up, shell);
    }

    /// <summary>A mast one block thick from <paramref name="y0"/> to <paramref name="y1"/>; what stands on it keeps its cube.</summary>
    internal void Mast(int x, int z, int y0, int y1, ushort block)
    {
        Piece().Cover(x, y0, z, x, y1 + 1, z);
        for (int y = y0; y <= y1; y++)
        {
            Form(x, y, z, ShapeCode.Pack(BlockShape.Post, 0), block);
        }
    }

    /// <summary>A radio dish on its post at row <paramref name="y"/>: plate and rim are cut from below, one round bowl.</summary>
    internal void Dish(int cx, int cz, int y, ushort post, ushort plate)
    {
        Piece().Cover(cx - 2, y, cz - 2, cx + 2, y + 2, cz + 2);
        Form(cx, y, cz, ShapeCode.Pack(BlockShape.Post, 0), post);
        Rim(cx - 1, cx + 1, cz - 1, cz + 1, y + 1, Down, plate);
        for (int n = -1; n <= 1; n++)
        {
            foreach (int far in new[] { -2, 2 })
            {
                int x = far > 0 ? 2 : 3, z = far > 0 ? 4 : 5, turn = n > 0 ? 1 : 0; // the sides it looks to, the end it bends round
                Form(cx + far, y + 2, cz + n, n == 0 ? Slope(Down, x) : Corner(Down, x, 5 - turn), plate);
                Form(cx + n, y + 2, cz + far, n == 0 ? Slope(Down, z) : Corner(Down, z, 3 - turn), plate);
            }
        }
    }

    /// <summary>An ore hopper on its spout at row <paramref name="y"/>: the lower ring narrows to a funnel.</summary>
    internal void Hopper(int cx, int cz, int y, ushort hull)
    {
        Piece().Cover(cx - 1, y, cz - 1, cx + 1, y + 2, cz + 1);
        Rim(cx - 1, cx + 1, cz - 1, cz + 1, y + 1, Down, hull);
    }

    private void Rim(int x0, int x1, int z0, int z1, int y, int flat, ushort block)
    {
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                int a = x == x1 ? 2 : x == x0 ? 3 : -1, b = z == z1 ? 4 : z == z0 ? 5 : -1;
                if (a >= 0 || b >= 0)
                {
                    Form(x, y, z, a >= 0 && b >= 0 ? Corner(flat, a, b) : Slope(flat, Math.Max(a, b)), block);
                }
            }
    }

    private static int Slope(int flat, int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[low]);

    private static int Corner(int flat, int a, int b) => HullEdgeForms.OuterCorner(HullEdgeForms.Sides[flat], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);

    private void Form(int x, int y, int z, int shape, ushort block) => _pieces[^1].Add(new LookMask.HandCell(x, y, z, block, shape, null, null));

    /// <summary>Begins the next piece.</summary>
    private LookMask Piece()
    {
        _pieces.Add(new List<LookMask.HandCell>());
        return _mask;
    }

    // ---------------------------------------------------------------- the last step

    /// <summary>The finished station with its look; without one (<paramref name="trim"/> null) as it is. <paramref name="profile"/>: the
    /// profile a template's own list names, null = the stations'.</summary>
    internal static StationStructure Dress(StationStructure s, StationTrim? trim, GameContent content, long seed, LookProfile? profile = null)
    {
        profile ??= LookProfiles.Station;
        if (trim is null || (LookProfiles.Swap?.Invoke(profile) ?? profile).IsEmpty)
        {
            return s;
        }

        if (trim._mask.Off)
        {
            return StructureLook.Dress(s, true, profile, content, seed, trim._mask);
        }

        var field = new LookField(s.ToGrid(), LookGround.Free, content, Array.Empty<SettlementMarker>());
        foreach (var piece in trim._pieces)
        {
            if (piece.TrueForAll(c => field.Grid.Get(c.X, c.Y, c.Z) == c.Expect))
            {
                trim._mask.Cells.AddRange(piece);
            }
        }

        trim.KeepMouthsFree(field);
        trim.PlaceGroups(field, seed);
        return trim.WithBelly(StructureLook.Dress(s, true, profile, content, seed, trim._mask), field);
    }

    /// <summary>The space before every energy field that looks outside, one block wider all round and out to the edge of the box: nothing
    /// is set where a ship flies in.</summary>
    private void KeepMouthsFree(LookField field)
    {
        var g = field.Grid;
        ushort wall = _content.GetBlock("force_field")?.NumericId.Value ?? 0;
        for (int side = 2; side < 6 && wall != 0; side++)
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < g.Blocks.Length; i++)
            {
                if (g.Blocks[i] == wall && field.LooksOut(i, side) && seen.Add(i))
                {
                    CoverMouth(field, i, side, wall, seen);
                }
            }
        }
    }

    private void CoverMouth(LookField field, int first, int side, ushort wall, HashSet<int> seen)
    {
        var open = new Stack<int>(new[] { first });
        Vector3i min = field.CellOf(first), max = min;
        while (open.Count > 0)
        {
            int at = open.Pop();
            var p = field.CellOf(at);
            min = new Vector3i(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
            max = new Vector3i(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
            for (int next = 0; next < 6; next++)
            {
                if (next / 2 != side / 2 && field.Next(at, next, out int beside) && field.Grid.Blocks[beside] == wall && field.LooksOut(beside, side) && seen.Add(beside))
                {
                    open.Push(beside);
                }
            }
        }

        var g = field.Grid;
        bool alongX = side < 4;
        _mask.Cover(side == 2 ? max.X + 1 : alongX ? 0 : min.X - 1, min.Y - 1, side == 4 ? max.Z + 1 : alongX ? min.Z - 1 : 0,
            side == 3 ? min.X - 1 : alongX ? g.W - 1 : max.X + 1, max.Y + 1, side == 5 ? min.Z - 1 : alongX ? max.Z + 1 : g.L - 1);
    }

    // ---------------------------------------------------------------- the groups on the roofs

    /// <summary>One group on every second roof or so, off its middle and along its long side. Which roof, which group and where is a hash.</summary>
    private void PlaceGroups(LookField field, long seed)
    {
        ushort plate = _content.GetBlock("iron_wall")?.NumericId.Value ?? 0;
        var order = new List<(ulong Roll, int Module)>();
        for (int i = 0; i < _modules.Count; i++)
        {
            order.Add((StableHashing.Mix64(StableHashing.Mixed("station:roof", seed) + (ulong)i), i));
        }

        order.Sort();
        int left = LookProfiles.Station.MaxAdded;
        foreach (var (roll, module) in order)
        {
            if (roll % 100 < GroupShare && left >= 4 && plate != 0)
            {
                left -= PlaceGroup(field, _modules[module], roll / 100, plate);
            }
        }
    }

    private int PlaceGroup(LookField field, (Vector3i Min, Vector3i Max) box, ulong roll, ushort plate)
    {
        bool alongX = box.Max.X - box.Min.X >= box.Max.Z - box.Min.Z;
        int row = box.Max.Y + 1, w = box.Max.X - box.Min.X, l = box.Max.Z - box.Min.Z;
        int runs = (alongX ? w : l) - (2 * RoofRim), wide = (alongX ? l : w) - (2 * RoofRim);
        for (int g = 0; g < Groups.Length; g++)
        {
            var group = Groups[(int)((roll + (ulong)g) % (ulong)Groups.Length)];
            int length = 0, width = 0;
            foreach (var (along, across, _) in group)
            {
                (length, width) = (Math.Max(length, along), Math.Max(width, across));
            }

            int spots = (runs - length + 1) * (wide - width + 1);
            for (int n = 0; n < spots && runs >= length && wide >= width; n++)
            {
                int spot = (int)(((roll >> 8) + (ulong)n) % (ulong)spots);
                int a0 = RoofRim + (spot / (wide - width + 1)), b0 = RoofRim + (spot % (wide - width + 1));
                Vector3i At(int a, int b) => new(box.Min.X + (alongX ? a0 + a : b0 + b), row, box.Min.Z + (alongX ? b0 + b : a0 + a));
                if (Array.TrueForAll(group, c => Stands(field, At(c.Along, c.Across), plate)))
                {
                    foreach (var (along, across, form) in group)
                    {
                        var p = At(along, across);
                        _mask.Cells.Add(new LookMask.HandCell(p.X, p.Y, p.Z, 0, ShapeCode.Pack(form, alongX ? 0 : 1), plate, null));
                    }

                    return group.Length;
                }
            }
        }

        return 0;
    }

    /// <summary>Whether a part may stand here: on bare plating, under the open sky, nothing beside it, not before a mouth.</summary>
    private bool Stands(LookField field, Vector3i p, ushort plate)
    {
        var g = field.Grid;
        if (!g.In(p.X, p.Y, p.Z) || p.Y == 0 || g.Get(p.X, p.Y - 1, p.Z) != plate || _mask.Covers(p.X, p.Y, p.Z))
        {
            return false;
        }

        for (int x = p.X - 1; x <= p.X + 1; x++)
            for (int z = p.Z - 1; z <= p.Z + 1; z++)
            {
                if (!g.In(x, p.Y, z) || !field.Is(g.Index(x, p.Y, z), LookField.Outside))
                {
                    return false;
                }
            }

        return true;
    }

    // ---------------------------------------------------------------- the belly

    /// <summary>Dyes the edge of the belly dark where its plates carry no dye yet. <paramref name="plain"/>: the station before its
    /// look, where every block still says which of its sides look out.</summary>
    private StationStructure WithBelly(StationStructure s, LookField plain)
    {
        var grid = s.ToGrid();
        for (int i = 0; i < grid.Blocks.Length; i++)
        {
            var p = plain.CellOf(i);
            if (plain.Grid.Blocks[i] != 0 && plain.Blocks.Is(grid.Blocks[i], LookBlocks.Plating) && !grid.Mods.ContainsKey(i) && plain.LooksOut(i, Down)
                && !_mask.Covers(p.X, p.Y, p.Z) && (plain.LooksOut(i, 2) || plain.LooksOut(i, 3) || plain.LooksOut(i, 4) || plain.LooksOut(i, 5)))
            {
                grid.Mods[i] = (BellyDye, 0);
            }
        }

        return s.WithCells(grid);
    }
}

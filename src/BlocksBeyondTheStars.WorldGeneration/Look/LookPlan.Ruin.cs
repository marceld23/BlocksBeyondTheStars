// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a fallen building: what is left of the intact look, then broken edges where something broke away, and smaller
/// pieces in the rubble (<see cref="RuinCutter"/>). Never fewer blocks, only smaller ones, so the ruin pass keeps the last word on what
/// stands.</summary>
internal sealed partial class LookPlan
{
    private BitArray? _wasSolid;

    /// <summary>Whether a profile of the plan gives a ruin more than what is left of the intact look.</summary>
    public bool Breaks => _wasSolid is not null;

    private void RememberIntact(VoxelGrid grid)
    {
        _wasSolid = new BitArray(grid.Blocks.Length);
        for (int i = 0; i < grid.Blocks.Length; i++)
        {
            _wasSolid[i] = grid.Blocks[i] != 0;
        }
    }

    /// <summary>Counts a box of the intact building as built up: a generator that draws its building broken already (a watchtower without
    /// its top) gets broken edges there as if the ruin pass had taken the missing blocks.</summary>
    public void CountAsWhole(VoxelGrid grid, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        for (int x = x0; x <= x1 && _wasSolid is not null; x++)
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                {
                    if (grid.In(x, y, z))
                    {
                        _wasSolid[grid.Index(x, y, z)] = true;
                    }
                }
    }

    /// <summary>Lays the look over a ruin. <paramref name="seated"/>: the markers as they came to rest; nothing changes under, at or over
    /// one, nor beside a door. Small parts are gone with the power. <paramref name="dress"/>: what will be put up in the ruin later, for a
    /// statue is a way up too.</summary>
    public int LayRuin(VoxelGrid grid, IReadOnlyList<SettlementMarker> seated, in LookGround ground, LayoutDress? dress = null)
    {
        var clear = ClearOf(grid, seated);
        var guard = _wasSolid is not null && _regions.Any(r => r.Profile.RuinKeepRows > 0)
            ? new RuinClimb(Dressed(grid, seated, dress), ground, RuinClimb.WallTop(grid, _wasSolid)) : null;
        var loose = Loose(grid, ground, clear);
        var laid = new List<int>();
        Lay(grid, c =>
        {
            bool wanted = c.Kind != LookKind.Part && !clear.Contains(c.Index) && !loose.Contains(c.Index) && (guard is null || (!c.Added && guard.MayLower(c.Index)));
            if (wanted)
            {
                laid.Add(c.Index);
            }

            return wanted;
        });
        if (_wasSolid is null)
        {
            return laid.Count;
        }

        var cutter = new RuinCutter(new LookField(grid, ground, _content, seated), _content, _wasSolid, clear, guard, laid);
        return laid.Count + _regions.Where(r => r.Profile.RuinEdges > 0 || r.Profile.Rubble > 0).Sum(cutter.Break);
    }

    /// <summary>What a list adds and nothing carries any more: like every added cell it needs all the blocks it touched, or the ground;
    /// one that touched only others of the list needs one of them to stay.</summary>
    private HashSet<int> Loose(VoxelGrid grid, in LookGround ground, HashSet<int> clear)
    {
        var loose = new HashSet<int>();
        var hanging = new HashSet<int>();
        var carried = new Stack<Vector3i>();
        foreach (var c in _cells.Where(c => c.Kind == LookKind.Hand && c.Added))
        {
            var p = new Vector3i(c.Index / (grid.H * grid.L), c.Index / grid.L % grid.H, c.Index % grid.L);
            loose.Add(c.Index);
            if (clear.Contains(c.Index) || grid.Blocks[c.Index] != 0 || !Stands(grid, c))
            {
                continue;
            }

            if (c.Stand != 0 || (ground.Grounded && p.Y <= ground.FloorAt(p.X, p.Z) + 1))
            {
                loose.Remove(c.Index);
                carried.Push(p);
            }
            else
            {
                hanging.Add(c.Index);
            }
        }

        while (carried.TryPop(out var p))
        {
            foreach (var d in HullEdgeForms.Sides)
            {
                var next = new Vector3i(p.X + d.X, p.Y + d.Y, p.Z + d.Z);
                if (grid.In(next.X, next.Y, next.Z) && grid.Index(next.X, next.Y, next.Z) is var i && hanging.Remove(i))
                {
                    loose.Remove(i);
                    carried.Push(next);
                }
            }
        }

        return loose;
    }

    /// <summary>The ruin with its dress, on a copy.</summary>
    private static VoxelGrid Dressed(VoxelGrid grid, IReadOnlyList<SettlementMarker> markers, LayoutDress? dress)
    {
        if (dress is null)
        {
            return grid;
        }

        var copy = VoxelGrid.CopyOf(grid.W, grid.H, grid.L, grid.Blocks, grid.Mods, grid.Shapes);
        copy.Cavity.Or(grid.Cavity);
        copy.Air.Or(grid.Air);
        dress.Apply(copy, markers.ToList());
        return copy;
    }

    private static HashSet<int> ClearOf(VoxelGrid grid, IReadOnlyList<SettlementMarker> seated)
    {
        var clear = new HashSet<int>();
        foreach (var m in seated)
        {
            int ring = LookField.IsWayIn(m.Type) ? 1 : 0;
            for (int x = m.LocalPos.X - ring; x <= m.LocalPos.X + ring; x++)
                for (int y = m.LocalPos.Y - 1; y <= m.LocalPos.Y + 2; y++)
                    for (int z = m.LocalPos.Z - ring; z <= m.LocalPos.Z + ring; z++)
                    {
                        if (grid.In(x, y, z))
                        {
                            clear.Add(grid.Index(x, y, z));
                        }
                    }
        }

        return clear;
    }
}

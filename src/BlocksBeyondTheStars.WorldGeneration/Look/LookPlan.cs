// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a grid, planned on the intact building (<see cref="StructureLook.Plan(VoxelGrid, IReadOnlyList{SettlementMarker}, GameContent, LookProfile, in LookGround, long, LookMask?)"/>)
/// and laid over the finished one.</summary>
internal sealed partial class LookPlan
{
    /// <summary>What a limit takes away, first to last. Roof edges, awnings and what a list sets always stay.</summary>
    private static readonly LookKind[][] DropOrder =
    {
        new[] { LookKind.Part }, new[] { LookKind.SecondBand }, new[] { LookKind.Sill }, new[] { LookKind.Battlement, LookKind.Coping },
        new[] { LookKind.Upright }, new[] { LookKind.Under },
    };

    private readonly IReadOnlyList<LookRegion> _regions;
    private readonly GameContent _content;
    private readonly List<List<LookCell>> _found = new();
    private List<LookCell> _cells = new();

    public LookPlan(IReadOnlyList<LookRegion> regions, GameContent content) => (_regions, _content) = (regions, content);

    /// <summary>The cells in index order.</summary>
    public IReadOnlyList<LookCell> Cells => _cells;

    /// <summary>How many cells get another form or a part; the dark base is only a dye and does not count.</summary>
    public int Count => Seen(_cells);

    /// <summary>How many of them the plain building leaves free.</summary>
    public int Added => _cells.Count(c => c.Added);

    /// <summary>Adds what was found for the next region, within that region's own limits.</summary>
    internal void Add(IEnumerable<LookCell> cells) => _found.Add(cells.ToList());

    internal void Finish(LookField field, LookProfile? all)
    {
        int n = 0;
        foreach (var region in _regions.Where(r => !r.ChangesNothing))
        {
            _cells.AddRange(Within(_found[n++], region.Profile, field));
        }

        _cells = all is null || _regions.Count == 1 ? _cells : Within(_cells, all, field);
        _cells.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (_regions.Any(r => r.Profile.RuinEdges > 0 || r.Profile.Rubble > 0))
        {
            RememberIntact(field.Grid);
        }
    }

    /// <summary>Lays the look: every cell whose block still is the intact one, still free where a part goes, and whose neighbours still
    /// stand; what a list sets stays, but in a ruin (<see cref="LayRuin"/>). Returns how many cells it changed or added.</summary>
    public int Lay(VoxelGrid grid) => Lay(grid, _ => true);

    private int Lay(VoxelGrid grid, Func<LookCell, bool> wanted)
    {
        int laid = 0;
        foreach (var c in _cells)
        {
            int i = c.Index;
            if (grid.Blocks[i] != c.Expect || (grid.Shapes.TryGetValue(i, out int shape) ? shape : 0) != c.ExpectShape || (c.Kind != LookKind.Hand && !Stands(grid, c)) || !wanted(c)
                || (c.Added && (grid.Cavity[i] || grid.Air[i])))
            {
                continue;
            }

            grid.Blocks[i] = c.Block;
            if (c.Shape != 0)
            {
                grid.Shapes[i] = c.Shape;
            }
            else if (c.Kind == LookKind.Hand)
            {
                grid.Shapes.Remove(i);
            }

            Dye(grid, c);
            laid++;
        }

        return laid;
    }

    private static void Dye(VoxelGrid grid, LookCell c)
    {
        var (tint, glow) = grid.Mods.TryGetValue(c.Source >= 0 ? c.Source : c.Index, out var mods) ? mods : (0, 0);
        tint = c.Dye ?? tint;
        if (tint != 0 || glow != 0)
        {
            grid.Mods[c.Index] = (tint, glow);
        }
        else
        {
            grid.Mods.Remove(c.Index);
        }
    }

    private static bool Stands(VoxelGrid grid, LookCell c)
    {
        for (int side = 0; side < 6; side++)
        {
            var d = HullEdgeForms.Sides[side];
            if ((c.Stand & (1 << side)) != 0 && grid.Blocks[c.Index + (((d.X * grid.H) + d.Y) * grid.L) + d.Z] == 0)
            {
                return false;
            }
        }

        return true;
    }

    // ---------------------------------------------------------------- the limits

    private static int Seen(List<LookCell> cells) => cells.Count(c => c.Kind != LookKind.Base);

    private static List<LookCell> Within(List<LookCell> cells, LookProfile p, LookField field)
    {
        foreach (var kinds in DropOrder)
        {
            if (Seen(cells) <= p.MaxCells && cells.Count(c => c.Added) <= p.MaxAdded)
            {
                break;
            }

            var rest = cells.FindAll(c => Array.IndexOf(kinds, c.Kind) < 0);
            cells = Seen(rest) >= p.MinCells ? rest : cells;
        }

        foreach (var kinds in DropOrder)
        {
            var full = FullChunks(cells, p.MaxPerChunk, field);
            if (full.Count == 0)
            {
                break;
            }

            // Whole groups that reach into a full chunk: never half a row.
            var gone = new HashSet<(LookKind, int)>(cells.Where(c => Array.IndexOf(kinds, c.Kind) >= 0 && full.Contains(ChunkOf(field, c.Index)))
                .Select(c => (c.Kind, c.Group)));
            cells = cells.FindAll(c => !gone.Contains((c.Kind, c.Group)));
        }

        return cells;
    }

    private static HashSet<(int X, int Y, int Z)> FullChunks(List<LookCell> cells, int max, LookField field)
    {
        var counts = new Dictionary<(int X, int Y, int Z), int>();
        foreach (var c in Seen(cells) > max ? cells : new List<LookCell>()) // most houses have fewer in all
        {
            if (c.Kind != LookKind.Base)
            {
                var chunk = ChunkOf(field, c.Index);
                counts[chunk] = counts.TryGetValue(chunk, out int known) ? known + 1 : 1;
            }
        }

        return new HashSet<(int X, int Y, int Z)>(counts.Where(c => c.Value > max).Select(c => c.Key));
    }

    private static (int X, int Y, int Z) ChunkOf(LookField field, int i)
    {
        var p = field.CellOf(i);
        return (p.X / 16, p.Y / 16, p.Z / 16);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The look of a monument (#4813): planned on the archetype as it is drawn, laid over what the weather left, after the runes.</summary>
public static partial class MonumentGenerator
{
    private static LookPlan PlanLook(Canvas c, string archetype, GameContent content, long seed)
    {
        var grid = c.Grid();
        var plan = StructureLook.Plan(grid, c.Markers, content, IsFossil(archetype) ? LookProfiles.Fossil : LookProfiles.Monument, LookGround.Row(0), seed, MaskOf(c));
        if (IsFossil(archetype) || archetype == "circle")
        {
            plan.CountAsWhole(grid, 0, 0, 0, c.W - 1, c.H - 1, c.L - 1); // bones and standing stones are worn all over
        }

        foreach (var (x0, y0, z0, x1, y1, z1) in c.Broken)
        {
            plan.CountAsWhole(grid, x0, y0, z0, x1, y1, z1);
        }

        return plan;
    }

    /// <summary>A column that ends at <paramref name="top"/> although it was built up to <paramref name="whole"/>.</summary>
    private static void Stump(Canvas c, int x, int z, int top, int whole, ushort masonry)
    {
        Column(c, x, z, top, masonry);
        c.Broken.Add((x, top + 1, z, x, whole, z));
    }

    /// <summary>The course under a cornice that sails out over it keeps its edges: the cornice hangs on them.</summary>
    private static LookMask? MaskOf(Canvas c)
        => c.Cornice is { } row ? new LookMask().Cover(0, row - 1, 0, c.W - 1, row - 1, c.L - 1) : null;

    private static void LayLook(LookPlan plan, Canvas c, ushort masonry)
    {
        plan.LayRuin(c.Grid(), c.Markers, LookGround.Row(0));
        if (plan.Breaks && c.Cornice is { } row)
        {
            CloseCornice(c, row, masonry);
        }
    }

    /// <summary>The archetype draws a cornice as three rows of slabs with a gap on either side of the middle one, so the outer two touch
    /// the lintel along a line only. Where the lintel still stands and a row beside the gap too, a slab closes it to one plate.</summary>
    private static void CloseCornice(Canvas c, int row, ushort masonry)
    {
        int cz = c.L / 2;
        for (int x = 0; x < c.W; x++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                if (c.Get(x, row, cz + side) == 0 && c.Get(x, row - 1, cz + side) != 0 && c.Get(x, row, cz + (2 * side)) != 0)
                {
                    c.Set(x, row, cz + side, masonry, ShapeCode.Pack(BlockShape.Slab, 0));
                }
            }
        }
    }
}

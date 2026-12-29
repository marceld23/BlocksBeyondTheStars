// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4806: the look of a structure — cut roof edges, stepped roofs filled to slopes, awnings, sills, bands, small parts — found by
/// rule over a finished building and laid as the generator's last step. The plan is made from the INTACT building, so rooms, markers,
/// loot and every random draw come out exactly as without it, and a ruin wears what is left of the look.
/// <list type="bullet">
/// <item><b>Outside only.</b> A free cell is outside when it looks out of the box in at least three of the six directions or sees the
/// sky. A block takes a form only when every other side of it touches a full block, so no room is ever opened.</item>
/// <item><b>By profile.</b> What a kind of building gets is a <see cref="LookProfile"/>; the default one changes nothing.</item>
/// <item><b>By hand.</b> A template may carry a list (<c>data/structure_trims</c>): cells never to touch, and cells set one by one
/// (<see cref="LookMask"/>).</item>
/// </list>
/// Pure and deterministic: no random stream is drawn, every free choice is a hash of the seed and the cell.
/// </summary>
public static partial class StructureLook
{
    /// <summary>Whether a world of <paramref name="terrainGeneration"/> builds its structures with the look.</summary>
    public static bool For(int terrainGeneration) => terrainGeneration >= WorldDescription.RefinedStructuresGeneration;

    /// <summary>The same where a caller may decide it itself: <paramref name="look"/> null follows the generation.</summary>
    internal static bool For(bool? look, int terrainGeneration) => look ?? For(terrainGeneration);

    /// <summary>The look of one building that fills the whole grid, read from its intact cells.</summary>
    internal static LookPlan Plan(VoxelGrid intact, IReadOnlyList<SettlementMarker> markers, GameContent content, LookProfile profile,
        in LookGround ground, long seed, LookMask? mask = null)
        => Plan(intact, markers, content, new[] { LookRegion.Whole(intact, profile, seed, mask) }, ground, profile);

    /// <summary>
    /// The look of a grid that holds several buildings, each with its own profile, seed and hand list. What is outside is decided over
    /// the whole grid, so two houses wall to wall stay closed to each other. The regions must not overlap.
    /// <paramref name="all"/> carries the limits of everything together (null = only the regions' own).
    /// </summary>
    internal static LookPlan Plan(VoxelGrid intact, IReadOnlyList<SettlementMarker> markers, GameContent content,
        IReadOnlyList<LookRegion> regions, in LookGround ground, LookProfile? all = null)
    {
        var plan = new LookPlan(regions, content);
        var field = (LookField?)null;
        foreach (var region in regions)
        {
            if (!region.ChangesNothing)
            {
                field ??= new LookField(intact, ground, content, markers, regions.Count == 1 ? regions[0].Mask?.Joints ?? 0 : 0);
                plan.Add(new LookPlanner(field, region, markers).Find());
            }
        }

        if (field is not null)
        {
            plan.Finish(field, all);
        }

        return plan;
    }

    /// <summary>Plans and lays the look of an intact building; returns how many cells it changed or added.</summary>
    internal static int Apply(VoxelGrid grid, IReadOnlyList<SettlementMarker> markers, GameContent content, LookProfile profile,
        in LookGround ground, long seed, LookMask? mask = null)
        => Plan(grid, markers, content, profile, ground, seed, mask).Lay(grid);
}

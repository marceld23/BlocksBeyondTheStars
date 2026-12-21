// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>What a burning cell held before it caught fire, as far as its look needs to know (#4519).</summary>
public enum FireFuelKind
{
    /// <summary>Not recorded: a fire lit before #4519, or one a save from before it carries.</summary>
    Unknown = 0,

    /// <summary>Something small standing on or lying over the ground — a plant, a rug, a pool of oil: the cell burns as
    /// flames over a bed of embers on the block below.</summary>
    Ground = 1,

    /// <summary>A tree crown: the flames stand in a charred shell of leaves.</summary>
    Crown = 2,

    /// <summary>A solid block: the flames lick round its charred, glowing body.</summary>
    Block = 3,
}

/// <summary>
/// What burns in a fire cell (#4519). A cell that catches fire becomes the <c>fire</c> block, so the client no longer
/// knows what stood there. The server therefore writes the <see cref="FireFuelKind"/> into the fire cell's shape
/// descriptor when it lights it, and the client draws the cell by it: an ember bed, a charred crown or a charred block
/// under the flames, instead of the same flames everywhere.
/// <para>
/// The kind rides in the descriptor's YAW bits with the form index 0. A descriptor with form 0 is a plain cube for every
/// reader of the form (<see cref="ShapeCode.ShapeOf"/>, <see cref="ShapeCode.IsCube"/>), a fire cell has no collider and
/// no faces a quarter turn could show, and the descriptor already travels in <c>BlockChanged</c>, in the chunk data and
/// in the saved block edits — so the kind reaches every client and survives a restart with no new message, no new
/// block and no change to the save format. Burning out writes the ash (or air) with descriptor 0 again.
/// </para>
/// </summary>
public static class FireFuel
{
    /// <summary>The kind a block burns as. Null (an unknown block) is <see cref="FireFuelKind.Unknown"/>.</summary>
    public static FireFuelKind KindOf(BlockDefinition? fuel)
    {
        if (fuel == null)
        {
            return FireFuelKind.Unknown;
        }

        if (TreeFoliage.IsKey(fuel.Key))
        {
            return FireFuelKind.Crown;
        }

        // Plants never fill their cell (several are Solid on paper, see WalkThroughBlocks), a liquid has no body to
        // char, and a rug is a sheet on the floor.
        if (FloraCatalog.IsPlantKey(fuel.Key) || !fuel.Solid || fuel.Liquid
            || PropShapes.DefaultPlaceShape(fuel.Key) == (int)BlockShape.Sheet)
        {
            return FireFuelKind.Ground;
        }

        return FireFuelKind.Block;
    }

    /// <summary>The shape descriptor a fire cell of this kind carries (0 for <see cref="FireFuelKind.Unknown"/>).</summary>
    public static int Stamp(FireFuelKind kind) => ShapeCode.Pack(0, (int)kind, ShapeCode.UpPlusY);

    /// <summary>The kind a fire cell's descriptor names; <see cref="FireFuelKind.Unknown"/> when it carries a form
    /// (never written for a fire cell) or no stamp.</summary>
    public static FireFuelKind FromStamp(int descriptor)
        => ShapeCode.ShapeOf(descriptor) == 0 ? (FireFuelKind)ShapeCode.OrientationOf(descriptor) : FireFuelKind.Unknown;
}

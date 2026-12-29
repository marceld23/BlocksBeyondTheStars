// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>How much of one side of its cell a building form covers.</summary>
public enum SideCover
{
    /// <summary>Nothing the form can answer for: an edge at most, or a form <see cref="FormSides"/> does not know.</summary>
    None,

    /// <summary>The whole side.</summary>
    Full,

    /// <summary>The half along one edge: the side of a slab, the high wall of a low ramp.</summary>
    Half,

    /// <summary>The quarter along one edge: the side of a panel.</summary>
    Quarter,

    /// <summary>The half under a diagonal: the cut side of a ramp.</summary>
    Triangle,

    /// <summary>The quarter under a flat diagonal: the cut side of a low ramp.</summary>
    LowTriangle,
}

/// <summary>
/// The cell sides of the six forms houses are built from: slab, panel, ramp, low ramp and the two corner ramps (#4808). Each is a
/// body over the full floor of its cell, up to a height that depends on the place (<see cref="HeightAt"/>), turned like
/// every form (<see cref="BlockShapeFacts.Turn"/>).
/// <para>
/// A side is answered as a mask of 8 × 8 sample points in the axes of the WORLD, so the two cells of a joint can be compared
/// directly: equal masks are equal outlines, and a side whose points all lie in the other one is covered by it. The points
/// stand off the grid, so none ever lies on an edge of an outline. All masks are worked out once.
/// </para>
/// </summary>
public static class FormSides
{
    /// <summary>The mask of a side that is covered completely.</summary>
    public const ulong FullMask = ulong.MaxValue;

    /// <summary>How many keys <see cref="KeyOf"/> can answer: the six forms in 24 orientations.</summary>
    public const int KeyCount = 6 * 24;

    /// <summary>What stands beside a form when it is nothing that can hide a side of it: air, glass, a plant, a door, any other form.</summary>
    public const int Open = -1;

    /// <summary>What stands beside a form when it is an opaque block that fills its cell and holds a body up.</summary>
    public const int Cube = -2;

    private const int Samples = 8;

    private static readonly BlockShape[] Forms =
    {
        BlockShape.Slab, BlockShape.Panel, BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp,
    };

    private static readonly ulong[] Masks = BuildMasks();

    /// <summary>The key of a form of this family in its orientation (0 … <see cref="KeyCount"/> - 1), or -1 for every other form. A slab
    /// and a panel look the same after every quarter turn, so their four turns share one key. Whether the cell wears a painted
    /// design does not matter here.</summary>
    public static int KeyOf(int descriptor)
    {
        int form = (BlockShape)ShapeCode.ShapeOf(descriptor) switch
        {
            BlockShape.Slab => 0,
            BlockShape.Panel => 1,
            BlockShape.Ramp => 2,
            BlockShape.LowRamp => 3,
            BlockShape.CornerRamp => 4,
            BlockShape.InnerCornerRamp => 5,
            _ => -1,
        };
        int up = ShapeCode.UpFaceOf(descriptor);
        if (form < 0 || up > 5)
        {
            return -1;
        }

        return (((form * 6) + up) * 4) + (form < 2 ? 0 : ShapeCode.OrientationOf(descriptor));
    }

    /// <summary>A descriptor with this key.</summary>
    public static int DescriptorOf(int key) => ShapeCode.Pack(Forms[key / 24], key & 3, key / 4 % 6);

    /// <summary>The sample points the form with this key covers on the cell side <paramref name="face"/> (the face order of
    /// <see cref="ShapeCode.FaceDirection"/>).</summary>
    public static ulong MaskOf(int key, int face) => Masks[(key * 6) + face];

    /// <summary>The face on the other side of a joint.</summary>
    public static int Opposite(int face) => face ^ 1;

    /// <summary>Whether everything of the side <paramref name="mine"/> lies behind the side <paramref name="other"/> it meets.</summary>
    public static bool Covers(ulong other, ulong mine) => (mine & ~other) == 0;

    /// <summary>
    /// Whether nobody can ever see the side <paramref name="face"/> of the form with this key, so that it need not be drawn.
    /// <paramref name="beside"/> = the key of the form that stands there, <see cref="Cube"/> or <see cref="Open"/>. Beside a cube only a full
    /// side is hidden: a smaller one leaves the cube's edges free, and those are cut (the bevel), so one would look into the form.
    /// </summary>
    public static bool IsHidden(int key, int face, int beside)
        => beside == Cube ? MaskOf(key, face) == FullMask : beside >= 0 && Covers(MaskOf(beside, Opposite(face)), MaskOf(key, face));

    /// <summary>Whether that side needs no collision face. In the collision mesh a cube has no cut edges, and toward a side that is not
    /// full it keeps its whole face, so it covers every side.</summary>
    public static bool IsUntouchable(int key, int face, int beside) => beside == Cube || IsHidden(key, face, beside);

    /// <summary>Whether the form with this key closes the side <paramref name="face"/> of its cell, so that the cube there needs neither
    /// a face nor a cut edge toward it.</summary>
    public static bool SealsCube(int key, int face) => MaskOf(key, face) == FullMask;

    /// <summary>The height of an unturned form over the place (<paramref name="x"/>, <paramref name="z"/>) of its floor; 0 … 1.</summary>
    public static double HeightAt(BlockShape shape, double x, double z) => shape switch
    {
        BlockShape.Slab => 0.5,
        BlockShape.Panel => 0.25,
        BlockShape.Ramp => z,
        BlockShape.LowRamp => z / 2,
        BlockShape.CornerRamp => Math.Min(x, z),
        BlockShape.InnerCornerRamp => Math.Max(x, z),
        _ => 0,
    };

    /// <summary>What the form covers of the cell side <paramref name="face"/>, by name.</summary>
    public static SideCover CoverOf(int descriptor, int face)
    {
        int key = KeyOf(descriptor);
        if (key < 0)
        {
            return SideCover.None;
        }

        ulong mask = MaskOf(key, face);
        if (mask == FullMask)
        {
            return SideCover.Full;
        }

        // A straight half or quarter is made of whole rows or columns of the mask; a cut side is not.
        bool straight = IsRows(mask) || IsColumns(mask);
        return CountOf(mask) switch
        {
            0 => SideCover.None,
            > 24 => straight ? SideCover.Half : SideCover.Triangle,
            _ => straight ? SideCover.Quarter : SideCover.LowTriangle,
        };
    }

    private static bool IsRows(ulong mask)
    {
        for (int row = 0; row < Samples; row++)
        {
            if (((mask >> (row * Samples)) & 0xFF) is not (0 or 0xFF))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsColumns(ulong mask)
    {
        for (int row = 1; row < Samples; row++)
        {
            if (((mask >> (row * Samples)) & 0xFF) != (mask & 0xFF))
            {
                return false;
            }
        }

        return true;
    }

    private static int CountOf(ulong mask)
    {
        int count = 0;
        for (; mask != 0; mask &= mask - 1)
        {
            count++;
        }

        return count;
    }

    private static ulong[] BuildMasks()
    {
        var masks = new ulong[KeyCount * 6];
        for (int key = 0; key < KeyCount; key++)
        {
            int descriptor = DescriptorOf(key);
            for (int face = 0; face < 6; face++)
            {
                masks[(key * 6) + face] = SampleSide(descriptor, face);
            }
        }

        return masks;
    }

    private static ulong SampleSide(int descriptor, int face)
    {
        var (dx, dy, dz) = ShapeCode.FaceDirection(face);
        ulong mask = 0;
        for (int i = 0; i < Samples; i++)
        {
            for (int j = 0; j < Samples; j++)
            {
                // Two unequal shifts keep every point off the half lines and the diagonals an outline can have.
                double a = ((i + 0.5) / Samples) - 0.5 + 0.01, b = ((j + 0.5) / Samples) - 0.5 + 0.023;
                double wx = dx != 0 ? dx * 0.5 : a;
                double wy = dy != 0 ? dy * 0.5 : dx != 0 ? a : b;
                double wz = dz != 0 ? dz * 0.5 : b;
                if (Contains(descriptor, wx, wy, wz))
                {
                    mask |= 1UL << ((j * Samples) + i);
                }
            }
        }

        return mask;
    }

    /// <summary>Whether the turned form contains a point of its cell, measured from the middle of the cell (-0.5 … 0.5). The floor
    /// belongs to the body, its upper face does not.</summary>
    public static bool Contains(int descriptor, double wx, double wy, double wz)
    {
        // The turn is linear and keeps lengths, so its rows are also the way back.
        var x = BlockShapeFacts.Turn(descriptor, 1, 0, 0);
        var y = BlockShapeFacts.Turn(descriptor, 0, 1, 0);
        var z = BlockShapeFacts.Turn(descriptor, 0, 0, 1);
        double lx = (wx * x.X) + (wy * x.Y) + (wz * x.Z) + 0.5;
        double ly = (wx * y.X) + (wy * y.Y) + (wz * y.Z) + 0.5;
        double lz = (wx * z.X) + (wy * z.Y) + (wz * z.Z) + 0.5;
        return ly < HeightAt((BlockShape)ShapeCode.ShapeOf(descriptor), lx, lz);
    }
}

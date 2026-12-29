// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4817: the forms the builders of the story places set themselves while they write: what is round, broken or on the inside of a room,
/// where the rule of <see cref="StructureLook"/> finds no edge. A builder asks <see cref="Wanted"/>; its caller decides by wrapping the
/// sink (<see cref="StructureLookSink.For"/>), so a world without the look gets the plain blocks. Every free choice is a hash of the cell:
/// the vault's random stream belongs to its loot as well.
/// </summary>
internal static class StoryForms
{
    private const int Up = 0;
    private const int Down = 1;

    /// <summary>Whether what goes into <paramref name="sink"/> is to have the look.</summary>
    public static bool Wanted(IStructureCellSink sink)
        => sink is StructureLookSink && !(LookProfiles.Swap?.Invoke(LookProfiles.Story) ?? LookProfiles.Story).IsEmpty;

    /// <summary>A slope open above that falls to one side (<see cref="HullEdgeForms.Sides"/>).</summary>
    public static int Slope(int low) => HullEdgeForms.Slope(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[low]);

    /// <summary>The gentle one, half a block high.</summary>
    public static int LowRamp(int low) => ShapeCode.WithShape(Slope(low), (int)BlockShape.LowRamp);

    /// <summary>A block of which only the corner away from two sides is left at full height.</summary>
    public static int Corner(int a, int b) => HullEdgeForms.OuterCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);

    /// <summary>
    /// The form of a cell on the edge of a level shape, cut toward the outside so that ramps, outer and inner corners join all the way
    /// round, on a square as on a circle. 0 = not on the edge, a strip one block wide, or a cell with two inner corners.
    /// </summary>
    /// <param name="inside">Which columns belong to the shape.</param>
    /// <param name="x">The cell's column.</param>
    /// <param name="z">The cell's column.</param>
    /// <param name="under">Cut the lower edge instead of the upper one.</param>
    public static int Edge(Func<int, int, bool> inside, int x, int z, bool under = false)
    {
        bool strip = (!inside(x + 1, z) && !inside(x - 1, z)) || (!inside(x, z + 1) && !inside(x, z - 1));
        if (strip || !inside(x, z))
        {
            return 0;
        }

        var flat = HullEdgeForms.Sides[under ? Down : Up];
        int a = OpenSide(!inside(x + 1, z), !inside(x - 1, z), 2), b = OpenSide(!inside(x, z + 1), !inside(x, z - 1), 4);
        if (a >= 0 && b >= 0)
        {
            return HullEdgeForms.OuterCorner(flat, HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);
        }

        if (a >= 0 || b >= 0)
        {
            return HullEdgeForms.Slope(flat, HullEdgeForms.Sides[Math.Max(a, b)]);
        }

        int corner = 0;
        for (int sx = 2; sx < 4; sx++)
            for (int sz = 4; sz < 6; sz++)
            {
                if (inside(x + HullEdgeForms.Sides[sx].X, z) && inside(x, z + HullEdgeForms.Sides[sz].Z)
                    && !inside(x + HullEdgeForms.Sides[sx].X, z + HullEdgeForms.Sides[sz].Z))
                {
                    if (corner != 0)
                    {
                        return 0;
                    }

                    corner = HullEdgeForms.InnerCorner(flat, HullEdgeForms.Sides[sx], HullEdgeForms.Sides[sz]);
                }
            }

        return corner;
    }

    /// <summary>The piece between wall and ceiling in a free cell of a room: full at the wall and above, cut toward the room. 0 = no wall
    /// beside the cell.</summary>
    /// <param name="room">Which columns are the room.</param>
    /// <param name="x">The cell's column.</param>
    /// <param name="z">The cell's column.</param>
    public static int Cove(Func<int, int, bool> room, int x, int z)
    {
        int a = OpenSide(!room(x - 1, z), !room(x + 1, z), 2), b = OpenSide(!room(x, z - 1), !room(x, z + 1), 4);
        return a >= 0 && b >= 0 ? HullEdgeForms.InnerCorner(HullEdgeForms.Sides[Down], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b])
            : a >= 0 || b >= 0 ? HullEdgeForms.Slope(HullEdgeForms.Sides[Down], HullEdgeForms.Sides[Math.Max(a, b)]) : 0;
    }

    /// <summary>The hash of a column in [0, 1) for a free choice.</summary>
    public static double Roll(string salt, int x, int z) => SoaniriBuilder.Hash(salt, string.Empty, x, z);

    /// <summary>The head of a pillar that broke: a slanting stump that keeps one corner, or one with a corner knocked off.</summary>
    public static int Broken(string salt, int x, int z)
    {
        int roll = (int)(Roll(salt, x, z) * 8), a = 2 + (roll & 1), b = 4 + ((roll >> 1) & 1);
        return roll < 4 ? Corner(a, b) : HullEdgeForms.InnerCorner(HullEdgeForms.Sides[Up], HullEdgeForms.Sides[a], HullEdgeForms.Sides[b]);
    }

    /// <summary>
    /// The top of a wall that crumbled to another height in every column: against a neighbour that stands higher it slants down from it, at
    /// a corner that is open on two sides it breaks away. About a third stay blunt.
    /// </summary>
    /// <param name="roll">The column's hash in [0, 1).</param>
    /// <param name="height">The height of a column (0 = nothing stands there).</param>
    /// <param name="x">The column.</param>
    /// <param name="z">The column.</param>
    public static int Crumbled(double roll, Func<int, int, int> height, int x, int z)
    {
        int Beside(int side) => height(x + HullEdgeForms.Sides[side].X, z + HullEdgeForms.Sides[side].Z);
        int own = height(x, z), start = (int)(roll * 1000) & 3;
        for (int n = 0; n < 4 && roll < 0.7; n++)
        {
            int low = 2 + ((start + n) & 3);
            if (Beside(low ^ 1) > own && Beside(low) < own)
            {
                return Slope(low);
            }
        }

        int a = 2 + (start & 1), b = 4 + (start >> 1);
        return roll < 0.35 && Beside(a) < own && Beside(b) < own ? Corner(a, b) : 0;
    }

    /// <summary>A stone that fell from a wall or a pillar: small enough to step over.</summary>
    public static int Rubble(double roll)
    {
        int turn = (int)(roll * 1000) & 3;
        return (int)(roll * 100) % 3 switch
        {
            0 => ShapeCode.Pack(BlockShape.QuarterCube, turn),
            1 => LowRamp(2 + turn),
            _ => ShapeCode.Pack(BlockShape.Slab, 0),
        };
    }

    /// <summary>Whether a form may stand in a cell: under water it would leave a hole in the water, in a hillside one in the hill.</summary>
    public static bool IsFree(IStructureCellSink sink, GameContent content, int x, int y, int z)
        => sink.Get(x, y, z) is { IsAir: true } || content.BlockById(sink.Get(x, y, z)) is { Solid: false, Liquid: false, Key: not "water" };

    /// <summary>Writes a cell with a form.</summary>
    public static void PutForm(this IStructureCellSink sink, int x, int y, int z, BlockId block, int shape) => sink.Set(x, y, z, block, 0, 0, shape);

    /// <summary>The one side of a pair that is open; -1 = none or both.</summary>
    private static int OpenSide(bool plus, bool minus, int first) => plus == minus ? -1 : plus ? first : first + 1;
}

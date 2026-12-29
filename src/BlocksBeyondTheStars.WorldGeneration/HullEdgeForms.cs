// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4766: the turned form that cuts exactly the wanted edge off a full block. The caller says which sides look out of the hull
/// and gets the packed descriptor; the sides that are not cut stay full, so nothing opens toward the inside. The same three
/// answers as <c>slope</c>, <c>outer_corner</c> and <c>inner_corner</c> in <c>tools/ships/gen_ship_trims.py</c>.
/// </summary>
public static class HullEdgeForms
{
    /// <summary>The six directions, in the order of the up faces (<see cref="ShapeCode.FaceDirection"/>).</summary>
    public static readonly Vector3i[] Sides =
    {
        new(0, 1, 0), new(0, -1, 0), new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1),
    };

    // Which of a cell's eight corners a turned form keeps (bit x + 2y + 4z), to its descriptor.
    private static readonly Dictionary<int, int> Ramps = Turned(BlockShape.Ramp, (_, y, z) => y == 0 || z == 1);
    private static readonly Dictionary<int, int> Corners = Turned(BlockShape.CornerRamp, (x, y, z) => y == 0 || (x == 1 && z == 1));

    // An inner corner keeps seven corners whichever way it lies: here the up face decides too (up * 256 + kept corners).
    private static readonly Dictionary<int, int> InnerCorners = Turned(BlockShape.InnerCornerRamp, (x, y, z) => y == 0 || x == 1 || z == 1, byUp: true);

    /// <summary>A ramp whose slope looks out of the sides <paramref name="a"/> and <paramref name="b"/>.</summary>
    public static int Slope(Vector3i a, Vector3i b) => Ramps[Kept(c => !(On(c, a) && On(c, b)))];

    /// <summary>The corner where two slopes meet: it falls from <paramref name="flat"/> to the sides <paramref name="a"/> and
    /// <paramref name="b"/>.</summary>
    public static int OuterCorner(Vector3i flat, Vector3i a, Vector3i b) => Corners[Kept(c => !(On(c, flat) && (On(c, a) || On(c, b))))];

    /// <summary>The corner between two slopes that turn inward: only the corner at <paramref name="flat"/>, <paramref name="a"/>
    /// and <paramref name="b"/> is low, and the side <paramref name="flat"/> is the open one.</summary>
    public static int InnerCorner(Vector3i flat, Vector3i a, Vector3i b) => InnerCorners[(Array.IndexOf(Sides, flat) * 256) + Kept(c => !(On(c, flat) && On(c, a) && On(c, b)))];

    private static bool On((int X, int Y, int Z) corner, Vector3i side)
        => side.X != 0 ? corner.X == (side.X > 0 ? 1 : 0) : side.Y != 0 ? corner.Y == (side.Y > 0 ? 1 : 0) : corner.Z == (side.Z > 0 ? 1 : 0);

    private static int Kept(Func<(int X, int Y, int Z), bool> keeps)
    {
        int mask = 0;
        for (int i = 0; i < 8; i++)
        {
            mask |= keeps((i & 1, (i >> 1) & 1, i >> 2)) ? 1 << i : 0;
        }

        return mask;
    }

    private static Dictionary<int, int> Turned(BlockShape form, Func<int, int, int, bool> keeps, bool byUp = false)
    {
        var turns = new Dictionary<int, int>();
        for (int up = 0; up < 6; up++)
            for (int yaw = 0; yaw < 4; yaw++)
            {
                int descriptor = ShapeCode.Pack(form, yaw, up), mask = 0;
                for (int i = 0; i < 8; i++)
                {
                    int x = i & 1, y = (i >> 1) & 1, z = i >> 2;
                    if (!keeps(x, y, z))
                    {
                        continue;
                    }

                    var (tx, ty, tz) = BlockShapeFacts.Turn(descriptor, (2 * x) - 1, (2 * y) - 1, (2 * z) - 1);
                    mask |= 1 << (((tx + 1) / 2) + (ty + 1) + (2 * (tz + 1)));
                }

                mask += byUp ? up * 256 : 0;
                if (!turns.ContainsKey(mask))
                {
                    turns[mask] = descriptor;
                }
            }

        return turns;
    }
}

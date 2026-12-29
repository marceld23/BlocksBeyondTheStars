// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Turns and mirrors a form by its geometry. <see cref="TemplateTransform.TurnShape"/> steps the yaw, which turns a hanging
/// form the wrong way round; old worlds are built with that, so it stays, and the look uses this.</summary>
internal static class LookTurns
{
    // The world direction of a form's own three axes, to its (yaw, up): every one of the 24 turns.
    private static readonly Dictionary<((int, int, int), (int, int, int), (int, int, int)), (int Yaw, int Up)> Turns = AllTurns();

    /// <summary>The descriptor after <paramref name="turns"/> quarter turns of the building (a cell (x, z) goes to (L - 1 - z, x)).</summary>
    public static int Turn(int descriptor, int turns)
    {
        for (int n = ((turns % 4) + 4) % 4; n > 0 && !ShapeCode.IsCube(descriptor); n--)
        {
            descriptor = Mapped(descriptor, v => (-v.Z, v.Y, v.X), v => v);
        }

        return descriptor;
    }

    /// <summary>The descriptor of the building mirrored left to right. Every form is its own mirror image: the corner forms across
    /// their diagonal, the others across their middle.</summary>
    public static int MirrorX(int descriptor)
    {
        bool corner = (BlockShape)ShapeCode.ShapeOf(descriptor) is BlockShape.CornerRamp or BlockShape.InnerCornerRamp or BlockShape.QuarterCube;
        return ShapeCode.IsCube(descriptor) ? descriptor
            : Mapped(descriptor, v => (-v.X, v.Y, v.Z), corner ? v => (v.Z, v.Y, v.X) : v => (-v.X, v.Y, v.Z));
    }

    private static int Mapped(int descriptor, Func<(int X, int Y, int Z), (int, int, int)> world, Func<(int X, int Y, int Z), (int X, int Y, int Z)> own)
    {
        (int, int, int) Axis(int x, int y, int z)
        {
            var v = own((x, y, z));
            return world(BlockShapeFacts.Turn(descriptor, v.X, v.Y, v.Z));
        }

        var (yaw, up) = Turns[(Axis(1, 0, 0), Axis(0, 1, 0), Axis(0, 0, 1))];
        return ShapeCode.Pack(ShapeCode.ShapeOf(descriptor), yaw, up);
    }

    private static Dictionary<((int, int, int), (int, int, int), (int, int, int)), (int, int)> AllTurns()
    {
        var turns = new Dictionary<((int, int, int), (int, int, int), (int, int, int)), (int, int)>();
        for (int up = 0; up < 6; up++)
            for (int yaw = 0; yaw < 4; yaw++)
            {
                int d = ShapeCode.Pack(BlockShape.Ramp, yaw, up);
                turns[(BlockShapeFacts.Turn(d, 1, 0, 0), BlockShapeFacts.Turn(d, 0, 1, 0), BlockShapeFacts.Turn(d, 0, 0, 1))] = (yaw, up);
            }

        return turns;
    }
}

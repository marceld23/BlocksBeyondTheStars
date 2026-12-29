// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Concurrent;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What a turned form fills of its cell, in eighths: 8 x 8 x 8 small cells, a small one is full when its middle is. For the
/// proofs of the look: does a part touch what carries it, and are two descriptors the same body.</summary>
internal static class StructureLookForms
{
    public const int N = 8;

    private static readonly ConcurrentDictionary<int, bool[]> Known = new();

    /// <summary>The small cells of a descriptor, <c>(x * N + y) * N + z</c>, in the world's axes.</summary>
    public static bool[] Of(int descriptor) => Known.GetOrAdd(descriptor, Build);

    public static bool Same(int a, int b) => a == b || (ShapeCode.ShapeOf(a) == ShapeCode.ShapeOf(b) && Of(a).SequenceEqual(Of(b)));

    /// <summary>How many small faces two neighbouring cells share: <paramref name="b"/> lies beside <paramref name="a"/> on the side
    /// (dx, dy, dz).</summary>
    public static int Contact(int a, int b, int dx, int dy, int dz)
    {
        bool[] one = Of(a), other = Of(b);
        int faces = 0;
        for (int u = 0; u < N; u++)
            for (int v = 0; v < N; v++)
            {
                int Far(int d, int free) => d > 0 ? N - 1 : d < 0 ? 0 : free;
                var (x, y, z) = dx != 0 ? (Far(dx, 0), u, v) : dy != 0 ? (u, Far(dy, 0), v) : (u, v, Far(dz, 0));
                var (ox, oy, oz) = (dx != 0 ? N - 1 - x : x, dy != 0 ? N - 1 - y : y, dz != 0 ? N - 1 - z : z);
                faces += one[(((x * N) + y) * N) + z] && other[(((ox * N) + oy) * N) + oz] ? 1 : 0;
            }

        return faces;
    }

    private static bool[] Build(int descriptor)
    {
        var cells = new bool[N * N * N];
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
                for (int z = 0; z < N; z++)
                {
                    var (wx, wy, wz) = BlockShapeFacts.Turn(descriptor, (2 * x) + 1 - N, (2 * y) + 1 - N, (2 * z) + 1 - N);
                    int Cell(int w) => (w + N - 1) / 2;
                    cells[(((Cell(wx) * N) + Cell(wy)) * N) + Cell(wz)] = Fills(ShapeCode.ShapeOf(descriptor), Middle(x), Middle(y), Middle(z));
                }

        return cells;
    }

    private static double Middle(int cell) => (cell + 0.5) / N;

    /// <summary>The forms the look lays, as <c>BlockShapeGeometry</c> of the client draws them; the small ship parts by the foot they
    /// stand on. Any other form counts as its whole cell.</summary>
    private static bool Fills(int shape, double x, double y, double z)
    {
        const double Slack = 1e-9; // a slope runs through the middles of the small cells
        double fromAxis = Math.Max(Math.Abs(x - 0.5), Math.Abs(z - 0.5));
        return (BlockShape)shape switch
        {
            BlockShape.Slab => y < 0.5,
            BlockShape.Panel => y < 0.25,
            BlockShape.Sheet => y < 0.125,
            BlockShape.Ramp => y <= z + Slack,
            BlockShape.LowRamp => y <= (z / 2) + Slack,
            BlockShape.CornerRamp => y <= Math.Min(x, z) + Slack,
            BlockShape.InnerCornerRamp => y <= Math.Max(x, z) + Slack,
            BlockShape.QuarterCube => x < 0.5 && y < 0.5 && z < 0.5,
            BlockShape.Pyramid or BlockShape.Cone => fromAxis <= (1 - y) / 2,
            BlockShape.Post => fromAxis < 0.2,
            BlockShape.Beam => Math.Abs(y - 0.5) < 0.2 && Math.Abs(z - 0.5) < 0.2,
            BlockShape.HullVent or BlockShape.RunningLight => y < 0.2,
            BlockShape.PipeRun => Math.Abs(z - 0.5) < 0.2 && (y > 0.25 || Math.Abs(x - 0.5) > 0.2),
            BlockShape.Antenna => y < 0.2 ? fromAxis < 0.3 : fromAxis < 0.1,
            _ => true,
        };
    }
}

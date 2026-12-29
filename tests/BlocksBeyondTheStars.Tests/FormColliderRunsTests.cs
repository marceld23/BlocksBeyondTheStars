// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4808: the joined collision faces of slopes, slabs and panels. Rays through random heaps of cubes and forms check that the
/// surface has no hole: wherever a ray goes from the open into something solid or out of it, a face has to stand, also over a chunk
/// border and beside a chunk that is not there. The cube side of a joint follows the rule the client's mesher uses.
/// </summary>
public sealed class FormColliderRunsTests
{
    private const int N = WorldConstants.ChunkSize;

    /// <summary>A triangle of the collision mesh in blocks, with the direction it looks.</summary>
    private readonly record struct Tri((double X, double Y, double Z) A, (double X, double Y, double Z) B, (double X, double Y, double Z) C);

    /// <summary>A small world: air, cubes, forms that take part, and forms that count as open for everyone (a painted or a glass one).</summary>
    private sealed class Heap
    {
        private readonly Dictionary<(int X, int Y, int Z), (int Key, bool Apart)> _cells = new();

        public IEnumerable<(int X, int Y, int Z)> Cells => _cells.Keys;

        public void SetCube(int x, int y, int z) => _cells[(x, y, z)] = (FormSides.Cube, false);

        public void SetForm(int x, int y, int z, int descriptor, bool apart = false) => _cells[(x, y, z)] = (FormSides.KeyOf(descriptor), apart);

        public (int Key, bool Apart) At(int x, int y, int z) => _cells.GetValueOrDefault((x, y, z), (FormSides.Open, false));

        /// <summary>What a neighbour takes the cell for.</summary>
        public int Beside(int x, int y, int z) => At(x, y, z) is { Apart: false } c ? c.Key : FormSides.Open;

        public bool Solid(double x, double y, double z)
        {
            int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y), cz = (int)Math.Floor(z);
            int key = At(cx, cy, cz).Key;
            return key == FormSides.Cube
                || (key >= 0 && FormSides.Contains(FormSides.DescriptorOf(key), x - cx - 0.5, y - cy - 0.5, z - cz - 0.5));
        }

        public Heap Only(Func<(int X, int Y, int Z), bool> loaded)
        {
            var part = new Heap();
            foreach (var (cell, value) in _cells.Where(c => loaded(c.Key)))
            {
                part._cells[cell] = value;
            }

            return part;
        }
    }

    /// <summary>The collision mesh of one chunk, and how many polygons the forms gave.</summary>
    private static List<Tri> Mesh(Heap heap, int chunkX, FormColliderRuns runs)
    {
        var bits = new byte[N * N * N];
        runs.Clear();
        foreach (var (x, y, z) in heap.Cells.Where(c => c.X >> 4 == chunkX))
        {
            var (key, apart) = heap.At(x, y, z);
            int hidden = 0;
            for (int f = 0; f < 6; f++)
            {
                var (dx, dy, dz) = ShapeCode.FaceDirection(f);
                int beside = heap.Beside(x + dx, y + dy, z + dz);
                if (key == FormSides.Cube)
                {
                    bool closed = beside == FormSides.Cube || (beside >= 0 && FormSides.SealsCube(beside, FormSides.Opposite(f)));
                    bits[WorldConstants.LocalIndex(x & 15, y, z)] |= (byte)(closed ? 0 : 1 << f);
                }
                else if (!apart && FormSides.IsUntouchable(key, f, beside))
                {
                    hidden |= 1 << f;
                }
            }

            if (key >= 0)
            {
                runs.Add(x & 15, y, z, key, hidden, bits);
            }
        }

        runs.Build();
        return Triangles(runs, bits, chunkX);
    }

    private static List<Tri> Triangles(FormColliderRuns runs, byte[] bits, int chunkX)
    {
        var mesh = new List<Tri>();
        int at = 0;
        foreach (int size in runs.Sizes)
        {
            AddPolygon(mesh, runs.Corners.Skip(at).Take(size * 3).ToArray(), chunkX * N, 0, 0);
            at += size * 3;
        }

        for (int x = 0; x < N; x++)
        {
            for (int y = 0; y < N; y++)
            {
                for (int z = 0; z < N; z++)
                {
                    for (int f = 0; f < 6; f++)
                    {
                        if ((bits[WorldConstants.LocalIndex(x, y, z)] & (1 << f)) != 0)
                        {
                            AddPolygon(mesh, CubeSide(f), (chunkX * N) + x, y, z);
                        }
                    }
                }
            }
        }

        return mesh;
    }

    /// <summary>A full cell side in the winding of the client's cube faces: the full sides of two forms, turned.</summary>
    private static int[] CubeSide(int face)
    {
        int slab = FormSides.KeyOf(ShapeCode.Pack(BlockShape.Slab, 0, FormSides.Opposite(face)));
        return FormColliderRuns.FacesOf(slab).Single(c => SideOf(c) == face && c.Length == 12);
    }

    private static int SideOf(int[] c)
    {
        for (int f = 0; f < 6; f++)
        {
            var (dx, dy, dz) = ShapeCode.FaceDirection(f);
            int axis = dx != 0 ? 0 : dy != 0 ? 1 : 2, plane = dx + dy + dz > 0 ? 4 : 0;
            if (Enumerable.Range(0, c.Length / 3).All(i => c[(i * 3) + axis] == plane))
            {
                return f;
            }
        }

        return -1;
    }

    private static void AddPolygon(List<Tri> mesh, int[] c, double ox, double oy, double oz)
    {
        (double X, double Y, double Z) P(int i) => (ox + (c[i * 3] / 4.0), oy + (c[(i * 3) + 1] / 4.0), oz + (c[(i * 3) + 2] / 4.0));
        mesh.Add(new Tri(P(0), P(1), P(2)));
        if (c.Length == 12)
        {
            mesh.Add(new Tri(P(0), P(2), P(3)));
        }
    }

    /// <summary>Where a ray meets a triangle, and whether it comes from the front; null = it does not.</summary>
    private static (double T, bool Front)? Hit(in Tri t, (double X, double Y, double Z) o, (double X, double Y, double Z) d)
    {
        var e1 = Minus(t.B, t.A);
        var e2 = Minus(t.C, t.A);
        var p = Cross(d, e2);
        double det = Dot(e1, p);
        if (Math.Abs(det) < 1e-12)
        {
            return null;
        }

        var s = Minus(o, t.A);
        double u = Dot(s, p) / det;
        var q = Cross(s, e1);
        double v = Dot(d, q) / det;
        return u < 0 || v < 0 || u + v > 1 ? null : (Dot(e2, q) / det, Dot(Cross(e1, e2), d) < 0);
    }

    private static (double X, double Y, double Z) Minus((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    private static (double X, double Y, double Z) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b)
        => ((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    /// <summary>Walks a ray through the heap: every step between open and solid needs a face of the mesh that looks the right way.</summary>
    private static int CheckRay(Heap heap, List<Tri> mesh, List<Tri> every, (double X, double Y, double Z) o, (double X, double Y, double Z) d)
    {
        var stops = every.Select(t => Hit(t, o, d)).Where(h => h.HasValue).Select(h => h!.Value.T).OrderBy(t => t).ToList();
        var hits = mesh.Select(t => Hit(t, o, d)).Where(h => h.HasValue).Select(h => h!.Value).ToList();
        int steps = 0;
        bool Inside(double t) => heap.Solid(o.X + (t * d.X), o.Y + (t * d.Y), o.Z + (t * d.Z));
        for (int i = 0; i < stops.Count; i++)
        {
            double before = i == 0 ? stops[0] - 1 : (stops[i - 1] + stops[i]) / 2;
            double after = i == stops.Count - 1 ? stops[i] + 1 : (stops[i] + stops[i + 1]) / 2;
            if (i > 0 && stops[i] - stops[i - 1] < 1e-9)
            {
                continue; // the same place once more: the pair was judged at its first stop
            }

            int last = i;
            while (last + 1 < stops.Count && stops[last + 1] - stops[i] < 1e-9)
            {
                last++;
            }

            after = last == stops.Count - 1 ? stops[i] + 1 : (stops[last] + stops[last + 1]) / 2;
            bool from = Inside(before), to = Inside(after);
            if (from != to)
            {
                steps++;
                Assert.True(hits.Any(h => Math.Abs(h.T - stops[i]) < 1e-6 && h.Front == to), $"hole on the ray {o} -> {d} at {stops[i]}");
            }
        }

        // Nothing stands where no form has a face, and no face is there twice.
        foreach (var h in hits)
        {
            Assert.Contains(stops, s => Math.Abs(s - h.T) < 1e-6);
            Assert.Single(hits, other => Math.Abs(other.T - h.T) < 1e-9 && other.Front == h.Front);
        }

        return steps;
    }

    /// <summary>Every face of every cell, whether hidden or not: the only places a ray can step in or out.</summary>
    private static List<Tri> EveryFace(Heap heap)
    {
        var mesh = new List<Tri>();
        foreach (var (x, y, z) in heap.Cells)
        {
            int key = heap.At(x, y, z).Key;
            foreach (var c in key == FormSides.Cube ? Enumerable.Range(0, 6).Select(CubeSide) : FormColliderRuns.FacesOf(key))
            {
                AddPolygon(mesh, c, x, y, z);
            }
        }

        return mesh;
    }

    private static readonly BlockShape[] Forms =
    {
        BlockShape.Slab, BlockShape.Panel, BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp,
    };

    private static Heap RandomHeap(Random random, int x0, int y0, int z0, int size)
    {
        var heap = new Heap();
        int same = ShapeCode.Pack(Forms[random.Next(6)], random.Next(4), random.Next(6)); // a form that comes often, so faces join
        for (int x = x0; x < x0 + size; x++)
        {
            for (int y = y0; y < y0 + size; y++)
            {
                for (int z = z0; z < z0 + size; z++)
                {
                    int roll = random.Next(100);
                    if (roll < 20)
                    {
                        heap.SetCube(x, y, z);
                    }
                    else if (roll < 50)
                    {
                        heap.SetForm(x, y, z, same);
                    }
                    else if (roll < 80)
                    {
                        heap.SetForm(x, y, z, ShapeCode.Pack(Forms[random.Next(6)], random.Next(4), random.Next(6)), apart: roll >= 75);
                    }
                }
            }
        }

        return heap;
    }

    private static int CheckHeap(Heap heap, List<Tri> mesh, Random random, (double X, double Y, double Z) middle, int rays)
    {
        var every = EveryFace(heap);
        int steps = 0;
        for (int i = 0; i < rays; i++)
        {
            // Along an axis beside a seam between two cells, or anywhere in any direction.
            double Seam() => random.Next(-3, 4) + ((random.Next(2) * 2) - 1) * 0.0007 * (1 + random.NextDouble());
            double Any() => (random.NextDouble() * 6) - 3;
            var place = i % 2 == 0 ? (Seam(), Seam() + 0.00013, Seam() + 0.00031) : (Any(), Any(), Any());
            var way = (i % 6) switch
            {
                0 => (1.0, 0.0, 0.0),
                2 => (0.0, 1.0, 0.0),
                4 => (0.0, 0.0, 1.0),
                _ => (random.NextDouble() - 0.5, random.NextDouble() - 0.5, random.NextDouble() - 0.5),
            };
            var o = (middle.X + place.Item1 - (20 * way.Item1), middle.Y + place.Item2 - (20 * way.Item2), middle.Z + place.Item3 - (20 * way.Item3));
            steps += CheckRay(heap, mesh, every, o, way);
        }

        return steps;
    }

    [Fact]
    public void ARandomHeap_HasNoHole()
    {
        var random = new Random(4808);
        var runs = new FormColliderRuns();
        int steps = 0;
        for (int i = 0; i < 60; i++)
        {
            var heap = RandomHeap(random, 5, 5, 5, 6);
            steps += CheckHeap(heap, Mesh(heap, 0, runs), random, (8, 8, 8), 60);
        }

        Assert.True(steps > 5000, $"only {steps} steps between open and solid were met");
    }

    [Fact]
    public void AHeapOverAChunkBorder_HasNoHole_AndNeitherWhileOneChunkIsMissing()
    {
        var random = new Random(1808);
        var runs = new FormColliderRuns();
        for (int i = 0; i < 30; i++)
        {
            var heap = RandomHeap(random, 13, 5, 5, 6);
            var both = Mesh(heap, 0, runs);
            both.AddRange(Mesh(heap, 1, runs));
            CheckHeap(heap, both, random, (16, 8, 8), 60);

            var alone = heap.Only(c => c.X < N);
            CheckHeap(alone, Mesh(alone, 0, runs), random, (16, 8, 8), 60);
        }
    }

    private static int Polygons(Heap heap, out int cubeSides)
    {
        var runs = new FormColliderRuns();
        int all = Mesh(heap, 0, runs).Count;
        cubeSides = (all - runs.Sizes.Sum(s => s - 2)) / 2;
        return runs.Sizes.Count;
    }

    [Fact]
    public void ARowOfRamps_GivesOneSlope_AndTwoEnds()
    {
        var heap = new Heap();
        for (int x = 2; x < 10; x++)
        {
            heap.SetForm(x, 4, 4, ShapeCode.Pack(BlockShape.Ramp, 0));
        }

        Assert.Equal(3, Polygons(heap, out int sides));
        Assert.Equal(16, sides); // eight floors and eight high walls, which the caller joins like cube faces
    }

    [Fact]
    public void RampsUpAHill_JoinAlongTheSlopeToo()
    {
        var heap = new Heap();
        for (int x = 2; x < 6; x++)
        {
            for (int k = 0; k < 5; k++)
            {
                heap.SetForm(x, 4 + k, 4 + k, ShapeCode.Pack(BlockShape.Ramp, 0));
            }
        }

        Assert.Equal(1 + 10, Polygons(heap, out _)); // one plane, and the open triangle of each cell at the two ends
    }

    [Fact]
    public void AFieldOfSlabs_GivesOneTop_AndFourEdges()
    {
        foreach (var shape in new[] { BlockShape.Slab, BlockShape.Panel })
        {
            for (int up = 0; up < 6; up++)
            {
                var heap = new Heap();
                for (int a = 0; a < 5; a++)
                {
                    for (int b = 0; b < 3; b++)
                    {
                        var (x, y, z) = up < 2 ? (a, 0, b) : up < 4 ? (0, a, b) : (a, b, 0);
                        heap.SetForm(4 + x, 4 + y, 4 + z, ShapeCode.Pack(shape, (a + b) & 3, up)); // the turn of a slab does not matter
                    }
                }

                Assert.Equal(5, Polygons(heap, out int sides));
                Assert.Equal(15, sides);
            }
        }
    }

    [Fact]
    public void TheSameChunkTwice_GivesTheSamePolygons_AndNothingIsLeftOver()
    {
        var random = new Random(77);
        var runs = new FormColliderRuns();
        var heap = RandomHeap(random, 5, 5, 5, 6);
        var first = Mesh(heap, 0, runs);
        Mesh(RandomHeap(random, 2, 2, 2, 8), 0, runs);
        Assert.Equal(first, Mesh(heap, 0, runs));

        runs.Clear();
        runs.Build();
        Assert.Empty(runs.Sizes);
        Assert.Empty(runs.Corners);
    }

    /// <summary>The faces are those the client draws: read from the geometry source, which no .NET test can load.</summary>
    [Fact]
    public void TheFaces_AreThoseOfTheClientsGeometry()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts", "BlockShapeGeometry.cs");
        string text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
        foreach (var shape in new[] { BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp })
        {
            int start = text.IndexOf($"private static void {shape}(List<Face> f)", StringComparison.Ordinal);
            string body = text.Substring(start, text.IndexOf("\n        }\n", start, StringComparison.Ordinal) - start);
            var drawn = body.Split('\n').Where(l => l.Contains("f.Add(", StringComparison.Ordinal))
                .Select(l => string.Join(' ', Regex.Matches(l, @"new\((?<x>[\d.]+)f?, (?<y>[\d.]+)f?, (?<z>[\d.]+)f?\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5))
                    .SelectMany(m => new[] { m.Groups["x"].Value, m.Groups["y"].Value, m.Groups["z"].Value })
                    .Select(v => (int)Math.Round(4 * double.Parse(v, CultureInfo.InvariantCulture)))));
            var collides = FormColliderRuns.FacesOf(FormSides.KeyOf(ShapeCode.Pack(shape, 0))).Select(c => string.Join(' ', c));
            Assert.Equal(drawn, collides);
        }

        Assert.Contains("BlockShape.Slab:", text, StringComparison.Ordinal);
    }
}

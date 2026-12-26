// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4709: the geyser's opening — sixteen outlines, a surface without gaps, dark downwards.</summary>
public sealed class VentFormTests
{
    private const float Eps = 1e-4f;
    private readonly ITestOutputHelper _out;

    public VentFormTests(ITestOutputHelper output) => _out = output;

    public static IEnumerable<object[]> Variants() => Enumerable.Range(0, VentForm.Variants).Select(v => new object[] { v });

    [Fact]
    public void AllSixteenVariants_LookDifferent()
    {
        var outlines = new HashSet<string>(StringComparer.Ordinal);
        for (int v = 0; v < VentForm.Variants; v++)
        {
            outlines.Add(string.Join(",", Cells().Select(c => VentForm.CellAt(v, c.X, c.Z))));
        }

        Assert.Equal(16, outlines.Count);
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void TheOutline_IsAnIrregularHoleInALowRim(int variant)
    {
        var cells = Cells().ToDictionary(c => c, c => VentForm.CellAt(variant, c.X, c.Z));
        Assert.InRange(cells.Count(c => c.Value < 0), 10, 14);
        Assert.InRange(cells.Count(c => c.Value == 2), 2, 4);
        Assert.DoesNotContain(cells.Values, h => h > 2);
        foreach (var ((x, z), high) in cells)
        {
            bool inner = x is >= 2 and <= 5 && z is >= 2 and <= 5;
            Assert.True(high >= 0 || inner, "a hole outside the cut-out");
            Assert.True(high != 0 || !inner, "a cell of the cut-out is neither hole nor rim");
            Assert.True(high == 0 || (x is >= 1 and <= 6 && z is >= 1 and <= 6), "the rim comes too near to the cell's side");
            for (int i = 0; high < 0 && i < 9; i++)
            {
                Assert.NotEqual(0, cells[(x + (i % 3) - 1, z + (i / 3) - 1)]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void TheSurface_IsClosed_UpToTheRimsFoot(int variant)
    {
        var faces = VentForm.Faces(variant);
        foreach (var (a, b) in ShapeChamferTests.OpenSegments(faces.Select(Facet).ToList()))
        {
            var mid = (a + b) * 0.5f;
            Assert.True(Same(a.Y, VentForm.Ground) && Same(b.Y, VentForm.Ground), $"open edge {a} -> {b} off the ground's plane");
            Assert.False(InCutOut(mid.X, mid.Z, -Eps), $"open edge {a} -> {b} inside the cut-out");
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void EveryPointOfTheCutOut_IsCoveredOnce(int variant)
    {
        var up = VentForm.Faces(variant).Where(f => Vector3.Normalize(Normal(f)).Y > 0.01f).ToList();
        for (int i = 0; i < 97; i++)
        {
            for (int j = 0; j < 97; j++)
            {
                var p = new Vector2(0.25013f + (0.4989f * i / 96f), 0.25017f + (0.4983f * j / 96f)); // never on a raster line
                Assert.True(up.Count(f => Over(f, p)) == 1, $"{p} is covered {up.Count(f => Over(f, p))} times");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void NoPolygon_LiesInTheGround_OrNearTheCellsSides(int variant)
    {
        foreach (var f in VentForm.Faces(variant))
        {
            var corners = Corners(f);
            Assert.False(corners.All(p => Same(p.Y, VentForm.Ground)), "a polygon in the ground's plane");
            Assert.True(corners.All(p => p.X >= 0.125f - Eps && p.X <= 0.875f + Eps && p.Z >= 0.125f - Eps && p.Z <= 0.875f + Eps));
            Assert.True(corners.All(p => p.Y >= VentForm.Floor - Eps && p.Y <= 1.25f + Eps));
            Assert.Equal(f.IsShaft, corners.All(p => p.Y <= VentForm.Ground + Eps));
            Assert.True(!f.IsShaft || corners.All(p => InCutOut(p.X, p.Z, Eps)), "the shaft leaves the cut-out");

            var n = Vector3.Normalize(Normal(f));
            Vector3[] axes = { Vector3.UnitY, -Vector3.UnitY, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ };
            Assert.InRange(Vector3.Dot(n, axes[f.Dir]), f.IsSlanted ? 0.55f : 0.9999f, f.IsSlanted ? 0.75f : 1.0001f);
        }

        Assert.True(VentForm.Floor > 0f);
    }

    [Fact]
    public void TheShaft_GetsDarkerDownwards_AndTakesNoSnow()
    {
        foreach (var share in new Func<float, float>[] { VentForm.Tint, VentForm.Sky, VentForm.Lamp })
        {
            for (float y = VentForm.Floor; y < VentForm.Ground - 0.05f; y += 0.05f)
            {
                Assert.True(share(y) < share(y + 0.05f));
            }

            Assert.InRange(share(VentForm.Ground), 0.29f, 0.51f);
            Assert.InRange(share(VentForm.Floor), 0f, 0.09f);
        }

        Assert.True(VentForm.Sky(VentForm.Ground) < 0.55f, "from the shader's BBTS_SHADE_FLOOR on, snow would lie on the floor");
    }

    [Fact]
    public void AVent_KeepsItsVariant_AndAllVariantsOccur()
    {
        var seen = new int[VentForm.Variants];
        for (int x = -40; x < 40; x++)
        {
            for (int z = -40; z < 40; z++)
            {
                int v = VentForm.VariantOf(x, 64 + (x & 3), z);
                Assert.Equal(v, VentForm.VariantOf(x, 64 + (x & 3), z));
                seen[v]++;
            }
        }

        Assert.All(seen, n => Assert.InRange(n, 250, 550)); // 400 each if they were dealt evenly
        Assert.Equal((8, 15), (VentForm.VariantOf(17, 63, -5), VentForm.VariantOf(-240, 12, 1031))); // a new hash would redeal every vent
        Assert.Same(VentForm.Faces(3), VentForm.Faces(3));
    }

    [Fact]
    public void AVent_StaysSmall()
    {
        for (int v = 0; v < VentForm.Variants; v++)
        {
            var faces = VentForm.Faces(v);
            int triangles = faces.Sum(f => f.IsQuad ? 2 : 1), shaft = faces.Where(f => f.IsShaft).Sum(f => f.IsQuad ? 2 : 1);
            _out.WriteLine($"variant {v}: {faces.Length} polygons, {triangles} triangles ({shaft} in the shaft), {faces.Sum(f => f.Corners)} vertices");
            Assert.InRange(triangles, 100, 400);
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void TheSteam_StartsOverTheHole_AndOverAllOfIt(int variant)
    {
        var used = new HashSet<(int X, int Z)>();
        for (int i = 0; i <= 200; i++)
        {
            for (int j = 0; j <= 20; j++) // both ends too: Unity's random value includes 1
            {
                var (x, z) = VentForm.InHole(variant, i / 200f, j / 20f);
                var cell = ((int)(x * VentForm.Grid), (int)(z * VentForm.Grid));
                Assert.True(VentForm.CellAt(variant, cell.Item1, cell.Item2) < 0, $"({x}, {z}) lies over the rim");
                used.Add(cell);
            }
        }

        Assert.Equal(Cells().Count(c => VentForm.CellAt(variant, c.X, c.Z) < 0), used.Count);
    }

    private static IEnumerable<(int X, int Z)> Cells()
        => Enumerable.Range(0, VentForm.Grid * VentForm.Grid).Select(i => (i % VentForm.Grid, i / VentForm.Grid));

    private static ShapeFacet Facet(VentFace f)
        => new(f.A, f.B, f.C, f.D, f.IsQuad, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, 1);

    private static Vector3[] Corners(VentFace f) => Enumerable.Range(0, f.Corners).Select(i => f[i]).ToArray();

    private static Vector3 Normal(VentFace f) => Vector3.Cross(f.B - f.A, (f.IsQuad ? f.D : f.C) - f.A);

    private static bool Same(float a, float b) => Math.Abs(a - b) < Eps;

    /// <summary>Whether a place lies in the cut-out, made wider by <paramref name="more"/> on every side.</summary>
    private static bool InCutOut(float x, float z, float more)
        => x > VentForm.CutLow - more && x < VentForm.CutHigh + more && z > VentForm.CutLow - more && z < VentForm.CutHigh + more;

    private static bool Over(VentFace f, Vector2 p)
    {
        var c = Corners(f);
        for (int i = 0; i < c.Length; i++)
        {
            Vector3 a = c[i], b = c[(i + 1) % c.Length];
            if (((b.X - a.X) * (p.Y - a.Z)) - ((b.Z - a.Z) * (p.X - a.X)) > 0f) // upward faces turn clockwise seen in (x, z)
            {
                return false;
            }
        }

        return true;
    }
}

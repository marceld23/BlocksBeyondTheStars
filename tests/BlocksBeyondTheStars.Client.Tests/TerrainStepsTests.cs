// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The terrain steps: one step runs through several blocks and is the same on every client; a missing piece never lies against a
/// block that does not have it, so the drawn surface of a whole landscape — steps and plain blocks with their cut edges — is
/// closed; tops stay walkable; flat ground stays whole; a ledge one block high has its steps like the edge of a high wall; and
/// the steps cost fewer vertices than the forms they follow.
/// </summary>
public sealed class TerrainStepsTests
{
    private const int G = TerrainForms.G;
    private const int Size = 48;
    private const int Top = 26;
    private const long Salt = 424242;
    private static readonly int[] Dx = { 0, 0, 1, -1, 0, 0 };
    private static readonly int[] Dy = { 1, -1, 0, 0, 0, 0 };
    private static readonly int[] Dz = { 0, 0, 0, 0, 1, -1 };

    /// <summary>A landscape of terraces with halls under them, rock, grass over earth and earth side by side: straight edges, walls
    /// up to twelve blocks high, overhangs, ridges and lone bumps.</summary>
    private static bool Solid(int x, int y, int z)
        => x >= 0 && z >= 0 && y >= 0 && x < Size && z < Size && y < Height(x, z)
           && !(y >= 5 && y <= 8 && ((x >> 2) + (z >> 2)) % 3 == 0);

    private static int Height(int x, int z)
        => 10 + (3 * ((((x >> 3) * 7) + ((z >> 3) * 13)) % 5)) + ((((x >> 1) * 31) + ((z >> 1) * 17)) % 4 == 0 ? 1 : 0);

    private static byte Family(int x, int y, int z)
        => x < 16 ? TerrainForms.FamilyRock
            : x < 32 && y == Height(x, z) - 1 ? TerrainForms.FamilyGrass
            : TerrainForms.FamilySoft;

    /// <summary>The faces of a cell that show (the mesher's order).</summary>
    private static int Exposed(int x, int y, int z)
    {
        int open = 0;
        for (int f = 0; f < 6; f++)
        {
            open |= Solid(x + Dx[f], y + Dy[f], z + Dz[f]) ? 0 : 1 << f;
        }

        return open;
    }

    /// <summary>The ground as a chunk build knows it: nothing outside its own chunk.</summary>
    private sealed class ChunkGround : ITerrainGround
    {
        private readonly (int X, int Y, int Z) _chunk;

        public ChunkGround(int x, int y, int z) => _chunk = (x >> 4, y >> 4, z >> 4);

        public int GroundAt(int wx, int wy, int wz)
            => (wx >> 4, wy >> 4, wz >> 4) == _chunk && Solid(wx, wy, wz)
                ? TerrainSteps.Ground(Family(wx, wy, wz), Exposed(wx, wy, wz))
                : 0;
    }

    private static TerrainStepForm FormOf(int x, int y, int z, out TopNotch notch, float density = 1f)
    {
        var form = new TerrainStepForm();
        TerrainSteps.TrySelect(new ChunkGround(x, y, z), x, y, z, Salt, density, form, out notch);
        return form;
    }

    private static IEnumerable<(int X, int Y, int Z)> VisibleCells()
    {
        for (int x = 0; x < Size; x++)
        {
            for (int z = 0; z < Size; z++)
            {
                for (int y = 0; y < Top; y++)
                {
                    if (Solid(x, y, z) && Exposed(x, y, z) != 0)
                    {
                        yield return (x, y, z);
                    }
                }
            }
        }
    }

    [Fact]
    public void AMissingPiece_NeverLiesAgainstABlockThatDoesNotHaveIt()
    {
        int formed = 0;
        foreach (var (x, y, z) in VisibleCells())
        {
            var form = FormOf(x, y, z, out _);
            formed += form.Count > 0 ? 1 : 0;
            for (int f = 0; f < 6 && form.Count > 0; f++)
            {
                int nx = x + Dx[f], ny = y + Dy[f], nz = z + Dz[f];
                if (!Solid(nx, ny, nz))
                {
                    continue;
                }

                var beside = FormOf(nx, ny, nz, out _);
                for (int a = 0; a < G; a++)
                {
                    for (int b = 0; b < G; b++)
                    {
                        var (mx, my, mz) = Border(f, a, b);
                        var (ox, oy, oz) = Border(f ^ 1, a, b);
                        Assert.True(form.Filled(mx, my, mz) == beside.Filled(ox, oy, oz), $"the step of {x},{y},{z} ends flush at face {f}");
                    }
                }
            }
        }

        Assert.True(formed > 600, $"only {formed} cells with a step");
    }

    /// <summary>The micro cell (a, b) of the layer at a cell's face.</summary>
    private static (int X, int Y, int Z) Border(int face, int a, int b)
    {
        int end = (face & 1) == 0 ? G - 1 : 0;
        return face < 2 ? (a, end, b) : face < 4 ? (end, a, b) : (a, b, end);
    }

    [Fact]
    public void AStep_RunsOnIntoTheNextBlock_OrOutIntoTheOpen()
    {
        int whole = 0;
        foreach (var (x, y, z) in VisibleCells())
        {
            var form = FormOf(x, y, z, out _);
            for (int i = 0; i < form.Count; i++)
            {
                var box = form[i];
                bool alongZ = box.Z1 - box.Z0 >= box.X1 - box.X0; // a step is at most three deep and at least five long
                int from = alongZ ? box.Z0 : box.X0, to = alongZ ? box.Z1 : box.X1;
                Assert.False(from > 0 && to < G, $"a dent in the single block {x},{y},{z}");
                Assert.InRange(alongZ ? box.X1 - box.X0 : box.Z1 - box.Z0, 2, 3);
                whole += from == 0 && to == G ? 1 : 0;
            }

            for (int layer = 0; layer < G; layer++)
            {
                Assert.True(LeftInLayer(form, layer) >= 25, $"too little is left of {x},{y},{z}");
            }
        }

        Assert.True(whole > 100, $"only {whole} blocks with a step along their whole length");
    }

    private static int LeftInLayer(TerrainStepForm form, int y)
    {
        int left = 0;
        for (int i = 0; i < G * G; i++)
        {
            left += form.Filled(i % G, y, i / G) ? 1 : 0;
        }

        return left;
    }

    [Fact]
    public void TheNotch_IsThePieceMissingFromTheTopEdge()
    {
        int grass = 0;
        foreach (var (x, y, z) in VisibleCells())
        {
            var form = FormOf(x, y, z, out var notch);
            if ((Exposed(x, y, z) & 1) == 0 || form.Count == 0)
            {
                Assert.False(notch.Any);
                continue;
            }

            var box = form[0];
            Assert.Equal(G, box.Y1);
            Assert.Equal((box.X0, box.Y0, box.Z0, box.X1, box.Z1), (notch.X0, notch.Floor, notch.Z0, notch.X1, notch.Z1));
            Assert.InRange(notch.Depth, 2, 3);
            Assert.NotEqual(0, Exposed(x, y, z) & (1 << notch.Side));
            if (Family(x, y, z) == TerrainForms.FamilyGrass)
            {
                grass++;
                Assert.Equal(1, form.Count); // the grass details know one missing piece
                Assert.InRange(notch.Floor, 5, 6);
            }
        }

        Assert.True(grass > 40, $"only {grass} grass edges with a step");
    }

    [Fact]
    public void FlatGround_Ceilings_AndSwitchedOffForms_StayWhole()
    {
        foreach (var (x, y, z) in VisibleCells())
        {
            Assert.Equal(0, FormOf(x, y, z, out _, density: 0f).Count);
            if ((Exposed(x, y, z) & 0x3C) == 0)
            {
                Assert.Equal(0, FormOf(x, y, z, out _).Count);
            }
        }
    }

    /// <summary>A long straight edge of one material at x = 8, the ground beside it a number of blocks lower.</summary>
    private sealed class Ledge : ITerrainGround
    {
        public const int X = 8, Y = 21;
        private readonly byte _family;
        private readonly int _drop;

        public Ledge(byte family, int drop) => (_family, _drop) = (family, drop);

        public int GroundAt(int wx, int wy, int wz)
        {
            if (wx >> 4 != 0 || wy >> 4 != Y >> 4 || !Filled(wx, wy))
            {
                return 0;
            }

            int open = 0;
            for (int f = 0; f < 6; f++)
            {
                open |= Filled(wx + Dx[f], wy + Dy[f]) ? 0 : 1 << f;
            }

            return TerrainSteps.Ground(_family, open);
        }

        private bool Filled(int x, int y) => y <= (x >= X ? Y : Y - _drop);
    }

    [Theory]
    [InlineData(TerrainForms.FamilyRock, 0.25, 0.75)]
    [InlineData(TerrainForms.FamilySoft, 0.1, 0.6)]
    [InlineData(TerrainForms.FamilyGrass, 0.0, 0.0)]
    public void ALedgeOneBlockHigh_HasItsStepsLikeAHighWall_OnlyNeverTallOnes(byte family, double leastTall, double mostTall)
    {
        var low = new Ledge(family, drop: 1);
        var high = new Ledge(family, drop: 3);
        var form = new TerrainStepForm();
        int steps = 0, tall = 0;
        const int Length = 512;
        for (int z = 0; z < Length; z++)
        {
            bool here = TerrainSteps.TrySelect(high, Ledge.X, Ledge.Y, z, Salt, 1f, form, out var above);
            bool goesOn = here && form[0].Y0 == 0;
            TerrainSteps.TrySelect(high, Ledge.X, Ledge.Y - 1, z, Salt, 1f, form, out _);
            Assert.Equal(goesOn, form.Count > 0); // the block below has the other half exactly where the edge says so
            Assert.Equal(here, TerrainSteps.TrySelect(low, Ledge.X, Ledge.Y, z, Salt, 1f, form, out var below));
            Assert.True(!below.Any || below.Floor >= 4, "a step of a low ledge must stay in its own block");
            Assert.Equal((above.Z0, above.Z1), (below.Z0, below.Z1)); // it only reaches less far down
            steps += here ? 1 : 0;
            tall += goesOn ? 1 : 0;
        }

        Assert.InRange(steps / (double)Length, 0.2, 0.5); // about every third edge block: most of them stay whole
        Assert.InRange(tall / (double)steps, leastTall, mostTall);
    }

    [Fact]
    public void ABlockWithoutAStep_GetsTheCubesBevel()
    {
        var mesh = new TerrainStepMesh();
        mesh.Build(new TerrainStepForm(), 0x3F, 0);
        Assert.Equal((6, 12, 8), (mesh.Faces.Count, mesh.Cuts.Count(c => c.IsQuad), mesh.Cuts.Count(c => !c.IsQuad)));
        Assert.All(mesh.Cuts, c => Assert.True(c.IsSlanted));
        Assert.All(mesh.Faces, f => Assert.True(f.Outer && f.Walls == 0));
        var top = mesh.Faces.Single(f => f.Dir == 0);
        Assert.Equal(new Vector3(TerrainStepMesh.Width, 1f, TerrainStepMesh.Width), top.Low);
        Assert.Equal(new Vector3(1f - TerrainStepMesh.Width, 1f, 1f - TerrainStepMesh.Width), top.High);

        // Standing on a floor: the four upright strips end on it, and each cut is closed there.
        int feet = TerrainStepMesh.CapBit(0, 2, -1, -1);
        int caps = (1 << feet) | (1 << (feet + 2)) | (1 << (feet + 4)) | (1 << (feet + 6));
        mesh.Build(new TerrainStepForm(), 0x3D, caps);
        Assert.Equal((5, 8, 8), (mesh.Faces.Count, mesh.Cuts.Count(c => c.IsQuad), mesh.Cuts.Count(c => !c.IsQuad)));
        Assert.Equal(4, mesh.Cuts.Count(c => !c.IsQuad && c.Outward == Vector3.UnitY));
        Assert.All(mesh.Cuts, c => Assert.Equal(c.Outward != Vector3.UnitY, c.IsSlanted)); // a cap is no edge to light
    }

    [Fact]
    public void TheWholeSurface_IsClosed_AndCheaperThanTheOlderForms()
    {
        var mesh = new TerrainStepMesh();
        var lines = new Dictionary<(Point3 Direction, Point3 Moment), Dictionary<long, int>>();
        long steps = 0, older = 0;
        int most = 0;
        foreach (var (x, y, z) in VisibleCells())
        {
            var form = FormOf(x, y, z, out _);
            int exposed = Exposed(x, y, z);
            mesh.Build(form, exposed, CapMask(x, y, z, exposed));
            int vertices = 0;
            foreach (var corners in Polygons(mesh))
            {
                vertices += corners.Length;
                AddEdges(lines, corners.Select(c => new Point3((x * 1000) + Mm(c.X), (y * 1000) + Mm(c.Y), (z * 1000) + Mm(c.Z))).ToArray());
            }

            if (form.Count > 0)
            {
                steps += vertices;
                most = Math.Max(most, vertices);
            }

            older += 4 * OlderFaces(x, y, z, exposed);
        }

        int open = lines.Values.Count(line => line.Values.Any(v => v != 0));
        Assert.Equal(0, open); // lines of the surface with an open edge
        Assert.True(steps < older, $"the steps take {steps} vertices, the older forms took {older}");
        Assert.InRange(most, 1, 200);
    }

    private static int Mm(float v) => (int)MathF.Round(v * 1000f);

    private static int OlderFaces(int x, int y, int z, int exposed)
    {
        var vox = new bool[TerrainForms.Cells];
        if (!TerrainForms.TrySelect(Family(x, y, z), exposed, x, y, z, Salt, 1f, vox, out _))
        {
            return 0;
        }

        var kinds = Enumerable.Range(0, 6).Select(f => (exposed & (1 << f)) != 0 ? TerrainForms.SideOpen : TerrainForms.SideSolid).ToArray();
        var rects = new List<TerrainForms.Rect3>();
        TerrainForms.BuildFaces(vox, kinds, Enumerable.Range(0, 6).Select(_ => vox).ToArray(), rects, 256);
        return rects.Count;
    }

    /// <summary>The chunk mesher's cap rule for a cell among cubes and steps (<c>ChunkMesher.BevelCapMask</c>): a strip that ends at a
    /// covering neighbour needs a cap unless both faces of the edge show there too.</summary>
    private static int CapMask(int x, int y, int z, int exposed)
    {
        int mask = 0;
        for (int edge = 0; edge < 12; edge++)
        {
            int a = edge >> 2 == 2 ? 1 : 0, b = edge >> 2 == 0 ? 1 : 2, c = 3 - a - b;
            int sa = (edge & 2) != 0 ? 1 : -1, sb = (edge & 1) != 0 ? 1 : -1;
            int faces = (1 << Dir(a, sa)) | (1 << Dir(b, sb));
            for (int end = 0; end < 2; end++)
            {
                int d = Dir(c, end == 0 ? -1 : 1);
                if ((exposed & (1 << d)) == 0 && (Exposed(x + Dx[d], y + Dy[d], z + Dz[d]) & faces) != faces)
                {
                    mask |= 1 << (TerrainStepMesh.CapBit(a, b, sa, sb) + end);
                }
            }
        }

        return mask;
    }

    private static int Dir(int axis, int sign) => (axis == 1 ? 0 : axis == 0 ? 2 : 4) + (sign > 0 ? 0 : 1);

    /// <summary>Every polygon of the mesh, its corners in the order that looks outward.</summary>
    private static IEnumerable<Vector3[]> Polygons(TerrainStepMesh mesh)
    {
        foreach (var f in mesh.Faces)
        {
            Vector3 l = f.Low, h = f.High;
            var p = f.Dir switch
            {
                < 2 => new[] { new Vector3(l.X, l.Y, l.Z), new Vector3(l.X, l.Y, h.Z), new Vector3(h.X, l.Y, h.Z), new Vector3(h.X, l.Y, l.Z) },
                < 4 => new[] { new Vector3(l.X, l.Y, l.Z), new Vector3(l.X, h.Y, l.Z), new Vector3(l.X, h.Y, h.Z), new Vector3(l.X, l.Y, h.Z) },
                _ => new[] { new Vector3(l.X, l.Y, l.Z), new Vector3(h.X, l.Y, l.Z), new Vector3(h.X, h.Y, l.Z), new Vector3(l.X, h.Y, l.Z) },
            };
            yield return (f.Dir & 1) == 0 ? p : Enumerable.Reverse(p).ToArray();
        }

        foreach (var c in mesh.Cuts)
        {
            var p = c.IsQuad ? new[] { c.A, c.B, c.C, c.D } : new[] { c.A, c.B, c.C };
            yield return c.Flipped ? Enumerable.Reverse(p).ToArray() : p;
        }
    }

    /// <summary>A whole-number vector (millimetres).</summary>
    private readonly record struct Point3(long X, long Y, long Z)
    {
        public static Point3 operator -(Point3 a, Point3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public Point3 Cross(Point3 b) => new((Y * b.Z) - (Z * b.Y), (Z * b.X) - (X * b.Z), (X * b.Y) - (Y * b.X));
    }

    /// <summary>Lays the polygon's edges onto the lines they run along: +1 where an edge begins and −1 where it ends, seen in the
    /// line's own direction, the other way round for an edge that runs against it. On a closed surface everything cancels —
    /// also where one long edge meets several short ones.</summary>
    private static void AddEdges(Dictionary<(Point3 Direction, Point3 Moment), Dictionary<long, int>> lines, Point3[] corners)
    {
        for (int i = 0; i < corners.Length; i++)
        {
            Point3 a = corners[i], b = corners[(i + 1) % corners.Length], d = b - a;
            long g = Gcd(Gcd(Math.Abs(d.X), Math.Abs(d.Y)), Math.Abs(d.Z));
            if (g == 0)
            {
                continue;
            }

            long first = d.X != 0 ? d.X : d.Y != 0 ? d.Y : d.Z;
            int sign = first > 0 ? 1 : -1;
            var u = new Point3(sign * d.X / g, sign * d.Y / g, sign * d.Z / g);
            if (!lines.TryGetValue((u, a.Cross(u)), out var line))
            {
                lines[(u, a.Cross(u))] = line = new Dictionary<long, int>();
            }

            long from = d.X != 0 ? a.X : d.Y != 0 ? a.Y : a.Z, to = d.X != 0 ? b.X : d.Y != 0 ? b.Y : b.Z;
            line[from] = line.GetValueOrDefault(from) + 1;
            line[to] = line.GetValueOrDefault(to) - 1;
        }
    }

    private static long Gcd(long a, long b) => b == 0 ? a : Gcd(b, a % b);
}

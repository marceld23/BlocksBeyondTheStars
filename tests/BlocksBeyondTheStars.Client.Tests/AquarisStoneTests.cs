// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Aquaris;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The stones of the Aquaris (#4924): the shipped glyph tile with its signs lit, the piece of it each face shows, and the merged mesh.</summary>
public sealed class AquarisStoneTests
{
    private readonly ITestOutputHelper _out;

    public AquarisStoneTests(ITestOutputHelper output) => _out = output;

    private static byte[] Shipped()
        => File.ReadAllBytes(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", GlyphStoneTile.SourceKey + ".bytes"));

    [Fact]
    public void OnlyTheSignsShine_NotTheJointsBetweenTheStones()
    {
        byte[] source = Shipped();
        byte[] tile = GlyphStoneTile.Paint(source)!;
        int n = GlyphStoneTile.Size * GlyphStoneTile.Size;
        var lit = Enumerable.Range(0, n).Where(i => tile[(i * 4) + 3] == 0).ToList();
        _out.WriteLine($"{100f * lit.Count / n:0.0} % of the tile shines");
        Assert.InRange(lit.Count / (float)n, 0.07f, 0.16f);
        Assert.All(lit, i => Assert.Equal(GlyphStoneTile.SignRed, (tile[i * 4], tile[(i * 4) + 1], tile[(i * 4) + 2])));
        foreach (int joint in new[] { 8, 25, 41, 57 })
        {
            Assert.DoesNotContain(lit, i => i % GlyphStoneTile.Size == joint); // the joints between the columns run through these
        }

        // Everything else keeps the ruins' stone.
        Assert.All(Enumerable.Range(0, n).Except(lit), i => Assert.True(tile[i * 4] == source[i * 4] && tile[(i * 4) + 2] == source[(i * 4) + 2] && tile[(i * 4) + 3] == 255));
        Assert.Null(GlyphStoneTile.Paint(null));
        Assert.Null(GlyphStoneTile.Paint(new byte[12]));
        Assert.DoesNotContain(GlyphStoneTile.Paint(new byte[n * 4])!.Where((_, i) => i % 4 == 3), a => a == 0); // a plain tile has no signs
    }

    [Theory]
    [InlineData(0.2f, 0.2f)]
    [InlineData(0.14f, 0.22f)]
    [InlineData(0.30f, 0.16f)]
    [InlineData(0.08f, 0.24f)]
    public void EveryFaceShowsAWholeSign_AndNoJoint(float across, float along)
    {
        byte[] tile = GlyphStoneTile.Paint(Shipped())!;
        for (int pick = 0; pick < 14; pick++)
        {
            var w = GlyphStoneTile.Window(across, along, pick);
            Assert.Equal(across > along, w.Turned);
            float left = (w.U - w.HalfU) * GlyphStoneTile.Size, right = (w.U + w.HalfU) * GlyphStoneTile.Size;
            Assert.True(new[] { 8.5f, 25f, 41f, 57f }.All(j => right < j || left > j + 1f), $"pick {pick}: {left}..{right}");
            int lit = 0;
            for (int i = 0; i < 400; i++)
            {
                var (u, v) = w.At((((i % 20) + 0.5f) / 10f) - 1f, (((i / 20) + 0.5f) / 10f) - 1f);
                int x = (int)(u * GlyphStoneTile.Size), y = (int)MathF.Floor(v * GlyphStoneTile.Size);
                lit += tile[((((y + GlyphStoneTile.Size) % GlyphStoneTile.Size * GlyphStoneTile.Size) + x) * 4) + 3] == 0 ? 1 : 0;
            }

            Assert.True(lit is > 40 and < 200, $"pick {pick}: {lit / 4f:0} % of the face shines");
        }
    }

    [Theory]
    [InlineData(0f, 24, 12)]
    [InlineData(0.18f, 96, 44)]
    public void AStone_IsAClosedBoxWithEveryFaceOutward(float cut, int vertices, int triangles)
    {
        var mesh = new StoneMesh();
        var centre = new Vector3(0.3f, 1f, -0.2f);
        var size = new Vector3(0.22f, 0.14f, 0.30f);
        mesh.AddStone(centre, size, Quaternion.CreateFromYawPitchRoll(0.4f, -0.3f, 0.9f), cut, 5);
        Assert.Equal(vertices, mesh.Positions.Count);
        Assert.Equal(vertices, mesh.Normals.Count);
        Assert.Equal(vertices, mesh.Uvs.Count);
        Assert.Equal(triangles * 3, mesh.Triangles.Count);

        double volume = 0;
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            Vector3 a = mesh.Positions[mesh.Triangles[i]], b = mesh.Positions[mesh.Triangles[i + 1]], c = mesh.Positions[mesh.Triangles[i + 2]];
            var normal = Vector3.Cross(b - a, c - a);
            Assert.True(Vector3.Dot(normal, a - centre) > 0f, "a face looks inward");
            Assert.True(Vector3.Dot(Vector3.Normalize(normal), mesh.Normals[mesh.Triangles[i]]) > 0.999f, "the light comes from the wrong side");
            volume += Vector3.Dot(a - centre, Vector3.Cross(b - centre, c - centre)) / 6.0;
        }

        // Closed: the volume of the box, a little less with cut edges.
        double box = size.X * size.Y * size.Z;
        Assert.InRange(volume / box, cut > 0f ? 0.85 : 0.9999, cut > 0f ? 0.99 : 1.0001);
        Assert.All(mesh.Uvs, uv => Assert.InRange(uv.X, 0f, 1f));
    }

    [Fact]
    public void TheEye_TakesItsPictureFromTheFront()
    {
        var mesh = new StoneMesh();
        mesh.AddFromFront(Vector3.Zero, new Vector3(TechnicianBody.EyeWidth, TechnicianBody.EyeWidth, TechnicianBody.EyeDepth), TechnicianBody.EyeCut);
        for (int i = 0; i < mesh.Positions.Count; i++)
        {
            Assert.Equal((mesh.Positions[i].X / TechnicianBody.EyeWidth) + 0.5f, mesh.Uvs[i].X, 4);
            Assert.Equal((mesh.Positions[i].Y / TechnicianBody.EyeWidth) + 0.5f, mesh.Uvs[i].Y, 4);
        }

        // Seen from the front it is a regular octagon: no corner sticks out into the ring around it.
        Assert.InRange(mesh.Positions.Max(p => new Vector2(p.X, p.Y).Length()), 0.32f, 0.33f);
    }
}

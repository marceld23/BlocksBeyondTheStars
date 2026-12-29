// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: the planet's map laid out under a flying ship.</summary>
public sealed class FarUnderlayTests
{
    private const int Around = 6400, Period = 3200, Sea = 60;

    /// <summary>A map whose heights and colours name their texel; the first quarter of the columns is sea.</summary>
    private static PlanetMapData Map()
    {
        const int w = 64, h = 32;
        var map = new PlanetMapData
        {
            Width = w,
            Height = h,
            Circumference = Around,
            LatitudePeriod = Period,
            Rgba = new byte[w * h * 4],
            Heights = new short[w * h],
            Flags = new byte[w * h],
        };
        for (int i = 0; i < w * h; i++)
        {
            bool sea = i % w < w / 4;
            map.Heights[i] = (short)(sea ? 20 + (i % 7) : 100 + (i % w));
            map.Flags[i] = sea ? PlanetMapData.FlagSea : (byte)0;
            map.Rgba[i * 4] = (byte)(i % w);
            map.Rgba[(i * 4) + 1] = (byte)(i / w);
        }

        return map;
    }

    [Theory]
    [InlineData(3000f, 200f, 1000f)]
    [InlineData(10f, -1590f, 700f)] // both seams
    [InlineData(-6390f, 4800f, 300f)] // laps away
    public void TheMeshCoversTheDisc_AndEachPointIsItsTexel(float x, float z, float radius)
    {
        var map = Map();
        var mesh = FarUnderlay.Build(map, x, z, radius, Sea);
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            double worldX = x + (double)mesh.Positions[v * 3], worldZ = z + (double)mesh.Positions[(v * 3) + 2];
            int px = (int)System.Math.Floor(Mod(worldX, Around) / 100.0), py = (int)System.Math.Floor(Mod(worldZ + (Period / 2), Period) / 100.0);
            int texel = (py * map.Width) + px;
            Assert.Equal(System.Math.Max((int)map.Heights[texel], Sea) - FarUnderlay.Depth, mesh.Positions[(v * 3) + 1]);
            Assert.Equal((uint)(px | (py << 8)), mesh.Colors[v]);
            Assert.InRange(mesh.Positions[(v * 3) + 1], mesh.MinY, mesh.MaxY);
        }

        for (int a = 0; a < 64; a++)
            foreach (float share in new[] { 0f, 0.3f, 0.7f, 0.99f })
            {
                double angle = a * System.Math.PI / 32.0;
                Assert.True(Covered(mesh, (float)System.Math.Cos(angle) * radius * share, (float)System.Math.Sin(angle) * radius * share), $"hole at {a}, {share}");
            }
    }

    [Fact]
    public void TheSeaIsFlat_AndCarriesItsFlagUnlessItIsFrozen()
    {
        var map = Map();
        var mesh = FarUnderlay.Build(map, 800f, 0f, 400f, Sea, seaFlag: 128);
        Assert.NotEqual(0, mesh.VertexCount);
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            Assert.Equal(Sea - FarUnderlay.Depth, mesh.Positions[(v * 3) + 1]);
            Assert.Equal(1f, mesh.Normals[(v * 3) + 1]);
            Assert.Equal(128u, mesh.Colors[v] >> 24);
        }

        System.Array.Fill(map.Flags, (byte)(PlanetMapData.FlagSea | PlanetMapData.FlagFrozen));
        Assert.All(FarUnderlay.Build(map, 800f, 0f, 400f, Sea, seaFlag: 128).Colors, c => Assert.Equal(0u, c >> 24));
    }

    [Fact]
    public void EveryTriangleLooksUp_AndNothingIsBuiltWithoutARange()
    {
        var mesh = FarUnderlay.Build(Map(), 3000f, 0f, 500f, int.MinValue);
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            int a = mesh.Triangles[t] * 3, b = mesh.Triangles[t + 1] * 3, c = mesh.Triangles[t + 2] * 3;
            float abX = mesh.Positions[b] - mesh.Positions[a], abZ = mesh.Positions[b + 2] - mesh.Positions[a + 2];
            float acX = mesh.Positions[c] - mesh.Positions[a], acZ = mesh.Positions[c + 2] - mesh.Positions[a + 2];
            Assert.True((abZ * acX) - (abX * acZ) > 0f); // the cross product's Y: clockwise from above, Unity's front
        }

        Assert.Equal(0, FarUnderlay.Build(Map(), 0f, 0f, 0f, Sea).VertexCount);
        Assert.Equal(0, FarUnderlay.Build(new PlanetMapData(), 0f, 0f, 500f, Sea).VertexCount);
    }

    private static double Mod(double v, double period) => v - (period * System.Math.Floor(v / period));

    private static bool Covered(FarUnderlayMesh m, float x, float z)
    {
        for (int t = 0; t < m.Triangles.Length; t += 3)
        {
            float Side(int i, int j)
            {
                int a = m.Triangles[t + i] * 3, b = m.Triangles[t + j] * 3;
                return ((m.Positions[b] - m.Positions[a]) * (z - m.Positions[a + 2])) - ((m.Positions[b + 2] - m.Positions[a + 2]) * (x - m.Positions[a]));
            }

            float s0 = Side(0, 1), s1 = Side(1, 2), s2 = Side(2, 0);
            if ((s0 <= 0.5f && s1 <= 0.5f && s2 <= 0.5f) || (s0 >= -0.5f && s1 >= -0.5f && s2 >= -0.5f))
            {
                return true;
            }
        }

        return false;
    }
}

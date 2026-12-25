// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The crystal far forms: every plant whose solid shape is the cone has one, it stands inside its cell on the floor, its facets
/// are flat and look outward, it holds together in the wind, it costs about what the cone cost, and its variants differ.
/// </summary>
public sealed class CrystalFarFormsTests
{
    public static IEnumerable<object[]> Forms()
        => from kind in new[] { CrystalFarForms.Cluster, CrystalFarForms.Shards, CrystalFarForms.Cup }
           from variant in Enumerable.Range(0, CrystalFarForms.Variants)
           select new object[] { kind, variant };

    [Theory]
    [InlineData("flora_crystal", CrystalFarForms.Cluster)]
    [InlineData("flora_shardbloom", CrystalFarForms.Shards)]
    [InlineData("flora_frostflower", CrystalFarForms.Shards)] // by its shape only: today it is no solid plant and never asks
    [InlineData("flora_emberbloom", CrystalFarForms.Cup)]
    [InlineData("flora_cactus", CrystalFarForms.None)]
    [InlineData("crystal", CrystalFarForms.None)]
    public void KindOf_NamesThePlantsWhoseSolidShapeIsTheCone(string key, byte kind)
        => Assert.Equal(kind, CrystalFarForms.KindOf(key));

    [Theory]
    [MemberData(nameof(Forms))]
    public void AFarForm_StandsInItsCell_AndCostsAboutACone(byte kind, int variant)
    {
        var facets = CrystalFarForms.Build(kind, variant);
        var points = facets.SelectMany(Corners).ToList();
        Assert.InRange(points.Count, 40, CrystalFarForms.MaxVertices);
        Assert.All(points, p => Assert.True(p.X is > 0f and < 1f && p.Z is > 0f and < 1f && p.Y is > -0.001f and < 1f, $"{p} leaves the cell"));
        Assert.InRange(points.Min(p => p.Y), -0.001f, 0.001f);
        Assert.InRange(points.Max(p => p.Y), 0.45f, 0.9f);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void Facets_AreFlat(byte kind, int variant)
    {
        foreach (var f in CrystalFarForms.Build(kind, variant))
        {
            Assert.True(f.Normal.Length() > 1e-4f, "a facet without a surface");
            if (f.IsQuad)
            {
                Assert.InRange(Vector3.Dot(Vector3.Normalize(f.Normal), f.C - f.A), -0.001f, 0.001f);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void FacetsThatMeet_BendTogetherInTheWind(byte kind, int variant)
    {
        // The block shader moves each corner by its height on the tile (BbtsBlockSway): the height in the cell, whatever way the
        // facet looks, or facets that share a corner drift apart.
        foreach (var f in CrystalFarForms.Build(kind, variant))
        {
            var places = Corners(f).Select(f.OnTile).ToList();
            Assert.Equal(Corners(f).Select(p => p.Y), places.Select(p => p.Y));
            Assert.All(places, p => Assert.InRange(p.X, 0f, 1f));
            float width = places.Max(p => p.X) - places.Min(p => p.X), height = places.Max(p => p.Y) - places.Min(p => p.Y);
            Assert.True(Math.Max(width, height) > 0.05f, "a facet that shows a single point of the tile");
        }
    }

    [Fact]
    public void TheClustersFacets_LookOutward()
    {
        for (int variant = 0; variant < CrystalFarForms.Variants; variant++)
        {
            // The tall stone comes first: five sides, a lower and an upper facet each, around the middle of the cell.
            foreach (var f in CrystalFarForms.Build(CrystalFarForms.Cluster, variant).Take(10))
            {
                var middle = Corners(f).Aggregate(Vector3.Zero, (sum, p) => sum + p) / (f.IsQuad ? 4f : 3f);
                Assert.True(Vector3.Dot(f.Normal, middle - new Vector3(0.5f, middle.Y, 0.5f)) > 0f, "a facet of the tall stone looks inward");
            }
        }
    }

    [Fact]
    public void Variants_Differ()
    {
        var tips = Enumerable.Range(0, CrystalFarForms.Variants)
            .Select(v => CrystalFarForms.Build(CrystalFarForms.Cluster, v)[1].A)
            .ToList();
        Assert.Equal(tips.Count, tips.Distinct().Count());
        Assert.Empty(CrystalFarForms.Build(CrystalFarForms.None, 0));
    }

    private static IEnumerable<Vector3> Corners(CrystalFarForms.Facet f)
        => f.IsQuad ? new[] { f.A, f.B, f.C, f.D } : new[] { f.A, f.B, f.C };
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4724: the crowns that are solid blocks — which they are, when they are drawn as crowns, which faces they draw,
/// and the boxes of the stiff ones.</summary>
public sealed class CrownBodiesTests
{
    private const float Tiny = 1e-4f;

    [Fact]
    public void TheList_IsTheFourSolidCrownBlocks_AndNoTreeCrown()
    {
        Assert.Equal(new[] { "fifi_blossom", "mushroom_cap", "paul_leaf", "paul_petals" }, CrownBodies.Keys.OrderBy(k => k, StringComparer.Ordinal));
        var content = ContentLoader.LoadFromDirectory(Path.Combine(ClientTestPaths.RepoRoot(), "data"));
        foreach (string key in CrownBodies.Keys)
        {
            var block = content.GetBlock(key);
            Assert.NotNull(block);
            Assert.False(TreeFoliage.IsKey(key), $"{key}: a tree crown is walked through, lets light by and burns away");
            Assert.True(WalkThroughBlocks.CubeHasCollider(key, block!.Liquid), $"{key} keeps its collider");
        }

        foreach (string key in TreeFoliage.Keys.Concat(new[] { "mushroom_stem", "stone", null! }))
        {
            Assert.Equal(CrownBodyKind.None, CrownBodies.KindOf(key));
        }
    }

    [Fact]
    public void OnlyTheStiffOnesHaveACore()
        => Assert.Equal(new[] { "mushroom_cap", "paul_leaf" },
            CrownBodies.Keys.Where(k => CrownBodies.HasCore(CrownBodies.KindOf(k))).OrderBy(k => k, StringComparer.Ordinal));

    [Theory]
    [InlineData(CrownBodyKind.Petals, false, 0, true)]
    [InlineData(CrownBodyKind.Petals, true, 0, false)]
    [InlineData(CrownBodyKind.Slab, true, 0, false)]
    [InlineData(CrownBodyKind.Cap, true, 0, false)]
    [InlineData(CrownBodyKind.Blossom, true, 0, true)] // a planted Fifi plant looks like a wild one
    [InlineData(CrownBodyKind.Blossom, true, 3, false)]
    [InlineData(CrownBodyKind.Cap, false, 3, false)]
    [InlineData(CrownBodyKind.None, false, 0, false)]
    public void APlacedBlock_StaysTheSmoothCube_ExceptTheBlossom(CrownBodyKind kind, bool changed, int shape, bool shown)
        => Assert.Equal(shown, CrownBodies.Shown(kind, changed, shape));

    [Theory]
    [InlineData(true, CrownBodyKind.Cap, CrownBodyKind.None, true, true)]      // air
    [InlineData(true, CrownBodyKind.Cap, CrownBodyKind.None, false, true)]     // the stem, the ground: cut edges beside a cluster
    [InlineData(true, CrownBodyKind.Cap, CrownBodyKind.Cap, false, false)]     // cap on cap: nothing, near or far
    [InlineData(true, CrownBodyKind.Petals, CrownBodyKind.Blossom, false, false)]
    [InlineData(true, CrownBodyKind.Petals, CrownBodyKind.Slab, false, true)]  // one sways, one stands: a slit opens between them
    [InlineData(true, CrownBodyKind.Slab, CrownBodyKind.Petals, false, true)]
    [InlineData(false, CrownBodyKind.Petals, CrownBodyKind.Slab, false, false)] // no clusters: the full cube's rule, and all stand still
    [InlineData(false, CrownBodyKind.Cap, CrownBodyKind.None, false, false)]
    [InlineData(false, CrownBodyKind.Cap, CrownBodyKind.None, true, true)]
    public void Faces_FollowTheFullCube_UnlessAClusterStandsThere(bool clusters, CrownBodyKind body, CrownBodyKind neighbour, bool open, bool drawn)
        => Assert.Equal(drawn, CrownBodies.DrawsFace(clusters, body, neighbour, open));

    [Theory]
    [InlineData(63, 0, true)]
    [InlineData(31, 32, true)]
    [InlineData(31, 0, false)]
    [InlineData(0, 0, false)]
    public void ACellIsInside_WhenEverySideIsClosed(int bodies, int sealing, bool inside)
        => Assert.Equal(inside, CrownBodies.Inside(bodies, sealing));

    [Fact]
    public void AColourPlace_IsTheMiddleOfAField()
    {
        for (int i = 0; i < 200; i++)
        {
            var at = CrownBodies.ColourPlace(new Vector3(i * 0.037f, i * 0.071f, i * 0.053f));
            foreach (float v in new[] { at.X, at.Y })
            {
                Assert.InRange(v, 0.0624f, 0.9376f);
                Assert.Equal(0.5f, (v * 8f) - MathF.Floor(v * 8f), 3);
            }
        }
    }

    /// <summary>Each small cube has a colour of its own, so two that overlapped would flicker where they share a plane.</summary>
    [Fact]
    public void ALooseBody_IsSmallCubes_ThatNeverOverlap()
    {
        var cells = Enumerable.Range(0, CrownBodyBoxes.LooseVariants).Select(v => CrownBodyBoxes.Outer(CrownBodyKind.Petals, v)).ToList();
        Assert.All(cells, c => Assert.InRange(c.Count, 12, 18));
        Assert.InRange(CrownBodyBoxes.LooseInner.Count, 3, 7);
        foreach (var boxes in cells.Append(CrownBodyBoxes.LooseInner))
        {
            Assert.DoesNotContain(boxes, b => b.Core);
            for (int i = 0; i < boxes.Count; i++)
            {
                Assert.InRange(boxes[i].Max.X - boxes[i].Min.X, 0.24f, 0.38f);
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    Assert.False(Overlap(boxes[i], boxes[j]), $"cubes {i} and {j} overlap");
                }
            }
        }
    }

    /// <summary>A player stands on caps and giant leaves: straight down, every one of the cell's 8 × 8 places is covered by
    /// something that reaches the cell's border (the cap's plate does not).</summary>
    [Theory]
    [InlineData(CrownBodyKind.Slab)]
    [InlineData(CrownBodyKind.Cap)]
    public void AStiffBody_IsClosedFromAbove(CrownBodyKind kind)
    {
        for (int variant = 0; variant < CrownBodyBoxes.Variants; variant++)
        {
            var boxes = CrownBodyBoxes.Outer(kind, variant).Where(b => b.Max.Y - b.Min.Y > 0.1f).ToList();
            for (int place = 0; place < 64; place++)
            {
                float x = ((place % 8) + 0.5f) / 8f, z = ((place / 8) + 0.5f) / 8f;
                Assert.True(boxes.Any(b => b.Min.X < x && b.Max.X > x && b.Min.Z < z && b.Max.Z > z), $"{kind} {variant}: open at {x}, {z}");
            }
        }
    }

    [Fact]
    public void AStiffBody_IsAClosedCubeWithSmallOnesAround_ThatNeverOverlap()
    {
        foreach (var kind in new[] { CrownBodyKind.Slab, CrownBodyKind.Cap })
        {
            for (int variant = 0; variant < CrownBodyBoxes.Variants; variant++)
            {
                var boxes = CrownBodyBoxes.Outer(kind, variant);
                Assert.Equal(new Vector3(0.125f), boxes[0].Min);
                Assert.Equal(new Vector3(0.875f), boxes[0].Max);
                var small = boxes.Where(b => !b.Core).ToList();
                Assert.InRange(small.Count, 9, 20);
                Assert.All(boxes, b =>
                {
                    Assert.True(b.Min.X >= 0f && b.Min.Y >= 0f && b.Min.Z >= 0f);
                    Assert.True(b.Max.X <= 1f && b.Max.Y <= 1f && b.Max.Z <= 1f);
                });
                for (int i = 0; i < small.Count; i++)
                {
                    Assert.InRange(small[i].Part, 0, 5);
                    for (int j = i + 1; j < small.Count; j++)
                    {
                        Assert.False(Overlap(small[i], small[j]), $"{kind} {variant}: cubes {i} and {j} overlap");
                    }
                }

                // Together they still reach every side of the cell: the outline stays a metre wide.
                Assert.Equal(0f, small.Min(b => b.Min.X));
                Assert.Equal(0f, small.Min(b => b.Min.Z));
                Assert.Equal(1f, small.Max(b => b.Max.X));
                Assert.Equal(1f, small.Max(b => b.Max.Y));
                Assert.Equal(1f, small.Max(b => b.Max.Z));
            }
        }
    }

    [Fact]
    public void ACap_StaysAboveItsGills_OnAClosedPlate()
    {
        for (int variant = 0; variant < CrownBodyBoxes.Variants; variant++)
        {
            var boxes = CrownBodyBoxes.Outer(CrownBodyKind.Cap, variant);
            Assert.All(boxes, b => Assert.True(b.Min.Y > Tiny, "a box on the floor would flicker against the gills"));
            Assert.Contains(boxes, b => b.Core && b.Max.Y < 0.1f && b.Max.X - b.Min.X > 0.98f && b.Max.Z - b.Min.Z > 0.98f);
        }
    }

    [Fact]
    public void TheVariants_Differ()
    {
        var looks = Enumerable.Range(0, CrownBodyBoxes.Variants)
            .Select(v => string.Join(";", CrownBodyBoxes.Outer(CrownBodyKind.Slab, v).Select(b => $"{b.Min}{b.Max}"))).ToList();
        Assert.Equal(looks.Count, looks.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>The mesher, the clusters and the shader share the cutout codes 1.2 and 1.3; none of the shader's windows may
    /// treat a body as a leaf cutout, and a stiff one never moves.</summary>
    [Fact]
    public void TheCodes_AgreeWithTheShader()
    {
        string root = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars");
        string mesher = File.ReadAllText(Path.Combine(root, "Scripts", "ChunkMesher.CrownBodies.cs"));
        Assert.Contains("LeafCodeCrownBody = 1.2f", mesher, StringComparison.Ordinal);
        Assert.Contains("LeafCodeCrownBodyStill = 1.3f", mesher, StringComparison.Ordinal);
        string air = File.ReadAllText(Path.Combine(root, "Shaders", "AtmosphereCommon.hlsl"));
        Assert.Contains("bool crown = leafCode > 0.5 && leafCode < 1.25;", air, StringComparison.Ordinal);
        Assert.Contains("leafCode < 0.5 || leafCode > 1.25", air, StringComparison.Ordinal);
        string atlas = File.ReadAllText(Path.Combine(root, "Shaders", "BlockAtlas.shader"));
        Assert.Contains("closedCrown && i.leaf.x > 1.1", atlas, StringComparison.Ordinal);
        Assert.Contains("leafCode > 1.25 ? 0.3 : 1.0", atlas, StringComparison.Ordinal);
        // A glowing body keeps its light: neither the crown's shading nor the painted cubes' tones dim it.
        Assert.Contains("float bodyGlow = closedCrown && i.leaf.x > 1.1 ? i.mat.a : 0.0;", atlas, StringComparison.Ordinal);
        Assert.Contains("texel.rgb *= lerp(puff.x, 1.0, bodyGlow);", atlas, StringComparison.Ordinal);
        Assert.Contains("if (closedCrown && pictured && i.leaf.x > 1.1 && i.mat.a > 0.5)", atlas, StringComparison.Ordinal); // it keeps its picture of small blossoms
        Assert.Contains("albedo *= lerp(BbtsCrownBody(", atlas, StringComparison.Ordinal);
    }

    private static bool Overlap(CrownBodyBoxes.Box a, CrownBodyBoxes.Box b)
        => a.Min.X < b.Max.X - Tiny && b.Min.X < a.Max.X - Tiny && a.Min.Y < b.Max.Y - Tiny && b.Min.Y < a.Max.Y - Tiny
            && a.Min.Z < b.Max.Z - Tiny && b.Min.Z < a.Max.Z - Tiny;
}

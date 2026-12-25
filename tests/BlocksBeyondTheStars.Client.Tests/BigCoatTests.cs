// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The coat of the very big animals (<see cref="BigCoat"/>): one picture as long as the trunk that does not repeat inside, meets
/// itself at its edges, keeps the marks of every pattern, and runs on over the seams between the boxes and, nearly, over the
/// edges of the back.
/// </summary>
public sealed class BigCoatTests
{
    private const int Size = 128;

    /// <summary>Every pattern a big picture is made of: the ones over the whole body.</summary>
    public static TheoryData<CoatPattern> WholeBodyPatterns()
    {
        var all = new TheoryData<CoatPattern>();
        foreach (var pattern in CreatureCoat.SurfacePatterns.Concat(CreatureCoat.TilePatterns))
        {
            all.Add(pattern);
        }

        return all;
    }

    private static byte[]? BundledTile(string key)
    {
        string file = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", key + ".bytes");
        return File.Exists(file) ? File.ReadAllBytes(file) : null;
    }

    [Theory]
    [MemberData(nameof(WholeBodyPatterns))]
    public void ThePicture_KeepsTheMarksOfThePattern(CoatPattern pattern)
    {
        foreach (int size in new[] { 128, 256 }) // the two sizes the tiers bake
        {
            foreach (uint seed in new[] { 1u, 4711u, 3000000001u })
            {
                float own = CoatMasks.Draw(pattern, CoatPart.Torso, seed, BundledTile).Average();
                float kept = BigCoat.Mask(pattern, CoatPart.Torso, seed, size, BundledTile).Count(m => m > 0.5f) / (float)(size * size);
                Assert.True(own > 0f, $"{pattern} has no mask");
                Assert.InRange(kept / own, 0.75f, 1.5f); // dots of one texel and thin veins once were smoothed away
            }
        }
    }

    [Theory]
    [InlineData(CoatPattern.Spots)]
    [InlineData(CoatPattern.Patches)]
    [InlineData(CoatPattern.Rosettes)]
    [InlineData(CoatPattern.TigerStripes)]
    [InlineData(CoatPattern.CrossStripes)]
    public void TheFourQuartersOfAPicture_AreNotTheSame(CoatPattern pattern)
    {
        var mask = BigCoat.Mask(pattern, CoatPart.Torso, 4711u, Size);
        float covered = mask.Average();
        Assert.InRange(covered, 0.05f, 0.85f); // it is there, and it leaves the body's colour
        Assert.Equal(mask, BigCoat.Mask(pattern, CoatPart.Torso, 4711u, Size)); // every client draws the same animal

        const int Half = Size / 2;
        foreach (var (dx, dy) in new[] { (Half, 0), (0, Half), (Half, Half) })
        {
            float apart = 0f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    apart += Math.Abs(mask[(y * Size) + x] - mask[((y + dy) % Size * Size) + ((x + dx) % Size)]);
                }
            }

            // A repeat differs by 0, two pictures with nothing in common by 2·c·(1 − c).
            Assert.True(apart / mask.Length > 0.8f * covered * (1f - covered), $"{pattern} repeats after {dx}, {dy}");
        }
    }

    [Fact]
    public void APicture_MeetsItselfAtItsEdges()
    {
        var mask = BigCoat.Mask(CoatPattern.Patches, CoatPart.Torso, 99u, Size);
        float inside = 0f, edge = 0f;
        for (int i = 0; i < Size; i++)
        {
            edge += Math.Abs(mask[(i * Size) + Size - 1] - mask[i * Size]) + Math.Abs(mask[((Size - 1) * Size) + i] - mask[i]);
            inside += Math.Abs(mask[(i * Size) + 40] - mask[(i * Size) + 41]) + Math.Abs(mask[(40 * Size) + i] - mask[(41 * Size) + i]);
        }

        Assert.True(edge < (inside * 2f) + (Size * 0.05f), $"a seam: {edge} at the edge, {inside} inside");
    }

    [Fact]
    public void OnlyAPatternWithADirection_TurnsOnTheLegs()
    {
        Assert.Equal(CoatPart.Torso, BigCoat.Lie(CoatPattern.Spots, CoatPart.Limb));
        Assert.Equal(CoatPart.Limb, BigCoat.Lie(CoatPattern.TigerStripes, CoatPart.Limb));
        Assert.Equal(BigCoat.Mask(CoatPattern.Spots, CoatPart.Torso, 5u, 64), BigCoat.Mask(CoatPattern.Spots, CoatPart.Limb, 5u, 64));
        Assert.NotEqual(BigCoat.Mask(CoatPattern.TigerStripes, CoatPart.Torso, 5u, 64), BigCoat.Mask(CoatPattern.TigerStripes, CoatPart.Limb, 5u, 64));
    }

    [Fact]
    public void ThePattern_RunsOnOverASeam_AndOverTheEdgeOfTheBack()
    {
        // The flank at a seam between two boxes: the same point of the animal, whichever box it belongs to.
        var seam = new Vector3(BigCoat.HalfWidth, 1.6f, 0.3f);
        Assert.Equal(BigCoat.Unroll(seam, new Vector3(1f, 0.1f, 0.2f)), BigCoat.Unroll(seam, new Vector3(1f, -0.1f, -0.2f)));

        // Both edges of the back, seen from the flank and from above.
        foreach (float side in new[] { -1f, 1f })
        {
            var edge = new Vector3(side * BigCoat.HalfWidth, BigCoat.BackLine, -0.7f);
            var flank = BigCoat.Unroll(edge, new Vector3(side, 0f, 0f));
            var back = BigCoat.Unroll(edge, Vector3.UnitY);
            Assert.Equal(flank.X, back.X, 4);
            Assert.Equal(flank.Y, back.Y, 4);
        }

        // Round the corner from the right flank to the chest.
        var corner = new Vector3(BigCoat.HalfWidth, 1.5f, 1.7f);
        Assert.Equal(BigCoat.Unroll(corner, Vector3.UnitX), BigCoat.Unroll(corner, Vector3.UnitZ));
    }

    [Fact]
    public void OnARealBack_ThePatternIsOffByHalfAUnitAtMost()
    {
        foreach (int segments in new[] { 2, 3 })
        {
            foreach (float girth in new[] { 1f, 1.15f, 1.3f })
            {
                var layout = new TitanLayout(segments, girth, 0u);
                foreach (var box in layout.Coat)
                {
                    for (int i = 0; i <= 10; i++)
                    {
                        float z = box.Rear + ((box.Front - box.Rear) * i / 10f);
                        if (box.TopAt(z) >= layout.BackAt(z) - 0.001f) // the ends inside the next box are not to be seen
                        {
                            Assert.InRange(Off(1f, box, z), 0f, 0.25f);
                            Assert.InRange(Off(-1f, box, z), 0f, 0.55f);
                        }
                    }
                }
            }
        }

        static float Off(float side, BodyBox box, float z)
        {
            var edge = new Vector3(side * box.WidthAt(z) * 0.5f, box.TopAt(z), z);
            return Vector2.Distance(BigCoat.Unroll(edge, new Vector3(side, 0f, 0f)), BigCoat.Unroll(edge, Vector3.UnitY));
        }
    }

    [Fact]
    public void Lay_TouchesOnlyTheTrianglesItIsGiven()
    {
        var points = new[] { new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(1f, 1f, 0f), new Vector3(1f, 1f, 1f) };
        var uvs = Enumerable.Repeat(new Vector2(9f, 9f), 4).ToArray();
        BigCoat.Lay(points, new[] { 0, 2, 1 }, new Vector2(0.25f, 0f), uvs);
        Assert.Equal(new Vector2(9f, 9f), uvs[3]);
        Assert.Equal(1f / BigCoat.Reach, uvs[1].X - uvs[0].X, 4); // one unit along the body
        Assert.Equal(1f / BigCoat.Reach, uvs[2].Y - uvs[0].Y, 4); // one unit up
        Assert.Equal(0.25f, uvs[0].X, 4);
    }

    [Fact]
    public void Bake_MixesTheColours_AndKeepsTheGlowInTheAlpha()
    {
        const int Fine = 256;
        var glow = new float[CoatMasks.Size * CoatMasks.Size];
        glow[0] = 1f;
        var mask = new float[Fine * Fine];
        mask[1] = 1f;
        var made = BigCoat.Bake(null, (0.2f, 0.4f, 0.6f), (1f, 0f, 0f), mask, glow, (0f, 1f, 0f), Fine);
        Assert.Equal(Fine * Fine * 4, made.Length);
        Assert.Equal(new byte[] { 0, 255, 0, 0 }, made.Take(4));                 // shines
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, made.Skip(4).Take(4));       // the pattern
        Assert.Equal(new byte[] { 51, 102, 153, 255 }, made.Skip(8).Take(4));    // the body
        Assert.Equal(new byte[] { 0, 255, 0, 0 }, made.Skip(CoatMasks.Size * 4).Take(4)); // four times along the picture
    }

    [Fact]
    public void TheGlowMarks_AreAsBigOnEveryTier()
    {
        // Two columns of the glow tile shine: a thirty-second of the picture, four times, whatever its size.
        var glow = Enumerable.Range(0, CoatMasks.Size * CoatMasks.Size).Select(i => i % CoatMasks.Size < 2 ? 1f : 0f).ToArray();
        foreach (int size in new[] { 128, 256 })
        {
            var made = BigCoat.Bake(null, (0f, 0f, 0f), (0f, 0f, 0f), null, glow, (1f, 1f, 1f), size);
            var row = Enumerable.Range(0, size).Where(x => made[(x * 4) + 3] == 0).ToArray();
            Assert.Equal(4 * size / 128, row.Length);
            Assert.Equal(size / 4, row[size / 128] - row[0]);
        }
    }

    [Theory]
    [InlineData(128)]
    [InlineData(256)]
    public void TheHidesDrawing_StaysSmallBesideThePattern(int size)
    {
        // A tile that is dark on one half: the drawing comes again after an eighth of the picture (a metre or so on a titan).
        var hide = Enumerable.Range(0, CoatBake.TileBytes).Select(i => (i & 3) == 3 || (i / 4 % CoatMasks.Size) >= 32 ? (byte)255 : (byte)0).ToArray();
        var made = BigCoat.Bake(hide, (1f, 1f, 1f), (1f, 1f, 1f), null, null, (0f, 0f, 0f), size);
        for (int x = 0; x < size; x++)
        {
            Assert.Equal(x % (size / 8) < size / 16 ? 0 : 255, made[x * 4]);
        }
    }
}

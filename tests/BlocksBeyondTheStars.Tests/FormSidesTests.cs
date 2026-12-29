// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4808: what the six building forms cover of their cell sides. The masks are compared with the outlines of the form's own
/// faces (<see cref="FormColliderRuns.FacesOf"/>) by exact arithmetic, in all 24 orientations and for every pair of forms, because a
/// side that is wrongly taken for hidden is a hole in a wall.
/// </summary>
public sealed class FormSidesTests
{
    /// <summary>The outline of a form in a cell side, as corners in the side's two world axes (quarters of a block).</summary>
    private static List<(int A, int B)> Outline(int key, int side)
    {
        var (dx, dy, dz) = ShapeCode.FaceDirection(side);
        int axis = dx != 0 ? 0 : dy != 0 ? 1 : 2, plane = dx + dy + dz > 0 ? 4 : 0;
        int first = axis == 0 ? 1 : 0, second = axis == 2 ? 1 : 2;
        foreach (var c in FormColliderRuns.FacesOf(key))
        {
            var corners = Enumerable.Range(0, c.Length / 3).ToArray();
            if (corners.All(i => c[(i * 3) + axis] == plane))
            {
                return corners.Select(i => (c[(i * 3) + first], c[(i * 3) + second])).ToList();
            }
        }

        return new List<(int, int)>();
    }

    private static int DoubleArea(List<(int A, int B)> p)
    {
        int sum = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]);
            sum += (a.A * b.B) - (a.B * b.A);
        }

        return Math.Abs(sum);
    }

    /// <summary>Whether a convex outline contains a point, its edge included.</summary>
    private static bool Contains(List<(int A, int B)> p, (int A, int B) q)
    {
        bool left = false, right = false;
        for (int i = 0; i < p.Count; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]);
            int turn = ((b.A - a.A) * (q.B - a.B)) - ((b.B - a.B) * (q.A - a.A));
            left |= turn > 0;
            right |= turn < 0;
        }

        return p.Count > 0 && !(left && right);
    }

    private static IEnumerable<int> Keys() => Enumerable.Range(0, FormSides.KeyCount).Where(k => FormSides.KeyOf(FormSides.DescriptorOf(k)) == k);

    [Fact]
    public void OnlyTheSixForms_HaveAKey_AndEveryOrientationHasOne()
    {
        var known = new[] { BlockShape.Slab, BlockShape.Panel, BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp };
        for (int shape = 0; shape <= ShapeCode.MaxShapeIndex; shape++)
        {
            for (int up = 0; up < 6; up++)
            {
                for (int yaw = 0; yaw < 4; yaw++)
                {
                    int form = ShapeCode.Pack(shape, yaw, up);
                    int key = FormSides.KeyOf(form);
                    Assert.Equal(known.Contains((BlockShape)shape), key >= 0);
                    if (key >= 0)
                    {
                        bool box = (BlockShape)shape is BlockShape.Slab or BlockShape.Panel;
                        Assert.Equal(ShapeCode.Pack(shape, box ? 0 : yaw, up), FormSides.DescriptorOf(key));
                    }
                }
            }
        }

        Assert.Equal((4 * 24) + (2 * 6), Keys().Count());
    }

    /// <summary>A turned slab shares its key with the unturned one, so its geometry must be the same as well.</summary>
    [Theory]
    [InlineData(BlockShape.Slab)]
    [InlineData(BlockShape.Panel)]
    public void AQuarterTurn_DoesNotChangeASlabOrAPanel(BlockShape shape)
    {
        var random = new Random(4808);
        for (int i = 0; i < 2000; i++)
        {
            double x = random.NextDouble() - 0.5, y = random.NextDouble() - 0.5, z = random.NextDouble() - 0.5;
            int up = i % 6;
            bool still = FormSides.Contains(ShapeCode.Pack(shape, 0, up), x, y, z);
            for (int yaw = 1; yaw < 4; yaw++)
            {
                Assert.Equal(still, FormSides.Contains(ShapeCode.Pack(shape, yaw, up), x, y, z));
            }
        }
    }

    [Fact]
    public void ASideCovers_TheAreaItsFaceHas()
    {
        foreach (int key in Keys())
        {
            for (int side = 0; side < 6; side++)
            {
                int area = DoubleArea(Outline(key, side)); // 32 = the whole side
                var (dx, dy, dz) = ShapeCode.FaceDirection(side);
                var cover = BlockShapeFacts.SideCoverOf(FormSides.DescriptorOf(key), dx, dy, dz);
                Assert.Equal(area switch { 32 => FormSides.FullMask, 0 => 0UL, _ => FormSides.MaskOf(key, side) }, FormSides.MaskOf(key, side));
                Assert.Equal(area, cover switch
                {
                    SideCover.Full => 32,
                    SideCover.Half or SideCover.Triangle => 16,
                    SideCover.Quarter or SideCover.LowTriangle => 8,
                    _ => 0,
                });
                Assert.Equal(cover is SideCover.Triangle or SideCover.LowTriangle, Outline(key, side).Count == 3);
            }
        }
    }

    /// <summary>The mask comparison says "covered" exactly where one outline lies in the other.</summary>
    [Fact]
    public void OneSideCoversAnother_ExactlyWhenItsOutlineContainsIt()
    {
        foreach (int mine in Keys())
        {
            foreach (int other in Keys())
            {
                for (int side = 0; side < 6; side++)
                {
                    var outline = Outline(mine, side);
                    if (outline.Count == 0)
                    {
                        continue;
                    }

                    var cover = Outline(other, FormSides.Opposite(side));
                    bool inside = outline.All(p => Contains(cover, p));
                    Assert.Equal(inside, FormSides.IsHidden(mine, side, other));
                    Assert.Equal(inside, FormSides.IsUntouchable(mine, side, other));
                }
            }
        }
    }

    [Fact]
    public void BesideACube_OnlyAFullSideIsHidden_ButNoneCollides()
    {
        foreach (int key in Keys())
        {
            for (int side = 0; side < 6; side++)
            {
                bool full = DoubleArea(Outline(key, side)) == 32;
                Assert.Equal(full, FormSides.IsHidden(key, side, FormSides.Cube));
                Assert.Equal(full, FormSides.SealsCube(key, side));
                Assert.True(FormSides.IsUntouchable(key, side, FormSides.Cube));
                Assert.False(FormSides.IsHidden(key, side, FormSides.Open));
                Assert.False(FormSides.IsUntouchable(key, side, FormSides.Open));
            }
        }
    }

    /// <summary>The older question of the hull mesher keeps its answer: the four slopes only.</summary>
    [Fact]
    public void SlopeFillsSide_AgreesForTheSlopes_AndStaysFalseForSlabAndPanel()
    {
        foreach (int key in Keys())
        {
            int form = FormSides.DescriptorOf(key);
            bool slope = (BlockShape)ShapeCode.ShapeOf(form) is not (BlockShape.Slab or BlockShape.Panel);
            for (int side = 0; side < 6; side++)
            {
                var (dx, dy, dz) = ShapeCode.FaceDirection(side);
                Assert.Equal(slope && FormSides.SealsCube(key, side), BlockShapeFacts.SlopeFillsSide(form, dx, dy, dz));
            }
        }
    }

    [Fact]
    public void AFormWithoutAKey_CoversNothing()
    {
        Assert.Equal(SideCover.None, BlockShapeFacts.SideCoverOf(0, 0, -1, 0));
        Assert.Equal(SideCover.None, BlockShapeFacts.SideCoverOf(ShapeCode.Pack(BlockShape.Stairs, 0), 0, -1, 0));
        Assert.Equal(SideCover.Full, BlockShapeFacts.SideCoverOf(ShapeCode.Pack(BlockShape.Slab, 0), 0, -1, 0));
        Assert.Equal(SideCover.None, BlockShapeFacts.SideCoverOf(ShapeCode.Pack(BlockShape.Slab, 0), 0, 1, 0));
    }
}

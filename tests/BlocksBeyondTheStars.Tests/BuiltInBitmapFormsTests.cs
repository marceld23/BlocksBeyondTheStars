// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4336: the built-in furniture forms drawn from an 8×8×8 bitmap (armchair, sofa ends, stool, wall shelf, bookcase,
/// counter, planter box, window frame) and ship parts (#4765) — their table, numbering, box budget, seats, mirror twins and descriptor round
/// trips. The forms live in the built-in reserve and are never player forms.
/// </summary>
public sealed class BuiltInBitmapFormsTests
{
    private static readonly int[] ExpectedSeats =
    {
        (int)BlockShape.Armchair, (int)BlockShape.SofaLeft, (int)BlockShape.SofaRight, (int)BlockShape.Stool,
    };

    public static TheoryData<int> FormIndices()
    {
        var data = new TheoryData<int>();
        foreach (var f in BuiltInBitmapForms.All)
        {
            data.Add(f.Index);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void EveryBitmap_IsValid_NonEmpty_AndWithinTheBoxBudget(int index)
    {
        var form = BuiltInBitmapForms.Of(index);
        Assert.NotNull(form);
        Assert.Equal(CustomShape.LargeChars, form!.Voxels.Length);
        Assert.True(CustomShape.IsValidVoxels(form.Voxels), $"{form.Shape}: malformed bitmap");
        Assert.Contains(form.Voxels, c => c != '0');
        var boxes = CustomShape.Merge(form.Voxels);
        Assert.NotEmpty(boxes);
        Assert.True(boxes.Count <= CustomShape.MaxBoxes, $"{form.Shape}: {boxes.Count} boxes > {CustomShape.MaxBoxes}");
    }

    [Fact]
    public void Numbers_AreUnique_InTheReserve_AndFillItFrom255Down_WithTheTwoCornerRamps()
    {
        int[] indices = BuiltInBitmapForms.All.Select(f => f.Index).ToArray();
        Assert.Equal(indices.Length, indices.Distinct().Count());
        Assert.All(indices, i => Assert.True(ShapeCode.IsReservedIndex(i), $"{i} is outside the reserve"));
        Assert.Equal(indices.OrderByDescending(i => i), indices);

        // The two smooth corner ramps (#4762) take their numbers from the same reserve and have no bitmap.
        int[] all = indices.Concat(new[] { (int)BlockShape.CornerRamp, (int)BlockShape.InnerCornerRamp }).OrderByDescending(i => i).ToArray();
        Assert.Equal(Enumerable.Range(256 - all.Length, all.Length).Reverse(), all);
        Assert.Equal(all, ShapeCode.BuiltInShapeIndices().Where(ShapeCode.IsReservedIndex).OrderByDescending(i => i));
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void EveryForm_IsABuiltInBitmapForm_NeverAPlayerForm(int index)
    {
        var form = BuiltInBitmapForms.Of(index)!;
        Assert.Equal(index, (int)form.Shape);
        Assert.True(ShapeCode.IsBuiltIn(index));
        Assert.True(ShapeCode.IsValidShape(index));
        Assert.True(ShapeCode.IsBitmapForm(index));
        Assert.False(ShapeCode.IsCustomShape(index));
        Assert.Contains(BuiltInForms.Options, o => o.Shape == index && o.LocKey == form.LocKey);
        Assert.Equal(form.LocKey, ItemNames.BuiltInShapeKey(index));
    }

    [Fact]
    public void Seats_AreTheArmchair_TheSofaEnds_AndTheStool()
    {
        Assert.Equal(ExpectedSeats.OrderBy(i => i), BuiltInBitmapForms.Seats.OrderBy(i => i));
        foreach (var f in BuiltInBitmapForms.All)
        {
            Assert.Equal(ExpectedSeats.Contains(f.Index), FurnitureShapes.IsSeat(f.Index));
        }

        // One seat list for the server's base index and the seat checks.
        Assert.Equal(
            new[] { (int)BlockShape.Chair, (int)BlockShape.Bench }.Concat(ExpectedSeats).OrderBy(i => i),
            FurnitureShapes.SeatForms.OrderBy(i => i));
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void OnlyTheSofaEnds_HaveAMirrorTwin(int index)
    {
        var form = BuiltInBitmapForms.Of(index)!;
        string mirrored = BuiltInBitmapForms.MirrorX(form.Voxels);
        int twin = BuiltInBitmapForms.MirrorOf(index);
        Assert.Equal(BuiltInBitmapForms.Of(twin)!.Voxels, mirrored);
        bool isSofaEnd = form.Shape is BlockShape.SofaLeft or BlockShape.SofaRight;
        Assert.Equal(isSofaEnd, twin != index);
    }

    [Fact]
    public void MirrorShape_SwapsTheSofaEnds_AndMirrorsTheYaw()
    {
        int left = ShapeCode.Pack(BlockShape.SofaLeft, 1, ShapeCode.UpPlusY);
        Assert.True(TemplateTransform.CanMirrorShape(left));
        int mirrored = TemplateTransform.MirrorShape(left);
        Assert.Equal((int)BlockShape.SofaRight, ShapeCode.ShapeOf(mirrored));
        Assert.Equal(3, ShapeCode.OrientationOf(mirrored));
        Assert.Equal(left, TemplateTransform.MirrorShape(mirrored));

        int armchair = ShapeCode.Pack(BlockShape.Armchair, 0, ShapeCode.UpPlusY);
        Assert.Equal(armchair, TemplateTransform.MirrorShape(armchair));

        // A corner ramp (#4762) points at a corner: mirrored, (+X,+Z) becomes (−X,+Z), one quarter turn further.
        foreach (var corner in new[] { BlockShape.CornerRamp, BlockShape.InnerCornerRamp })
        {
            for (int yaw = 0; yaw < 4; yaw++)
            {
                int d = ShapeCode.Pack(corner, yaw, ShapeCode.UpPlusY);
                int m = TemplateTransform.MirrorShape(d);
                var (x, _, z) = BlockShapeFacts.Turn(d, 1, 0, 1);
                Assert.Equal((-x, 0, z), BlockShapeFacts.Turn(m, 1, 0, 1));
                Assert.Equal((int)corner, ShapeCode.ShapeOf(m));
                Assert.Equal(d, TemplateTransform.MirrorShape(m));
            }
        }

        // Tipped onto a wall, a form that points along its yaw has no simple mirror, as for the chair.
        Assert.False(TemplateTransform.CanMirrorShape(ShapeCode.Pack(BlockShape.Shelf, 0, 2)));
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void Descriptor_RoundTrips_ThoughItIsNegative(int index)
    {
        for (int yaw = 0; yaw < 4; yaw++)
        {
            int descriptor = ShapeCode.Pack(index, yaw, ShapeCode.UpPlusY);
            Assert.True(descriptor < 0, "a form of 128 or more sets the top bits");
            Assert.Equal(index, ShapeCode.ShapeOf(descriptor));
            Assert.Equal(yaw, ShapeCode.OrientationOf(descriptor));
            Assert.Equal(ShapeCode.UpPlusY, ShapeCode.UpFaceOf(descriptor));
        }
    }

    [Fact]
    public void TurnShape_TurnsTheYaw_AndKeepsDesignAndCell()
    {
        int descriptor = ShapeCode.WithCell(ShapeCode.WithDesign(ShapeCode.Pack(BlockShape.Armchair, 0, ShapeCode.UpPlusY), 1234), 3);
        int turned = TemplateTransform.TurnShape(descriptor);
        Assert.Equal((int)BlockShape.Armchair, ShapeCode.ShapeOf(turned));
        Assert.Equal(1, ShapeCode.OrientationOf(turned));
        Assert.Equal(1234, ShapeCode.DesignOf(turned));
        Assert.Equal(3, ShapeCode.CellOf(turned));

        int fourTimes = descriptor;
        for (int i = 0; i < 4; i++)
        {
            fourTimes = TemplateTransform.TurnShape(fourTimes);
        }

        Assert.Equal(descriptor, fourTimes);
    }

    [Theory]
    [InlineData(ShapeCode.FirstReservedBuiltIn)]
    [InlineData(200)]
    [InlineData(238)]
    [InlineData((int)BlockShape.CornerRamp)] // defined, but smooth: no bitmap
    [InlineData((int)BlockShape.InnerCornerRamp)]
    public void AReserveIndexWithoutABitmap_IsNoBitmapForm(int index)
    {
        Assert.False(BuiltInBitmapForms.IsDefined(index));
        Assert.False(BuiltInBitmapForms.TryGetVoxels(index, out string voxels));
        Assert.Equal(string.Empty, voxels);
        Assert.False(ShapeCode.IsBitmapForm(index));
        Assert.False(FurnitureShapes.IsSeat(index));
        Assert.Equal(index, BuiltInBitmapForms.MirrorOf(index));
    }
}

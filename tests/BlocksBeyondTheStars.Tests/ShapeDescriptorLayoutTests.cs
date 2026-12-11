// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The bit layout of the shape descriptor after #4334: the form index widened from 6 to 8 bits — its two high bits
/// in 30..31, the cell of a multi-block form shrunk to 27..29 — without moving any other field, so every descriptor
/// written before reads exactly as it did.
/// </summary>
public sealed class ShapeDescriptorLayoutTests
{
    [Fact]
    public void EveryField_RoundTrips_OverAllFormsYawsUpFacesCellsAndDesigns()
    {
        for (int form = 0; form <= ShapeCode.MaxShapeIndex; form++)
        {
            for (int yaw = 0; yaw < 4; yaw++)
            {
                for (int up = 0; up < 6; up++)
                {
                    int packed = ShapeCode.Pack(form, yaw, up);
                    for (int cell = 0; cell <= ShapeCode.MaxCellIndex; cell++)
                    {
                        foreach (int design in new[] { 0, ShapeCode.MaxDesignId })
                        {
                            int d = ShapeCode.WithCell(ShapeCode.WithDesign(packed, design), cell);
                            if (form != ShapeCode.ShapeOf(d) || yaw != ShapeCode.OrientationOf(d) || up != ShapeCode.UpFaceOf(d)
                                || design != ShapeCode.DesignOf(d) || cell != ShapeCode.CellOf(d))
                            {
                                Assert.Fail($"form {form} yaw {yaw} up {up} cell {cell} design {design} read back as " +
                                            $"form {ShapeCode.ShapeOf(d)} yaw {ShapeCode.OrientationOf(d)} up {ShapeCode.UpFaceOf(d)} " +
                                            $"cell {ShapeCode.CellOf(d)} design {ShapeCode.DesignOf(d)}");
                            }

                            // Stripping the cell and the paint gives back the bare form + orientation.
                            Assert.Equal(packed, ShapeCode.WithoutDesign(ShapeCode.WithoutCell(d)));
                        }
                    }
                }
            }
        }
    }

    /// <summary>Descriptors exactly as the 6-bit code wrote them (literal values, not built with today's Pack): bits
    /// 30..31 were never set, so each reads the same form, yaw, up-face, design and cell as before.</summary>
    [Theory]
    [InlineData(0x0, 0, 0, 0, 0, 0)]                // a plain cube
    [InlineData(0x117, 5, 3, 1, 0, 0)]              // a ramp, yaw 3, upside down
    [InlineData(0xFE, 63, 2, 0, 0, 0)]              // the bench, yaw 2 — the old top of the field
    [InlineData(0x126, 9, 2, 1, 0, 0)]              // a closed trapdoor (panel under the ceiling)
    [InlineData(0x328, 10, 0, 3, 0, 0)]             // a torch on a wall (the light-mount post)
    [InlineData(0x15000, 0, 0, 0, 42, 0)]           // a painted cube
    [InlineData(0x1826904C, 19, 0, 0, 1234, 3)]     // the first player form, painted, cell 3
    [InlineData(0x3FFFFCF1, 60, 1, 4, 0xFFFF, 7)]   // the last old player form, every other field at its maximum
    public void OldDescriptors_ReadExactlyAsBefore(int descriptor, int form, int yaw, int up, int design, int cell)
    {
        Assert.Equal(form, ShapeCode.ShapeOf(descriptor));
        Assert.Equal(yaw, ShapeCode.OrientationOf(descriptor));
        Assert.Equal(up, ShapeCode.UpFaceOf(descriptor));
        Assert.Equal(design, ShapeCode.DesignOf(descriptor));
        Assert.Equal(cell, ShapeCode.CellOf(descriptor));
        Assert.True(descriptor >= 0); // the sign bit was never set before #4334
    }

    [Fact]
    public void ACellFieldOfThreeBits_HoldsEveryCellAMultiBlockFormCanHave()
        => Assert.True(CustomShape.MaxCells - 1 <= ShapeCode.MaxCellIndex,
            $"a form may have {CustomShape.MaxCells} cells, the descriptor holds cells 0..{ShapeCode.MaxCellIndex}");

    [Fact]
    public void AFormOfSixtyFourOrMore_UsesTheTopBits_AndMayMakeTheDescriptorNegative()
    {
        Assert.Equal(0, ShapeCode.Pack(63, 0, 0) >> 30);                     // the old range never reaches the top bits
        Assert.Equal(1 << 30, ShapeCode.Pack(64, 0, 0));                    // form 64 = high bits 01, low bits 0
        Assert.True(ShapeCode.Pack(128, 0, 0) < 0);                         // form 128 sets bit 31
        Assert.True(ShapeCode.Pack(ShapeCode.LastHighCustom, 0, 0) < 0);   // so does the last player form (149)
        Assert.False(ShapeCode.IsCube(ShapeCode.Pack(ShapeCode.FirstHighCustom, 0, 0)));
        Assert.Equal(255, ShapeCode.ShapeOf(-1));                           // every bit set still reads a form in range
    }

    [Fact]
    public void WithShape_ReplacesOnlyTheForm()
    {
        int d = ShapeCode.WithCell(ShapeCode.WithDesign(ShapeCode.Pack(ShapeCode.LastHighCustom, 2, 5), 0xABCD), 6);

        foreach (int form in new[] { 0, 19, 63, 64, 149, 255 })
        {
            int changed = ShapeCode.WithShape(d, form);
            Assert.Equal(form, ShapeCode.ShapeOf(changed));
            Assert.Equal(2, ShapeCode.OrientationOf(changed));
            Assert.Equal(5, ShapeCode.UpFaceOf(changed));
            Assert.Equal(0xABCD, ShapeCode.DesignOf(changed));
            Assert.Equal(6, ShapeCode.CellOf(changed));
        }
    }

    [Fact]
    public void TheBedPartner_AndTheSeatFacing_ReadTheFormThroughAllItsBits()
    {
        // A player form whose LOW six bits equal a bed half (64 + 62 = 126) is no bed half: anything that masked the
        // form with 0x3F would see one.
        int lookalike = ShapeCode.Pack(64 + (int)BlockShape.BedHead, 1, 0);
        Assert.False(FurnitureShapes.TryBedPartnerOffset(lookalike, out _, out _));
        Assert.Equal(0, FurnitureShapes.BedPartnerDescriptor(lookalike));
        Assert.False(FurnitureShapes.TrySeatFacingYawDegrees(ShapeCode.Pack(64 + (int)BlockShape.Chair, 0, 0), out _));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #2438: the client's fall guard asks whether the cell at chest or eye height can really enclose the player. A carpet,
/// a plate or a slab laid into the feet cell must not count — that is what teleported Justus "to my last position" every
/// time he placed one — while a plain cube or a full-height form still does.
/// </summary>
public sealed class BlockShapeFactsTests
{
    [Theory]
    [InlineData(BlockShape.Cube, true)]
    [InlineData(BlockShape.Pyramid, true)]
    [InlineData(BlockShape.Dome, true)]
    [InlineData(BlockShape.Sphere, true)]
    [InlineData(BlockShape.Ramp, true)]
    [InlineData(BlockShape.Stairs, true)]
    [InlineData(BlockShape.Cone, true)]
    [InlineData(BlockShape.Cylinder, true)]
    [InlineData(BlockShape.Slab, false)]
    [InlineData(BlockShape.Panel, false)]
    [InlineData(BlockShape.Sheet, false)]
    [InlineData(BlockShape.LowRamp, false)]
    [InlineData(BlockShape.QuarterCube, false)]
    [InlineData(BlockShape.Post, false)]
    [InlineData(BlockShape.Beam, false)]
    [InlineData(BlockShape.Table, false)]
    [InlineData(BlockShape.Chair, false)]
    [InlineData(BlockShape.Fence, false)]
    [InlineData(BlockShape.Pot, false)]
    [InlineData(BlockShape.Bench, false)]
    [InlineData(BlockShape.BedHead, false)]
    [InlineData(BlockShape.BedFoot, false)]
    [InlineData(BlockShape.Armchair, false)] // #4336: of the bitmap furniture only the counter fills its cell
    [InlineData(BlockShape.SofaLeft, false)]
    [InlineData(BlockShape.SofaRight, false)]
    [InlineData(BlockShape.Stool, false)]
    [InlineData(BlockShape.Shelf, false)]
    [InlineData(BlockShape.Bookcase, false)]
    [InlineData(BlockShape.Counter, true)]
    [InlineData(BlockShape.Trough, false)]
    [InlineData(BlockShape.WindowFrame, false)]
    [InlineData(BlockShape.CornerRamp, true)] // #4762: like the ramp they join
    [InlineData(BlockShape.InnerCornerRamp, true)]
    [InlineData(BlockShape.HullVent, false)] // #4765: the ship parts stand free in their cell
    [InlineData(BlockShape.GunBarrel, false)]
    [InlineData(BlockShape.GunMuzzle, false)]
    [InlineData(BlockShape.Antenna, false)]
    [InlineData(BlockShape.PipeRun, false)]
    [InlineData(BlockShape.RunningLight, false)]
    public void CanEnclosePlayer_OnlyForFormsThatFillTheCell(BlockShape shape, bool encloses)
        => Assert.Equal(encloses, BlockShapeFacts.CanEnclosePlayer((int)shape));

    [Fact]
    public void APlayerDesignedForm_CountsAsEnclosing_TheGuardCannotKnowItsCells()
    {
        int custom = ShapeCode.FirstCustom;
        Assert.True(ShapeCode.IsCustomShape(custom));
        Assert.True(BlockShapeFacts.CanEnclosePlayer(custom));
    }

    /// <summary>#4762: a direction of the form's frame turned like the rest of the code says: +Z along the yaw, +Y to the
    /// up-face, and every orientation a rotation (the three axes stay a right-handed set).</summary>
    [Fact]
    public void Turn_FollowsTheYaw_AndTheUpFace()
    {
        for (int up = 0; up < 6; up++)
        {
            for (int yaw = 0; yaw < 4; yaw++)
            {
                int d = ShapeCode.Pack(BlockShape.Ramp, yaw, up);
                var x = BlockShapeFacts.Turn(d, 1, 0, 0);
                var y = BlockShapeFacts.Turn(d, 0, 1, 0);
                var z = BlockShapeFacts.Turn(d, 0, 0, 1);
                Assert.Equal(ShapeCode.FaceDirection(up), y);
                Assert.Equal(z, (x.Y * y.Z - x.Z * y.Y, x.Z * y.X - x.X * y.Z, x.X * y.Y - x.Y * y.X));
                if (up == ShapeCode.UpPlusY)
                {
                    Assert.Equal(ShapeCode.YawDirection(yaw), (z.X, z.Z));
                }
            }
        }
    }

    [Theory]
    [InlineData(BlockShape.Ramp, 2)] // the side it stands on and its high wall
    [InlineData(BlockShape.LowRamp, 1)]
    [InlineData(BlockShape.CornerRamp, 1)]
    [InlineData(BlockShape.InnerCornerRamp, 3)]
    [InlineData(BlockShape.Cube, 0)] // the rule is about slopes only
    [InlineData(BlockShape.Stairs, 0)]
    [InlineData(BlockShape.Slab, 0)]
    [InlineData(BlockShape.HullVent, 0)]
    public void SlopeFillsSide_CountsTheFullSides_InEveryOrientation(BlockShape shape, int sides)
    {
        for (int up = 0; up < 6; up++)
        {
            for (int yaw = 0; yaw < 4; yaw++)
            {
                int d = ShapeCode.Pack(shape, yaw, up);
                int count = 0;
                for (int face = 0; face < 6; face++)
                {
                    var (x, y, z) = ShapeCode.FaceDirection(face);
                    count += BlockShapeFacts.SlopeFillsSide(d, x, y, z) ? 1 : 0;
                }

                Assert.Equal(sides, count);
                if (sides > 0)
                {
                    var (dx, dy, dz) = ShapeCode.FaceDirection(up);
                    Assert.True(BlockShapeFacts.SlopeFillsSide(d, -dx, -dy, -dz)); // the side it stands on
                }
            }
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>The struts and the ramp of a parked ship (#4796): what the message's numbers become, and how it moves.</summary>
public sealed class LandingGearPlanTests
{
    private const float Descend = 3.3f;

    private static int[] Cells(params (int X, int Y, int Z, int Yaw)[] cells)
        => cells.SelectMany(c => new[] { c.X, c.Y, c.Z, (int)BlockShape.Ramp, c.Yaw }).ToArray();

    [Fact]
    public void AnEmptyGear_IsEmpty()
    {
        Assert.True(LandingGearPlan.Read(Array.Empty<int>(), Array.Empty<int>(), false).IsEmpty);
        Assert.True(LandingGearPlan.Read(null, null, true).IsEmpty);
    }

    [Fact]
    public void AMessageCutShort_LeavesOutWhatIsNotWhole()
    {
        var plan = LandingGearPlan.Read(new[] { 1, 2, -1, 3, 9, 9 }, new[] { 4, -1, -1, 3 }, false);
        Assert.Single(plan.Struts);
        Assert.Empty(plan.Slopes);
        Assert.True(LandingGearPlan.Read(new[] { 1, 2, -1, 0 }, null, false).IsEmpty); // a leg without a length
    }

    [Fact]
    public void ALeg_HangsUnderTheHullInTheMiddleOfItsColumn()
    {
        var leg = Assert.Single(LandingGearPlan.Read(new[] { 2, 5, -1, 3 }, null, false).Struts);
        Assert.Equal((2.5f, 0f, 5.5f, 3), (leg.X, leg.Top, leg.Z, leg.Length));
    }

    [Fact]
    public void ARampThreeWide_IsOnePiece()
    {
        var cells = new List<(int, int, int, int)>();
        for (int step = 0; step < 4; step++)
        {
            for (int x = 3; x <= 5; x++)
            {
                cells.Add((x, -step, -1 - step, 0));
            }
        }

        var slope = Assert.Single(LandingGearPlan.Read(null, Cells(cells.ToArray()), false).Slopes);
        Assert.Equal((4.5f, 1f, 0f), (slope.X, slope.Y, slope.Z)); // at the hull's front wall, level with the hatch floor
        Assert.Equal((0, -1, 3, 4), (slope.OutX, slope.OutZ, slope.Width, slope.Steps));
        Assert.Equal(4f * MathF.Sqrt(2f), slope.Length, 4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ARamp_MeetsTheEdgesOfItsCells_WhicheverWayItGoes(int yaw)
    {
        var (hx, hz) = ShapeCode.YawDirection(yaw);
        var slope = Assert.Single(LandingGearPlan.Read(null, Cells((10, 4, 20, yaw), (10 - hx, 3, 20 - hz, yaw)), false).Slopes);
        Assert.Equal(2, slope.Steps);
        Assert.Equal((10.5f + hx * 0.5f, 5f, 20.5f + hz * 0.5f), (slope.X, slope.Y, slope.Z));
        Assert.Equal((-hx, -hz), (slope.OutX, slope.OutZ));

        // Two steps out and two down is the lower edge of the second cell.
        Assert.Equal(10.5f - hx * 1.5f, slope.X + slope.OutX * 2f, 4);
        Assert.Equal(20.5f - hz * 1.5f, slope.Z + slope.OutZ * 2f, 4);
    }

    [Fact]
    public void ColumnsOfUnequalLength_StaySeparatePieces()
    {
        var slopes = LandingGearPlan.Read(null, Cells((0, 0, -1, 0), (1, 0, -1, 0), (1, -1, -2, 0)), false).Slopes;
        Assert.Equal(new[] { 1, 2 }, slopes.Select(s => s.Steps).OrderBy(n => n));
        Assert.All(slopes, s => Assert.Equal(1, s.Width));
    }

    [Fact]
    public void ALadder_IsOneColumnThatFacesAwayFromTheHull()
    {
        var plan = LandingGearPlan.Read(null, Cells((4, 0, -1, 0), (4, -1, -1, 0), (4, -2, -1, 0)), true);
        var ladder = Assert.Single(plan.Ladders);
        Assert.Empty(plan.Slopes);
        Assert.Equal((4.5f, 1f, -0.5f, 3), (ladder.X, ladder.Top, ladder.Z, ladder.Count));
        Assert.Equal((0, -1), (ladder.OutX, ladder.OutZ));
        Assert.True(plan.TryCell(4, -2, -1, out int yaw));
        Assert.Equal(0, yaw);
        Assert.False(plan.TryCell(4, -3, -1, out _));
    }

    [Fact]
    public void TheLegs_ComeOutInTheLastSecond_AndAreOutBeforeTheGround()
    {
        Assert.Equal(0f, LandingGearPose.LegsOut(0f, Descend));
        Assert.Equal(0f, LandingGearPose.LegsOut(Descend - 1f, Descend));
        Assert.Equal(1f, LandingGearPose.LegsOut(Descend - 0.2f + 0.001f, Descend));
        Assert.Equal(1f, LandingGearPose.LegsOut(Descend + 5f, Descend)); // a skipped film
    }

    [Fact]
    public void ALeg_NeverReachesPastItsFoot_AndEndsAtRest()
    {
        for (int length = 1; length <= 8; length++)
        {
            for (float share = 0f; share <= 1f; share += 0.05f)
            {
                for (float since = 0f; since <= 1f; since += 0.05f)
                {
                    var leg = LandingGearPose.Leg(length, share, LandingGearPose.Spring(since, false));
                    Assert.InRange(leg.Sole, -length, 0f);
                    Assert.InRange(leg.Ankle, leg.Sole, 0f);
                    Assert.InRange(leg.Sleeve, leg.Ankle, 0f);
                }
            }

            Assert.Equal(-length, LandingGearPose.Leg(length, 1f, 0f).Sole);
        }

        Assert.Equal(0f, LandingGearPose.Spring(LandingGearPose.SpringSeconds, false));
        Assert.Equal(LandingGearPose.SpringDepth, LandingGearPose.Spring(LandingGearPose.SpringSeconds / 2f, false), 4);
    }

    [Fact]
    public void WithoutCameraMovement_TheLegsDoNotGive()
        => Assert.Equal(0f, LandingGearPose.Spring(LandingGearPose.SpringSeconds / 2f, true));

    [Fact]
    public void TheRamp_WaitsForTheLegs_AndNeverGoesUnderTheGround()
    {
        Assert.Equal(0f, LandingGearPose.RampOut(LandingGearPose.SpringSeconds));
        Assert.Equal(1f, LandingGearPose.RampOut(LandingGearPose.SettleSeconds + 0.001f));
        float last = 0f;
        for (float share = 0f; share <= 1f; share += 0.02f)
        {
            float down = LandingGearPose.RampReach(share) * MathF.Sin(LandingGearPose.RampTilt(share) * MathF.PI / 180f);
            Assert.InRange(down, last, MathF.Sin(MathF.PI / 4f) + 0.0001f);
            last = down;
        }

        Assert.Equal(1f, LandingGearPose.RampReach(1f));
        Assert.Equal(LandingGearPose.RampDegrees, LandingGearPose.RampTilt(1f));
    }

    /// <summary>Every corner of the plate and its rails, and both rods, at every length and in every moment.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(8)]
    public void NoPartOfARamp_LiesUnderTheGround(int steps)
    {
        const float rod = 0.05f;
        float length = steps * MathF.Sqrt(2f), under = LandingGearPose.RampEnd(length, LandingGearPose.PlateThickness);
        Assert.InRange(under, length - 0.2f, length - 0.1f);
        for (float share = 0f; share <= 1f; share = share is < 1f and > 0.99f ? 1f : share + 0.01f)
        {
            float reach = LandingGearPose.RampReach(share), tilt = LandingGearPose.RampTilt(share) * MathF.PI / 180f;
            Assert.InRange(Height(0f, length * reach), -steps - 0.0001f, 0.0001f);
            Assert.InRange(Height(-LandingGearPose.PlateThickness, under * reach), -steps - 0.0001f, 0f);
            float hold = Height(-LandingGearPose.PlateThickness, LandingGearPose.RodHold(length) * reach);
            Assert.True(Math.Min(hold, -LandingGearPose.RodTop) - rod > -steps, $"a rod at {hold}");

            float Height(float above, float along) => above * MathF.Cos(tilt) - along * MathF.Sin(tilt);
        }

        Assert.Equal(-steps, (-LandingGearPose.PlateThickness - under) * MathF.Sin(MathF.PI / 4f), 4); // it ends right on the ground
    }

    [Fact]
    public void ALeavingShip_DrawsEverythingInWithinASecond()
    {
        Assert.Equal((1f, 1f), (LandingGearPose.LegsLeft(0f), LandingGearPose.RampLeft(0f)));
        Assert.Equal((0f, 0f), (LandingGearPose.LegsLeft(LandingGearPose.DrawInSeconds), LandingGearPose.RampLeft(LandingGearPose.DrawInSeconds)));
        Assert.True(LandingGearPose.RampLeft(0.6f) < LandingGearPose.LegsLeft(0.6f));
    }
}

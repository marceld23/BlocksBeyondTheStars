// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4919: the figure under the rocket hang glider (<see cref="RocketWingPose"/>) and its first-person view.</summary>
[Trait("Suite", "ClientCore")]
public sealed class RocketWingPoseTests
{
    private static Quaternion Pitch(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * MathF.PI / 180f);

    /// <summary>Where the arm's hand really is, from its shoulder, with the figure's own arm lengths.</summary>
    private static Vector3 HandOf(ClimbFigurePose.Arm arm)
        => Vector3.Transform(
            new Vector3(0f, -ClimbFigurePose.UpperArm, 0f) + Vector3.Transform(new Vector3(0f, -ClimbFigurePose.LowerArm, 0f), Pitch(arm.Elbow)),
            arm.Shoulder);

    [Fact]
    public void BothHands_HoldTheBar_HoweverFarTheBodyLies()
    {
        for (float tilt = 0f; tilt <= RocketWingPose.FullTilt; tilt += 3f)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var grip = RocketWingPose.GripFromShoulder(side, tilt);
                var arm = RocketWingPose.Arm(side, tilt);
                Assert.True((HandOf(arm) - grip).Length() < 0.01f, $"{tilt} degrees: hand {HandOf(arm)}, bar {grip}");
                Assert.True(arm.Elbow is < -5f and > -130f, $"{tilt} degrees: elbow {arm.Elbow}");
                Assert.True(grip.Z > (tilt < RocketWingPose.RestTilt ? 0.25f : 0.30f), $"{tilt} degrees: the bar is {grip.Z:0.00} m before the shoulder"); // less only while the wing still unfolds
            }
        }
    }

    [Fact]
    public void TheBody_IsNearlyUprightOnTheSpot_AndLiesFlatFromEight()
    {
        Assert.Equal(RocketWingPose.RestTilt, RocketWingPose.Tilt(0f));
        Assert.Equal(RocketWingPose.RestTilt, RocketWingPose.Tilt(-3f)); // blown backwards
        Assert.Equal(RocketWingPose.FullTilt, RocketWingPose.Tilt(8f), 3);
        Assert.Equal(RocketWingPose.FullTilt, RocketWingPose.Tilt(10f), 3);
        for (float v = 0f; v < 8f; v += 0.5f)
        {
            Assert.True(RocketWingPose.Tilt(v + 0.5f) > RocketWingPose.Tilt(v));
        }

        Assert.Equal(0f, RocketWingPose.HeadLift(RocketWingPose.RestTilt));
        Assert.InRange(RocketWingPose.HeadLift(RocketWingPose.FullTilt) + RocketWingPose.FullTilt, 15f, 35f); // the eyes stay ahead
    }

    [Fact]
    public void TheSail_StaysLevel_OverTheHeadAndOverTheBack()
    {
        foreach (float tilt in new[] { 0f, RocketWingPose.RestTilt, 45f, RocketWingPose.FullTilt })
        {
            var level = new Vector3(0.3f, RocketWingPose.SailLift, 0.2f);
            var inWorld = Vector3.Transform(RocketWingPose.InFigure(level, tilt) - RocketWingPose.Root, Pitch(tilt));
            Assert.True((inWorld - level).Length() < 1e-4f);
        }

        var middle = new Vector3(0f, RocketWingPose.SailLift, 0f);
        Assert.True(RocketWingPose.InFigure(middle, RocketWingPose.RestTilt).Y > 2.3f);
        Assert.True(RocketWingPose.InFigure(middle, RocketWingPose.FullTilt).Z < -1f);
    }

    [Fact]
    public void InFirstPerson_TheEdgeIsAtTheTop_AndTheBarInTheLowerThird()
    {
        float half = MathF.Tan(30f * MathF.PI / 180f); // half the picture's height at the reference field of view
        Assert.InRange(RocketWingPose.ViewEdge.Y / RocketWingPose.ViewEdge.Z / half, 0.8f, 0.95f);
        Assert.InRange(RocketWingPose.ViewBar.Y / RocketWingPose.ViewBar.Z / half, -0.7f, -0.34f);
        Assert.True(RocketWingPose.ViewGripX < 0f); // the left hand; the held item stays on the right
    }
}

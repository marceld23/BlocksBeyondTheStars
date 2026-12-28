// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4739: the long escort cruiser in a pilot's sights. A nose on its bow takes the shot although the ship's middle lies far off
/// the nose; a nose on a drone beside or above it locks the drone; the bracket frame is as wide as the ship looks.
/// The pilot sits at the origin and looks along +Z when nothing else is said.
/// </summary>
public sealed class EscortCruiserSightTests
{
    private static readonly Vector3f Half = EscortCruiserAim.HalfSize(TestContent.Shared.GetGiantShip(CruiserWreckRules.TemplateKey)!);
    private static readonly Vector3f Right = new(1f, 0f, 0f), Up = new(0f, 1f, 0f), Ahead = new(0f, 0f, 1f);
    private const float DroneRadius = 2.5f;

    [Fact]
    public void ANoseOnTheBow_TakesTheShot_FromADroneBehindIt()
    {
        // Side-on, its middle 30 units away and 33° to the left; the nose is on the bow. A drone hangs dead ahead, 50 units out.
        const float range = 60f, off = 33f;
        var centre = Dir(-off, 0f, 30f);
        Assert.True(EscortCruiserAim.NoseMeetsHull(Vector3f.Zero, Ahead, centre, Right, Half, 0f, out float hullAt));
        float align = (float)Math.Cos(off * Math.PI / 180.0);
        float drone = EscortCruiserSight.FireScore(1f, 50f, range, onHull: false, 0f);
        Assert.True(EscortCruiserSight.FireScore(align, 30f, range, onHull: true, hullAt) > drone);
        Assert.True(EscortCruiserSight.FireScore(align, 30f, range, onHull: false, 0f) < drone, "by its middle alone the drone would win");

        // Beside the hull its middle may lie across or behind the nose: the shot at the visible hull still counts.
        Assert.True(EscortCruiserSight.FireScore(-0.2f, 15f, range, onHull: true, 8f) > 0.9f);
        // A drone in front of the hull is nearer and wins.
        Assert.True(EscortCruiserSight.FireScore(1f, 12f, range, onHull: false, 0f) > EscortCruiserSight.FireScore(align, 30f, range, onHull: true, hullAt));
        Assert.Equal(1f - (0.5f * 0.25f), EscortCruiserSight.FireScore(1f, 30f, range, onHull: false, 0f), 4); // everybody else as before
    }

    [Theory]
    [InlineData(16f)]
    [InlineData(30f)]
    [InlineData(45f)]
    public void ANoseOnADrone_LocksTheDrone_BesideABowOnCruiser_AndAboveASideOnOne(float droneAt)
    {
        Assert.True(SpaceTargeting.AheadScore(0f, 0f, droneAt, 0f, 0f, 1f, DroneRadius, 12f, out float drone));

        var beside = Dir(15f, 0f, EscortCruiserRules.StandOff);
        bool seen = EscortCruiserSight.AheadScore(beside, Normal(beside, -1f), Half, Ahead, 12f, out float bowOn);
        Assert.True(!seen || drone < bowOn, $"bow-on: drone {drone:0.0}, cruiser {bowOn:0.0}");

        var below = Dir(0f, -20f, EscortCruiserRules.StandOff);
        seen = EscortCruiserSight.AheadScore(below, Right, Half, Ahead, 12f, out float sideOn);
        Assert.True(!seen || drone < sideOn, $"side-on: drone {drone:0.0}, cruiser {sideOn:0.0}");
    }

    [Fact]
    public void ANoseOnTheCruiser_FindsIt_FromBowToStern()
    {
        for (float z = -21f; z <= 21f; z += 3f)
        {
            var centre = new Vector3f(-z, 0f, EscortCruiserRules.StandOff); // side-on: the nose meets the hull z units before its middle
            Assert.True(EscortCruiserSight.AheadScore(centre, Right, Half, Ahead, 4f, out float score), $"{z}");
            Assert.True(score < 0f, $"{z}: the hull itself covers the nose, {score:0.0}");
        }

        Assert.False(EscortCruiserSight.AheadScore(new Vector3f(-45f, 0f, 48f), Right, Half, Ahead, 12f, out _)); // well past its bow
        Assert.False(EscortCruiserSight.AheadScore(new Vector3f(0f, 0f, -48f), Ahead, Half, Ahead, 12f, out _));  // behind the pilot
    }

    [Fact]
    public void TheFrame_IsAsWideAsTheShipLooks()
    {
        float most = EscortCruiserLook.TargetRadius(Half) * 1.25f;
        float distance = EscortCruiserRules.StandOff;

        // Bow first: the camera ahead of the bow, looking back along the ship. The bow's end is nearer, so it looks bigger.
        float bowOn = EscortCruiserSight.FrameRadius(new Vector3f(0f, 0f, distance), new Vector3f(-1f, 0f, 0f), Up, Half, most);
        Assert.Equal(Half.X * distance / (distance - Half.Z), bowOn, 2);
        Assert.InRange(bowOn, 13f, 16f);

        // From the side it holds the whole length.
        float sideOn = EscortCruiserSight.FrameRadius(new Vector3f(-distance, 0f, 0f), new Vector3f(0f, 0f, -1f), Up, Half, most);
        Assert.InRange(sideOn, Half.Z, Half.Z * 1.25f);

        // Beside the hull, or with it behind the camera: never more than the most.
        Assert.Equal(most, EscortCruiserSight.FrameRadius(new Vector3f(-9f, 0f, 0f), new Vector3f(1f, 0f, 0f), Up, Half, most));
        Assert.Equal(most, EscortCruiserSight.FrameRadius(new Vector3f(0f, 0f, distance), Right, Up, Half, most));
    }

    /// <summary>A way of <paramref name="distance"/> units, turned to the right and up from straight ahead.</summary>
    private static Vector3f Dir(float rightDeg, float upDeg, float distance)
    {
        double r = rightDeg * Math.PI / 180.0, u = upDeg * Math.PI / 180.0;
        return new Vector3f((float)(Math.Sin(r) * Math.Cos(u)) * distance, (float)Math.Sin(u) * distance, (float)(Math.Cos(r) * Math.Cos(u)) * distance);
    }

    private static Vector3f Normal(Vector3f v, float sign)
    {
        float k = sign / (float)Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));
        return new Vector3f(v.X * k, v.Y * k, v.Z * k);
    }
}

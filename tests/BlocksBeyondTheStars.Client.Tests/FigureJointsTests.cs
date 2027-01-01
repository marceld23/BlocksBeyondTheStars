// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.People;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4775: elbows and knees that read as joints. The boxes of a limb run past the joint into each other, so a bend shows a corner and not a
/// notch. Calculated in the plane the joint bends in: the corner a solid limb would have on the outside of the bend, against the boxes
/// that are drawn.
/// </summary>
public sealed class FigureJointsTests
{
    private const float Deg = MathF.PI / 180f;

    /// <summary>The thigh and the shin round the knee, the bend going back (+); the upper arm, the band and the forearm round the elbow.</summary>
    private static readonly AvatarBox ThighAtKnee = AvatarArmourFit.UpperLeg.From(0f, -AvatarArmourFit.KneeDrop);
    private static readonly AvatarBox ArmAtElbow = AvatarArmourFit.UpperArm.From(0f, -AvatarArmourFit.ElbowDrop);

    [Theory]
    [InlineData(18f, 0.001f)] // standing
    [InlineData(45f, 0.001f)]
    [InlineData(70f, 0.001f)] // the deepest bend of a walk
    [InlineData(80f, 0.015f)] // on a chair, in the open cockpit
    public void ABentKnee_KeepsItsCorner(float bend, float most)
        => Assert.InRange(MissingCorner(ThighAtKnee, new[] { AvatarArmourFit.LowerLeg }, bend, front: true), 0f, most);

    [Theory]
    [InlineData(13f, 0.001f)] // hanging
    [InlineData(48f, 0.001f)] // carrying
    [InlineData(75f, 0.001f)]
    [InlineData(90f, 0.011f)] // reaching
    public void ABentElbow_KeepsItsCorner(float bend, float most)
        => Assert.InRange(MissingCorner(ArmAtElbow, new[] { AvatarArmourFit.LowerArm, AvatarArmourFit.ElbowJoint }, -bend, front: false), 0f, most);

    [Fact]
    public void TheLimbs_AreAsLongAsTheyWere_AndTheirEndsStayInsideEachOther()
    {
        // The hand, the foot, the pivots and every height stay: only the ends at the joints grew.
        Assert.Equal(-0.42f, AvatarArmourFit.LowerArm.Bottom, 4);
        Assert.Equal(-0.42f, AvatarArmourFit.LowerLeg.Bottom, 4);
        Assert.Equal(0f, AvatarArmourFit.UpperArm.Top, 4);
        Assert.Equal(0f, AvatarArmourFit.UpperLeg.Top, 4);
        Assert.Equal((-0.42f, -0.46f, 1.5f, 0.92f), (AvatarArmourFit.ElbowDrop, AvatarArmourFit.KneeDrop, AvatarArmourFit.ShoulderY, AvatarArmourFit.HipY));

        // Straight, the shin's upper end is inside the thigh and the forearm's inside the band.
        Assert.True(Within(AvatarArmourFit.LowerLeg.Width, ThighAtKnee.Width) && AvatarArmourFit.LowerLeg.Top < ThighAtKnee.Top);
        Assert.True(Within(AvatarArmourFit.LowerArm.Width, AvatarArmourFit.ElbowJoint.Width) && AvatarArmourFit.LowerArm.Top < AvatarArmourFit.ElbowJoint.Top);
        Assert.True(Within(ArmAtElbow.Width, AvatarArmourFit.ElbowJoint.Width), "the band lies over the sleeve");
    }

    [Fact]
    public void NothingSticksOutOfABentLimb()
    {
        // The upper ends swing out on the inside of the bend: never far enough to read as a spur.
        for (int bend = 0; bend <= 90; bend += 5)
        {
            Assert.InRange(Spur(ThighAtKnee, AvatarArmourFit.LowerLeg, bend), 0f, 0.0215f);
            Assert.InRange(Spur(ArmAtElbow, AvatarArmourFit.LowerArm, bend), 0f, 0.0215f);
        }
    }

    [Fact]
    public void TheShoulderCap_IsTheArmsOwn_AndStaysUnderTheHeightOfThePads()
    {
        var cap = AvatarArmourFit.ShoulderCap.From(AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY);
        Assert.True(cap.Top <= AvatarArmourFit.Shoulder.Top + 0.0001f && cap.Top < AvatarArmourFit.Chest.Top, "the figure is no higher at the shoulders");
        Assert.True(cap.Right <= AvatarArmourFit.Shoulder.Right + 0.0001f, "and no wider: the box the torso was painted on ends there");
        Assert.True(cap.Left < AvatarArmourFit.Chest.Right - 0.04f, "it reaches into the chest, so no gap opens beside it");
        Assert.True(Within(AvatarArmourFit.UpperArm.Width, AvatarArmourFit.ShoulderCap.Width) && AvatarArmourFit.ShoulderCap.Bottom < 0f, "the sleeve goes into it");
        Assert.False(AvatarArmourFit.ShareAFace(cap, AvatarArmourFit.Chest));

        // Raised, stretched and hanging: the cap's top stays inside a box round the shoulder that a pack and a head leave free.
        for (int raised = -180; raised <= 40; raised += 10)
        {
            float arm = MathF.Max(raised, -AvatarArmourFit.ShoulderCapTurn);
            foreach (float y in new[] { AvatarArmourFit.ShoulderCap.Top, AvatarArmourFit.ShoulderCap.Bottom })
            {
                foreach (float z in new[] { AvatarArmourFit.ShoulderCap.Back, AvatarArmourFit.ShoulderCap.Front })
                {
                    var (up, ahead) = Turn(y, z, arm);
                    Assert.InRange(ahead, AvatarArmourFit.Chest.Back - 0.005f, AvatarArmourFit.Chest.Front + 0.005f);
                    Assert.True(AvatarArmourFit.ShoulderY + up < AvatarArmourFit.Chest.Top + 0.02f, $"{arm}: up to {up}");
                }
            }
        }
    }

    /// <summary>The upper end of a painted arm always showed beside the shoulder, from 1.50 down, and the torso's painting above it. A cap
    /// that reaches further out would lay dots of the torso over dots of the arm.</summary>
    [Fact]
    public void TheShoulderCap_HidesNoDotOfTheArmsOuterSide()
    {
        var cap = AvatarArmourFit.ShoulderCap.From(AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY);
        var arm = AvatarArmourFit.UpperArm.From(AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY);
        Assert.True(cap.Bottom < arm.Top, "they overlap in height");
        Assert.True(arm.Right > cap.Right + AvatarArmourFit.Clearance, $"the sleeve is outside: {arm.Right} and {cap.Right}");
        Assert.True(cap.Left < arm.Left - AvatarArmourFit.Clearance, "on the inner side the cap closes the way to the chest");

        // In front and behind it is the other way round, as it was with the blocks: the torso's painting goes on over the arm.
        Assert.True(cap.Front > arm.Front && cap.Back < arm.Back && AvatarArmourFit.Shoulder.Front > arm.Front);
    }

    /// <summary>An arm straight up leaves the cap level. Turned over with the arm it would hang 14 cm down beside the chest.</summary>
    [Fact]
    public void ARaisedArm_LeavesNoStumpBesideTheChest()
    {
        float lowest = 0f;
        foreach (float z in new[] { AvatarArmourFit.ShoulderCap.Back, AvatarArmourFit.ShoulderCap.Front })
        {
            lowest = MathF.Min(lowest, Turn(AvatarArmourFit.ShoulderCap.Top, z, -AvatarArmourFit.ShoulderCapTurn).Y);
        }

        Assert.InRange(lowest, -0.09f, 0f);
        Assert.Contains("PlaceClimbArms(); // on a wall the hands have their place on it, and the arms follow (PlayerAvatar.Climb.cs)\n            PlaceWingArms(); // #4919: … and under the open sail on its bar (PlayerAvatar.Wing.cs)\n            PlaceRifle(dt); // #4920: a rifle has both arms (PlayerAvatar.Rifle.cs)\n            PlaceFloat(dt); // #4928: stones hang beside the figure (PlayerAvatar.Float.cs)\n            PlaceShoulderCaps();", Script("PlayerAvatar.cs"));
    }

    [Fact]
    public void TheNeck_ReachesFromTheChestIntoTheHead()
    {
        Assert.True(AvatarArmourFit.Neck.Bottom < AvatarArmourFit.Chest.Top && AvatarArmourFit.Neck.Top > ChildFigure.HeadCentre - 0.1f);
        Assert.True(AvatarArmourFit.Neck.Top < ChildFigure.HeadCentre, "inside the head even when it tips");
    }

    [Fact]
    public void Standing_TheFeetStayWhereTheyAre()
    {
        // The knee goes forward and the foot comes back under the hip; the sole lifts a centimetre, it is four in the ground.
        float hip = RestPose.Thigh * Deg, shin = (RestPose.Thigh + RestPose.Knee) * Deg;
        float ahead = -(MathF.Sin(hip) * 0.46f) - (MathF.Sin(shin) * 0.41f);
        float lift = 0.87f - (MathF.Cos(hip) * 0.46f) - (MathF.Cos(shin) * 0.41f);
        Assert.InRange(ahead, -0.02f, 0.02f);
        Assert.InRange(lift, 0f, 0.012f);
        Assert.True(RestPose.Share(1f, machine: true) < RestPose.Share(1f, machine: false));
        Assert.Equal(0f, RestPose.Share(0f, machine: false));
    }

    /// <summary>The figure is built from these boxes, and only one shoulder of the two is drawn.</summary>
    [Fact]
    public void TheFigure_ShowsTheCaps_OrTheBlocksUnderAChestPiece_AndKneeBlocksOnlyOnAMachine()
    {
        string clothes = Script("PlayerAvatar.Clothes.cs");
        Assert.Contains("ShowSuitParts(_shoulderBlocks, _visible && plates);", clothes);
        Assert.Contains("ShowSuitParts(_shoulderCaps, _visible && !plates);", clothes);
        Assert.Contains("ShowSuitParts(_kneeBlocks, _visible && _colours.Clothes.KneeBlocks);", clothes);
        string figure = Script("PlayerAvatar.cs");
        Assert.Contains("            ApplyJointsVisible(); // #4775", figure);
        Assert.Contains("AddCube(\"Neck\", transform, AvatarArmourFit.Neck, _suit ? _shell : _skin);", figure);
        Assert.Same(AvatarPaintMap.Of("ShoulderL"), AvatarPaintMap.Of("ShoulderCapL"));
        Assert.Same(AvatarPaintMap.Of("ShoulderR"), AvatarPaintMap.Of("ShoulderCapR"));
        Assert.DoesNotContain(AvatarPaintMap.Boxes, b => b.Name.StartsWith("ShoulderCap", StringComparison.Ordinal));
    }

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    private static bool Within(float inner, float outer) => inner < outer;

    /// <summary>How far the drawn boxes stay behind the corner of a limb that bends like a bent beam: the place where the outer face of the
    /// upper box and the outer face of the lower box meet. 0 = the corner is there.</summary>
    private static float MissingCorner(AvatarBox upper, AvatarBox[] turning, float bend, bool front)
    {
        float side = front ? 1f : -1f, half = upper.Depth * 0.5f, below = turning[0].Depth * 0.5f;
        var (dy, dz) = Turn(-1f, 0f, bend);      // along the lower limb
        var (ny, nz) = Turn(0f, side, bend);     // out of its outer face
        // upper face: z = side * half; lower face: p = n * below + d * t
        float t = ((side * half) - (nz * below)) / dz;
        var corner = ((ny * below) + (dy * t), side * half);

        float least = Distance(upper, corner.Item1, corner.Item2, 0f);
        foreach (var box in turning)
        {
            least = MathF.Min(least, Distance(box, corner.Item1, corner.Item2, bend));
        }

        return least;
    }

    /// <summary>How far the ends of the two boxes stand out of the other one and out of the limb on the inside of the bend.</summary>
    private static float Spur(AvatarBox upper, AvatarBox lower, float bend)
    {
        float most = 0f;
        foreach (float z in new[] { lower.Back, lower.Front })
        {
            // The upper end of the lower box may stand out of the upper box, in front or behind.
            var (y, ahead) = Turn(lower.Top, z, bend);
            if (y > upper.Bottom)
            {
                most = MathF.Max(most, MathF.Abs(ahead) - (upper.Depth * 0.5f));
            }
        }

        return MathF.Max(0f, most);
    }

    private static float Distance(AvatarBox box, float y, float z, float bend)
    {
        var (py, pz) = Turn(y, z, -bend);
        float dy = MathF.Max(0f, MathF.Max(box.Bottom - py, py - box.Top)), dz = MathF.Max(0f, MathF.Max(box.Back - pz, pz - box.Front));
        return MathF.Sqrt((dy * dy) + (dz * dz));
    }

    /// <summary>Unity's turn about x: a positive angle takes a hanging limb back.</summary>
    private static (float Y, float Z) Turn(float y, float z, float degrees)
    {
        float s = MathF.Sin(degrees * Deg), c = MathF.Cos(degrees * Deg);
        return ((c * y) - (s * z), (s * y) + (c * z));
    }
}

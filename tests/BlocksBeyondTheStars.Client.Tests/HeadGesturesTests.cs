// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4779: the head's gestures come on top of the look. A villager shakes its head at the player it looks at, on its feet and on a
/// chair; it looks up at a firework from a chair too; somebody ill in bed is awake.
/// </summary>
public sealed class HeadGesturesTests
{
    [Theory]
    [InlineData(0f)]
    [InlineData(35f)]
    [InlineData(-75f)]
    public void AShake_IsAsWide_WhileTheHeadLooksAtSomebody(float look)
    {
        float left = 0f, right = 0f;
        for (int i = 0; i <= 200; i++)
        {
            float yaw = HeadGestures.Yaw(0f, look, 1f, HeadGestures.Shake(i / 200f));
            left = MathF.Min(left, yaw - look);
            right = MathF.Max(right, yaw - look);
            Assert.InRange(yaw, -HeadGestures.YawLimit - 0.001f, HeadGestures.YawLimit + 0.001f);
        }

        Assert.True(right - left > 40f, $"the head swings {right - left:0} degrees from side to side");
        Assert.InRange(HeadGestures.Yaw(0f, look, 1f, HeadGestures.Shake(0f)), look - 0.01f, look + 0.01f);
        Assert.InRange(HeadGestures.Yaw(0f, look, 1f, HeadGestures.Shake(1f)), look - 0.01f, look + 0.01f);
    }

    [Fact]
    public void WithoutAGesture_TheHead_GoesFromThePoseToTheLook()
    {
        Assert.Equal(9f, HeadGestures.Yaw(9f, 60f, 0f, 0f));
        Assert.Equal(60f, HeadGestures.Yaw(9f, 60f, 1f, 0f));
        Assert.Equal(34.5f, HeadGestures.Yaw(9f, 60f, 0.5f, 0f), 3);
    }

    [Theory]
    [InlineData(0f, 0f, 1f, 0f, 0f)]      // over the face
    [InlineData(1f, 0f, 1f, 30f, 0f)]     // beside the bed, to its right: as far as a pillow lets it
    [InlineData(-0.2f, 0f, 1f, -11.3f, 0f)]
    [InlineData(0f, -1.6f, 1f, 0f, 18f)]  // at the foot of the bed: the head comes up a little
    [InlineData(0f, 1f, 1f, 0f, 0f)]      // behind the bed: never into the pillow
    public void SomebodyAwakeInBed_TurnsTheHeadALittle(float x, float y, float z, float yaw, float pitch)
    {
        Assert.True(HeadGestures.OnPillow(x, y, z, out float turned, out float lifted));
        Assert.Equal(yaw, turned, 1);
        Assert.Equal(pitch, lifted, 1);
    }

    [Fact]
    public void NobodyLooks_ThroughTheBed()
        => Assert.False(HeadGestures.OnPillow(0.4f, 0f, -1f, out _, out _));

    /// <summary>The curves above do nothing alone: the figure has to play them on top of the look, and the village has to ask for them.</summary>
    [Fact]
    public void TheFigure_PlaysThemOnTopOfTheLook_AndTheVillageAsksForThem()
    {
        string head = Script("AvatarHead.cs");
        Assert.Contains("HeadGestures.Yaw(yaw - steadyYaw, _yaw - steadyYaw, _yawBlend > 0.001f ? _yawBlend : 0f, gesture, room)", head);
        string figure = ClientTestPaths.ScriptPartsText("PlayerAvatar");
        Assert.Contains("_head.localRotation = _headPose.Pose(headYaw, nod, _headSteadyPitch, _headSteadyYaw);", figure);
        Assert.Contains("gestures: !Asleep && !_climbing && !_down", figure);
        Assert.Contains("private bool Asleep => _lying && !_headPose.AwakeInBed;", figure);
        Assert.Contains("_face.Pose(dt, shut: Asleep || _down, drowsy: _lying);", figure);

        string village = Script("NpcView.cs");
        Assert.Contains("n.Avatar.SetAwakeInBed(AwakeInBed(n));", village);
        Assert.Contains("n.Pose == 2 && n.ActivityKey == \"npc.activity.sick\";", village);
        Assert.Contains("look &= !n.Avatar.LooksUp;", village);
        Assert.Contains("!(n.Pose == 1 && gesture == BlocksBeyondTheStars.Networking.Messages.NpcGestures.HeadShake)", Script("NpcView.Feel.cs"));
    }

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));
}

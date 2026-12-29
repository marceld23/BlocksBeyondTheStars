// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.Feel;

/// <summary>#4778: a face in time: moods that come and go, blinks, speech, the startle, and what a face far away saves.</summary>
public sealed class FaceMotionTests
{
    private const float Frame = 1f / 60f;

    private static FaceMotion Face(int seed = 5) => new(seed, FaceShape.For(seed, LowerFace.Bare));

    private static void Run(FaceMotion face, float seconds, float step = Frame, bool shut = false, bool drowsy = false)
    {
        for (float t = 0f; t < seconds; t += step)
        {
            face.Step(step, shut, drowsy);
        }
    }

    [Theory]
    [InlineData(0.005f)]
    [InlineData(0.016f)]
    [InlineData(0.1f)]
    [InlineData(0.25f)]
    public void AMood_Comes_Stays_AndLeavesTheFaceExactlyAtRest(float step)
    {
        foreach (var mood in Enum.GetValues<FaceMood>().Where(m => m != FaceMood.Neutral))
        {
            var face = Face();
            face.SetMood(mood);
            Run(face, 1f, step);
            Assert.True(FacePose.Apart(face.Pose, FaceExpressions.Of(mood)) < 0.002f, $"{mood} did not come in steps of {step}");
            face.SetMood(FaceMood.Neutral);
            Run(face, 1.7f, step);
            Assert.Equal(default, face.Pose);
        }
    }

    [Fact]
    public void AMood_IsQuickToCome_SlowerToGo_AndNeverJumps()
    {
        var face = Face();
        face.SetMood(FaceMood.Smile);
        Run(face, FaceMotion.EaseIn);
        Assert.InRange(face.Pose.Smile, 0.035f, 0.038f);

        face.SetMood(FaceMood.Neutral);
        Run(face, FaceMotion.EaseIn);
        Assert.InRange(face.Pose.Smile, 0.008f, 0.02f);

        foreach (var mood in new[] { FaceMood.Smile, FaceMood.Sad, FaceMood.Surprised, FaceMood.Annoyed })
        {
            face.SetMood(mood);
            for (int i = 0; i < 20; i++)
            {
                var before = face.Pose;
                face.Step(Frame);
                Assert.True(FacePose.Apart(before, face.Pose) < 0.35f, $"{mood} jumps");
            }
        }
    }

    [Fact]
    public void AMood_CanBeHalfAsStrong_OrTakeTheBrowsOfAnother()
    {
        var face = Face();
        face.SetMood(FaceMood.Smile, 0.6f);
        Run(face, 1f);
        Assert.Equal(0.6f * 0.038f, face.Pose.Smile, 4);

        face.SetMood(FaceMood.Smile, 1f, FaceMood.Surprised); // a greeting
        Run(face, 1f);
        Assert.Equal(FaceExpressions.Of(FaceMood.Surprised).BrowL, face.Pose.BrowL, 4);
        Assert.Equal(0.038f, face.Pose.Smile, 4);
    }

    [Fact]
    public void TheEyes_Blink_SometimesTwice_ButNotInASurprise()
    {
        var face = Face();
        int blinks = 0;
        float shutFor = 0f, longest = 0f;
        for (float t = 0f; t < 120f; t += Frame)
        {
            bool was = face.Pose.LidUp > 0.8f;
            face.Step(Frame);
            bool shut = face.Pose.LidUp > 0.8f;
            blinks += shut && !was ? 1 : 0;
            shutFor = shut ? shutFor + Frame : 0f;
            longest = Math.Max(longest, shutFor);
        }

        Assert.InRange(blinks, 20, 45); // every three to six and a half seconds, some of them double
        Assert.True(longest < 0.15f);

        face.SetMood(FaceMood.Surprised);
        for (float t = 0f; t < 20f; t += Frame)
        {
            face.Step(Frame);
            Assert.Equal(0f, face.Pose.LidUp);
        }
    }

    [Fact]
    public void ASleeper_HasTheEyesShut_SomebodyIllHalfOpen()
    {
        var face = Face();
        Run(face, 0.5f, shut: true);
        Assert.Equal(1f, face.Pose.LidUp);
        Assert.False(Boxes(face)[(int)FacePart.EyeL].Shown);
        Assert.True(Boxes(face)[(int)FacePart.LidUpL].Shown, "a line, not an empty face");
        Run(face, 0.5f, drowsy: true);
        Assert.Equal(0.5f, face.Pose.LidUp);
    }

    private static FaceBox[] Boxes(FaceMotion face)
    {
        var boxes = new FaceBox[FaceExpressions.PartCount];
        FaceExpressions.Boxes(face.Face, face.Pose, boxes);
        return boxes;
    }

    [Fact]
    public void ThePupils_FollowAGlance_AndComeBack()
    {
        var face = Face();
        face.Glance(1f, -1f);
        Run(face, 1f);
        Assert.InRange(face.Pose.GazeX, 0.03f, 0.05f);
        Assert.True(face.Pose.GazeY < -0.01f);
        face.Glance(0f, 0f);
        Run(face, 1.5f);
        Assert.Equal(default, face.Pose);
    }

    [Fact]
    public void ATalkingMouth_ChangesSevenToNineTimesASecond_AndNobodySpeaksInStep()
    {
        for (int seed = 1; seed < 60; seed++)
        {
            var seen = Enumerable.Range(0, 200).Select(i => FaceMotion.TalkShape(seed, i)).ToList();
            Assert.All(seen.Zip(seen.Skip(1)), p => Assert.NotEqual(p.First, p.Second));
            Assert.All(seen, s => Assert.InRange(s, 0, FaceExpressions.TalkShapes - 1));
            Assert.Equal(50, seen.Count(s => s == 0)); // shut every fourth time
            Assert.Equal(FaceExpressions.TalkShapes, seen.Distinct().Count());
        }

        FaceMotion a = Face(11), b = Face(12);
        int opened = 0, apart = 0;
        for (float t = 0f; t < 10f; t += Frame)
        {
            foreach (var face in new[] { a, b })
            {
                face.Talk(0.25f);
                bool was = face.Pose.Open > 0.045f;
                face.Step(Frame);
                opened += !was && face.Pose.Open > 0.045f ? 1 : 0;
                Assert.InRange(face.Pose.Open, 0f, FaceExpressions.MostOpen);
            }

            apart += Math.Abs(a.Pose.Open - b.Pose.Open) > 0.02f ? 1 : 0;
        }

        Assert.InRange(opened / 2, 15, 30); // it shuts about twice a second
        Assert.True(apart > 200, "two people speak in step");

        Run(a, 1.5f);
        Assert.Equal(default, a.Pose);
    }

    [Fact]
    public void AMoodsEyes_StayWhileItsOwnerSpeaks()
    {
        var face = Face();
        face.SetMood(FaceMood.Annoyed);
        Run(face, 0.5f);
        face.Talk(1f);
        Run(face, 0.5f);
        Assert.Equal(FaceExpressions.Of(FaceMood.Annoyed).TiltL, face.Pose.TiltL, 3);
        Assert.True(face.Speaks);
    }

    [Fact]
    public void AStartle_IsAWideOh_ThatEndsAtRest()
    {
        var face = Face();
        face.Gasp(AvatarGestures.HandsUpSeconds);
        Run(face, 0.5f);
        Assert.Equal(FaceExpressions.MostOpen, face.Pose.Open, 3);
        Assert.True(face.Pose.Wide > 0.01f && face.Pose.BrowL > 0.05f, "eyes wide, brows up: startled and funny");
        Assert.InRange(face.Pose.TiltL, -1f, 1f); // brows with the inner ends up would be fear
        Run(face, 2f);
        Assert.Equal(default, face.Pose);
    }

    [Fact]
    public void AFaceFarAway_ShowsOnlyShutEyesAndAnOpenMouth_ThenNothing()
    {
        Assert.Equal(FaceDetail.Full, FaceMotion.DetailOf(24f, FaceDetail.Rest));
        Assert.Equal(FaceDetail.Coarse, FaceMotion.DetailOf(23f, FaceDetail.Coarse));
        Assert.Equal(FaceDetail.Full, FaceMotion.DetailOf(23f, FaceDetail.Full)); // no flicker on the line
        Assert.Equal(FaceDetail.Coarse, FaceMotion.DetailOf(16f, FaceDetail.Rest));
        Assert.Equal(FaceDetail.Rest, FaceMotion.DetailOf(12f, FaceDetail.Full));
        Assert.Equal(FaceDetail.Full, FaceMotion.DetailOf(float.PositiveInfinity, FaceDetail.Rest));

        var face = Face();
        face.SetMood(FaceMood.Annoyed);
        Run(face, 1f);
        Assert.Equal(default, face.Shown(FaceDetail.Coarse));
        face.SetMood(FaceMood.Joy);
        Run(face, 1f);
        Assert.Equal(FaceExpressions.MostOpen, face.Shown(FaceDetail.Coarse).Open, 3);
        Assert.Equal(0f, face.Shown(FaceDetail.Coarse).BrowL);
        Assert.Equal(default, face.Shown(FaceDetail.Rest));
        face.SetMood(FaceMood.Asleep);
        Run(face, 1f);
        Assert.Equal(1f, face.Shown(FaceDetail.Coarse).LidUp);
    }

    [Fact]
    public void TheClient_BuildsEveryPart_NeverChangesAPlayersTones_AndHidesWhatRests()
    {
        string build = Script("PlayerAvatar.Face.cs"), face = Script("AvatarFace.cs");
        Assert.Contains("bool own = lowerFace == LowerFace.Breather;", build, StringComparison.Ordinal);
        Assert.Contains("own ? hair : Tone(FaceTones.Brow(skinTone, hairTone))", build, StringComparison.Ordinal);
        Assert.Contains("own ? FaceTones.StockMouth : FaceTones.Mouth(skinTone)", build, StringComparison.Ordinal);
        Assert.Contains("i < FaceExpressions.PartCount", build, StringComparison.Ordinal);
        Assert.Contains("ShadowCastingMode.Off", build, StringComparison.Ordinal);
        Assert.Contains("part.Renderer.enabled = shown && !drawn && part.Wanted;", face, StringComparison.Ordinal);
        Assert.Contains("if (!pose.Equals(_drawnPose))", face, StringComparison.Ordinal);
        Assert.Contains("lowerFace: LowerFace.Bare", Script("WorldEntities.Bandits.cs"), StringComparison.Ordinal); // a robber is no player
    }

    private static string Script(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "client", "Assets")))
        {
            dir = dir.Parent;
        }

        return File.ReadAllText(Path.Combine(dir!.FullName, "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));
    }
}

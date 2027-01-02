// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The stones of the floating items (#4928) as the real item data describes them: how they stand, and what they do over time.</summary>
[Trait("Suite", "ClientCore")]
public sealed class FloatMotionTests
{
    private const float Frame = 1f / 60f;

    public static TheoryData<string> Held => new TheoryData<string>
    {
        "aquaris_ring", "aquaris_triangle", "aquaris_drill", "aquaris_pump", "aquaris_scanner",
    };

    internal static FloatPattern Pattern(string item, bool figure = false)
        => FloatPattern.Of(TestContent.Shared.GetItem(item)!.HeldFloat!, figure);

    internal static FloatMotion Motion(string item, bool figure = false)
        => new FloatMotion(Pattern(item, figure)) { Pause = TestContent.Shared.GetItem(item)!.Tool!.CooldownSeconds };

    private static OrientedBox Box(FloatMotion motion, int stone)
    {
        var pose = motion.Pose(stone, 1f);
        return new OrientedBox(pose.At, motion.Pattern.Stones[stone].Size * 0.5f, pose.Turn);
    }

    private static void Run(FloatMotion motion, float seconds, bool calm = false)
    {
        for (float t = 0f; t < seconds; t += Frame)
        {
            motion.Step(Frame, calm);
        }
    }

    [Fact]
    public void EveryFloatingTool_IsCoveredHere()
    {
        var all = TestContent.Shared.Items.Values.Where(i => i.HeldFloat != null && i.Tool != null).Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal);
        Assert.Equal(Held.Select(r => (string)r[0]).OrderBy(k => k, StringComparer.Ordinal), all);
    }

    [Theory]
    [MemberData(nameof(Held))]
    public void ThePattern_HasTheStonesOfTheData_AndNoneTouchesAnother_WhateverItDoes(string item)
    {
        var shape = TestContent.Shared.GetItem(item)!.HeldFloat!;
        foreach (bool figure in new[] { false, true })
        {
            var motion = Motion(item, figure);
            Assert.Equal(shape.Stones, motion.Pattern.Stones.Count);
            for (int frame = 0; frame < 300; frame++)
            {
                motion.Work(0.1f);
                if (frame % 40 == 0)
                {
                    motion.Fire();
                }

                motion.Step(Frame, calm: false);
                for (int a = 0; a < shape.Stones; a++)
                {
                    for (int b = a + 1; b < shape.Stones; b++)
                    {
                        Assert.True(Box(motion, a).Gap(Box(motion, b)) > 0.001f, $"{item}: stones {a} and {b} touch in frame {frame} (figure {figure})");
                    }
                }
            }
        }
    }

    /// <summary>The copy of the ring that is not drawn (first or third person) hears every shot and is never stepped.</summary>
    [Fact]
    public void ARingThatWasNotDrawnDuringAFight_DoesNotWhirl_WhenItIsSeenAgain()
    {
        var motion = Motion("aquaris_ring");
        for (int shot = 0; shot < 60; shot++)
        {
            motion.Fire();
        }

        Run(motion, 0.3f);
        var before = motion.Pose(0, 1f).At;
        Run(motion, 0.12f); // in this time a turning ring moves on by 45 degrees
        var now = motion.Pose(0, 1f).At;
        float radius = new Vector2(before.X, before.Y).Length(), moved = new Vector2(now.X - before.X, now.Y - before.Y).Length();
        Assert.True(moved < radius * 0.1f, $"moved {moved:0.000} at radius {radius:0.000}");
    }

    [Theory]
    [MemberData(nameof(Held))]
    public void NoStoneJumps_BetweenTwoFrames(string item)
    {
        var motion = Motion(item);
        int count = motion.Pattern.Stones.Count;
        var before = new Vector3[count];
        for (int frame = 0; frame < 400; frame++)
        {
            if (frame is 60 or 90 or 120 or 200)
            {
                motion.Fire();
            }

            if (frame is > 100 and < 220)
            {
                motion.Work(0.1f);
            }

            motion.Step(Frame, calm: false);
            for (int i = 0; i < count; i++)
            {
                var at = motion.Middle + motion.Pose(i, 1f).At;
                Assert.True(frame == 0 || Vector3.Distance(at, before[i]) < 0.055f, $"{item}: stone {i} jumps {Vector3.Distance(at, before[i])} m in frame {frame}");
                before[i] = at;
            }
        }
    }

    [Theory]
    [MemberData(nameof(Held))]
    public void WithReducedEffects_NothingMoves_ButTheGlowStillSpeaks(string item)
    {
        var motion = Motion(item);
        Run(motion, 1f, calm: true);
        var rest = Enumerable.Range(0, motion.Pattern.Stones.Count).Select(i => motion.Pose(i, 1f)).ToArray();
        motion.Fire();
        motion.Work(1f);
        bool told = false;
        for (float t = 0f; t < 1f; t += Frame)
        {
            motion.Step(Frame, calm: true);
            Assert.Equal(Vector3.Zero, motion.Middle);
            Assert.Equal(0f, motion.Forward);
            for (int i = 0; i < rest.Length; i++)
            {
                Assert.Equal((rest[i].At, rest[i].Turn), (motion.Pose(i, 1f).At, motion.Pose(i, 1f).Turn));
                told |= motion.Glow(i) != rest[i].Glow;
            }
        }

        Assert.True(told);
    }

    [Fact]
    public void TheRing_ShootsOneStoneAfterTheOther_AlwaysFromTheSamePlace()
    {
        var motion = Motion("aquaris_ring");
        motion.Step(Frame, calm: false);
        for (int shot = 0; shot < 20; shot++)
        {
            int stone = motion.Next;
            Assert.Equal(shot % 8, stone);
            Assert.Equal(FloatMotion.GlowLevels - 1, motion.Glow(stone));
            var from = motion.Muzzle();
            Assert.True(motion.Fire());
            Assert.Equal(0, motion.Glow(stone)); // it is spent
            Run(motion, 0.2f);
            Assert.True(Vector3.Distance(from, motion.Muzzle()) < 0.02f, "the next stone has not come up");
            Run(motion, 0.35f);
            Assert.Equal(2, motion.Glow(stone)); // the pause of half a second is over: it shines again
        }
    }

    [Fact]
    public void TheTriangle_GivesEveryShotOfAPressItsOwnStone()
    {
        var motion = Motion("aquaris_triangle");
        motion.Step(Frame, calm: false);
        var from = new List<Vector3>();
        for (int shot = 0; shot < 3; shot++)
        {
            from.Add(motion.Muzzle());
            Assert.Equal(shot == 0, motion.Fire()); // only the first is a new press: one sound
        }

        Assert.Equal(3, from.Distinct().Count());
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(0, motion.Glow(i)));
        Run(motion, 1.4f);
        Assert.All(Enumerable.Range(0, 3), i => Assert.NotEqual(FloatMotion.GlowLevels - 1, motion.Glow(i)));
        Run(motion, 0.15f);
        Assert.Contains(Enumerable.Range(0, 3), i => motion.Glow(i) == FloatMotion.GlowLevels - 1); // ready again
        Assert.True(motion.Fire());
    }

    [Fact]
    public void AWeapon_MovesForwardWithTheShot_AndComesBack()
    {
        var motion = Motion("aquaris_ring");
        Run(motion, 0.5f);
        Assert.Equal(0f, motion.Forward);
        motion.Fire();
        Run(motion, 0.15f);
        Assert.Equal(1f, motion.Forward);
        Run(motion, 1.2f);
        Assert.Equal(0f, motion.Forward);
        motion.Work(5f); // a hand that digs with the ring in it: the stones have nothing to do with it
        Run(motion, 0.2f);
        Assert.Equal((0f, false), (motion.Used, motion.Working));
    }

    [Fact]
    public void TheDrill_TurnsRingAgainstRing_RoundAStillMiddle()
    {
        var motion = Motion("aquaris_drill");
        Assert.Equal(new[] { 5, 4, 3, 1 }, motion.Pattern.Stones.GroupBy(s => s.Group).Select(g => g.Count()));
        for (int i = 0; i < 60; i++)
        {
            motion.Work(0.3f);
            motion.Step(Frame, calm: false);
        }

        Assert.Equal(Vector3.Zero, motion.Middle);
        Assert.False(motion.Fire()); // it is no weapon
        var ways = new List<double>();
        foreach (int stone in new[] { 0, 5, 9 }) // the first of each ring
        {
            var a = motion.Pose(stone, 1f).At;
            motion.Work(0.3f);
            var copy = motion.Muzzle();
            motion.Step(Frame, calm: false);
            var b = motion.Pose(stone, 1f).At;
            ways.Add(Math.Asin(((a.X * b.Y) - (a.Y * b.X)) / (Math.Sqrt((a.X * a.X) + (a.Y * a.Y)) * Math.Sqrt((b.X * b.X) + (b.Y * b.Y)))) * 180 / Math.PI / Frame);
            Assert.Equal(copy, motion.Muzzle()); // the tip stays where it points
        }

        Assert.InRange(ways[0], 300, 365);
        Assert.InRange(ways[1], -365, -300);
        Assert.InRange(ways[2], 300, 365);
    }

    [Fact]
    public void TheScannerOpensItsEye_AndThePumpsStonesRun_WhileTheyWork()
    {
        var eye = Motion("aquaris_scanner");
        Run(eye, 0.5f);
        float half = eye.Pose(2, 1f).At.Y;
        eye.Work(0.4f);
        Run(eye, 0.3f);
        Assert.True(eye.Pose(2, 1f).At.Y > half * 1.4f);
        Assert.Equal(FloatMotion.GlowLevels - 1, eye.Glow(0));

        var pump = Motion("aquaris_pump");
        Run(pump, 0.5f);
        Assert.All(Enumerable.Range(0, 6), i => Assert.Equal(0f, pump.Pose(i, 1f).At.Z, 4));
        pump.Work(0.4f);
        Run(pump, 0.3f);
        Assert.Contains(Enumerable.Range(0, 6), i => Math.Abs(pump.Pose(i, 1f).At.Z) > 0.02f);
    }

    [Theory]
    [MemberData(nameof(Held))]
    public void TheStonesFlyTogether_WithoutAJumpAtTheEnd(string item)
    {
        var motion = Motion(item);
        motion.Step(Frame, calm: false);
        for (int i = 0; i < motion.Pattern.Stones.Count; i++)
        {
            Assert.Equal(0f, motion.Pose(i, 0f).Scale);
            Assert.Equal(1f, motion.Pose(i, 1f).Scale);
            Assert.True(Vector3.Distance(motion.Pose(i, 0.999f).At, motion.Pose(i, 1f).At) < 0.002f);
        }

        Assert.Contains(Enumerable.Range(0, motion.Pattern.Stones.Count), i => Vector3.Distance(motion.Pose(i, 0f).At, motion.Pose(i, 1f).At) > 0.08f);
    }

    [Fact]
    public void AFrame_AllocatesNothing_AndTheSameFramesGiveTheSamePicture()
    {
        var a = Motion("aquaris_drill");
        var b = Motion("aquaris_drill");
        void Frames(FloatMotion motion, int count)
        {
            for (int frame = 0; frame < count; frame++)
            {
                motion.Work(0.2f);
                motion.Step(Frame, calm: false);
                for (int i = 0; i < 13; i++)
                {
                    motion.Pose(i, 1f);
                }

                motion.Muzzle();
            }
        }

        Frames(a, 50);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Frames(a, 200);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Frames(b, 250);
        Assert.All(Enumerable.Range(0, 13), i => Assert.Equal(a.Pose(i, 1f).At, b.Pose(i, 1f).At));
    }

    [Fact]
    public void AnOrbit_AndAPatternNobodyKnows_StillHaveTheirStones()
    {
        var orbit = new FloatMotion(FloatPattern.Of(TestContent.Shared.GetItem("aquaris_light")!.HeldFloat!));
        Assert.Equal(3, orbit.Pattern.Stones.Count);
        Assert.All(orbit.Pattern.Stones, s => Assert.Equal(0.5f, new Vector2(s.At.X, s.At.Z).Length(), 3)); // level, round whoever wears them
        var first = orbit.Pose(0, 1f).At;
        Run(orbit, 1f);
        Assert.Equal(30.0, Math.Acos(Vector3.Dot(first, orbit.Pose(0, 1f).At) / 0.25f) * 180 / Math.PI, 0);

        var unknown = FloatPattern.Of(new HeldFloatProperties { Pattern = "spiral", Stones = 4, Radius = 0.2f, Size = 0.05f });
        Assert.Equal(4, unknown.Stones.Count);
    }
}

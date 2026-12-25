// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The weight of a moving animal, its legs on the ground, its wings and its lids — the plain rules under the living
/// motion. Ranges and orderings, never exact angles.</summary>
public sealed class CreatureMotionTests
{
    private const float Frame = 1f / 60f;

    // --- the body's weight ---

    [Fact]
    public void AStandingBody_HoldsStill()
    {
        var sway = new CreatureBodySway(1f);
        Run(sway, 1f, speedAt: _ => 0f, turnPerSecond: 0f);

        Assert.Equal(0f, sway.LeanDeg, 3);
        Assert.Equal(0f, sway.NoseDeg, 3);
        Assert.Equal(0f, sway.HeadLeadDeg, 3);
        Assert.Equal(0f, sway.TailSwingDeg, 3);
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(-60f)]
    public void InACurve_TheBodyLeansIn_TheHeadLeads_TheTailSwingsOut(float turn)
    {
        var sway = new CreatureBodySway(1f);
        Run(sway, 2f, speedAt: _ => 3f, turn);
        float right = Math.Sign(turn);

        Assert.InRange(sway.LeanDeg * -right, 2f, 9f); // a right turn lowers the right side: negative roll
        Assert.InRange(sway.HeadLeadDeg * right, 3f, CreatureBodySway.MaxHeadLead);
        Assert.InRange(sway.TailSwingDeg * -right, 4f, 40f);
    }

    [Fact]
    public void AHeavyBody_LeansLess_AndLater()
    {
        var light = new CreatureBodySway(0.6f);
        var heavy = new CreatureBodySway(3.5f);
        Run(light, 0.2f, _ => 3f, 90f);
        Run(heavy, 0.2f, _ => 3f, 90f);
        Assert.True(Math.Abs(light.LeanDeg) > Math.Abs(heavy.LeanDeg) * 1.5f, $"{light.LeanDeg} against {heavy.LeanDeg}");

        Run(light, 2f, _ => 3f, 90f);
        Run(heavy, 2f, _ => 3f, 90f);
        Assert.True(Math.Abs(light.LeanDeg) > Math.Abs(heavy.LeanDeg));
    }

    [Fact]
    public void TheNose_LiftsOnTheStart_AndDipsOnTheStop()
    {
        var sway = new CreatureBodySway(1f);
        float lowest = 0f, highest = 0f;
        Run(sway, 1f, t => Math.Min(4f, t * 8f), 0f, s => lowest = Math.Min(lowest, s.NoseDeg));
        Run(sway, 1f, t => Math.Max(0f, 4f - (t * 10f)), 0f, s => highest = Math.Max(highest, s.NoseDeg));

        Assert.InRange(lowest, -5f, -1.5f);
        Assert.InRange(highest, 1.5f, 7f);
        Assert.InRange(sway.NoseDeg, -0.5f, 0.5f); // and it is level again afterwards
    }

    [Fact]
    public void TheHeading_MayCrossSouth_WithoutASpin()
    {
        var sway = new CreatureBodySway(1f);
        for (int i = 0; i < 30; i++)
        {
            sway.Step(Frame, i % 2 == 0 ? 179.9f : -179.9f, 180f, 2f);
            Assert.InRange(sway.TurnRate, -20f, 20f);
        }
    }

    [Fact]
    public void ALongFrame_NeverFlingsAnything()
    {
        var sway = new CreatureBodySway(0.5f);
        float heading = 0f;
        for (int i = 0; i < 40; i++)
        {
            heading += i % 3 == 0 ? 170f : -40f;
            sway.Step(0.5f, heading, heading, i % 2 == 0 ? 8f : 0f);
            Assert.InRange(sway.LeanDeg, -9f, 9f);
            Assert.InRange(sway.NoseDeg, -5f, 7f);
            Assert.InRange(sway.TailSwingDeg, -60f, 60f);
            Assert.InRange(sway.EarDeg, -70f, 50f);
        }
    }

    // --- the damped spring ---

    [Fact]
    public void TheSpring_SwingsOver_AndSettlesOnItsGoal()
    {
        var tail = default(MotionSpring);
        float furthest = 0f;
        for (float t = 0f; t < 3f; t += Frame)
        {
            furthest = Math.Max(furthest, tail.Step(1f, hertz: 1.6f, damping: 0.35f, Frame));
        }

        Assert.InRange(furthest, 1.1f, 1.4f);
        Assert.InRange(tail.Value, 0.99f, 1.01f);

        float held = tail.Value;
        Assert.Equal(held, tail.Step(5f, 1.6f, 0.35f, dt: 0f)); // a pause
        tail.Reset(0.3f);
        Assert.InRange(tail.Step(0.3f, 1.6f, 0.35f, Frame), 0.299f, 0.301f); // no leftover swing
    }

    [Fact]
    public void TheSpring_LooksAlikeAtThirtyAndAtAHundredAndTwentyFrames()
    {
        var slow = default(MotionSpring);
        var fast = default(MotionSpring);
        for (int i = 0; i < 90; i++)
        {
            slow.Step(1f, 1.6f, 0.35f, 1f / 30f);
            for (int k = 0; k < 4; k++)
            {
                fast.Step(1f, 1.6f, 0.35f, 1f / 120f);
            }

            Assert.InRange(slow.Value - fast.Value, -0.15f, 0.15f);
        }
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(5f)]
    public void TheSpring_StaysCalm_AtAnyFrameTime(float dt)
    {
        var tail = default(MotionSpring);
        for (int i = 0; i < 40; i++)
        {
            Assert.InRange(tail.Step(1f, 3f, 0.22f, dt), 0f, 1.5f);
        }

        Assert.InRange(tail.Value, 0.98f, 1.02f);
    }

    // --- a leg on a spot ---

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ALeg_PutsItsSoleOnTheSpot(int knee)
    {
        foreach (float x in new[] { -0.2f, 0f, 0.2f })
        {
            foreach (float y in new[] { -0.55f, -0.8f })
            {
                for (float z = -0.4f; z <= 0.41f; z += 0.1f)
                {
                    var leg = CreatureLegSolve.At(x, y, z, 0.55f, 0.45f, knee);
                    var foot = leg.Foot(0.55f, 0.45f);
                    Assert.InRange(foot.X - x, -0.002f, 0.002f);
                    Assert.InRange(foot.Y - y, -0.002f, 0.002f);
                    Assert.InRange(foot.Z - z, -0.002f, 0.002f);
                    Assert.True(leg.KneeDeg * knee >= 0f, "the knee folds the way it was built");
                }
            }
        }
    }

    [Fact]
    public void TheLeg_NeverTurnsRound_AsTheFootPassesUnderTheHip()
    {
        var before = CreatureLegSolve.At(0.05f, -0.85f, 0.4f, 0.55f, 0.45f, 1);
        for (float z = 0.38f; z >= -0.4f; z -= 0.02f)
        {
            var now = CreatureLegSolve.At(0.05f, -0.85f, z, 0.55f, 0.45f, 1);
            Assert.True(now.PitchDeg > before.PitchDeg - 0.5f, "the thigh only swings back");
            Assert.InRange(now.PitchDeg - before.PitchDeg, -0.5f, 8f);
            Assert.InRange(now.RollDeg - before.RollDeg, -0.01f, 0.01f);
            before = now;
        }
    }

    [Fact]
    public void ASpotOutOfReach_StretchesTheLeg_AndNothingBreaks()
    {
        var far = CreatureLegSolve.At(0f, -1.5f, 0f, 0.5f, 0.5f, 1);
        Assert.InRange(far.Foot(0.5f, 0.5f).Y, -0.985f, -0.97f);
        foreach (var spot in new[] { (0f, 0f, 0f), (0f, 0.4f, 0f), (0.3f, 0.2f, -2f) })
        {
            var leg = CreatureLegSolve.At(spot.Item1, spot.Item2, spot.Item3, 0.5f, 0.5f, -1);
            Assert.True(float.IsFinite(leg.PitchDeg) && float.IsFinite(leg.KneeDeg) && float.IsFinite(leg.RollDeg));
        }
    }

    // --- wings ---

    [Fact]
    public void AClimbingBird_NeverStopsBeating()
    {
        var wings = new CreatureFlightRhythm(0.2f, 7);
        Fly(wings, 1f, climb: 2f, 99f);
        float weakest = 1f;
        Fly(wings, 8f, climb: 2f, 99f, () => weakest = Math.Min(weakest, wings.Strength));
        Assert.True(weakest > 0.95f, $"it fell to {weakest}");
    }

    [Fact]
    public void LevelItBeatsAndSails_SinkingItMostlySails()
    {
        float level = SailingShare(climb: 0f);
        float sinking = SailingShare(climb: -1.5f);
        Assert.InRange(level, 0.1f, 0.8f);
        Assert.True(sinking > level, $"sinking {sinking}, level {level}");
    }

    [Fact]
    public void OnlyASinkingBirdNearTheGround_Flares()
    {
        var wings = new CreatureFlightRhythm(0f, 1);
        Fly(wings, 1f, climb: -1f, aboveGround: 20f);
        Assert.True(wings.Flare < 0.01f);
        Fly(wings, 1f, climb: -1f, aboveGround: 1f);
        Assert.True(wings.Flare > 0.95f);
        Fly(wings, 1f, climb: 1f, aboveGround: 1f);
        Assert.True(wings.Flare < 0.01f, "taking off is not landing");
    }

    [Fact]
    public void AFlock_DoesNotBeatInStep_AndBigWingsBeatSlowly()
    {
        var one = new CreatureFlightRhythm(0.2f, 11);
        var two = new CreatureFlightRhythm(0.2f, 12);
        float apart = 0f;
        for (int i = 0; i < 120; i++)
        {
            one.Step(Frame, 1f, 3f, 99f);
            two.Step(Frame, 1f, 3f, 99f);
            Assert.InRange(one.Stroke, -0.81f, 1.01f);
            apart = Math.Max(apart, Math.Abs(one.Stroke - two.Stroke));
        }

        Assert.True(apart > 0.3f);
        Assert.True(new CreatureFlightRhythm(1f, 1).Rate < new CreatureFlightRhythm(0f, 1).Rate * 0.5f);
    }

    // --- lids ---

    [Fact]
    public void OpenLids_AreNotDrawn_ExceptForABlink()
    {
        var lids = new CreatureLids(5);
        int shown = 0;
        float most = 0f;
        for (int i = 0; i < 1200; i++)
        {
            lids.Step(Frame, 0f, startled: false);
            shown += lids.Visible ? 1 : 0;
            most = Math.Max(most, lids.Closed);
        }

        Assert.True(most > 0.9f, "it blinked within twenty seconds");
        Assert.True(shown < 1200 * 0.12f, $"{shown} of 1200 frames");
    }

    [Fact]
    public void Lids_RestHalfway_ShutInSleep_AndFlyOpenWhenStartled()
    {
        var lids = new CreatureLids(5);
        Look(lids, 0.4f, 0.45f);
        Assert.InRange(lids.Closed, 0.3f, 1f);
        Look(lids, 2f, 1f);
        Assert.Equal(1f, lids.Closed);
        Look(lids, 0.4f, CreatureLids.Content, startled: true);
        Assert.False(lids.Visible);
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void ALid_HangsFromTheTopOfTheEye(float closed)
        => Assert.Equal(0.2f, CreatureLids.Offset(closed, 0.2f) + (closed * 0.2f), 5);

    private static void Run(CreatureBodySway sway, float seconds, Func<float, float> speedAt, float turnPerSecond, Action<CreatureBodySway>? look = null)
    {
        float heading = 0f;
        for (float t = 0f; t < seconds; t += Frame)
        {
            heading += turnPerSecond * Frame;
            sway.Step(Frame, heading, heading, speedAt(t));
            look?.Invoke(sway);
        }
    }

    private static void Fly(CreatureFlightRhythm wings, float seconds, float climb, float aboveGround, Action? look = null)
    {
        for (float t = 0f; t < seconds; t += Frame)
        {
            wings.Step(Frame, climb, 4f, aboveGround);
            look?.Invoke();
        }
    }

    private static float SailingShare(float climb)
    {
        var wings = new CreatureFlightRhythm(0.2f, 3);
        int sailing = 0, all = 0;
        Fly(wings, 20f, climb, 99f, () =>
        {
            sailing += wings.Strength < 0.2f ? 1 : 0;
            all++;
        });
        return sailing / (float)all;
    }

    private static void Look(CreatureLids lids, float seconds, float mood, bool startled = false)
    {
        for (float t = 0f; t < seconds; t += Frame)
        {
            lids.Step(Frame, mood, startled);
        }
    }
}

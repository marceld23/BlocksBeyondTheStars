// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4671: when Unity's traced light is released, built anew after a failure, and given up. Unity loses track of
/// the scene after 64 frames in which nobody asked its light for anything; the guard's limit is half of that.</summary>
[Trait("Suite", "ClientCore")]
public sealed class IndirectLightGuardTests
{
    private const string Condition = "NullReferenceException: Object reference not set to an instance of an object";

    private const string Stack =
        "UnityEngine.Rendering.Universal.SurfaceCacheWorldAdapter.UpdateMeshRenderers (Unity.Collections.NativeArray`1[T] transformChangedIds) (at <0>:0)\n"
        + "UnityEngine.Rendering.Universal.SurfaceCacheWorldAdapter.Update (UnityEngine.Rendering.Universal.SurfaceCacheWorldChangeSet changes) (at <0>:0)";

    /// <summary>A guard whose light runs since frame 1.</summary>
    private static IndirectLightGuard Running()
    {
        var guard = new IndirectLightGuard();
        guard.BeginSession(0);
        Assert.Equal(IndirectLightStep.Renew, guard.Step(1, wanted: true, draws: true));
        return guard;
    }

    [Fact]
    public void OnlyTheOneKnownException_IsRecognised()
    {
        Assert.True(IndirectLightGuard.IsLostTracking(Condition, Stack));
        Assert.False(IndirectLightGuard.IsLostTracking(Condition, "BlocksBeyondTheStars.Client.HudUi.Update () (at <0>:0)"));
        Assert.False(IndirectLightGuard.IsLostTracking("InvalidOperationException: " + Condition, Stack));
        Assert.False(IndirectLightGuard.IsLostTracking(null, null));
        Assert.False(IndirectLightGuard.IsLostTracking(Condition, string.Empty));
    }

    [Fact]
    public void TheMenuReleasesIt_AndTheFirstFrameOfAWorldBuildsIt()
    {
        var guard = new IndirectLightGuard();
        Assert.Equal(IndirectLightStep.Release, guard.Step(1, wanted: false, draws: false)); // Unity built it with the pipeline
        Assert.Equal(IndirectLightStep.Keep, guard.Step(2, wanted: false, draws: false));    // once is enough
        Assert.Equal(IndirectLightStep.Renew, guard.Step(900, wanted: true, draws: true));
        Assert.Equal(IndirectLightStep.Keep, guard.Step(901, wanted: true, draws: true));
    }

    [Theory]
    [InlineData(IndirectLightGuard.IdleFrames, IndirectLightStep.Keep)]
    [InlineData(IndirectLightGuard.IdleFrames + 1, IndirectLightStep.Renew)]
    public void AGapWithoutAnyCamera_IsJudgedByTheFrameAfterIt(int gap, IndirectLightStep expected)
    {
        var guard = Running();
        Assert.Equal(expected, guard.Step(1 + gap, wanted: true, draws: true));
    }

    /// <summary>The hole of #4671: a cutscene's stage blinds the gameplay camera. It still begins every frame, but Unity's
    /// light is never asked. Such frames must count as idle: released in time, built anew by the first one that draws.</summary>
    [Fact]
    public void ACameraThatBeginsButDrawsNothing_DoesNotCountAsUse()
    {
        var guard = Running();
        int released = 0;
        for (int frame = 2; frame <= 200; frame++)
        {
            var step = guard.Step(frame, wanted: true, draws: false);
            Assert.NotEqual(IndirectLightStep.Renew, step);
            if (step == IndirectLightStep.Release)
            {
                Assert.Equal(1 + IndirectLightGuard.IdleFrames + 1, frame);
                released++;
            }
        }

        Assert.Equal(1, released);
        Assert.Equal(IndirectLightStep.Renew, guard.Step(201, wanted: true, draws: true));
    }

    [Fact]
    public void AFailure_BuildsItAnewInTheNextFrame()
    {
        var guard = Running();
        guard.Step(2, wanted: true, draws: true);
        Assert.NotNull(guard.Fail(2, now: 10));

        Assert.Equal(IndirectLightStep.Renew, guard.Step(3, wanted: true, draws: true));
        Assert.Equal(IndirectLightStep.Keep, guard.Step(4, wanted: true, draws: true));
        Assert.False(guard.GivenUp);
    }

    [Fact]
    public void ThreeFailuresWithinAMinute_GiveItUpForTheSession()
    {
        var guard = Running();
        guard.Fail(2, now: 10);
        guard.Step(3, wanted: true, draws: true);
        guard.Fail(3, now: 11);
        Assert.False(guard.GivenUp);
        guard.Step(4, wanted: true, draws: true);
        var facts = guard.Fail(4, now: 70); // the first one is exactly a minute ago: it still counts

        Assert.True(guard.GivenUp);
        Assert.True(facts!.GivenUp);
        Assert.Equal(3, facts.Failures);
        Assert.Equal(IndirectLightStep.Release, guard.Step(5, wanted: true, draws: true)); // the broken one goes at once
        Assert.Equal(IndirectLightStep.Keep, guard.Step(6, wanted: true, draws: true));    // and is not built again

        Assert.True(guard.BeginSession(now: 100)); // the next world starts afresh
        Assert.False(guard.GivenUp);
        Assert.Equal(IndirectLightStep.Renew, guard.Step(7, wanted: true, draws: true));
        guard.Fail(8, now: 101);
        Assert.False(guard.GivenUp); // the failures of the last session are forgotten
    }

    [Fact]
    public void FailuresSpreadOverTime_NeverGiveItUp()
    {
        var guard = Running();
        for (int i = 0; i < 20; i++)
        {
            guard.Fail(10 + i, now: i * 31); // two within any minute
        }

        Assert.False(guard.GivenUp);
        Assert.Equal(20, guard.Failures);
        Assert.False(guard.BeginSession(1000)); // nothing to switch back on
    }

    [Fact]
    public void OneFrameCountsOnce()
    {
        var guard = Running();
        Assert.NotNull(guard.Fail(2, now: 1));
        Assert.Null(guard.Fail(2, now: 1));
        Assert.Equal(1, guard.Failures);
    }

    /// <summary>The report must tell the possible causes apart: a long gap, blind frames, a light that failed right after
    /// it was built, a session that had just begun.</summary>
    [Fact]
    public void TheReport_CarriesWhatTheGuardKnew()
    {
        var guard = new IndirectLightGuard();
        guard.BeginSession(100);
        guard.Step(50, wanted: true, draws: true);
        for (int frame = 51; frame < 60; frame++)
        {
            guard.Step(frame, wanted: true, draws: false);
        }

        guard.Step(60, wanted: true, draws: true); // a gap of ten
        guard.Step(61, wanted: true, draws: true);
        var facts = guard.Fail(61, now: 107.9)!;

        var json = new Dictionary<string, object>();
        facts.WriteTo(json);
        var numbers = Assert.IsType<Dictionary<string, object>>(json["indirectLight"]);
        Assert.Equal(1, numbers["idleFrames"]);
        Assert.Equal(10, numbers["longestIdleFrames"]);
        Assert.Equal(9, numbers["blindFrames"]);
        Assert.Equal(11, numbers["framesSinceBuilt"]);
        Assert.Equal(1, numbers["renewals"]);
        Assert.Equal(7, numbers["secondsInSession"]);
        Assert.Equal(1, numbers["failures"]);
        Assert.Equal(false, numbers["givenUp"]);

        // It goes out through the crash report's own serialiser, as a block inside reportJson.
        string sent = FeedbackUploader.Serialize(new FeedbackReport { Title = "t", ReportJson = json }, null);
        Assert.Contains("\"longestIdleFrames\":10", sent);

        guard.EndSession();
        Assert.Equal(-1, guard.Fail(62, now: 200)!.SecondsInSession);
    }
}

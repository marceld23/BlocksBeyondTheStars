// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3279–#3283: the automatic graphics-preset calibration. The shell (menu) sample steps at most to Medium; High needs a
/// world measurement at Medium on the same GPU, read from the GPU time where there is one; a slow world only earns a hint.
/// </summary>
public sealed class QualityCalibrationTests
{
    private const string Gpu = "NVIDIA RTX 2000 Ada Generation Laptop GPU";

    private static FrameSampleStats Stats(float median, float p90, float gpuP90 = 0f, int frames = 900)
        => new FrameSampleStats(frames, median, p90, gpuP90);

    private static WorldSampleRecord World(FrameSampleStats s, int preset = QualityCalibration.Medium, string gpu = Gpu, float scale = 1f)
        => new WorldSampleRecord(preset, s, gpu, scale);

    [Fact]
    public void Stats_FromFrames_TakesMedianAndP90_AndGpuOnlyWhenMostFramesReportedIt()
    {
        var wall = Enumerable.Range(1, 100).Select(i => (float)i).ToList();
        var gpu = Enumerable.Range(1, 60).Select(i => i / 10f).ToList();
        var s = FrameSampleStats.From(wall, gpu);
        Assert.Equal(100, s.Frames);
        Assert.Equal(51f, s.MedianMs);
        Assert.Equal(91f, s.P90Ms);
        Assert.True(s.HasGpuTime);
        Assert.Equal(5.5f, s.GpuP90Ms, 3);

        var sparse = FrameSampleStats.From(Enumerable.Range(1, 100).Select(i => (float)i).ToList(), new List<float> { 3f, 4f });
        Assert.False(sparse.HasGpuTime);
        Assert.Equal(0, FrameSampleStats.From(new List<float>(), null).Frames);
    }

    [Fact]
    public void ShellStep_StepsDownWhenTheMenuStruggles_ButNeverBelowPotato()
    {
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.ShellStep(QualityCalibration.High, Stats(45f, 60f), mayStepUp: true));
        Assert.Equal(QualityCalibration.Potato, QualityCalibration.ShellStep(QualityCalibration.Potato, Stats(80f, 90f), mayStepUp: true));
    }

    [Fact]
    public void ShellStep_StepsUpWithHeadroom_ButNeverToHigh()
    {
        var fast = Stats(16.7f, 17f);
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.ShellStep(QualityCalibration.Low, fast, mayStepUp: true));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.ShellStep(QualityCalibration.Medium, fast, mayStepUp: true));
        Assert.Equal(QualityCalibration.Low, QualityCalibration.ShellStep(QualityCalibration.Low, fast, mayStepUp: false));
    }

    [Fact]
    public void ShellStep_WithGpuTime_ReadsTheGpu_NotTheVSyncCappedFrame()
    {
        // VSync-capped 16.7 ms frames but a GPU that needs 15 ms already: no headroom.
        Assert.Equal(QualityCalibration.Low, QualityCalibration.ShellStep(QualityCalibration.Low, Stats(16.7f, 17f, gpuP90: 15f), mayStepUp: true));
        // Missed VSync frames (33 ms p90) but a nearly idle GPU and a fine median: the GPU has room.
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.ShellStep(QualityCalibration.Low, Stats(16.7f, 33f, gpuP90: 4f), mayStepUp: true));
    }

    [Fact]
    public void StartStep_GoesToHigh_OnlyAfterAWorldMeasurementAtMediumWithRoom()
    {
        float roomyGpu = QualityCalibration.FrameBudgetMs * QualityCalibration.GpuBudgetShare / QualityCalibration.HighGpuCostFactor - 0.5f;
        var roomy = World(Stats(16.7f, 18f, roomyGpu));
        Assert.Equal(QualityCalibration.High, QualityCalibration.StartStep(QualityCalibration.Medium, true, roomy, Gpu, string.Empty));

        var tight = World(Stats(16.7f, 18f, roomyGpu + 2f));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, tight, Gpu, string.Empty));

        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, WorldSampleRecord.None, Gpu, string.Empty));
    }

    [Theory]
    [InlineData(4.9f, QualityCalibration.High)]
    [InlineData(5.0f, QualityCalibration.Medium)] // High would need 13.5 ms here, past the 13.3 ms a step up may fill
    [InlineData(6.5f, QualityCalibration.Medium)] // the reference laptop standing still
    [InlineData(8.06f, QualityCalibration.Medium)] // and walking
    public void StartStep_CountsHighAsDearAsItWasMeasured(float mediumGpuP90, int expected)
    {
        Assert.Equal(expected, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(Stats(16.7f, 18f, mediumGpuP90)), Gpu, string.Empty));

        // PerfProbe 2026-12-31, GPU p90 of High and Medium standing, walking and outdoors (ADVANCED_GRAPHICS.md). The factor lies at the
        // top end, where the walk is, and not far above it: every tenth more keeps High from cards that could draw it.
        float[] ratios = { 14.91f / 6.50f, 21.61f / 8.06f, 22.42f / 9.75f };
        Assert.InRange(QualityCalibration.HighGpuCostFactor, ratios.Max(), ratios.Max() * 1.05f);
    }

    [Fact]
    public void StartStep_NeedsACpuWithRoom_TheSamePresetAndTheSameGpu()
    {
        var cpuBound = World(Stats(28f, 35f, gpuP90: 2f));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, cpuBound, Gpu, string.Empty));

        var good = Stats(16.7f, 18f, gpuP90: 3f);
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(good, QualityCalibration.Low), Gpu, string.Empty));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(good, gpu: "Intel(R) UHD Graphics"), Gpu, string.Empty));
        Assert.Equal(QualityCalibration.Low, QualityCalibration.StartStep(QualityCalibration.Low, true, World(good), Gpu, string.Empty));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, false, World(good), Gpu, string.Empty));
    }

    [Fact]
    public void StartStep_DoesNotRetryHigh_OnAGpuThatAlreadyFailedIt()
    {
        var good = World(Stats(16.7f, 18f, gpuP90: 3f));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, good, Gpu, Gpu));
        Assert.Equal(QualityCalibration.High, QualityCalibration.StartStep(QualityCalibration.Medium, true, good, Gpu, "an older GPU"));
        Assert.True(QualityCalibration.RejectsHigh(QualityCalibration.High, QualityCalibration.Medium));
        Assert.False(QualityCalibration.RejectsHigh(QualityCalibration.Medium, QualityCalibration.Low));
    }

    [Fact]
    public void Browser_WithoutGpuTime_UsesTheVSyncRuleForHigh()
    {
        Assert.Equal(QualityCalibration.High, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(Stats(16.7f, 17f)), Gpu, string.Empty));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(Stats(16.7f, 25f)), Gpu, string.Empty));
    }

    [Theory]
    [InlineData("Microsoft Basic Render Driver", true)]
    [InlineData("llvmpipe (LLVM 15.0.7, 256 bits)", true)]
    [InlineData("Google SwiftShader", true)]
    [InlineData("NVIDIA GeForce RTX 4070", false)]
    [InlineData("", false)]
    public void SoftwareRenderers_NeverStepUp(string device, bool software)
    {
        Assert.Equal(software, QualityCalibration.IsSoftwareRenderer(device));
        Assert.Equal(!software, QualityCalibration.MayStepUp(device, onBattery: false));
        Assert.False(QualityCalibration.MayStepUp(device, onBattery: true));
    }

    [Fact]
    public void SlowWorldWatch_FiresOnce_WhenAWholeWindowIsSlow()
    {
        var watch = new SlowWorldWatch();
        int fired = 0;
        for (int i = 0; i < 2000; i++)
        {
            if (watch.Add(50f))
            {
                fired++;
            }
        }

        Assert.Equal(1, fired);
        Assert.True(watch.Fired);
    }

    [Fact]
    public void SlowWorldWatch_IgnoresShortHitches_AndResets()
    {
        var watch = new SlowWorldWatch();
        for (int i = 0; i < 4000; i++)
        {
            Assert.False(watch.Add(i % 50 == 0 ? 250f : 16.7f)); // a hitch every 50 frames
        }

        watch.Reset();
        for (int i = 0; i < 300; i++)
        {
            Assert.False(watch.Add(60f)); // 18 s: less than one window
        }

        watch.Reset(); // e.g. a cutscene started — the 18 s are dropped
        for (int i = 0; i < 300; i++)
        {
            Assert.False(watch.Add(60f));
        }

        Assert.False(watch.Fired);
    }

    /// <summary>What a slow card needs at another scale by the rule's own prediction, so the tests hold when the fixed share is moved.</summary>
    private static float GpuFor(float predictedMs, float at)
        => predictedMs / QualityCalibration.ScaledCost(World(Stats(40f, 45f, gpuP90: 1f)), at);

    [Fact]
    public void ASlowCard_DrawsMediumWithTheLargestScaleThatIsPredictedToFit()
    {
        var scales = QualityCalibration.MediumScales;
        Assert.Equal(new[] { 1f, 0.85f, 0.75f, 0.65f }, scales);
        for (int i = 1; i < scales.Count; i++)
        {
            float gpu = GpuFor(QualityCalibration.ScaleDownTargetMs - 0.1f, scales[i]);
            if (gpu > QualityCalibration.ScaleDownGpuMs)
            {
                Assert.Equal(scales[i], QualityCalibration.MediumScale(World(Stats(40f, 45f, gpu)), 1f, Gpu));
            }
        }

        Assert.Equal(0.65f, QualityCalibration.MediumScale(World(Stats(200f, 220f, gpuP90: 200f)), 1f, Gpu)); // nothing fits: the smallest
        Assert.True(QualityCalibration.MediumScale(World(Stats(26f, 30f, gpuP90: 25.1f)), 1f, Gpu) < 1f);
        Assert.Equal(1f, QualityCalibration.MediumScale(World(Stats(26f, 30f, gpuP90: 24.9f)), 1f, Gpu));
    }

    [Fact]
    public void WithoutAGpuTime_TheMedianDecides()
    {
        Assert.True(QualityCalibration.MediumScale(World(Stats(36f, 40f)), 1f, Gpu) < 1f);
        Assert.Equal(1f, QualityCalibration.MediumScale(World(Stats(33f, 60f)), 1f, Gpu)); // 30 fps, held by VSync
        Assert.Equal(1f, QualityCalibration.MediumScale(World(Stats(33.4f, 34f)), 1f, Gpu)); // or by the player's own limit
    }

    /// <summary>A frame rate the player holds at 30 is no slow processor: with room on the card the pixels come back.</summary>
    [Fact]
    public void AFrameRateHeldAtThirty_DoesNotKeepTheScaleDown()
    {
        Assert.Equal(0.75f, QualityCalibration.MediumScale(World(Stats(33.4f, 34f, gpuP90: 8f), scale: 0.65f), 0.65f, Gpu));
        Assert.Equal(0.65f, QualityCalibration.MediumScale(World(Stats(40f, 45f, gpuP90: 8f), scale: 0.65f), 0.65f, Gpu)); // the processor's
    }

    /// <summary>VSync shows 60, 30 or 20 fps, whatever the card really needs. A step up on that number would fall back at the next start,
    /// and again and again: without a GPU time the scale only goes down.</summary>
    [Fact]
    public void WithoutAGpuTime_TheScaleNeverSwings()
    {
        const float refresh = 1000f / 60f;
        Assert.Equal(0.65f, QualityCalibration.MediumScale(World(Stats(refresh, 18f), scale: 0.65f), 0.65f, Gpu));
        for (float whole = 5f; whole <= 80f; whole += 0.5f)
        {
            float scale = 1f;
            for (int start = 0; start < 12; start++)
            {
                float needs = whole * (0.35f + (0.65f * scale * scale));
                float shown = refresh * (float)System.Math.Ceiling(needs / refresh);
                float next = QualityCalibration.MediumScale(World(Stats(shown, shown * 1.1f), scale: scale), scale, Gpu);
                Assert.True(next <= scale, $"{whole} ms: {scale} -> {next}");
                scale = next;
            }
        }
    }

    /// <summary>The first start after the update finds a measurement of the Medium before #4885, which cost more. It must
    /// not make the picture softer; whether the machine is slow, the next measurement says.</summary>
    [Fact]
    public void AMeasurementOfTheMediumBefore_DoesNotShrinkTheNewOne()
    {
        var slow = Stats(28f, 32f, gpuP90: 27f);
        var old = World(slow, scale: 0f); // what a settings file without the field gives
        Assert.False(old.ScaleKnown);
        Assert.Equal(1f, QualityCalibration.MediumScale(old, 1f, Gpu));
        Assert.True(QualityCalibration.MediumScale(World(slow), 1f, Gpu) < 1f);
        Assert.Equal(QualityCalibration.High,
            QualityCalibration.StartStep(QualityCalibration.Medium, true, World(Stats(16.7f, 18f, gpuP90: 3f), scale: 0f), Gpu, string.Empty)); // High as before
    }

    /// <summary>A frame that waits for the processor gains nothing from fewer pixels, and it must not look like room for more either.</summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(0.75f)]
    public void ASlowProcessor_ChangesNothing(float current)
        => Assert.Equal(current, QualityCalibration.MediumScale(World(Stats(50f, 60f, gpuP90: 8f), scale: current), current, Gpu));

    [Fact]
    public void AScale_GoesUpOneStep_AndOnlyWithRoomForIt()
    {
        Assert.Equal(0.75f, QualityCalibration.MediumScale(World(Stats(17f, 20f, gpuP90: 5f), scale: 0.65f), 0.65f, Gpu));
        Assert.Equal(0.85f, QualityCalibration.MediumScale(World(Stats(17f, 20f, gpuP90: 5f), scale: 0.75f), 0.75f, Gpu));
        Assert.Equal(1f, QualityCalibration.MediumScale(World(Stats(17f, 20f, gpuP90: 5f), scale: 0.85f), 0.85f, Gpu));
        Assert.Equal(0.75f, QualityCalibration.MediumScale(World(Stats(22f, 25f, gpuP90: 19.9f), scale: 0.75f), 0.75f, Gpu)); // 0.85 would land above 20 ms
    }

    /// <summary>Start after start on the same machine, also on one whose fixed share is not the rule's: the scale settles, it never
    /// swings between two steps.</summary>
    [Theory]
    [InlineData(0.15f)]
    [InlineData(0.35f)]
    [InlineData(0.55f)]
    public void TheScale_Settles_WhateverTheMachine(float fixedShare)
    {
        for (float whole = 5f; whole <= 80f; whole += 0.5f)
        {
            float scale = 1f;
            var seen = new List<float>();
            for (int start = 0; start < 12; start++)
            {
                float gpu = whole * (fixedShare + ((1f - fixedShare) * scale * scale));
                scale = QualityCalibration.MediumScale(World(Stats(System.Math.Max(16.7f, gpu), gpu * 1.1f, gpu), scale: scale), scale, Gpu);
                seen.Add(scale);
            }

            Assert.Single(seen.Skip(6).Distinct());
        }
    }

    [Fact]
    public void AMeasurementOfAnotherPresetOrAnotherGpu_ShrinksNothing()
    {
        var slow = Stats(60f, 70f, gpuP90: 55f);
        Assert.Equal(1f, QualityCalibration.MediumScale(World(slow, QualityCalibration.High), 1f, Gpu));
        Assert.Equal(1f, QualityCalibration.MediumScale(WorldSampleRecord.None, 1f, Gpu));
        Assert.Equal(0.75f, QualityCalibration.MediumScale(WorldSampleRecord.None, 0.75f, Gpu)); // no news: the last scale stays
        Assert.Equal(1f, QualityCalibration.MediumScale(World(slow, gpu: "Intel(R) UHD Graphics"), 0.65f, Gpu)); // a new card starts with the whole picture
    }

    /// <summary>With fewer pixels every card looks fast: such a sample must not open the door to High.</summary>
    [Fact]
    public void ASampleWithFewerPixels_NeverCountsTowardHigh()
    {
        var fast = Stats(16.7f, 18f, gpuP90: 3f);
        Assert.Equal(QualityCalibration.High, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(fast), Gpu, string.Empty));
        Assert.Equal(QualityCalibration.Medium, QualityCalibration.StartStep(QualityCalibration.Medium, true, World(fast, scale: 0.85f), Gpu, string.Empty));
    }

    /// <summary>A record from a settings file of an older version, or an empty one, was drawn with all pixels, as far as High is asked.</summary>
    [Fact]
    public void ARecordWithoutAScale_IsTheWholePicture()
    {
        Assert.Equal(1f, default(WorldSampleRecord).Scale);
        Assert.Equal(1f, WorldSampleRecord.None.Scale);
    }

    [Theory]
    [InlineData(1f, -1, 0.9f)]
    [InlineData(1f, 1, 1f)]
    [InlineData(0.8f, -1, 0.7f)]
    [InlineData(0.8f, 1, 0.9f)]
    [InlineData(0.85f, -1, 0.8f)] // from an automatic step: the next tenth, in the direction the player pressed
    [InlineData(0.85f, 1, 0.9f)]
    [InlineData(0.75f, -1, 0.7f)]
    [InlineData(0.75f, 1, 0.8f)]
    [InlineData(0.65f, -1, 0.6f)]
    [InlineData(0.65f, 1, 0.7f)]
    [InlineData(0.5f, -1, 0.5f)]
    public void ThePlayersStep_GoesToTheNextTenth(float shown, int direction, float expected)
        => Assert.Equal(expected, QualityCalibration.NextOwnScale(shown, direction, 0.5f), 4);

    [Fact]
    public void AHiddenGpuName_StillMatchesItsOwnMeasurement()
    {
        string key = QualityCalibration.DeviceKey("");
        Assert.Equal(key, QualityCalibration.DeviceKey(null));
        Assert.Equal(Gpu, QualityCalibration.DeviceKey(" " + Gpu + " "));
        var good = World(Stats(16.7f, 17f), gpu: key);
        Assert.Equal(QualityCalibration.High, QualityCalibration.StartStep(QualityCalibration.Medium, true, good, key, string.Empty));
    }

    [Fact]
    public void HintUseful_OnlyWhenSomethingCanBeLowered()
    {
        Assert.True(QualityCalibration.HintUseful(QualityCalibration.Low, 2));
        Assert.True(QualityCalibration.HintUseful(QualityCalibration.Potato, 4));
        Assert.False(QualityCalibration.HintUseful(QualityCalibration.Potato, 2));
    }
}

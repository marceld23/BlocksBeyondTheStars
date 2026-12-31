// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The frame-time statistics of one sample window: the wall-clock median and p90 (what the player feels — CPU,
    /// GPU and VSync together) and, where the platform reports it, the GPU p90 (#3280).</summary>
    public readonly struct FrameSampleStats
    {
        public FrameSampleStats(int frames, float medianMs, float p90Ms, float gpuP90Ms)
        {
            Frames = frames;
            MedianMs = medianMs;
            P90Ms = p90Ms;
            GpuP90Ms = gpuP90Ms;
        }

        /// <summary>Frames in the window.</summary>
        public int Frames { get; }

        /// <summary>Median wall-clock frame time in ms.</summary>
        public float MedianMs { get; }

        /// <summary>90th-percentile wall-clock frame time in ms.</summary>
        public float P90Ms { get; }

        /// <summary>90th-percentile GPU frame time in ms; 0 when the platform reports no GPU time (the browser, an API
        /// without timer queries).</summary>
        public float GpuP90Ms { get; }

        /// <summary>Whether <see cref="GpuP90Ms"/> is a real measurement.</summary>
        public bool HasGpuTime => GpuP90Ms > 0f;

        /// <summary>The statistics of a window. <paramref name="wallMs"/> holds every frame; <paramref name="gpuMs"/> only
        /// the frames that reported a GPU time — fewer than half of the frames counts as "no GPU time" (a driver that
        /// answers now and then is not a measurement). Sorts both lists in place.</summary>
        public static FrameSampleStats From(List<float> wallMs, List<float>? gpuMs)
        {
            if (wallMs == null || wallMs.Count == 0)
            {
                return default;
            }

            wallMs.Sort();
            float gpu = 0f;
            if (gpuMs != null && gpuMs.Count * 2 >= wallMs.Count)
            {
                gpuMs.Sort();
                gpu = Percentile(gpuMs, 0.9f);
            }

            return new FrameSampleStats(wallMs.Count, Percentile(wallMs, 0.5f), Percentile(wallMs, 0.9f), gpu);
        }

        /// <summary>The value at fraction <paramref name="p"/> (0..1) of an ascending list; 0 for an empty one.</summary>
        public static float Percentile(List<float> sorted, float p)
        {
            if (sorted == null || sorted.Count == 0)
            {
                return 0f;
            }

            int i = (int)Math.Floor(p * sorted.Count);
            return sorted[Math.Max(0, Math.Min(sorted.Count - 1, i))];
        }

        public override string ToString()
            => HasGpuTime
                ? $"median {MedianMs:0.0} ms, p90 {P90Ms:0.0} ms, GPU p90 {GpuP90Ms:0.0} ms, {Frames} frames"
                : $"median {MedianMs:0.0} ms, p90 {P90Ms:0.0} ms, no GPU time, {Frames} frames";
    }

    /// <summary>
    /// The rules of the automatic graphics-preset calibration (#1423, #3279–#3283). The preset is an index on the ladder
    /// Potato 0 · Low 1 · Medium 2 · High 3 (the client's <c>QualityPreset</c>). Three moments decide:
    /// <list type="bullet">
    ///   <item><b>Session start</b> (<see cref="StartStep"/>): Medium → High, and only on the strength of a measurement
    ///   taken IN THE WORLD at Medium on this GPU — the menu backdrop is a space scene without terrain, SSAO, shadow
    ///   cascades or grass and says nothing about what High costs (#3281). The step lands before the first frame of the
    ///   session, never during play. The same measurement decides with how many pixels a slow graphics card draws
    ///   Medium (<see cref="MediumScale"/>, #4887).</item>
    ///   <item><b>Shell sample</b> (<see cref="ShellStep"/>): splash, intro and main menu step one notch down when the device
    ///   struggles even there, and up — at most to Medium — when there is headroom.</item>
    ///   <item><b>World</b>: the measurement is only recorded for the next start; a slow world never lowers a preset
    ///   by itself, it only earns the player a hint (<see cref="SlowWorldWatch"/>, #3282).</item>
    /// </list>
    /// Step-ups read the GPU time where the platform reports it (#3280); wall-clock frames are VSync-capped and often
    /// CPU-bound, so they only say "hits the display rate". Step-downs read the wall-clock median: what the player feels.
    /// </summary>
    public static class QualityCalibration
    {
        public const int Potato = 0;
        public const int Low = 1;
        public const int Medium = 2;
        public const int High = 3;

        /// <summary>Median worse than 25 fps: the device is struggling → one notch down.</summary>
        public const float StepDownMedianMs = 40f;

        /// <summary>Without GPU time: ≥ 90 % of the (VSync-capped) frames hit the 60 Hz budget → headroom for more.</summary>
        public const float StepUpP90Ms = 18f;

        /// <summary>The frame budget the calibration aims for: 60 fps.</summary>
        public const float FrameBudgetMs = 1000f / 60f;

        /// <summary>Share of <see cref="FrameBudgetMs"/> the GPU may fill after a step up (a margin for heavier places
        /// than the measured one: a jungle, a settlement at night, rain).</summary>
        public const float GpuBudgetShare = 0.8f;

        /// <summary>With GPU time, a step up also needs the wall-clock median at or under this — a CPU that already misses
        /// 50 fps gains nothing from a heavier preset (High adds CPU work too: grass shells, decals, the room probe).</summary>
        public const float CpuMedianLimitMs = 20f;

        /// <summary>GPU time of High relative to Medium in the same world spot (#3283). PerfProbe 2026-12-31 on the reference
        /// laptop, with the lighter Medium of #4885, measured 2.3 × standing and on open ground and 2.7 × walking (GPU p90). The
        /// factor lies at the top end, because a world sample is mostly taken while the player walks. The runs, the machine and
        /// the numbers: docs/developer/ADVANCED_GRAPHICS.md § "Automatic preset calibration".</summary>
        public const float HighGpuCostFactor = 2.7f;

        /// <summary>The shares of the 3D picture's width and height that a slow graphics card may draw Medium with (#4887), from the
        /// whole one down. The interface is never drawn smaller.</summary>
        public static readonly IReadOnlyList<float> MediumScales = new[] { 1f, 0.85f, 0.75f, 0.65f };

        /// <summary>The share of Medium's GPU time that does not hang on the number of pixels (shadow maps, vertices). Measured on a Radeon
        /// 780M on 2026-12-31: half the pixels saved 14.1 of 48.9 ms, so 58 % hangs on them.</summary>
        public const float FixedGpuShare = 0.42f;

        /// <summary>A GPU p90 above this (40 fps) is too slow for the scale it was measured at.</summary>
        public const float ScaleDownGpuMs = 25f;

        /// <summary>With a GPU time: a median above this (30 fps) is a slow frame, whoever is to blame.</summary>
        public const float ScaleDownMedianMs = 1000f / 30f;

        /// <summary>Without a GPU time: a median above this is too slow. A little more than 30 fps take, or a frame rate that VSync or the
        /// player's own limit holds at 30 would count as slow.</summary>
        public const float ScaleDownMedianOnlyMs = 35f;

        /// <summary>A slow frame whose GPU p90 lies below this waits for the processor; fewer pixels would not help it.</summary>
        public const float SlowCpuGpuMs = 20f;

        /// <summary>The time a scale has to be predicted at on the way down, and on the way up. A step up lands well below where a step down
        /// begins, so the scale does not swing from start to start.</summary>
        public const float ScaleDownTargetMs = 22f, ScaleUpTargetMs = 20f;

        /// <summary>True for a software rasterizer: such a device never steps up.</summary>
        public static bool IsSoftwareRenderer(string? deviceName)
        {
            if (string.IsNullOrEmpty(deviceName))
            {
                return false;
            }

            return Contains(deviceName, "Microsoft Basic Render") || Contains(deviceName, "llvmpipe")
                || Contains(deviceName, "softpipe") || Contains(deviceName, "SwiftShader");
        }

        /// <summary>The name under which a GPU is remembered. A platform that hides the adapter name (a privacy-masked
        /// browser) gets a fixed stand-in, so its measurement still matches the next session.</summary>
        public static string DeviceKey(string? deviceName)
            => string.IsNullOrWhiteSpace(deviceName) ? "(unnamed GPU)" : deviceName.Trim();

        /// <summary>Whether a step up is allowed at all this session: not on a software renderer, not on battery.</summary>
        public static bool MayStepUp(string? deviceName, bool onBattery) => !onBattery && !IsSoftwareRenderer(deviceName);

        /// <summary>The shell sample's verdict: one notch down when even the menu struggles, one notch up — never past
        /// Medium — when there is headroom and stepping up is allowed; otherwise the preset stays.</summary>
        public static int ShellStep(int preset, FrameSampleStats shell, bool mayStepUp)
        {
            if (shell.Frames == 0)
            {
                return preset;
            }

            if (shell.MedianMs > StepDownMedianMs && preset > Potato)
            {
                return preset - 1;
            }

            if (mayStepUp && preset < Medium && HasHeadroom(shell, 1f))
            {
                return preset + 1;
            }

            return preset;
        }

        /// <summary>Whether a window leaves room for a preset that costs <paramref name="gpuCostFactor"/> times the GPU time
        /// of the measured one. With GPU time: that GPU time fits the budget share and the CPU is not already struggling.
        /// Without: the VSync-capped p90 hits the 60 Hz budget (the factor cannot be applied to a capped number).</summary>
        public static bool HasHeadroom(FrameSampleStats s, float gpuCostFactor)
        {
            if (s.Frames == 0)
            {
                return false;
            }

            if (s.HasGpuTime)
            {
                return s.GpuP90Ms * gpuCostFactor <= FrameBudgetMs * GpuBudgetShare && s.MedianMs <= CpuMedianLimitMs;
            }

            return s.P90Ms < StepUpP90Ms;
        }

        /// <summary>Whether a world measurement taken at Medium shows room for High.</summary>
        public static bool WorldAllowsHigh(FrameSampleStats world) => HasHeadroom(world, HighGpuCostFactor);

        /// <summary>The session-start step (#3281): Medium → High when the last world measurement was taken at Medium on
        /// THIS GPU, shows room for High, and High was not already rejected on this GPU. Anything else keeps the preset.</summary>
        public static int StartStep(int preset, bool mayStepUp, WorldSampleRecord world, string? deviceName, string? highRejectedOn)
        {
            if (!mayStepUp || preset != Medium || world.Preset != Medium || world.Scale < 0.999f)
            {
                return preset; // a sample with fewer pixels says nothing about High with all of them
            }

            if (!SameDevice(world.DeviceName, deviceName) || SameDevice(highRejectedOn, deviceName))
            {
                return preset;
            }

            return WorldAllowsHigh(world.Stats) ? High : preset;
        }

        /// <summary>With which share of the 3D picture's width and height the coming session draws Medium (#4887): fewer pixels when the
        /// last world measurement at Medium on THIS GPU was too slow, more again when its GPU time shows room. On another GPU the whole
        /// picture: what the last one could not do says nothing about this one.</summary>
        /// <param name="world">The last world measurement, with the scale it was taken at.</param>
        /// <param name="current">The scale of the last session.</param>
        /// <param name="deviceName">This session's GPU.</param>
        public static float MediumScale(WorldSampleRecord world, float current, string? deviceName)
        {
            if (world.Preset != Medium || world.Stats.Frames == 0 || !world.ScaleKnown)
            {
                return current; // without its scale it is a sample of the Medium before #4885, which cost more
            }

            if (!SameDevice(world.DeviceName, deviceName))
            {
                return MediumScales[0];
            }

            var s = world.Stats;
            if (s.HasGpuTime && s.MedianMs > ScaleDownMedianMs && s.GpuP90Ms < SlowCpuGpuMs)
            {
                return current;
            }

            if (ScaleTooDear(s))
            {
                return LargestScaleWithin(world, ScaleDownTargetMs);
            }

            if (!s.HasGpuTime)
            {
                return current; // VSync holds the median at the display's rate, so it never shows how much room there is
            }

            float next = NextLargerScale(current);
            return next > current && ScaledCost(world, next) <= ScaleUpTargetMs ? next : current;
        }

        /// <summary>Whether a world measurement asks for fewer pixels.</summary>
        public static bool ScaleTooDear(FrameSampleStats s)
            => s.Frames > 0 && (s.HasGpuTime ? s.GpuP90Ms > ScaleDownGpuMs : s.MedianMs > ScaleDownMedianOnlyMs);

        /// <summary>What the measured frame would cost at another scale, in ms: the GPU time, or the median where there is none.</summary>
        public static float ScaledCost(WorldSampleRecord world, float scale)
        {
            float pixels = (scale * scale) / (world.Scale * world.Scale);
            float cost = world.Stats.HasGpuTime ? world.Stats.GpuP90Ms : world.Stats.MedianMs;
            return cost * (FixedGpuShare + ((1f - FixedGpuShare) * pixels));
        }

        /// <summary>The player's next 3D resolution, a tenth away from <paramref name="shown"/> — which may be one of
        /// <see cref="MediumScales"/> and lie between two tenths.</summary>
        public static float NextOwnScale(float shown, int direction, float least)
        {
            const double Even = 0.001; // 0.8f is not quite eight tenths
            double tenths = direction < 0 ? Math.Ceiling((shown * 10.0) - Even) - 1.0 : Math.Floor((shown * 10.0) + Even) + 1.0;
            return (float)Math.Max(least, Math.Min(1.0, tenths / 10.0));
        }

        private static float LargestScaleWithin(WorldSampleRecord world, float targetMs)
        {
            foreach (float scale in MediumScales)
            {
                if (ScaledCost(world, scale) <= targetMs)
                {
                    return scale;
                }
            }

            return MediumScales[MediumScales.Count - 1];
        }

        private static float NextLargerScale(float current)
        {
            for (int i = MediumScales.Count - 1; i >= 0; i--)
            {
                if (MediumScales[i] > current + 0.001f)
                {
                    return MediumScales[i];
                }
            }

            return current;
        }

        /// <summary>True when a shell step left High: the GPU is remembered so High is not tried on it again.</summary>
        public static bool RejectsHigh(int before, int after) => before == High && after < High;

        /// <summary>Whether a "the game runs slowly" hint can suggest anything: a lower preset, or a shorter view distance
        /// than two chunks.</summary>
        public static bool HintUseful(int preset, int viewDistanceChunks) => preset > Potato || viewDistanceChunks > 2;

        private static bool SameDevice(string? a, string? b)
            => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.Equals(a, b, StringComparison.Ordinal);

        private static bool Contains(string haystack, string needle)
            => haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>A world measurement kept for the next session start (#3281): the preset it was taken on, its statistics,
    /// the GPU that rendered it, and with how many pixels.</summary>
    public readonly struct WorldSampleRecord
    {
        private readonly float _scale;

        public WorldSampleRecord(int preset, FrameSampleStats stats, string? deviceName, float scale = 1f)
        {
            Preset = preset;
            Stats = stats;
            DeviceName = deviceName ?? string.Empty;
            _scale = scale;
        }

        /// <summary>False for a measurement of a version that did not write its scale down (#4887).</summary>
        public bool ScaleKnown => _scale > 0f;

        /// <summary>The share of the 3D picture's width and height that was drawn; 1 = all of it, also where it is not known (#4887).</summary>
        public float Scale => ScaleKnown ? _scale : 1f;

        /// <summary>The preset it was measured on; -1 = no measurement.</summary>
        public int Preset { get; }

        public FrameSampleStats Stats { get; }

        public string DeviceName { get; }

        /// <summary>No measurement yet.</summary>
        public static WorldSampleRecord None => new WorldSampleRecord(-1, default, string.Empty);
    }

    /// <summary>
    /// The slow-world watchdog (#3282): collects wall-clock frame times in tumbling windows of
    /// <see cref="WindowSeconds"/> and fires once when a whole window ran at a median slower than
    /// <see cref="SlowMedianMs"/> (under 25 fps). A short hitch moves no median; <see cref="Reset"/> drops a half-filled
    /// window when the world stops counting (loading, a cutscene, the space view). It only ever triggers a hint — it never
    /// changes a setting.
    /// </summary>
    public sealed class SlowWorldWatch
    {
        public const float WindowSeconds = 30f;
        public const float SlowMedianMs = 40f;

        private readonly List<float> _frames = new List<float>(2048);
        private float _seconds;

        /// <summary>True once the hint fired; it stays fired for the rest of the session.</summary>
        public bool Fired { get; private set; }

        /// <summary>Drops the window in progress.</summary>
        public void Reset()
        {
            _frames.Clear();
            _seconds = 0f;
        }

        /// <summary>Adds one frame; true exactly once, on the frame that closes the first slow window.</summary>
        public bool Add(float frameMs)
        {
            if (Fired || frameMs <= 0f)
            {
                return false;
            }

            _frames.Add(frameMs);
            _seconds += frameMs / 1000f;
            if (_seconds < WindowSeconds)
            {
                return false;
            }

            _frames.Sort();
            bool slow = FrameSampleStats.Percentile(_frames, 0.5f) > SlowMedianMs;
            Reset();
            if (slow)
            {
                Fired = true;
            }

            return slow;
        }
    }
}

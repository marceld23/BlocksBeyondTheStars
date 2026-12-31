// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The persisted state of the automatic preset calibration (#3281): the last world measurement, which the next
    /// session start reads to decide Medium → High and with how many pixels Medium is drawn (#4887), and the GPU on which High
    /// was already rejected.</summary>
    public sealed partial class ClientSettings
    {
        /// <summary>The preset the last world measurement was taken on; -1 = none yet. Only written while
        /// <see cref="PresetAuto"/> is set.</summary>
        public int AutoWorldPreset = -1;

        /// <summary>Its wall-clock median and p90 and its GPU p90 (0 = the platform reported no GPU time), in ms.</summary>
        public float AutoWorldMedianMs;
        public float AutoWorldP90Ms;
        public float AutoWorldGpuP90Ms;
        public int AutoWorldFrames;

        /// <summary>The GPU (<c>SystemInfo.graphicsDeviceName</c>) that rendered it — another GPU ignores the measurement.</summary>
        public string AutoWorldGpu = "";

        /// <summary>The 3D resolution it was drawn at, as a share of the screen's; 0 = not written down, a measurement from before the lighter
        /// Medium (#4885). Such a one does not shrink the picture (<see cref="WorldSampleRecord.ScaleKnown"/>).</summary>
        public float AutoWorldScale;

        /// <summary>The 3D resolution the calibration chose for Medium on a slow graphics card (#4887), as a share of the screen's; 1 = all
        /// of it. Read it through <see cref="AutoScaleNow"/>.</summary>
        public float AutoRenderScale = 1f;

        /// <summary>The player has moved the 3D resolution, perhaps back to 100 %: from then on it is theirs, and the automatic one stays away.</summary>
        public bool RenderScaleByHand;

        /// <summary>Whether the calibration may choose the 3D resolution: it chose the preset too, that is Medium, the player left the 3D
        /// resolution alone, and it is a desktop computer. Never on a probe or capture run, whose pictures would shrink.</summary>
        public bool AutoScaleAllowed => PresetAuto && Preset == QualityPreset.Medium && !RenderScaleByHand && RenderScale > 0.999f
            && HighDetails.DesktopClass && AutoQualityCalibrator.Enabled;

        /// <summary>The automatic share of the 3D resolution in effect; 1 = none.</summary>
        public float AutoScaleNow => AutoScaleAllowed
            ? UnityEngine.Mathf.Clamp(AutoRenderScale, QualityCalibration.MediumScales[QualityCalibration.MediumScales.Count - 1], 1f)
            : 1f;

        /// <summary>The player's own 3D resolution times the automatic one.</summary>
        public float DrawnScale => UnityEngine.Mathf.Clamp(RenderScale, RenderScaleMin, 1f) * AutoScaleNow;

        /// <summary>The GPU on which the menu calibration had to step down from High: High is not tried again on it.</summary>
        public string AutoHighRejectedGpu = "";

        /// <summary>The stored world measurement as the calibration rules read it.</summary>
        public WorldSampleRecord AutoWorldSample => AutoWorldPreset < 0
            ? WorldSampleRecord.None
            : new WorldSampleRecord(AutoWorldPreset,
                new FrameSampleStats(AutoWorldFrames, AutoWorldMedianMs, AutoWorldP90Ms, AutoWorldGpuP90Ms), AutoWorldGpu, AutoWorldScale);

        /// <summary>Keeps a world measurement for the next session start.</summary>
        public void RecordWorldSample(QualityPreset preset, FrameSampleStats stats, string gpu, float scale)
        {
            AutoWorldPreset = (int)preset;
            AutoWorldScale = scale;
            AutoWorldMedianMs = stats.MedianMs;
            AutoWorldP90Ms = stats.P90Ms;
            AutoWorldGpuP90Ms = stats.GpuP90Ms;
            AutoWorldFrames = stats.Frames;
            AutoWorldGpu = gpu ?? "";
        }
    }
}

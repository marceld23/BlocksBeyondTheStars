// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the tree crowns cost while they are drawn, frame by frame (diagnostics: PerfProbe writes one line per phase). Filled by
    /// <see cref="CrownTufts"/>'s once-a-frame step with the numbers of the frame before.
    /// </summary>
    public static class CrownWorkStats
    {
        private static double _clusters, _reach, _view, _buildMs;
        private static int _frames, _builds;
        private static float _leastMid, _worstBuildMs, _worstFrameMs, _frameMs, _near, _mid;

        /// <summary>One window's numbers; the averages are per frame.</summary>
        [Serializable]
        public sealed class Window
        {
            public float clusters, tuftFacesInReach, tuftFacesInView;
            public float nearRange, middleRange, leastMiddleRange; // metres: at the window's end, and the least within it
            public int tuftBuilds;
            public float tuftBuildMs, tuftBuildWorstMs, tuftBuildWorstFrameMs; // worst: the longest one chunk, or all of them, held a frame

            public override string ToString()
                => $"crowns: {clusters:0} clusters a frame; tufts: {tuftFacesInReach:0} faces in reach, {tuftFacesInView:0} submitted in view; "
                   + $"near range {nearRange:0.0} m, middle range {middleRange:0.0} m (least {leastMiddleRange:0.0} m); "
                   + $"tuft builds: {tuftBuilds} in {tuftBuildMs:0.00} ms, worst chunk {tuftBuildWorstMs:0.00} ms, worst frame {tuftBuildWorstFrameMs:0.00} ms";
        }

        /// <summary>The frame before this one: what was submitted, and the ranges it was drawn with.</summary>
        public static void AddFrame(int clusters, int facesInReach, int facesInView, float nearRange, float middleRange)
        {
            _leastMid = _frames == 0 ? middleRange : Mathf.Min(_leastMid, middleRange);
            _frames++;
            _clusters += clusters;
            _reach += facesInReach;
            _view += facesInView;
            _near = nearRange;
            _mid = middleRange;
            _worstFrameMs = Mathf.Max(_worstFrameMs, _frameMs);
            _frameMs = 0f;
        }

        /// <summary>A chunk's tufts were built, or a part of them (main thread).</summary>
        public static void AddBuild(float ms, bool done)
        {
            _builds += done ? 1 : 0;
            _buildMs += ms;
            _frameMs += ms;
            _worstBuildMs = Mathf.Max(_worstBuildMs, ms);
        }

        public static void Reset()
        {
            _clusters = _reach = _view = _buildMs = 0d;
            _frames = _builds = 0;
            _worstBuildMs = _worstFrameMs = _frameMs = 0f;
        }

        public static Window Snapshot()
        {
            double frames = Math.Max(1, _frames);
            return new Window
            {
                clusters = (float)(_clusters / frames),
                tuftFacesInReach = (float)(_reach / frames),
                tuftFacesInView = (float)(_view / frames),
                nearRange = _near,
                middleRange = _mid,
                leastMiddleRange = _leastMid,
                tuftBuilds = _builds,
                tuftBuildMs = (float)_buildMs,
                tuftBuildWorstMs = _worstBuildMs,
                tuftBuildWorstFrameMs = Mathf.Max(_worstFrameMs, _frameMs),
            };
        }
    }
}

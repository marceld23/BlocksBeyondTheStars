// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The shape of a flame on its card (#4518), as the <c>BlockFlame</c> shader draws it per pixel — the same formulas
    /// here in plain code, so the headless suite can check what no test can see in a shader: that the flame is a teardrop
    /// that stands on its foot, is hottest low on its axis, frays into tongues toward the tip and leaves the card's
    /// corners empty. <b>Change both together</b>: <c>BbtsFlameHeat</c> in <c>Shaders/BlockFlame.shader</c> is this.
    /// <para>
    /// The card's frame: <c>x</c> runs −1..1 across it, <c>y</c> 0..1 from the foot to the tip. <c>noise</c> (0..1, mean
    /// about 0.5) is the scrolling noise read at the pixel, <c>sway</c> (−1..1) the slow sideways drift of the tip.
    /// </para>
    /// </summary>
    public static class FlameShape
    {
        /// <summary>Heat below this draws nothing; from <see cref="AlphaFull"/> the flame is solid.</summary>
        public const float AlphaFrom = 0.06f, AlphaFull = 0.34f;

        /// <summary>Half the flame's width at height <paramref name="y"/>, in the card's x units: wide low down, a point
        /// at the top, and a little drawn in at the very foot so it reads as rounded.</summary>
        public static float HalfWidth(float y)
        {
            y = Clamp01(y);
            float teardrop = 0.86f * (float)Math.Pow(1f - y, 0.62);
            return teardrop * (0.72f + (0.28f * Smooth(0f, 0.18f, y)));
        }

        /// <summary>The heat of the flame at a pixel: about 1 in the core, 0 at the outline, below 0 outside. The noise
        /// counts for little at the foot and for much at the tip, which is what tears the tip into tongues.</summary>
        public static float Heat(float x, float y, float noise, float sway)
        {
            y = Clamp01(y);
            float xs = x + (sway * 0.22f * y * y); // the tip sways, the foot stands
            float body = 1f - (Math.Abs(xs) / Math.Max(HalfWidth(y), 0.001f));
            float heat = (body * (1.15f - (0.55f * y))) + ((noise - 0.5f) * (0.45f + (1.5f * y))) - (0.1f * y);
            return heat * Smooth(0f, 0.07f, y); // a soft foot instead of a cut line
        }

        /// <summary>How solid the flame is at that heat, 0..1.</summary>
        public static float Alpha(float heat) => Smooth(AlphaFrom, AlphaFull, heat);

        private static float Smooth(float e0, float e1, float v)
        {
            float t = Clamp01((v - e0) / (e1 - e0));
            return t * t * (3f - (2f * t));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}

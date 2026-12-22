// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The magnification steps of the binoculars: lowered, then ×2, ×3.3 and ×6 — and with Eagle Eyes (#4536) one or two
    /// stronger ones on top, up to what the eyes allow. Unity-free for the client tests.</summary>
    public static class OpticSteps
    {
        private static readonly float[] Steps = { 1f, 2f, 3.3f, BodyPageModel.BaseZoom, 8f, 10f };

        /// <summary>How many steps the wheel of clicks has (the lowered one included) for eyes that go up to
        /// <paramref name="bodyZoom"/> (0 = no cyber eyes).</summary>
        public static int Count(float bodyZoom)
        {
            float top = Math.Max(BodyPageModel.BaseZoom, bodyZoom);
            int n = 0;
            while (n < Steps.Length && Steps[n] <= top + 0.001f)
            {
                n++;
            }

            return n;
        }

        /// <summary>The step after <paramref name="step"/>, wrapping back to lowered after the strongest.</summary>
        public static int Next(int step, float bodyZoom) => (step + 1) % Count(bodyZoom);

        /// <summary>The magnification of a step.</summary>
        public static float Magnification(int step) => Steps[Math.Max(0, Math.Min(Steps.Length - 1, step))];

        /// <summary>The last step there can be.</summary>
        public static int Last => Steps.Length - 1;
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>The magnification steps of the binoculars: lowered, then three steps up to the strongest — ×2, ×3.3, ×6 with
    /// plain eyes, ×2, half, full with Eagle Eyes (#4541: 2 · 4 · 8 and 2 · 5 · 10, so stronger eyes cost no extra click).
    /// Unity-free for the client tests.</summary>
    public static class OpticSteps
    {
        /// <summary>How many steps the wheel of clicks has, the lowered one included — the same with every eyes.</summary>
        public const int Count = 4;

        /// <summary>The step after <paramref name="step"/>, wrapping back to lowered after the strongest.</summary>
        public static int Next(int step) => (step + 1) % Count;

        /// <summary>The magnification of a step for eyes that go up to <paramref name="bodyZoom"/> (0 = no cyber eyes).</summary>
        public static float Magnification(int step, float bodyZoom)
        {
            bool eagle = bodyZoom > BodyPageModel.BaseZoom;
            return step switch
            {
                <= 0 => 1f,
                1 => 2f,
                2 => eagle ? bodyZoom / 2f : 3.3f,
                _ => eagle ? bodyZoom : BodyPageModel.BaseZoom,
            };
        }
    }
}

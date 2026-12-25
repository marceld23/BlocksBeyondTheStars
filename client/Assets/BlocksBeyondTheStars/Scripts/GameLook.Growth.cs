// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living ground on a desktop client on Medium and High: the small growth in groups (<see cref="GrassClumps"/>,
    /// GrassClumps.Growth.cs) and the grass that parts for whoever walks through it (<see cref="GroundPush"/>). Low, Potato, the
    /// browser and phones run neither: the grass clumps' own range is 0 there, and both hang on it.
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>Measurement switches like the ones of <see cref="LookProbe"/>, which sets them by their tokens (all off in
        /// play). The even sprinkle of tufts and pebbles and the even meadow, as before the groups: <c>growth=off</c>.</summary>
        public static bool GrowthOff;

        /// <summary>Grass and plants stand still when somebody walks through them: <c>push=off</c>.</summary>
        public static bool PushOff;

        /// <summary>The small things around the leaders of a group are drawn over this share of the range: a low tuft or a chip is a
        /// few pixels beyond it, and there are four times as many of them.</summary>
        private static float GrowthFillShare => GrowthThin ? 0.55f : 0.43f;

        private static float _growthAdapt = 1f;

        /// <summary>True: the ground wears the growth in groups instead of the even sprinkle. Follows the player's "Ground
        /// details" setting, so whoever turned the small things off gets none back.</summary>
        public static bool Growth => !GrowthOff && GroundScatter.Enabled && GroundCover && GrassRangeNow > 0f;

        /// <summary>How far the leaders of a group (the tallest thing of each cell of its heart) are drawn right now, in metres
        /// (0 = none): 60 on High and 24 on Medium, times the budget's factor. From a rise of some ten metres the nearest open ground
        /// in view is 11 to 32 m away, and in half of such views most of it lies beyond 40 m: with that range the groups there had
        /// already shrunk into the ground.</summary>
        public static float GrowthRangeNow => Growth ? (GrowthThin ? 24f : 60f) * _growthAdapt : 0f;

        /// <summary>How far the rest of a group is drawn right now, in metres: 26 on High, 13 on Medium.</summary>
        public static float GrowthFillRangeNow => GrowthRangeNow * GrowthFillShare;

        /// <summary>How far a group stands on its dark foot, in metres: High only (0 = none).</summary>
        public static float GrowthFootRangeNow => GrowthThin ? 0f : Mathf.Min(32f, GrowthRangeNow);

        /// <summary>The thinner growth: about a third of the things per group (every preset below High).</summary>
        public static bool GrowthThin => FxKit.Preset != QualityPreset.High;

        /// <summary>The most things a frame may submit (before the shader drops the ones out of range).</summary>
        public static int GrowthBudget => GrowthThin ? 1200 : 4500;

        /// <summary>Keeps the growth inside <see cref="GrowthBudget"/>, asked every few frames with what is submitted: the slow
        /// steps of <see cref="AdaptPlantRange"/>, so a rocky wood pulls its range in without a visible line. True = the range
        /// moved.</summary>
        public static bool AdaptGrowthRange(int submitted)
        {
            float before = _growthAdapt;
            if (submitted > GrowthBudget)
            {
                _growthAdapt = Mathf.Max(0.5f, before * 0.96f);
            }
            else if (submitted < GrowthBudget * 0.8f)
            {
                _growthAdapt = Mathf.Min(1f, before * 1.02f);
            }

            return !Mathf.Approximately(_growthAdapt, before);
        }
    }
}

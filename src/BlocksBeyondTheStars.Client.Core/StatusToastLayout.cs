// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The box of the HUD's status toast (#4384, #4385), in HUD units. The toast was one line that never wrapped on a plate
    /// capped at the lane's width: about a hundred German messages stuck out of it, the longest past both screen edges. A
    /// message now wraps at the lane's width and the box grows downwards; one that fits on a line looks as it always did.
    /// Unity-free: the text's measurements come from the caller, so the game and its headless test share the rule.
    /// </summary>
    public static class StatusToastLayout
    {
        /// <summary>The toast's top edge: under the achievement banner (64…150) and the boss bar (156…206), with room for
        /// <see cref="MaxH"/> above the crosshair (432).</summary>
        public const float Top = 268f;

        /// <summary>The lane's width, and the least it keeps beside the touch controls.</summary>
        public const float LaneW = 840f, MinLaneW = 560f;

        /// <summary>The text size, and the smallest it shrinks to when a message needs more than <see cref="MaxLines"/>.</summary>
        public const float FontSize = 16f, MinFontSize = 11f;

        /// <summary>The height of a one-line toast's text box.</summary>
        public const float LineH = 24f;

        /// <summary>Lines a message may take at <see cref="FontSize"/>; a longer one (an admin's free text, the base wall
        /// report) shrinks into the same box. Our own messages stay within <see cref="TextLines"/>.</summary>
        public const int MaxLines = 5;

        /// <summary>The lines a message of ours may take in any language (StatusToastTextTests).</summary>
        public const int TextLines = 4;

        /// <summary>What a box is higher than its text.</summary>
        public const float PadH = 4f;

        /// <summary>The tallest box.</summary>
        public const float MaxH = (MaxLines * FontSize * ButtonLabelFit.LineHeightEm) + PadH;

        /// <summary>Kept free beside a wrapped line, so a rounding difference between measuring and drawing cannot push its
        /// last word onto a line of its own.</summary>
        public const float WrapSlack = 4f;

        private const int BalanceSteps = 7; // 420 units halved seven times: about 3 units

        /// <summary>The text's box; <see cref="Shrink"/> when the text must get smaller to fit it.</summary>
        public readonly struct Box
        {
            public Box(float width, float height, bool shrink)
            {
                Width = width;
                Height = height;
                Shrink = shrink;
            }

            public float Width { get; }

            public float Height { get; }

            public bool Shrink { get; }
        }

        /// <summary>
        /// The box for a text that is <paramref name="oneLineWidth"/> wide on one line and <paramref name="heightAt"/> high
        /// when wrapped at a width. A wrapped text takes the narrowest box that needs no more lines, so its lines come out
        /// about equally long instead of leaving one word alone on the last.
        /// </summary>
        public static Box Fit(float oneLineWidth, float laneWidth, Func<float, float> heightAt)
        {
            if (heightAt == null)
            {
                throw new ArgumentNullException(nameof(heightAt));
            }

            float room = laneWidth - WrapSlack;
            float height = heightAt(room);
            if (height + PadH > MaxH + 0.5f)
            {
                return new Box(laneWidth, MaxH, true);
            }

            float width = oneLineWidth > room ? BalancedWidth(room, height, heightAt) + WrapSlack : laneWidth;
            return new Box(width, Math.Max(LineH, height + PadH), false);
        }

        private static float BalancedWidth(float room, float height, Func<float, float> heightAt)
        {
            float tooNarrow = room / 2f, fits = room; // under half the width a wrapped text always takes another line
            for (int i = 0; i < BalanceSteps; i++)
            {
                float mid = (tooNarrow + fits) / 2f;
                if (heightAt(mid) <= height + 0.5f)
                {
                    fits = mid;
                }
                else
                {
                    tooNarrow = mid;
                }
            }

            return fits;
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the pad's two triggers ask for while they mine and place.</summary>
    [Flags]
    public enum PadTriggerPull
    {
        None = 0,

        /// <summary>The right trigger (RT): mine / attack.</summary>
        Mine = 1,

        /// <summary>The left trigger (LT): place / use.</summary>
        Place = 2,
    }

    /// <summary>
    /// Which trigger is pulled (#1220, #4571). Two sources: the two triggers read APART (XInput on Windows, 0..1 each), and
    /// the legacy Input Manager's one combined axis, where only the sign tells the sides apart and both together cancel each
    /// other out. That sign was an assumption, and Justus' report (2026-12-23: "when I press the left trigger I hear the
    /// drill") is what it looks like when it is wrong. So the separate values decide wherever they exist, and the combined
    /// axis is only the fallback (the browser, native Linux, a pad Windows sees through DirectInput alone).
    /// </summary>
    public static class PadTriggers
    {
        /// <summary>How far a trigger must travel before it counts. Deliberately generous: a pad's resting value differs.</summary>
        public const float Threshold = 0.5f;

        /// <summary>The triggers read apart, 0 (released) … 1 (pulled).</summary>
        public static PadTriggerPull FromSeparate(float left, float right)
            => (right >= Threshold ? PadTriggerPull.Mine : PadTriggerPull.None)
               | (left >= Threshold ? PadTriggerPull.Place : PadTriggerPull.None);

        /// <summary>The one combined axis, −1..1: negative = right trigger, positive = left trigger.</summary>
        public static PadTriggerPull FromCombined(float axis)
            => axis <= -Threshold ? PadTriggerPull.Mine
                : axis >= Threshold ? PadTriggerPull.Place
                : PadTriggerPull.None;
    }
}

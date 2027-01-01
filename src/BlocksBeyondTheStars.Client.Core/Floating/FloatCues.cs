// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Floating
{
    /// <summary>What a floating item sounds like (#4928): the clips by its pattern, never by the item's key.</summary>
    public static class FloatCues
    {
        /// <summary>The stones fly together.</summary>
        public const string Gather = "aquaris_gather";

        /// <summary>They are in their places.</summary>
        public const string Click = "aquaris_click";

        /// <summary>The loop of a turning cone.</summary>
        public const string ConeHum = "aquaris_cone_hum";

        /// <summary>The sound of a shot, or null for an item that has none of its own.</summary>
        public static string? Shot(HeldFloatProperties? shape) => shape?.Pattern switch
        {
            HeldFloatProperties.Ring => "aquaris_ring_shot",
            HeldFloatProperties.Triangle => "aquaris_triangle_shot",
            _ => null,
        };

        /// <summary>The loop while it digs; null = the ordinary drill's.</summary>
        public static string? Digging(HeldFloatProperties? shape) => shape?.Pattern == HeldFloatProperties.Cone ? ConeHum : null;
    }
}

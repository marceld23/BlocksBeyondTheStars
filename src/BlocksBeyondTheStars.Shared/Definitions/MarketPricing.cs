// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The trader discount (#3292, the flower set) as the whole percent the server sends and the client shows, so both read
/// the same number. What the discount does to a price is <see cref="MarketMath"/> (epic #4243: it lowers what the player
/// pays at a counter, never what a counter pays the player).
/// </summary>
public static class MarketPricing
{
    /// <summary>A discount as the whole percent the server sends (<c>TraderDiscountInfo.Percent</c>), 0..100.</summary>
    public static int ToPercent(float discount) => (int)Math.Round(Math.Clamp(discount, 0f, 1f) * 100.0, MidpointRounding.AwayFromZero);

    /// <summary>The discount of a whole percent — what the server prices with and the client shows, so both read the same
    /// number.</summary>
    public static float FromPercent(int percent) => Math.Clamp(percent, 0, 100) / 100f;
}

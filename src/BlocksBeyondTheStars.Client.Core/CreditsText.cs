// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How an amount of credits (epic #4243) reads on every screen — one place, so the wallet, a price, a purse
    /// and a feed line never write the same number in two ways. The unit is a locale text (<see cref="UnitKey"/>, "Cr").</summary>
    public static class CreditsText
    {
        /// <summary>The locale key of the unit behind an amount ("Cr").</summary>
        public const string UnitKey = "ui.wallet.unit";

        /// <summary>The locale key of the currency's name ("Credits").</summary>
        public const string NameKey = "ui.wallet.name";

        /// <summary>An amount with its unit: "35 Cr" (a no-break space, so a price never wraps between number and unit).</summary>
        public static string Amount(int credits, string unit)
            => credits.ToString(CultureInfo.InvariantCulture) + " " + unit;

        /// <summary>A change of the wallet for the feed: "+35 Cr" for a gain, "−60 Cr" (a real minus sign) for a loss.</summary>
        public static string Signed(int delta, string unit)
            => (delta < 0 ? "−" : "+") + Math.Abs((long)delta).ToString(CultureInfo.InvariantCulture) + " " + unit;
    }
}

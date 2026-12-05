// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The credits control of the player-to-player trade window (#4237): −10, −1, +1, +10 and "All", beside the knowledge
    /// control. Every step starts from the server's last answer and stays between 0 and the wallet; the server caps the
    /// offer again (it never trusts the number). The two lines say what I offer and — clearly, before I confirm — what the
    /// partner offers. Unity-free so the stepping and the wording are covered by plain .NET tests.
    /// </summary>
    public static class TradeCreditsControl
    {
        /// <summary>The small and the big step of the −/+ buttons.</summary>
        public const int SmallStep = 1, BigStep = 10;

        /// <summary>"You give: {0}" — my offer.</summary>
        public const string MineKey = "ui.trade.credits_mine";

        /// <summary>"{0} gives you {1}" — the partner's offer.</summary>
        public const string TheirsKey = "ui.trade.credits_theirs";

        /// <summary>"No credits to offer" — an empty wallet.</summary>
        public const string NoneKey = "ui.trade.credits_none";

        /// <summary>The offer after a −/+ step: the current offer plus <paramref name="delta"/>, kept between 0 and the wallet
        /// (an offer above a wallet that shrank meanwhile comes down to it).</summary>
        public static int Step(int offered, int delta, int wallet)
            => Clamp((long)offered + delta, wallet);

        /// <summary>The offer of the "All" button: the whole wallet.</summary>
        public static int All(int wallet) => Math.Max(0, wallet);

        /// <summary>Whether the control can offer anything at all.</summary>
        public static bool CanOffer(int wallet) => wallet > 0;

        /// <summary>My line: "You give: 35 Cr".</summary>
        public static string MineLine(int offered, Func<string, string> localize)
            => localize(MineKey).Replace("{0}", CreditsText.Amount(Math.Max(0, offered), localize(CreditsText.UnitKey)));

        /// <summary>The partner's line, "Ana gives you 120 Cr" — empty when they offer none.</summary>
        public static string TheirsLine(string? partner, int offered, Func<string, string> localize)
            => offered <= 0
                ? string.Empty
                : localize(TheirsKey).Replace("{0}", partner ?? string.Empty)
                    .Replace("{1}", CreditsText.Amount(offered, localize(CreditsText.UnitKey)));

        private static int Clamp(long value, int wallet)
        {
            long max = Math.Max(0, wallet);
            return (int)Math.Max(0L, Math.Min(max, value));
        }
    }
}

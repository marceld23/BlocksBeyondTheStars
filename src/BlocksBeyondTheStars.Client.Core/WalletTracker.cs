// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Follows the wallet the server sends with every inventory update (#4236) and decides which change is worth announcing.
    /// The first balance of a session is the baseline — joining must not read as "+1250 Cr" — and so is the first one after
    /// a re-join (<see cref="Reset"/>). Every later update that differs from the last one is a change. Unity-free so the rule
    /// is covered by plain .NET tests; <c>GameBootstrap</c> raises its <c>CreditsChanged</c> event from it.
    /// </summary>
    public sealed class WalletTracker
    {
        private bool _baselined;

        /// <summary>The last balance the server sent (0 before the first update).</summary>
        public int Balance { get; private set; }

        /// <summary>Takes the balance of an inventory update. True when it is a change to announce: not the session's
        /// first balance, and different from the last one; <paramref name="previous"/> is the balance before it.</summary>
        public bool Observe(int credits, out int previous)
        {
            previous = Balance;
            bool change = _baselined && credits != Balance;
            Balance = credits;
            _baselined = true;
            return change;
        }

        /// <summary>A new session (join / re-join): the next balance is a baseline again, not a change.</summary>
        public void Reset() => _baselined = false;
    }

    /// <summary>
    /// How a change of the wallet reads in the HUD's pickup feed (#4236): "+35 Cr" for a gain, "−60 Cr" for a loss. Gains
    /// merge with gains and losses with losses while their row is up — the way repeated pickups of one item count up in one
    /// row — so selling, then buying, shows both instead of a net figure nobody asked for.
    /// </summary>
    public static class WalletFeed
    {
        /// <summary>The feed row a gain merges into (never an item key: item keys have no '#').</summary>
        public const string GainKey = "#credits+";

        /// <summary>The feed row a loss merges into.</summary>
        public const string LossKey = "#credits-";

        /// <summary>The name of the credit token icon under <c>Resources/icons</c> (white line art, tinted at runtime).</summary>
        public const string IconName = "hud_credits";

        /// <summary>Whether a row key belongs to the wallet rather than to an item.</summary>
        public static bool IsWalletKey(string? key) => key == GainKey || key == LossKey;

        /// <summary>Whether a change goes to the feed: something changed, and no menu is open. Like a picked-up item, a
        /// change while a menu is open is not announced afterwards — the open screen shows the balance (the Tab menu's title
        /// row, a vendor's screen), and a mission turned in at the Tab menu names its credits in its own toast.</summary>
        public static bool ShouldAnnounce(int delta, bool menuOpen) => delta != 0 && !menuOpen;

        /// <summary>The row a change merges into.</summary>
        public static string RowKey(int delta) => delta < 0 ? LossKey : GainKey;

        /// <summary>The row's text for the merged total of its changes.</summary>
        public static string Label(int total, string unit) => CreditsText.Signed(total, unit);
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What an empty food bar means under the rules the server sent (#4834): the one place the client asks. In an Adventure
    /// world the bar stays and runs down, but nothing warns about it and nothing says the player starves.
    /// </summary>
    public static class HungerView
    {
        /// <summary>Whether an empty stomach costs this player health. True before the first rules arrive and with an older
        /// server that does not say (it always hurts there). Also true where hunger is switched off: the bar is full then, so
        /// nothing warns anyway.</summary>
        public static bool EmptyStomachHurts(ServerRules? rules) => rules == null || rules.Hunger != HungerRule.Harmless;

        /// <summary>#4847: whether the stomach growls in this world, and how. Silent until the rules arrive: a bar that is low
        /// at the join must not growl before it is known whether that matters here.</summary>
        public static StomachMode Stomach(ServerRules? rules) => rules == null || rules.Hunger == HungerRule.Off ? StomachMode.Silent
            : EmptyStomachHurts(rules) ? StomachMode.Warns
            : StomachMode.Harmless;
    }
}

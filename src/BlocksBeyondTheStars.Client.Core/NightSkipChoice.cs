// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The "Sleep until morning" rule on the client (#4848): its words on the wire and in the launch arguments, and
    /// whether a bed asks the question at all.</summary>
    public static class NightSkipChoice
    {
        /// <summary>The steps of the option in the order the menus show them; index i reads <see cref="LabelPrefix"/> + i.</summary>
        public static readonly string[] Steps = { "Off", "One", "Two", "Three", "All" };

        public const string LabelPrefix = "ui.worldopt.night.";

        /// <summary>The step of a new world: everybody.</summary>
        public const int DefaultStep = 4;

        /// <summary>Whether the server knows the rule; an older one gets no menu row.</summary>
        public static bool Known(ServerRules? rules) => !string.IsNullOrEmpty(rules?.NightSkip);

        /// <summary>Whether a bed offers "Sleep until morning": the server knows the rule and the world has it on.</summary>
        public static bool Offered(ServerRules? rules)
            => Known(rules) && !string.Equals(rules!.NightSkip, Steps[0], StringComparison.OrdinalIgnoreCase);
    }
}

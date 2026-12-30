// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Configuration;

/// <summary>How many players must choose "Sleep until morning" in a bed before the night of their world is skipped (#4848,
/// <see cref="GameRules.NightSkip"/>): <see cref="Off"/> never, <see cref="All"/> (default) everybody on foot on that world,
/// otherwise that many, or everybody when fewer are there. Appended values only: saves store the number.</summary>
public enum NightSkipRule
{
    Off = 0,
    One = 1,
    Two = 2,
    Three = 3,
    All = 4,
}

/// <summary>The sums of <see cref="NightSkipRule"/>, shared by server, switches and client.</summary>
public static class NightSkipRules
{
    /// <summary>How many of the <paramref name="present"/> players on foot must lie down; 0 when the rule is off or nobody is
    /// there.</summary>
    public static int Needed(NightSkipRule rule, int present) => rule switch
    {
        NightSkipRule.Off => 0,
        NightSkipRule.One or NightSkipRule.Two or NightSkipRule.Three => Math.Min((int)rule, Math.Max(0, present)),
        _ => Math.Max(0, present),
    };

    /// <summary>Reads a rule from its name or its number of players ("off", "1", "two", "all"); false for anything else.</summary>
    public static bool TryParse(string? value, out NightSkipRule rule)
        => Enum.TryParse((value ?? string.Empty).Trim(), ignoreCase: true, out rule) && Enum.IsDefined(typeof(NightSkipRule), rule);
}

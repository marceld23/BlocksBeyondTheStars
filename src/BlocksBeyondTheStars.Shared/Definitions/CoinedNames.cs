// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The English names the server coins and stores for a new base and for the wreck on a planet, and the way back from such a
/// stored name to its parts (#4732). Saves hold these texts, so their form never changes; the player reads the text of the
/// key instead.
/// </summary>
public static class CoinedNames
{
    /// <summary>"{name}'s Base".</summary>
    public const string BaseKey = "srv.base.name_of";

    /// <summary>"Wreck of the {id}".</summary>
    public const string WreckKey = "srv.wreck.name_of";

    /// <summary>"Derelict {id}": a wreck of alien build.</summary>
    public const string AlienWreckKey = "srv.wreck.name_derelict";

    /// <summary>"Guardian {id}": a wreck of the Guardians.</summary>
    public const string GuardianWreckKey = "srv.wreck.name_guardian";

    private const string BaseSuffix = "'s Base";

    private static readonly (string Prefix, string Key)[] Wrecks =
    {
        ("Wreck of the ", WreckKey),
        ("Derelict ", AlienWreckKey),
        ("Guardian ", GuardianWreckKey),
    };

    /// <summary>The stored name of a new base.</summary>
    public static string DefaultBase(string? owner) => (string.IsNullOrWhiteSpace(owner) ? "Player" : owner) + BaseSuffix;

    /// <summary>The player a stored name of the form "{name}'s Base" speaks of, else null. A typed name can have this form too: it
    /// is a default name only when that player owns the base.</summary>
    public static string? OwnerOfDefaultBase(string? stored)
        => stored != null && stored.Length > BaseSuffix.Length && stored.EndsWith(BaseSuffix, StringComparison.Ordinal)
            ? stored.Substring(0, stored.Length - BaseSuffix.Length)
            : null;

    /// <summary>The stored name of a wreck on a planet, by who built the ship (<see cref="ShipWreckRules"/>).</summary>
    public static string Wreck(string? origin, string id)
        => Wrecks[origin == "alien" ? 1 : origin == ShipWreckRules.OriginGuardian ? 2 : 0].Prefix + id;

    /// <summary>The text key and the ship's sign of a stored wreck name; null for any other text.</summary>
    public static (string Key, string Id)? SplitWreck(string? stored)
    {
        foreach (var (prefix, key) in Wrecks)
        {
            if (stored != null && stored.Length > prefix.Length && stored.StartsWith(prefix, StringComparison.Ordinal))
            {
                return (key, stored.Substring(prefix.Length));
            }
        }

        return null;
    }
}

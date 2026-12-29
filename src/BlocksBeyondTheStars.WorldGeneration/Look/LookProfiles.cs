// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The looks by kind of building, one family per file. A template's hand list may name another one by name.</summary>
internal static partial class LookProfiles
{
    /// <summary>The families a hand list or a builder outside this assembly names.</summary>
    public static readonly string[] Names = { "village", "city", "station", "wild", "industry", "rail", "ruin", "monument", "landmark", "story" };

    /// <summary>For tests on the current thread: stands in for every profile a generator picks, so a test can prove that the hook of a
    /// generator works while its own profile is still empty, or empty all of them.</summary>
    [ThreadStatic]
    internal static Func<LookProfile, LookProfile>? Swap;

    /// <summary>The profile of a name in <see cref="Names"/>; null for any other.</summary>
    public static LookProfile? ByName(string name) => name switch
    {
        "village" => Village,
        "city" => City,
        "station" => Station,
        "wild" => Wild,
        "industry" => Industry,
        "rail" => Rail,
        "ruin" => Ruin,
        "monument" => Monument,
        "landmark" => Landmark,
        "story" => Story,
        _ => null,
    };

    /// <summary>The profile a template's hand list names, else that of its kind.</summary>
    public static LookProfile Of(LookMask? mask, LookProfile kind) => (mask is null ? null : ByName(mask.Profile)) ?? kind;

    /// <summary>What a settlement of a tier is to have in all; the limits of its buildings are in their own profiles.</summary>
    public static LookProfile Settlement(string tier, bool ruined)
        => ruined ? Ruin : tier == StructureRoles.MetropolisTier || StructureRoles.IsTownStyleTier(tier) ? City : Village;
}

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
    public static readonly string[] Names = { "village", "city", "station", "wild", "industry", "rail", "ruin", "monument", "landmark", "works", "fallen_giant", "story", "maze" };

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
        "works" => Works,
        "fallen_giant" => FallenGiant,
        "story" => Story,
        "maze" => Maze,
        _ => null,
    };

    /// <summary>The profile a template's hand list names, else that of its kind; for one that falls with its broken edges.</summary>
    public static LookProfile Of(LookMask? mask, LookProfile kind, bool ruined = false)
    {
        var look = (mask is null ? null : ByName(mask.Profile)) ?? kind;
        return ruined ? Fallen(look) : look;
    }

    /// <summary>The look of the buildings of a settlement tier.</summary>
    public static LookProfile Settlement(string tier)
        => tier == StructureRoles.MetropolisTier || StructureRoles.IsTownStyleTier(tier) ? City : Village;

    /// <summary>What a whole settlement of a tier may have at most; the limits of each building are in its own profile.</summary>
    public static LookProfile Whole(string tier) => tier switch
    {
        StructureRoles.MetropolisTier => new LookProfile(), // by district
        "city" => new LookProfile { MaxCells = 2000, MaxAdded = 1800 },
        "town" => new LookProfile { MaxCells = 1000, MaxAdded = 800 },
        _ => new LookProfile { MaxCells = 600, MaxAdded = 250 },
    };

    /// <summary>A building's own look with what the ruin profile does to broken edges and rubble.</summary>
    public static LookProfile Fallen(LookProfile intact)
        => intact.RuinEdges > 0 || intact.Rubble > 0 ? intact // it says itself how it breaks
            : intact with { RuinEdges = Ruin.RuinEdges, Rubble = Ruin.Rubble, RuinKeepRows = Ruin.RuinKeepRows };

    /// <summary>The look of what a generator entry stands for: its source's own where it has one, else that of the pool.</summary>
    public static LookProfile OfSource(string sourceKey, LookProfile pool) => sourceKey == "maze_ruin" ? Maze : pool;
}

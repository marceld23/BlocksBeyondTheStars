// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4433: how a ship appears as a wreck (<see cref="ShipDefinition.Wreck"/>, the <c>wreck</c> object of a
/// <c>data/ships.json</c> entry). The Guardian drone and the Guardian UFO use it: they exist as wrecks only, their hull is
/// never turned into an alien wreck's crystal, they appear only while the matching space enemy is switched on in the world,
/// and claiming one costs a price on top of the repair.
/// </summary>
public sealed class ShipWreckRules
{
    /// <summary>The <see cref="Origin"/> of a Guardian wreck.</summary>
    public const string OriginGuardian = "guardian";

    /// <summary><see cref="Rule"/>: the world's space enemies (the drones) must be switched on.</summary>
    public const string RuleSpaceEnemies = "space_enemies";

    /// <summary><see cref="Rule"/>: the world's UFOs must be switched on.</summary>
    public const string RuleUfos = "ufos";

    /// <summary>The ship exists as a wreck only: it is left out of the raider and the trader pool, the creative "all ships"
    /// grant and the box wrecks of worlds older than the layout wrecks.</summary>
    public bool Only { get; set; }

    /// <summary>The origin every wreck of this ship has (<see cref="OriginGuardian"/>) instead of the drawn
    /// <c>human</c> / <c>alien</c>. Null or empty = drawn.</summary>
    public string? Origin { get; set; }

    /// <summary>The world rule that must be on for this ship to join a wreck pool (<see cref="RuleSpaceEnemies"/>,
    /// <see cref="RuleUfos"/>). Null or empty = always.</summary>
    public string? Rule { get; set; }

    /// <summary>What claiming the repaired wreck costs on top of the blocks of the repair.</summary>
    public List<ItemAmount> ClaimCost { get; set; } = new();

    /// <summary>The least number of loot caches in the wreck; null = the generator's default (two). A hull with two free
    /// floor cells cannot hold three crates.</summary>
    public int? LootCaches { get; set; }

    /// <summary>The least number of module caches in the wreck; null = the generator's default (one).</summary>
    public int? ModuleCaches { get; set; }

    /// <summary>The largest radius of a breach the decay tears into the hull, 1 or more; null = the generator's own (two or
    /// three blocks). A breach of that size takes everything above the ground of a hull that is only a few blocks wide.</summary>
    public int? BreachRadius { get; set; }

    /// <summary>Whether <paramref name="rule"/> is a rule this build knows (null or empty counts: no rule).</summary>
    public static bool IsKnownRule(string? rule)
        => string.IsNullOrEmpty(rule) || rule == RuleSpaceEnemies || rule == RuleUfos;
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// Data-driven crafting recipe, loaded from <c>data/recipes.json</c>. The server
/// validates station, blueprint unlock and material availability before crafting.
/// </summary>
public sealed class RecipeDefinition
{
    public string Key { get; set; } = string.Empty;

    /// <summary>Optional locale key for this recipe's own card title (#2544). Null = the output item's name. For a second
    /// recipe of the same item that must read differently in the crafting list — the hand-built "Wooden boat" next to
    /// the workshop's "Boat" — while still making the very same item.</summary>
    public string? NameKey { get; set; }

    /// <summary>Optional locale key for this recipe's own description in the crafting detail pane (#2544). Null = the
    /// output item's description.</summary>
    public string? DescriptionKey { get; set; }

    /// <summary>Where this recipe can be crafted.</summary>
    public CraftingStation Station { get; set; } = CraftingStation.Hand;

    /// <summary>For <see cref="CraftingStation.Factory"/> recipes (#2067): whether a spawned factory may roll this recipe
    /// into its seeded roster. False = offered only by factories of a planet type that lists it in <c>factoryRecipes</c>
    /// (Toxica-Maxima's ore washes); the default keeps every classic factory recipe in the pool.</summary>
    public bool FactoryPool { get; set; } = true;

    /// <summary>Blueprint that must be unlocked first; null/empty = available from the start.</summary>
    public string? RequiredBlueprint { get; set; }

    public List<ItemAmount> Inputs { get; set; } = new();
    public List<ItemAmount> Outputs { get; set; } = new();
}

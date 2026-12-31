// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Which recipes VEGA may name of her own accord (#4864): drills, weapons and protection, found through the item data, then the
/// ordered <c>craftTips</c> of <c>data/categories.json</c>. A few dozen of the more than 500 — decoration, blocks, wires and
/// everything that is only bought are not in it. Worked out once per content; whether a hint fits a player is asked elsewhere.
/// </summary>
internal sealed class CraftHintIndex
{
    /// <summary>One recipe worth a word. <paramref name="Tip"/> is its place in <c>craftTips</c>, -1 for gear only.</summary>
    internal sealed record Hint(RecipeDefinition Recipe, ItemDefinition Item, int Tip);

    private static readonly IReadOnlyList<Hint> None = Array.Empty<Hint>();

    private readonly GameContent _content;
    private List<Hint>? _all;
    private Dictionary<string, List<Hint>>? _byMaterial;

    /// <summary>Stores the reference only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal CraftHintIndex(GameContent content)
    {
        _content = content;
    }

    internal IReadOnlyList<Hint> All => _all ??= Build();

    /// <summary>The hints that need this material, directly or through one of their parts.</summary>
    internal IReadOnlyList<Hint> Using(string material)
    {
        if (_byMaterial is null)
        {
            _byMaterial = new Dictionary<string, List<Hint>>(StringComparer.Ordinal);
            foreach (var hint in All)
            {
                foreach (var m in _content.PathPlanner.ForTarget(PathTargets.Craft(hint.Recipe.Key)).Materials)
                {
                    if (!_byMaterial.TryGetValue(m.Item, out var list))
                    {
                        _byMaterial[m.Item] = list = new List<Hint>();
                    }

                    list.Add(hint);
                }
            }
        }

        return _byMaterial.TryGetValue(material, out var hints) ? hints : None;
    }

    /// <summary>Whether VEGA may send a player to this recipe at all: nothing that is bought, and nothing that needs a found
    /// factory or the matter forge.</summary>
    internal static bool MayBeNamed(RecipeDefinition recipe)
        => recipe.Inputs.Count > 0 && recipe.Outputs.Count > 0
           && recipe.Station is not (CraftingStation.Market or CraftingStation.Factory or CraftingStation.Transmuter);

    /// <summary>Something that comes in better and worse: a drill, a weapon, a piece of protection.</summary>
    internal static bool IsGear(ItemDefinition item)
        => item.Tool is { Kind: ToolKind.Drill } || GearRules.DamagePerSecond(item.Tool) > 0f || NextGoalRules.SuitWorth(item) > 0f;

    private List<Hint> Build()
    {
        var tips = _content.CategoryCatalog?.CraftTips ?? new List<string>();
        var hints = new List<Hint>();
        foreach (var recipe in _content.Recipes.Values.Where(MayBeNamed))
        {
            if (_content.GetItem(recipe.Outputs[0].Item) is { } item && tips.IndexOf(item.Key) is var tip && (tip >= 0 || IsGear(item)))
            {
                hints.Add(new Hint(recipe, item, tip));
            }
        }

        return hints;
    }
}

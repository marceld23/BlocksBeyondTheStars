// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Bread and nutrient paste (#4121): bread is baked over the campfire from grain and water, nutrient paste pressed at the
/// workbench (aboard: the workshop module) from berries and water. Each feeds more than its raw ingredients, both are food the
/// suit's ration dispenser takes (they sate and do no harm), the grocer sells bread, and the hearty stew stays the best meal.
/// </summary>
public sealed class BreadAndPasteTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private static float Hunger(string item) => Content.GetItem(item)!.ConsumeHunger;

    [Fact]
    public void Bread_IsBakedOverTheCampfire_AndFeedsMoreThanItsGrain()
    {
        var recipe = Content.Recipes["bread"];
        Assert.Equal(CraftingStation.Campfire, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint), "bread needs no blueprint — the fire is enough");
        Assert.Equal(new[] { ("grain", 3), ("water", 1) }, recipe.Inputs.Select(i => (i.Item, i.Count)));
        var output = Assert.Single(recipe.Outputs);
        Assert.Equal("bread", output.Item);

        float raw = recipe.Inputs.Where(i => i.Item == "grain").Sum(i => i.Count * Hunger("grain"));
        Assert.True(output.Count * Hunger("bread") > raw * 2f, "baking at least doubles what the grain feeds");
        Assert.True(Content.GetItem("bread")!.ConsumeHealth > 0f);
    }

    [Fact]
    public void NutrientPaste_IsPressedAtTheWorkbench_AndFeedsMoreThanItsBerries()
    {
        var recipe = Content.Recipes["nutrient_paste"];
        Assert.Equal(CraftingStation.Workshop, recipe.Station); // the workbench on a world, the workshop module aboard
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));
        Assert.Equal(new[] { ("berries", 2), ("water", 1) }, recipe.Inputs.Select(i => (i.Item, i.Count)));
        var output = Assert.Single(recipe.Outputs);
        Assert.Equal("nutrient_paste", output.Item);
        Assert.True(output.Count * Hunger("nutrient_paste") > 2 * Hunger("berries"));
    }

    [Theory]
    [InlineData("bread")]
    [InlineData("nutrient_paste")]
    public void BothAreDispenserFood_AndNeitherTopsTheStew(string item)
    {
        var def = Content.GetItem(item)!;
        Assert.Equal(ItemCategory.Consumable, def.Category);
        Assert.True(def.ConsumeHunger > 0f && def.ConsumeHealth >= 0f, "the ration dispenser takes food that sates and does no harm");
        Assert.True(def.ConsumeHunger < Hunger("hearty_stew"));
        Assert.True(def.MaxStack >= 20);
    }

    [Fact]
    public void TheGrocerSellsBread()
    {
        var trade = Content.Recipes["market_grocer_bread"];
        Assert.Equal(CraftingStation.Market, trade.Station);
        Assert.Equal("grocer", trade.MarketTheme);
        Assert.Equal("bread", Assert.Single(trade.Outputs).Item);
    }
}

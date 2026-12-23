// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The restaurant's dishes, sauces and drinks (#4589, #4590): what goes in, where they are made, that no blueprint gates
/// them, that the two plates are the most filling meals and every sauce ends up in a dish — and that buying the ingredients,
/// cooking and selling the result never earns a credit.
/// </summary>
public sealed class RestaurantFoodTests
{
    private static readonly string[] Dishes = { "steak", "ham", "roast_beef", "roast_poultry", "steak_plate", "roast_plate" };
    private static readonly string[] Sauces = { "berry_sauce", "mushroom_sauce", "fire_sauce" };
    private static readonly string[] Drinks = { "kids_punch", "star_lemonade", "comet_cola", "nebula_smoothie" };
    private static readonly GameContent Content = TestContent.Shared;

    private static IEnumerable<string> Everything => Dishes.Concat(Sauces).Concat(Drinks);

    private static float Hunger(string item) => Content.GetItem(item)!.ConsumeHunger;

    [Theory]
    [InlineData("steak", CraftingStation.Campfire, 1, "creature_meat*2 salt*1")]
    [InlineData("ham", CraftingStation.Campfire, 2, "creature_meat*2 salt*2")]
    [InlineData("roast_beef", CraftingStation.Campfire, 2, "creature_meat*3 salt*1")]
    [InlineData("roast_poultry", CraftingStation.Campfire, 1, "creature_meat*2 fire_sauce*1")]
    [InlineData("berry_sauce", CraftingStation.Hand, 2, "berries*3 water*1")]
    [InlineData("mushroom_sauce", CraftingStation.Campfire, 2, "mushroom_cap*1 milk*1")]
    [InlineData("fire_sauce", CraftingStation.Hand, 2, "pumpkin*1 salt*1")]
    [InlineData("steak_plate", CraftingStation.Campfire, 1, "steak*1 mushroom_sauce*1 bread*1")]
    [InlineData("roast_plate", CraftingStation.Campfire, 1, "roast_beef*1 berry_sauce*1 bread*1")]
    [InlineData("kids_punch", CraftingStation.Campfire, 2, "@fruit*1 berries*2 water*1")]
    [InlineData("star_lemonade", CraftingStation.Hand, 2, "@fruit*1 ice*1 water*1")]
    [InlineData("comet_cola", CraftingStation.Workshop, 2, "berries*2 @leaves*1 water*1")]
    [InlineData("nebula_smoothie", CraftingStation.Workshop, 2, "@fruit*1 berries*2 milk*1")]
    public void EachRecipe_NeedsNoBlueprint(string item, CraftingStation station, int count, string inputs)
    {
        var recipe = Content.Recipes[item];
        Assert.Equal(station, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint), item + " needs no blueprint");
        Assert.Equal(inputs, string.Join(" ", recipe.Inputs.Select(i => (string.IsNullOrEmpty(i.Group) ? i.Item : "@" + i.Group) + "*" + i.Count)));
        var output = Assert.Single(recipe.Outputs);
        Assert.Equal((item, count), (output.Item, output.Count));
    }

    [Fact]
    public void EverythingIsDispenserFood_FiledUnderFood_WithTextsInBothLanguages()
    {
        foreach (string key in Everything)
        {
            var def = Content.GetItem(key)!;
            Assert.Equal(ItemCategory.Consumable, def.Category);
            Assert.Equal(99, def.MaxStack);
            Assert.True(def.ConsumeHunger > 0f && def.ConsumeHealth >= 0f, key + ": the ration dispenser takes what sates and does no harm");
            Assert.Equal(Drinks.Contains(key), def.Drink);
            foreach (string code in new[] { "en", "de" })
            {
                var texts = TestLocales.Load(code);
                Assert.False(string.IsNullOrWhiteSpace(texts[def.NameKey]), $"{code}: {def.NameKey}");
                Assert.False(string.IsNullOrWhiteSpace(texts[def.DescriptionKey!]), $"{code}: {def.DescriptionKey}");
            }
        }
    }

    [Fact]
    public void TheTwoPlates_AreTheMostFillingMeals_AndASauceIsOnlyABite()
    {
        var best = Content.Items.Values.Where(i => i.Category == ItemCategory.Consumable && i.ConsumeHunger > 0f)
            .OrderByDescending(i => i.ConsumeHunger).Take(2).Select(i => i.Key);
        Assert.Equal(new[] { "steak_plate", "roast_plate" }, best);
        Assert.All(Sauces, s => Assert.InRange(Hunger(s), 10f, 12f));
        Assert.All(Dishes.Except(new[] { "steak_plate", "roast_plate" }), d => Assert.True(Hunger(d) < Hunger("hearty_stew"), d));
        Assert.Equal("nebula_smoothie", Content.Items.Values.Where(i => i.Drink).OrderByDescending(i => i.ConsumeHunger).First().Key);
    }

    [Fact]
    public void EverySauce_IsAnIngredientOfADish()
    {
        foreach (string sauce in Sauces)
        {
            Assert.Contains(Dishes, d => Content.Recipes[d].Inputs.Any(i => i.Item == sauce));
        }
    }

    /// <summary>The ingredients at their plain value never cost less than any vendor — even one who seeks the good — pays for
    /// what they cook into; and no counter sells an ingredient or a dish below what another pays for the result.</summary>
    [Fact]
    public void CookingForMoney_NeverPays()
    {
        var values = Content.MarketValues;
        foreach (string key in Everything)
        {
            var recipe = Content.Recipes[key];
            Assert.True(values.Has(key), key + " has no market value");
            double cost = recipe.Inputs.Sum(i => i.Count * Worth(values, i));
            double made = recipe.Outputs.Sum(o => o.Count * values.Of(o.Item));
            double share = Content.Market.Rules.SpecialistShare; // what a counter that lists the good pays
            Assert.True(made * share <= cost + 0.01, $"{key}: ingredients worth {cost:F1}, sold for {made * share:F1}");
        }
    }

    /// <summary>A unit's value: the cheapest valued member of the group where any will do.</summary>
    private static double Worth(MarketValues values, ItemAmount input)
        => string.IsNullOrEmpty(input.Group)
            ? values.Of(input.Item)
            : Content.ItemGroupMembers(input.Group).Where(values.Has).Select(values.Of).DefaultIfEmpty(0).Min();
}

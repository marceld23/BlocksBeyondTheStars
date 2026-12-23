// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4342: the furniture is tied into the game's loops, all in data — the "Furniture" build category, every piece made
/// without a blueprint, three villager wishes, the settlers' shop, the liner wreck's decoration roll and two achievements
/// (the achievements' recipe check is in <see cref="AchievementTests"/>, the category memberships in
/// <see cref="ContentCategoriesTests"/>).
/// </summary>
public sealed class FurnitureLoopsContentTests
{
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The pieces of the "Furniture" category.</summary>
    public static readonly TheoryData<string> Furniture = new()
    {
        "bed", "rug", "flower_pot", "cushion", "table_lamp", "floor_lamp", "ceiling_lamp", "wall_lamp", "flat_screen",
        "holo_screen", "item_frame", "photo_frame", "pinboard", "stove", "fridge", "wardrobe", "toilet", "sink", "bathtub",
        "neon_tube", "light_panel", "ring_lamp", "light_switch", "holo_computer",
    };

    [Theory]
    [MemberData(nameof(Furniture))]
    public void EveryPiece_IsInTheFurnitureCategory_AndMadeWithoutABlueprint(string item)
    {
        Assert.Contains("furniture", Content.Categories.OfItem(item));
        Assert.Contains(Content.Recipes.Values, r => r.Station != CraftingStation.Market && string.IsNullOrEmpty(r.RequiredBlueprint)
                                                     && r.Outputs.Any(o => o.Item == item));
    }

    [Fact]
    public void TheFurnitureCategory_SitsWithTheBuildingCategories()
    {
        var furniture = Content.Categories.Find("furniture");
        Assert.NotNull(furniture);
        Assert.Equal("building", furniture!.Group);
        Assert.Equal(Content.Categories.OrderOf("deco") + 1, Content.Categories.OrderOf("furniture")); // right after "Lights & Decor"
    }

    [Theory]
    [InlineData("armchair", "cushion")]
    [InlineData("reading_lamp", "table_lamp")]
    [InlineData("new_carpet", "rug")]
    public void TheFurnitureWishes_AskForThePiece(string wish, string item)
    {
        var template = Assert.Single(Content.Wishes, w => w.Key == wish);
        Assert.Equal(WishTemplate.KindDeliver, template.Kind);
        Assert.Equal(item, template.Item);
    }

    [Theory]
    [InlineData("cushion")]
    [InlineData("rug")]
    [InlineData("table_lamp")]
    public void TheSettlersShop_SellsHomeGoods_AtTheirWorth(string item)
    {
        var offer = Assert.Single(Content.Market.Counters["settlers"].Sells, o => o.Item == item);
        Assert.Equal(0, offer.Price); // no hand-set price: the shelf price follows the recipe's worth like every crafted good
        Assert.True(Content.MarketValues.Has(item), $"{item} has no market value");
    }

    [Fact]
    public void TheLinerWreck_HoldsCushionsAndLamps_AndItsValuablesKeepTheirShare()
    {
        var roll = Content.LootTable("giant_liner")!.Rolls.Single(r => r.Entries.Any(e => e.Item == "rug"));
        var items = roll.Entries.Select(e => e.Item).ToList();
        foreach (string piece in new[] { "cushion", "table_lamp", "floor_lamp", "wall_lamp", "ceiling_lamp" })
        {
            Assert.Contains(piece, items);
        }

        // Silver and gold kept a quarter of the decoration roll's weight when the furniture moved in.
        int total = roll.Entries.Sum(e => e.Weight);
        int valuables = roll.Entries.Where(e => e.Item is "silver_ingot" or "gold_ingot").Sum(e => e.Weight);
        Assert.Equal(0.25, valuables / (double)total, 3);
    }
}

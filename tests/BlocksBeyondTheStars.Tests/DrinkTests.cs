// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Drinks (#4187, #4188): berry juice, fruit juice, milkshake, leaf tea, hot cocoa and iced tea fill the food bar like any
/// food, carry the <c>drink</c> flag (the drinking sound, VEGA's wording), and the warm ones start a short, weak cold ward —
/// iced tea a heat ward. A drink is food first: it always feeds, whether its effect could start or not. Honey milk
/// (#4270) is the seventh: warm milk with honey, a warm drink like the tea.
/// </summary>
public sealed class DrinkTests : IDisposable
{
    private static readonly string[] Drinks = { "berry_juice", "fruit_juice", "milkshake", "leaf_tea", "hot_cocoa", "iced_tea", "honey_milk",
        "kids_punch", "star_lemonade", "comet_cola", "nebula_smoothie" }; // #4590: the restaurant's

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_drinks_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private float Food(string item) => _content.GetItem(item)!.ConsumeHunger;

    private SvGameServer Started(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "drinks"));
        var config = new ServerConfig
        {
            WorldName = "drinks",
            Seed = 99,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A player on foot with empty pockets and an empty ration dispenser, so a test stocks exactly what it means to.</summary>
    private static PlayerState OnFoot(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name).State;
        for (int i = 0; i < p.RationStore.SlotCount; i++)
        {
            p.RationStore.SetSlot(i, null);
        }

        for (int i = 0; i < p.Inventory.SlotCount; i++)
        {
            p.Inventory.SetSlot(i, null);
        }

        p.AboardShip = false;
        p.Position = new Vector3f(0, 64, 0);
        return p;
    }

    [Fact]
    public void EveryDrink_IsDispenserFood_StacksLikeFood_AndStaysBelowTheStew()
    {
        foreach (string key in Drinks)
        {
            var def = _content.GetItem(key)!;
            Assert.True(def.Drink, key + " is a drink");
            Assert.Equal(ItemCategory.Consumable, def.Category);
            Assert.Equal(99, def.MaxStack);
            Assert.True(def.ConsumeHunger > 0f && def.ConsumeHealth >= 0f, key + ": the ration dispenser takes what sates and does no harm");
            Assert.True(def.ConsumeHunger < Food("hearty_stew"), key + " stays below the best meal");
        }

        Assert.True(_content.GetItem("milk")!.Drink, "milk was drinkable before there were drinks");
        Assert.False(_content.GetItem("bread")!.Drink);
        Assert.False(_content.GetItem("hearty_stew")!.Drink);
    }

    [Fact]
    public void TheDrinkFlag_PicksTheSound()
    {
        Assert.Equal(ConsumableRules.DrinkCue, ConsumableRules.CueFor(_content.GetItem("berry_juice")));
        Assert.Equal(ConsumableRules.DrinkCue, ConsumableRules.CueFor(_content.GetItem("milk")));
        Assert.Equal(ConsumableRules.EatCue, ConsumableRules.CueFor(_content.GetItem("bread")));
        Assert.Equal(ConsumableRules.EatCue, ConsumableRules.CueFor(null)); // an item this client does not know
        Assert.NotEqual(ConsumableRules.EatCue, ConsumableRules.DrinkCue);
    }

    [Fact]
    public void Juice_IsPressedByHand_AndFeedsMoreThanWhatWentIn()
    {
        var berry = _content.Recipes["berry_juice"];
        Assert.Equal(CraftingStation.Hand, berry.Station);
        Assert.True(string.IsNullOrEmpty(berry.RequiredBlueprint));
        Assert.Equal(new[] { ("berries", 2), ("water", 1) }, berry.Inputs.Select(i => (i.Item, i.Count)));
        var berryOut = Assert.Single(berry.Outputs);
        Assert.Equal("berry_juice", berryOut.Item);
        Assert.True(berryOut.Count * Food("berry_juice") > 2 * Food("berries"));

        var fruit = _content.Recipes["fruit_juice"];
        Assert.Equal(CraftingStation.Hand, fruit.Station);
        Assert.True(string.IsNullOrEmpty(fruit.RequiredBlueprint));
        var fruitIn = fruit.Inputs.Single(i => i.Item != "water");
        Assert.Equal("fruit", fruitIn.Group); // any fruit, not one shape
        Assert.Equal(1, fruitIn.Count);
        var fruitOut = Assert.Single(fruit.Outputs);
        Assert.Equal("fruit_juice", fruitOut.Item);
        float bestFruit = _content.ItemGroupMembers("fruit").Max(Food);
        Assert.True(fruitOut.Count * Food("fruit_juice") > bestFruit, "pressing even the most filling fruit is worth it");
    }

    [Fact]
    public void TheFruitGroup_HoldsTheFourGoodFruits_AndNoToxicTwin()
    {
        var members = _content.ItemGroupMembers("fruit");
        Assert.Equal(new[] { "fruit_banana", "fruit_grape", "fruit_long", "fruit_round" }, members.OrderBy(m => m, StringComparer.Ordinal));
        Assert.All(members, m => Assert.True(_content.GetItem(m)!.ConsumeHealth >= 0f));
        Assert.DoesNotContain(_content.Items.Values, i => i.Group == "fruit" && i.Key.Contains("toxic", StringComparison.Ordinal));

        foreach (string code in new[] { "en", "de" })
        {
            Assert.True(TestLocales.Load(code).ContainsKey(GameContent.ItemGroupNameKey("fruit")), code + " names the fruit group");
        }
    }

    [Fact]
    public void Milkshake_IsMixedAtTheWorkbench_TeaBrewedOverTheFire_AndIceMakesItIcedTea()
    {
        var shake = _content.Recipes["milkshake"];
        Assert.Equal(CraftingStation.Workshop, shake.Station);
        Assert.Equal(new[] { ("milk", 1), ("berries", 2) }, shake.Inputs.Select(i => (i.Item, i.Count)));
        var shakeOut = Assert.Single(shake.Outputs);
        Assert.True(shakeOut.Count * Food("milkshake") > Food("milk") + (2 * Food("berries")));
        Assert.Equal(Food("milkshake"), Drinks.Where(d => d != "nebula_smoothie").Max(Food)); // only the smoothie (#4590) fills more

        var tea = _content.Recipes["leaf_tea"];
        Assert.Equal(CraftingStation.Campfire, tea.Station);
        Assert.Equal("leaves", tea.Inputs.Single(i => i.Item != "water").Group); // any leaves
        Assert.Equal("leaf_tea", Assert.Single(tea.Outputs).Item);

        var iced = _content.Recipes["iced_tea"];
        Assert.Equal(CraftingStation.Hand, iced.Station);
        Assert.Equal(new[] { ("leaf_tea", 1), ("ice", 1) }, iced.Inputs.Select(i => (i.Item, i.Count)));
        Assert.Equal("iced_tea", Assert.Single(iced.Outputs).Item);

        Assert.All(new[] { shake, tea, iced }, r => Assert.True(string.IsNullOrEmpty(r.RequiredBlueprint), r.Key + " needs no blueprint"));
    }

    [Fact]
    public void HotCocoa_IsOnlyBought_AndTheBurgerShopSellsShakes()
    {
        Assert.Contains(MarketCounters.Of(_content.Market, "grocer")!.Sells, o => o.Item == "hot_cocoa");
        Assert.DoesNotContain(_content.Recipes.Values, r => r.Outputs.Any(o => o.Item == "hot_cocoa")); // there is no cocoa plant

        Assert.Contains(MarketCounters.Of(_content.Market, "burgers")!.Sells, o => o.Item == "milkshake");
    }

    [Theory]
    [InlineData("leaf_tea", BioEffect.ColdWard, 3, 120f)]
    [InlineData("hot_cocoa", BioEffect.ColdWard, 4, 180f)]
    [InlineData("iced_tea", BioEffect.HeatWard, 3, 120f)]
    [InlineData("honey_milk", BioEffect.ColdWard, 3, 150f)]
    [InlineData("kids_punch", BioEffect.ColdWard, 3, 150f)]
    [InlineData("star_lemonade", BioEffect.HeatWard, 3, 120f)]
    public void AWarmDrinkCarriesAColdWard_IcedTeaAHeatWard(string item, BioEffect effect, int level, float seconds)
    {
        var started = ConsumableRules.EffectOf(_content.GetItem(item));
        Assert.NotNull(started);
        Assert.Equal(effect, started!.Effect);
        Assert.Equal(level, started.Level);
        Assert.Equal(seconds, started.SecondsLeft);
        Assert.Equal(BioSideEffect.None, started.Side); // a drink has no catch
        Assert.NotSame(started, ConsumableRules.EffectOf(_content.GetItem(item))); // fresh each time, never a shared instance

        // A first taste, far below what the bio lab makes: a small ward, and well under the cap.
        Assert.True(BioRules.Magnitude(effect, level) < BioRules.Magnitude(effect, BioRules.MaxLevel) / 2f);
    }

    [Fact]
    public void JuiceAndShake_StartNoEffect_AndNoOtherFoodDoes()
    {
        Assert.Null(ConsumableRules.EffectOf(_content.GetItem("berry_juice")));
        Assert.Null(ConsumableRules.EffectOf(_content.GetItem("fruit_juice")));
        Assert.Null(ConsumableRules.EffectOf(_content.GetItem("milkshake")));
        Assert.Null(ConsumableRules.EffectOf(null));
        Assert.Null(ConsumableRules.EffectOf(_content.GetItem("comet_cola")));
        Assert.Null(ConsumableRules.EffectOf(_content.GetItem("nebula_smoothie")));
        Assert.Equal(new[] { "honey_milk", "hot_cocoa", "iced_tea", "kids_punch", "leaf_tea", "star_lemonade" },
            _content.Items.Values.Where(i => ConsumableRules.EffectOf(i) is not null).Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void DrinkingLeafTea_FeedsAndStartsTheColdWard()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = OnFoot(server, "Brewer");
            p.Hunger = 40f;
            p.Inventory.Add("leaf_tea", 2, 99);

            server.ConsumeItem("Brewer", "leaf_tea");

            Assert.Equal(1, p.Inventory.CountOf("leaf_tea"));
            Assert.Equal(40f + Food("leaf_tea"), p.Hunger);
            var ward = Assert.Single(p.Effects);
            Assert.Equal(BioEffect.ColdWard, ward.Effect);
            Assert.Equal(3, ward.Level);
            Assert.Equal(120f, ward.SecondsLeft);

            // A second cup while the first still works starts the time again and never stacks.
            server.Tick(1.0);
            server.ConsumeItem("Brewer", "leaf_tea");
            ward = Assert.Single(p.Effects);
            Assert.Equal(3, ward.Level);
            Assert.Equal(120f, ward.SecondsLeft);
        }
    }

    [Fact]
    public void CocoaOverTea_TakesItsPlace_AndIcedTeaRunsBesideIt()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = OnFoot(server, "Sipper");
            p.Inventory.Add("leaf_tea", 1, 99);
            p.Inventory.Add("hot_cocoa", 1, 99);
            p.Inventory.Add("iced_tea", 1, 99);

            server.ConsumeItem("Sipper", "leaf_tea");
            server.ConsumeItem("Sipper", "hot_cocoa"); // the stronger cold ward replaces the weaker
            server.ConsumeItem("Sipper", "iced_tea"); // another kind: runs beside it

            Assert.Equal(2, p.Effects.Count);
            var cold = p.Effects.Single(e => e.Effect == BioEffect.ColdWard);
            Assert.Equal(4, cold.Level);
            Assert.Equal(180f, cold.SecondsLeft);
            Assert.Equal(3, p.Effects.Single(e => e.Effect == BioEffect.HeatWard).Level);
        }
    }

    [Fact]
    public void ADrinkIsFoodFirst_ItFeedsEvenWhenItsEffectCannotStart()
    {
        var server = Started(out var repo);
        using (repo)
        {
            // A stronger cold ward from the bio lab is running: the tea feeds, the ward stays as it is.
            var strong = OnFoot(server, "Chemist");
            strong.Hunger = 30f;
            strong.Effects.Add(new ActiveEffect { Effect = BioEffect.ColdWard, Level = 10, SecondsLeft = 300f });
            strong.Inventory.Add("leaf_tea", 1, 99);
            server.ConsumeItem("Chemist", "leaf_tea");
            Assert.Equal(0, strong.Inventory.CountOf("leaf_tea"));
            Assert.Equal(30f + Food("leaf_tea"), strong.Hunger);
            var kept = Assert.Single(strong.Effects);
            Assert.Equal(10, kept.Level);
            Assert.Equal(300f, kept.SecondsLeft);

            // Three effects are running already: no fourth one, but the cocoa is drunk and fills.
            var full = OnFoot(server, "Juggler");
            full.Hunger = 30f;
            full.Effects.Add(new ActiveEffect { Effect = BioEffect.Speed, Level = 5, SecondsLeft = 200f });
            full.Effects.Add(new ActiveEffect { Effect = BioEffect.Jump, Level = 5, SecondsLeft = 200f });
            full.Effects.Add(new ActiveEffect { Effect = BioEffect.Mining, Level = 5, SecondsLeft = 200f });
            full.Inventory.Add("hot_cocoa", 1, 99);
            server.ConsumeItem("Juggler", "hot_cocoa");
            Assert.Equal(0, full.Inventory.CountOf("hot_cocoa"));
            Assert.Equal(30f + Food("hot_cocoa"), full.Hunger);
            Assert.Equal(3, full.Effects.Count);
            Assert.DoesNotContain(full.Effects, e => e.Effect == BioEffect.ColdWard);
        }
    }

    [Fact]
    public void TheRationDispenser_HandsOutADrink_WithItsEffect()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var p = OnFoot(server, "Spacer");
            p.Inventory.Add("hot_cocoa", 2, 99);
            server.LoadRation("Spacer", "hot_cocoa", 2);
            Assert.Equal(2, p.RationStore.CountOf("hot_cocoa")); // a drink is food the dispenser takes

            p.Hunger = 10f; // low → the suit feeds
            server.Tick(1.0);

            Assert.Equal(1, p.RationStore.CountOf("hot_cocoa"));
            Assert.True(p.Hunger > 30f);
            var ward = Assert.Single(p.Effects);
            Assert.Equal(BioEffect.ColdWard, ward.Effect);
            Assert.Equal(4, ward.Level);
        }
    }

    [Theory]
    [InlineData("tool", true, 10f, BioEffect.None, 0, 0f, "not a consumable")]
    [InlineData("consumable", true, 0f, BioEffect.None, 0, 0f, "fills nothing")]
    [InlineData("consumable", false, 10f, BioEffect.None, 3, 0f, "names no consumeEffect")]
    [InlineData("consumable", false, 10f, BioEffect.None, 0, 60f, "names no consumeEffect")]
    [InlineData("consumable", true, 10f, BioEffect.ColdWard, 0, 120f, "a level 1")]
    [InlineData("consumable", true, 10f, BioEffect.ColdWard, 16, 120f, "a level 1")]
    [InlineData("consumable", true, 10f, BioEffect.ColdWard, 3, 5f, "seconds")]
    [InlineData("consumable", true, 10f, BioEffect.ColdWard, 3, 6000f, "seconds")]
    public void Validation_RejectsADrinkOrAnEffectThatMakesNoSense(
        string category, bool drink, float food, BioEffect effect, int level, float seconds, string expected)
    {
        var item = new ItemDefinition
        {
            Key = "odd_drink",
            Category = category == "tool" ? ItemCategory.Tool : ItemCategory.Consumable,
            Drink = drink,
            ConsumeHunger = food,
            ConsumeEffect = effect,
            ConsumeEffectLevel = level,
            ConsumeEffectSeconds = seconds,
        };
        var problems = new List<string>();

        ConsumableRules.Validate(item, problems);

        Assert.Contains(problems, p => p.Contains("odd_drink", StringComparison.Ordinal) && p.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Validation_AcceptsPlainFood_AndEveryShippedItem()
    {
        var problems = new List<string>();
        ConsumableRules.Validate(new ItemDefinition { Key = "plain", Category = ItemCategory.Consumable, ConsumeHunger = 10f }, problems);
        ConsumableRules.Validate(new ItemDefinition { Key = "ore", Category = ItemCategory.Material }, problems);
        foreach (var item in _content.Items.Values)
        {
            ConsumableRules.Validate(item, problems);
        }

        Assert.Empty(problems);
    }
}

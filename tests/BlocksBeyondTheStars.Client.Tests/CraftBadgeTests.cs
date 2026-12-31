// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4861: a card said "Materials missing" whatever was the matter — a missing blueprint, a workbench two rooms away. The
/// badge now names the first real reason, in one order for recipes, ship modules and ships.
/// </summary>
public sealed class CraftBadgeTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Known = { "test_bp" };
    private static readonly List<ItemAmount> Cost = new() { new ItemAmount("iron_ore", 2) };

    private static NetItemStack[] Ore(int count) => new[] { new NetItemStack { Slot = 0, Item = "iron_ore", Count = count } };

    private static CraftGateInput Input(int ore = 0, bool known = true, bool creative = false, bool factoryAway = false,
        bool station = true, int slots = 36)
        => new(Content, creative, new HashSet<string>(known ? Known : Array.Empty<string>()), ore > 0 ? Ore(ore) : Array.Empty<NetItemStack>(),
            Array.Empty<NetItemStack>(), Array.Empty<NetItemStack>(), aboard: false, slots, cargoSlots: 0, _ => factoryAway, _ => station);

    private static RecipeDefinition Recipe(CraftingStation station = CraftingStation.Workshop) => new()
    {
        Key = "test_recipe",
        Station = station,
        RequiredBlueprint = "test_bp",
        Inputs = { new ItemAmount("iron_ore", 2) },
        Outputs = { new ItemAmount("iron_plate", 1) },
    };

    [Fact]
    public void ARecipe_NamesBlueprintThenMaterialThenStationThenRoom()
    {
        Assert.Equal(CardBadge.NeedBlueprint, CraftGate.BadgeOf(Recipe(), Input(known: false, station: false, slots: 0)));
        Assert.Equal(CardBadge.NeedMaterials, CraftGate.BadgeOf(Recipe(), Input(ore: 1, station: false, slots: 1)));
        Assert.Equal(CardBadge.NeedStation, CraftGate.BadgeOf(Recipe(), Input(ore: 2, station: false, slots: 1)));
        Assert.Equal(CardBadge.NoRoom, CraftGate.BadgeOf(Recipe(), Input(ore: 2, slots: 1)));
        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf(Recipe(), Input(ore: 2)));
    }

    [Fact]
    public void AFactoryRecipe_SaysOnlyAtAFactory_BeforeItAsksForMaterial()
    {
        var bulk = Recipe(CraftingStation.Factory);

        Assert.Equal(CardBadge.NeedBlueprint, CraftGate.BadgeOf(bulk, Input(known: false, factoryAway: true)));
        Assert.Equal(CardBadge.OnlyAtFactory, CraftGate.BadgeOf(bulk, Input(factoryAway: true, station: false)));
        Assert.Equal(CardBadge.NeedMaterials, CraftGate.BadgeOf(bulk, Input(station: false)));
        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf(bulk, Input(ore: 2, station: false)));
    }

    [Fact]
    public void AModuleOrAShip_FollowsTheSameOrder()
    {
        Assert.Equal(CardBadge.NeedBlueprint, CraftGate.BadgeOf("test_bp", Cost, Input(known: false), placeInReach: false));
        Assert.Equal(CardBadge.NeedMaterials, CraftGate.BadgeOf("test_bp", Cost, Input(ore: 1), placeInReach: false));
        Assert.Equal(CardBadge.NeedStation, CraftGate.BadgeOf("test_bp", Cost, Input(ore: 2), placeInReach: false));
        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf("test_bp", Cost, Input(ore: 2)));
        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf(null, Cost, Input(ore: 2, known: false)));
    }

    [Fact]
    public void FreeBuilding_AsksForRoom_AndAModuleForItsWorkshop()
    {
        var input = Input(known: false, creative: true, factoryAway: true, station: false);

        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf(Recipe(CraftingStation.Factory), input));
        Assert.Equal(CardBadge.Ready, CraftGate.BadgeOf("test_bp", Cost, input));
        Assert.Equal(CardBadge.NeedStation, CraftGate.BadgeOf("test_bp", Cost, input, placeInReach: false)); // the server wants it aboard
        Assert.Equal(CardBadge.NoRoom, CraftGate.BadgeOf(Recipe(), Input(creative: true, slots: 0)));
    }

    /// <summary>The server refuses a tier below the fitted one, and an afterburner in a ship without a boost. Such a card must not
    /// say "craftable", in free building neither.</summary>
    [Fact]
    public void AModuleTheShipHasNoUseFor_SaysSo_WhateverThePlayerBrings()
    {
        CardBadge Of(string module, bool creative, string[]? fitted, bool noBoost = false)
            => CraftGate.BadgeOf(Content.GetShipModule(module)!, Input(known: false, creative: creative), placeInReach: true, fitted, noBoost);

        foreach (bool creative in new[] { true, false })
        {
            Assert.Equal(CardBadge.BetterFitted, Of("ai_core_mk2", creative, new[] { "ai_core_mk3" }));
            Assert.Equal(CardBadge.BetterFitted, Of("planet_scanner", creative, new[] { "guardian_scanner" }));
            Assert.Equal(CardBadge.NoBoost, Of("afterburner", creative, null, noBoost: true));
        }

        Assert.Equal(CardBadge.Ready, Of("ai_core_mk3", true, new[] { "ai_core_mk2" }));
        Assert.Equal(CardBadge.Ready, Of("afterburner", true, null));
        Assert.Equal(CardBadge.Ready, Of("ai_core_mk2", true, null, noBoost: true));
    }

    /// <summary>The badge is green exactly when the craft button is live, whatever is missing.</summary>
    [Fact]
    public void Ready_AndTheCraftButton_AlwaysAgree()
    {
        bool[] both = { true, false };
        foreach (var station in new[] { CraftingStation.Workshop, CraftingStation.Factory })
        {
            foreach (int ore in new[] { 0, 1, 2 })
            {
                foreach (int slots in new[] { 1, 36 })
                {
                    foreach (var (known, creative) in both.SelectMany(a => both.Select(b => (a, b))))
                    {
                        foreach (var (away, near) in both.SelectMany(a => both.Select(b => (a, b))))
                        {
                            var input = Input(ore, known, creative, away, near, slots);
                            Assert.Equal(CraftGate.Check(Recipe(station), input) == CraftBlock.None,
                                CraftGate.BadgeOf(Recipe(station), input) == CardBadge.Ready);
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void EveryBadge_HasATextOfItsOwn_InBothLanguages()
    {
        var keys = Enum.GetValues<CardBadge>().Select(CraftGate.BadgeKey).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
        foreach (string locale in new[] { "en", "de" })
        {
            string text = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", locale + ".json"));
            Assert.All(keys, k => Assert.Contains("\"" + k + "\":", text));
        }
    }
}

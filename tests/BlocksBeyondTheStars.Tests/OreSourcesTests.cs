// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4845: where every item comes from, read from the content — the data behind the source line of an ingredient.</summary>
public sealed class OreSourcesTests
{
    private const int NewestGeneration = int.MaxValue;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>Everything a recipe, a blueprint, a ship module or a ship asks for.</summary>
    private static IEnumerable<string> Needed()
        => Content.Recipes.Values.Where(r => r.Station != CraftingStation.Market).SelectMany(r => r.Inputs)
            .Concat(Content.Blueprints.Values.SelectMany(b => b.UnlockCost))
            .Concat(Content.ShipModules.Values.SelectMany(m => m.BuildCost))
            .Concat(Content.Ships.Values.SelectMany(s => s.CraftCost))
            .Select(a => a.Item).Distinct();

    [Fact]
    public void EveryRawMaterialSomethingNeeds_HasASource()
    {
        var lost = Needed().Where(i => Content.CraftDepth(i) == 0 && Content.Sources.Of(i).IsEmpty).ToList();
        Assert.True(lost.Count == 0, "raw materials without a source: " + string.Join(", ", lost));
    }

    [Fact]
    public void WhatComesFromAVein_IsRaw_EvenWithAConverterRecipe()
    {
        var veins = Content.Planets.Values.SelectMany(p => p.Ores).Select(o => Content.GetBlock(o.Block)!)
            .SelectMany(b => b.Drops).Select(d => d.Item).Distinct().ToList();
        Assert.Contains(veins, i => Content.CraftDepth(i) > 0); // the converter's recipes: the reason for the rule
        Assert.All(veins, i => Assert.True(Content.Sources.Of(i).FromVein && Content.Sources.IsRaw(i), i));
        Assert.True(Content.Sources.IsRaw("stone"));
        Assert.False(Content.Sources.IsRaw("iron_plate"));
        Assert.False(Content.Sources.IsRaw("no_such_item"));
    }

    [Theory]
    [InlineData("iron_ore")]
    [InlineData("copper_ore")]
    [InlineData("titanium_ore")]
    [InlineData("nickel_ore")]
    [InlineData("neodymium_ore")]
    public void AnOresWorlds_AreExactlyThePlanetTypesWithItsVein(string ore)
    {
        var expected = Content.Planets.Values.Where(p => !p.Void)
            .SelectMany(p => p.Ores.Where(o => o.Block == ore).Select(o => (p.Key, o.MinDepth)))
            .OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        var actual = Content.Sources.Of(ore).Worlds.Select(w => (w.Planet.Key, w.FromDepth))
            .OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TheRichestOrdinaryWorldsComeFirst()
    {
        var titanium = Content.Sources.Of("titanium_ore").Worlds.Where(w => !OreSources.IsSpecial(w.Planet)).ToList();
        Assert.Equal("asteroid_metallic", titanium[0].Planet.Key);
        int firstExotic = titanium.FindIndex(w => w.Planet.Exotic);
        Assert.True(firstExotic > 0 && titanium.Skip(firstExotic).All(w => w.Planet.Exotic));
    }

    [Theory]
    [InlineData("sounder_world")]
    [InlineData("toxica_maxima")]
    [InlineData("gds_desert")]
    [InlineData("asteroid_kuba_w")]
    [InlineData("sol_mars")]
    public void SpecialWorlds_AreNeverNamed(string planet)
        => Assert.True(OreSources.IsSpecial(Content.GetPlanet(planet)!));

    [Fact]
    public void TheOtherWays_ComeFromTheirOwnData()
    {
        SourceKinds Of(string item) => Content.Sources.Of(item).Kinds;
        Assert.True(Of("titanium_ore").HasFlag(SourceKinds.Traders));    // market.json
        Assert.True(Of("titanium_plate").HasFlag(SourceKinds.Wrecks));   // space_salvage.json
        Assert.True(Of("guardian_plate").HasFlag(SourceKinds.Machines)); // enemies.json
        Assert.True(Of("robber_cloth").HasFlag(SourceKinds.Robbers));
        Assert.False(Of("robber_cloth").HasFlag(SourceKinds.Machines));
        Assert.True(Of("nickel_ore").HasFlag(SourceKinds.Chests));       // loot_tables.json
        Assert.True(Of("milk").HasFlag(SourceKinds.Animals));            // creatures.json
        Assert.True(Of("toxic_fruit_long").HasFlag(SourceKinds.Plants)); // the poisonous twin of a fruit
        Assert.True(Of("tar").HasFlag(SourceKinds.Digging));
    }

    [Fact]
    public void AYoungVein_NamesTheGenerationItNeeds()
    {
        var rocky = Content.GetPlanet("rocky")!;
        Assert.Equal(53, Content.Sources.Of("quartz").Worlds.Single(w => w.Planet == rocky).MinGeneration);
        Assert.Contains(OreSources.VeinsOf(rocky, NewestGeneration), v => v.Block == "quartz_ore");
        var old = OreSources.VeinsOf(rocky, 52);
        Assert.DoesNotContain(old, v => v.Block == "quartz_ore");
        Assert.Equal(old.OrderBy(v => v.MinDepth).Select(v => v.Block), old.Select(v => v.Block));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The growth forms (generation 62): the shared rules — which blocks they are, how tall a bundle is —, their blocks, the table
/// <c>data/growth.json</c> and the pure rules of a heart (<c>GrowthRules</c>). What a generated world looks like is
/// <see cref="GrowthWorldTests"/>, what the server does with them <see cref="GrowthServerTests"/>.
/// </summary>
public sealed class GrowthFormsTests
{
    private readonly GameContent _content = TestContent.Shared;

    // --- The shared rules ---

    [Theory]
    [InlineData(GrowthForms.PrismClusterKey, 0.95f, 1.45f)]
    [InlineData(GrowthForms.OrbClusterKey, 0.6f, 1.1f)]
    [InlineData(GrowthForms.BigTuftKey, 0.7f, 1.1f)]
    [InlineData(GrowthForms.LedgeVineKey, 1f, 1f)] // always the whole cell, so that a strand has no gap
    [InlineData(GrowthForms.FingerCoralKey, 0.5f, 1.1f)]
    [InlineData(GrowthForms.BlossomVineKey, 0.9f, 1.7f)]
    public void Height_IsOneOfFourSteps_TakenFromTheCell(string key, float min, float max)
    {
        var steps = Enumerable.Range(0, GrowthForms.Steps).Select(s => GrowthForms.HeightOfStep(key, s)).ToArray();
        Assert.Equal(min, steps[0], 4);
        Assert.Equal(max, steps[^1], 4);
        Assert.Equal(steps.OrderBy(h => h), steps);

        var counts = new int[GrowthForms.Steps];
        for (int i = 0; i < 4000; i++)
        {
            int x = i % 80, y = 60 + (i % 7), z = (i / 80) - 25;
            int step = GrowthForms.StepAt(key, x, y, z);
            counts[step]++;
            Assert.Equal(steps[step], GrowthForms.Height(key, x, y, z)); // the height IS the step's: one mesh per step
        }

        Assert.All(counts, n => Assert.InRange(n, 850, 1150)); // every height as often as the others
    }

    [Theory]
    [InlineData("flora_grasstuft")]
    [InlineData("flora_crystal")]
    [InlineData("stone")]
    [InlineData("")]
    public void EveryOtherBlock_IsNoGrowthForm(string key)
    {
        Assert.False(GrowthForms.IsGrowthForm(key));
        Assert.False(GrowthForms.IsMineral(key));
        Assert.False(GrowthForms.Hangs(key));
        Assert.Equal(0.0, GrowthForms.RegrowSeconds(key));
        Assert.Equal(0f, GrowthForms.Height(key, 3, 64, -9));
    }

    [Fact]
    public void Heights_ArePinned_SoNoReleaseMovesThem()
    {
        // Client, server and far picture read the height from the cell: a changed hash would reshape every plant in every save.
        Assert.Equal(new[] { 1, 3, 2, 1, 0, 0 }, Enumerable.Range(0, 6).Select(i => GrowthForms.StepAt(GrowthForms.PrismClusterKey, i * 7, 64 + i, -i * 5)));
        Assert.Equal(new[] { 1, 0, 3, 0, 0, 0 }, Enumerable.Range(0, 6).Select(i => GrowthForms.StepAt(GrowthForms.OrbClusterKey, i * 7, 64 + i, -i * 5)));
        Assert.Equal(new[] { 2, 2, 2, 1, 3, 3 }, Enumerable.Range(0, 6).Select(i => GrowthForms.StepAt(GrowthForms.BigTuftKey, i * 7, 64 + i, -i * 5)));
        Assert.Equal(new[] { 2, 1, 2, 0, 1, 1 }, Enumerable.Range(0, 6).Select(i => GrowthForms.StepAt(GrowthForms.FingerCoralKey, i * 7, 64 + i, -i * 5)));
        Assert.Equal(new[] { 2, 0, 1, 2, 1, 3 }, Enumerable.Range(0, 6).Select(i => GrowthForms.StepAt(GrowthForms.BlossomVineKey, i * 7, 64 + i, -i * 5)));
    }

    [Fact]
    public void WhichFormHangs_AndHowLongEachTakesToComeBack()
    {
        Assert.Equal(new[] { GrowthForms.LedgeVineKey, GrowthForms.BlossomVineKey }, GrowthForms.Keys.Where(GrowthForms.Hangs));
        Assert.Equal(new[] { GrowthForms.PrismClusterKey, GrowthForms.FingerCoralKey }, GrowthForms.Keys.Where(GrowthForms.IsMineral));
        Assert.Equal(new[] { 600.0, 0.0, 0.0, 0.0, 600.0, 120.0 }, GrowthForms.Keys.Select(GrowthForms.RegrowSeconds)); // 0 = a plant's half minute
    }

    // --- The blocks ---

    [Fact]
    public void TheBlocks_ArePickedByHand_AndNeitherBurnNorShine()
    {
        var drops = new Dictionary<string, (string Item, int Count)[]>
        {
            [GrowthForms.PrismClusterKey] = new[] { ("crystal", 1) },
            [GrowthForms.OrbClusterKey] = new[] { ("berries", 1), ("plant_fiber", 1) },
            [GrowthForms.BigTuftKey] = new[] { ("plant_fiber", 2) },
            [GrowthForms.LedgeVineKey] = new[] { ("plant_fiber", 1) },
            [GrowthForms.FingerCoralKey] = new[] { ("salt", 2) },
            [GrowthForms.BlossomVineKey] = new[] { ("berries", 1), ("plant_fiber", 1) },
        };
        foreach (string key in GrowthForms.Keys)
        {
            var block = _content.GetBlock(key)!;
            Assert.Equal("flora", block.Category);
            Assert.Equal(drops[key], block.Drops.Select(d => (d.Item, d.Count)).OrderBy(d => d.Item, System.StringComparer.Ordinal));
            Assert.Equal(ToolKind.None, block.RequiredTool);
            Assert.Equal(0, block.MinToolTier);
            Assert.False(block.Flammable);
            Assert.Null(block.LightColor);
            Assert.Null(block.LightRadius);
            Assert.Null(block.Emission);
            Assert.True(WalkThroughBlocks.IsWalkThrough(key));

            var species = FloraCatalog.Find(key)!;
            Assert.True(species.Growth);
            Assert.False(species.Solid || species.Cultivated || species.Authored || species.Fruit || species.Aquatic);
            Assert.Equal(GrowthForms.Hangs(key), species.Hanging);
            Assert.Equal(key == GrowthForms.LedgeVineKey, species.Clings);
            Assert.Equal(WorldDescription.GrowthFormsGeneration, species.MinGeneration);
            Assert.All(species.Hosts, host => Assert.NotNull(_content.GetBlock(host)));
        }
    }

    [Fact]
    public void ACrystalGroupAndACoral_AreNeverToxic_OnAnyWorld()
    {
        int orbToxic = 0;
        foreach (var planet in _content.Planets.Values.Where(p => p.Growth is not null))
        {
            for (long seed = 1; seed <= 6; seed++)
            {
                var roster = FloraGenerator.GenerateRoster(planet, seed * 977, WorldDescription.GrowthFormsGeneration);
                Assert.False(roster.Single(s => s.BlockKey == GrowthForms.PrismClusterKey).Toxic, planet.Key);
                Assert.False(roster.Single(s => s.BlockKey == GrowthForms.FingerCoralKey).Toxic, planet.Key);
                orbToxic += roster.Single(s => s.BlockKey == GrowthForms.OrbClusterKey).Toxic ? 1 : 0;
            }
        }

        Assert.True(orbToxic > 0, "a ball plant is a plant like the others: some worlds roll it poisonous");
    }

    [Fact]
    public void TheRoster_ListsAFormAsGrowing_OnlyWhereTheTableNamesIt_AndNeverOnAnOlderWorld()
    {
        foreach (var planet in _content.Planets.Values)
        {
            foreach (var species in FloraGenerator.GenerateRoster(planet, 4711, WorldDescription.GrowthFormsGeneration).Where(s => GrowthForms.IsGrowthForm(s.BlockKey)))
            {
                Assert.Equal(planet.Growth?.Grows(species.BlockKey) == true, species.Active);
            }

            Assert.DoesNotContain(FloraGenerator.GenerateRoster(planet, 4711, WorldDescription.GrowthFormsGeneration - 1),
                s => GrowthForms.IsGrowthForm(s.BlockKey) && s.Active);
        }
    }

    // --- The table ---

    [Fact]
    public void TheTable_NamesWorldsWithAir_AndNoWorldWithALookOfItsOwn()
    {
        Assert.Equal(GrowthForms.Keys, _content.Growth.Forms.Select(f => f.Block));
        Assert.True(_content.Growth.Worlds.Count >= 25);
        foreach (var world in _content.Growth.Worlds)
        {
            var planet = _content.GetPlanet(world.Planet)!;
            Assert.Same(world, planet.Growth);
            Assert.False(planet.IsAirless, world.Planet);
            Assert.False(planet.Void, world.Planet);
            Assert.False(planet.Key.StartsWith("sol_", System.StringComparison.Ordinal), world.Planet);
            Assert.True(planet.FloraDensity > 0.0, world.Planet);
        }

        Assert.All(new[] { "flower_fields", "gamer_hills", "scrapyard", "titas", "valuma", "sounder_world", "asteroid", "orbital_station" },
            key => Assert.Null(_content.GetPlanet(key)!.Growth));
    }

    [Fact]
    public void ABrokenTable_IsNamed()
    {
        var content = new GameContent(
            blocks: new[] { new BlockDefinition { Key = "flora_grasstuft" }, new BlockDefinition { Key = GrowthForms.BigTuftKey } },
            items: System.Array.Empty<ItemDefinition>(),
            recipes: System.Array.Empty<RecipeDefinition>(),
            blueprints: System.Array.Empty<BlueprintDefinition>(),
            shipModules: System.Array.Empty<ShipModuleDefinition>(),
            locales: new Dictionary<GameLocale, Dictionary<string, string>>(),
            planets: new[] { new PlanetType { Key = "savanna" } });
        content.SetGrowth(new GrowthTable
        {
            Hearts = 1.5,
            Forms =
            {
                new GrowthFormRow { Block = "flora_grasstuft" },
                new GrowthFormRow { Block = GrowthForms.BigTuftKey, Min = 4, Max = 12, Search = 5, Rim = "stone", Places = { ["moon"] = 1.0 } },
            },
            Worlds =
            {
                new GrowthWorld { Planet = "nowhere" },
                new GrowthWorld { Planet = "savanna", Forms = { [GrowthForms.OrbClusterKey] = 0.4, [GrowthForms.BigTuftKey] = 0.9 }, VineFibre = 40 },
            },
        });

        var ex = Assert.Throws<ContentValidationException>(content.Validate);
        foreach (string part in new[] { "hearts", "flora_grasstuft", "bundles together", "search is", "'moon'", "rim 'stone'", "'nowhere'", "which is no form of the table", "add up", "vineFibre" })
        {
            Assert.Contains(ex.Problems, p => p.StartsWith("Growth", System.StringComparison.Ordinal) && p.Contains(part, System.StringComparison.Ordinal));
        }
    }

    // --- The rules of a heart ---

    [Fact]
    public void AHeart_FillsItsMiddleFirst_AndPutsTheRimOutside()
    {
        var row = new GrowthFormRow { Block = GrowthForms.OrbClusterKey, Min = 2, Max = 4, RimMin = 1, RimMax = 3 };
        var sizes = new HashSet<int>();
        for (ulong hash = 1; hash <= 400; hash++)
        {
            var spots = GrowthRules.SpotsFor(hash * 0x9E3779B97F4A7C15UL, row, 1, 2);
            sizes.Add(spots.Count);
            Assert.InRange(spots.Count(s => s.Form == 1), 2, 4);
            Assert.InRange(spots.Count(s => s.Form == 2), 1, 3);
            Assert.Equal(spots.Count, spots.Select(s => (s.DX, s.DZ)).Distinct().Count());
            Assert.All(spots, s => Assert.InRange(System.Math.Abs(s.DX) + System.Math.Abs(s.DZ), 0, 3));
            Assert.Equal((0, 0), (spots[0].DX, spots[0].DZ)); // the shuffle never empties the middle
            Assert.Equal(spots.Select(s => (s.DX, s.DZ, s.Form)),
                GrowthRules.SpotsFor(hash * 0x9E3779B97F4A7C15UL, row, 1, 2).Select(s => (s.DX, s.DZ, s.Form)));
        }

        Assert.Equal(new[] { 3, 4, 5, 6, 7 }, sizes.OrderBy(n => n));
        Assert.All(GrowthRules.SpotsFor(5, row, 1, -1), s => Assert.Equal(1, s.Form)); // no rim form: no rim
    }

    [Fact]
    public void TheSmallPlants_PayForTheBundles()
    {
        var tuft = new GrowthBid(new GrowthYield(2, 0, 0), default, free: false);
        var grass = new GrowthYield(1, 0, 0);
        var bids = Enumerable.Repeat(tuft, 4).ToList();
        var small = Enumerable.Repeat(grass, 6).ToList();
        var planted = new bool[4];
        var gone = new bool[6];

        // Six tufts of grass, a third stays: they pay for two bundles, no more.
        var open = GrowthRules.Settle(bids, small, 1.0 / 3.0, default, planted, gone);
        Assert.Equal(new[] { true, true, false, false }, planted);
        Assert.Equal(4, gone.Count(g => g));
        Assert.Equal(default, open);

        // Nothing around: nothing grows. A crystal group asks for no payment, but takes the crystal plant that stands there.
        Assert.False(Planted(tuft));
        Assert.True(Planted(new GrowthBid(new GrowthYield(0, 0, 1), default, free: true)));
        var two = new List<GrowthYield> { grass, new(1, 0, 1) };
        gone = new bool[2];
        GrowthRules.Settle(new[] { new GrowthBid(new GrowthYield(0, 0, 1), default, free: true) }, two, 0.0, default, new bool[1], gone);
        Assert.Equal(new[] { false, true }, gone);

        // Another heart owes a crystal: the crystal plant goes and its fibre buys part of the tuft.
        gone = new bool[2];
        open = GrowthRules.Settle(new[] { tuft }, two, 0.0, new GrowthYield(0, 0, 1), new bool[1], gone);
        Assert.Equal(new[] { true, true }, gone);
        Assert.Equal(default, open);

        // A heart that owes the vines two fibres: two more tufts of grass go, and the bundle stands all the same.
        gone = new bool[6];
        open = GrowthRules.Settle(new[] { tuft }, small, 0.0, new GrowthYield(2, 0, 0), planted = new bool[1], gone);
        Assert.True(planted[0]);
        Assert.Equal(4, gone.Count(g => g));
        Assert.Equal(default, open);
        Assert.Equal(2.5, Enumerable.Range(1, 4000).Average(i => GrowthRules.Owed(StableHashing.Mix64((ulong)i), 3, 2.5)), 1);

        static bool Planted(GrowthBid bid)
        {
            var planted = new bool[1];
            GrowthRules.Settle(new[] { bid }, System.Array.Empty<GrowthYield>(), 0.0, default, planted, System.Array.Empty<bool>());
            return planted[0];
        }
    }
}

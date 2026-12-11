// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The structures of a generation-53 world whose rooms the furnisher fills, pinned before generation 54 (#4341).</summary>
public sealed partial class RoomFurnisherGoldenTests
{
    private const int Gen53 = WorldDescription.HivesAndGemsGeneration;

    private static List<StructureTemplate> ModulePool() => Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    /// <summary>An integer-only hill (no trigonometry: a pinned hash must not hang on a platform's last float bit).</summary>
    private static int Steps(int x, int z) => 64 + (((x * 7) + (z * 3)) / 11 % 5) - (((x + (2 * z)) / 17) % 3);

    private static ulong Hash(SettlementStructure s, IReadOnlyList<string>? composition = null)
    {
        var h = StructureGoldens.Settlement(new StructureGoldenHash(Content), s);
        foreach (string key in composition ?? Array.Empty<string>())
        {
            h.Add(key);
        }

        return h.Value;
    }

    /// <summary>Procedural, module and kit settlements and whole templates of a generation-53 world.</summary>
    [Fact]
    public void Generation53Settlements_StandAsBefore()
    {
        var cases = new List<(string, ulong)>();
        var pool = ModulePool();
        foreach (string tier in new[] { "village", "town", "city" })
        {
            foreach (long seed in new long[] { 1, 20261211 })
            {
                cases.Add(($"gen53a:settlement:{tier}:{N(seed)}", Hash(SettlementGenerator.Generate(tier, false, seed, "grass", Content, terrainGeneration: Gen53))));
                var composition = new List<string>();
                var modules = SettlementGenerator.Generate(tier, false, seed, "sand", Content, pool, 0.5, composition, terrainGeneration: Gen53);
                cases.Add(($"gen53a:modules:{tier}:{N(seed)}", Hash(modules, composition)));
            }
        }

        foreach (var kit in Content.StructureKits.Where(k => k.KindOrDefault == StructureKit.KindSettlement && !k.IsPlanned && k.Tier == "village")
                     .OrderBy(k => k.Key, StringComparer.Ordinal).Take(2))
        {
            var layout = SettlementLayoutSpec.FromKit(kit, kit.Tier, new Random(3));
            var composition = new List<string>();
            var s = SettlementGenerator.Generate(kit.Tier, false, 3, "grass", Content, null, 0, composition, null, layout, kit, pool,
                terrainGeneration: Gen53);
            cases.Add(($"gen53a:kit:{kit.Key}", Hash(s, composition)));
        }

        foreach (var t in Content.SettlementTemplates.Where(t => !t.IsModule).OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            var stamp = new TemplateStamp { Turns = 1, Seed = 5, Surface = "grass", TerrainGeneration = Gen53 };
            cases.Add(($"gen53a:template:{t.Key}", Hash(SettlementGenerator.FromTemplate(t, Content, null, stamp))));
        }

        StructureGoldens.AssertPinned("generation-53 settlements", Generation53Pins, cases, scope: "gen53a:");
    }

    /// <summary>Planned settlements of a generation-53 world (plan revision 3) and a city with its suburbs.</summary>
    [Fact]
    public void Generation53PlannedSettlementsAndCities_StandAsBefore()
    {
        var cases = new List<(string, ulong)>();
        var pool = ModulePool();
        foreach (var (kit, tier) in new[] { ("village_grown_1", "village"), ("village_grown_3", "village"), ("town_grid_1", "town"), ("city_grown_1", "city") })
        {
            foreach (long seed in new long[] { 2, 9 })
            {
                var plan = SettlementPlanner.Plan(new SettlementPlanRequest
                {
                    Tier = tier,
                    Seed = seed,
                    Kit = Content.KitByKey(kit)!,
                    Pool = pool,
                    Ground = Steps,
                    Revision = SettlementPlan.RevisionFor(Gen53),
                });
                cases.Add(($"gen53b:plan:{kit}:{N(seed)}", Hash(SettlementPlanBaker.Bake(plan, tier, false, seed, "grass", Content, pool))));
            }
        }

        foreach (string? key in new[] { null, "city_gds_grown_1" })
        {
            var kit = key is null ? null : Content.KitByKey(key)!;
            var composition = new List<string>();
            var suburbs = new List<string>();
            var city = kit is null
                ? CityGenerator.Generate(11, Content, Array.Empty<CityGenerator.OpenZone>(), pool, 0.5, composition, null, terrainGeneration: Gen53)
                : CityGenerator.Generate(23, Content, Array.Empty<CityGenerator.OpenZone>(), null, 0.0, composition, null, CityLayoutSpec.FromKit(kit), kit,
                    pool, terrainGeneration: Gen53, suburbPlans: suburbs);
            cases.Add(($"gen53b:city:{key ?? "procedural"}", Hash(city, composition.Concat(suburbs).ToList())));
        }

        StructureGoldens.AssertPinned("generation-53 planned settlements and cities", Generation53Pins, cases, scope: "gen53b:");
    }

    /// <summary>Kit stations of a generation-53 world, composed and replayed — a kit station is stamped again every session.</summary>
    [Fact]
    public void Generation53KitStations_StandAsBefore()
    {
        var cases = new List<(string, ulong)>();
        foreach (var (key, purpose) in new[] { ("station_small_1", ""), ("station_medium_1", ""), ("station_medium_trade_1", StationPurposes.Trade), ("station_large_research_1", StationPurposes.Research) })
        {
            var kit = Content.KitByKey(key)!;
            foreach (long seed in new long[] { 1, 3 })
            {
                int colour = purpose.Length > 0 ? StationPurposes.ColourFor(seed) : 0;
                var s = StationKitComposer.Compose(kit, k => Content.TemplateByKey(StructureKit.KindStation, k), seed, Content,
                    out var composition, out var failure, purpose, colour, Gen53);
                Assert.True(s != null, $"{key}: {failure}");
                ulong hash = StructureGoldens.Station(Content, s!);
                cases.Add(($"gen53c:station:{key}:{N(seed)}", hash));
                var replay = StationKitComposer.Replay(composition, k => Content.TemplateByKey(StructureKit.KindStation, k), Content, kit.Tier,
                    out var replayFailure, Gen53);
                Assert.True(replay != null, $"{key} replay: {replayFailure}");
                Assert.Equal(hash, StructureGoldens.Station(Content, replay!));
            }
        }

        StructureGoldens.AssertPinned("generation-53 kit stations", Generation53Pins, cases, scope: "gen53c:");
    }

    /// <summary>Taken 2026-12-11 with the build before generation 54 (#4341).</summary>
    private static readonly Dictionary<string, string> Generation53Pins = new(StringComparer.Ordinal)
    {
        ["gen53a:settlement:village:1"] = "b47494fd5a011078",
        ["gen53a:modules:village:1"] = "c90507159e9ef9b2",
        ["gen53a:settlement:village:20261211"] = "b5593418962ce361",
        ["gen53a:modules:village:20261211"] = "c6a4a7697f7d3739",
        ["gen53a:settlement:town:1"] = "4c63a0753e378f49",
        ["gen53a:modules:town:1"] = "565c5b646bccce7d",
        ["gen53a:settlement:town:20261211"] = "a3033a7d8ee001d6",
        ["gen53a:modules:town:20261211"] = "22a1c7b5569ddbdb",
        ["gen53a:settlement:city:1"] = "b332c202dd6583de",
        ["gen53a:modules:city:1"] = "f7db1daf0f17b4ef",
        ["gen53a:settlement:city:20261211"] = "8a1f8d883cccd8af",
        ["gen53a:modules:city:20261211"] = "3ffda7634dc07d34",
        ["gen53a:kit:village_default_1"] = "3786f0ad35b87cc6",
        ["gen53a:kit:village_modular_1"] = "de9d795c3d37b662",
        ["gen53a:template:river_hamlet"] = "b6bbd34450f9d787",
        ["gen53a:template:river_hamlet_home"] = "b60b289f1033488e",
        ["gen53a:template:stilt_hamlet"] = "bb1b330f5708b531",
        ["gen53a:template:stilt_hamlet_home"] = "f47749cb5ab457a1",
        ["gen53a:template:stone_roundhouse"] = "c658ff6617cbb374",
        ["gen53a:template:stone_roundhouse_home"] = "0ca6a3adfd8f9f29",
        ["gen53a:template:walled_market"] = "1aeca72c6a499ea2",
        ["gen53a:template:walled_market_home"] = "908f0d81685b1b8b",
        ["gen53b:plan:village_grown_1:2"] = "f14c380999e07c1b",
        ["gen53b:plan:village_grown_1:9"] = "58acc614792a15d1",
        ["gen53b:plan:village_grown_3:2"] = "6ffd3a5f9eb5dd5e",
        ["gen53b:plan:village_grown_3:9"] = "f7559591522c0793",
        ["gen53b:plan:town_grid_1:2"] = "8ac8993957cb3186",
        ["gen53b:plan:town_grid_1:9"] = "3e254eb34dec57df",
        ["gen53b:plan:city_grown_1:2"] = "fa06c412748d6467",
        ["gen53b:plan:city_grown_1:9"] = "c125c1dba3074842",
        ["gen53b:city:procedural"] = "38351a555f2a7e42",
        ["gen53b:city:city_gds_grown_1"] = "300efd921d366bf9",
        ["gen53c:station:station_small_1:1"] = "d05f19d1691d20db",
        ["gen53c:station:station_small_1:3"] = "1f5207dbba27b20a",
        ["gen53c:station:station_medium_1:1"] = "57390feb15f5ef47",
        ["gen53c:station:station_medium_1:3"] = "512b38b0bffa9a77",
        ["gen53c:station:station_medium_trade_1:1"] = "1afb95c758b03fce",
        ["gen53c:station:station_medium_trade_1:3"] = "9d3ca44284a23728",
        ["gen53c:station:station_large_research_1:1"] = "b355c1f6ed08fa5a",
        ["gen53c:station:station_large_research_1:3"] = "52d96d36ad62a753",
    };
}

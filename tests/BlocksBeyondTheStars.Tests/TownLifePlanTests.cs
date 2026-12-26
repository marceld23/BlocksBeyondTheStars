// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The town life in the plans (terrain generation 63, #4681-#4684): the eighth city kits and the fourth town kits are the ones
/// before plus the new buildings, which come on top of the drawn ones — so every older building keeps its share; how many
/// cities and towns have a school, a fire station, a scrapyard; and the family rule: no settlement with houses is without a
/// child's bed. The modules are in <see cref="TownLifeModuleTests"/>, the untouched older worlds in
/// <see cref="TownLifeGenerationPinTests"/>.
/// </summary>
public sealed class TownLifePlanTests
{
    private const int Seeds = 200;
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private readonly ITestOutputHelper _out;

    public TownLifePlanTests(ITestOutputHelper output) => _out = output;

    private static SettlementPlan Plan(string kit, string tier, long seed, bool families = true)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = Content.KitByKey(kit)!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            WaterSide = (int)(seed % 5) - 1,
            Families = families,
        });

    private static int ChildBeds(SettlementPlan plan)
        => plan.Lots.Sum(l => l.Module.Length == 0 ? 0 : FamilyHouses.ChildBeds(SettlementPlanner.ModuleByKey(Pool, l.Module)));

    [Fact]
    public void TheNewKits_AreTheOnesBefore_PlusTheTownLife_AndVillagesKeepTheirs()
    {
        int now = WorldDescription.TownLifeGeneration;
        string[] Keys(string tier, int generation) => Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", generation)
            .Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "city_grown_8", "city_grid_8" }, Keys("city", now));
        Assert.Equal(new[] { "city_grown_7", "city_grid_7" }, Keys("city", now - 1));
        Assert.Equal(new[] { "town_grown_4", "town_grid_4" }, Keys("town", now));
        Assert.Equal(new[] { "town_grown_3", "town_grid_3" }, Keys("town", now - 1));
        Assert.Equal(new[] { "village_grown_3", "village_grid_3" }, Keys("village", now));
        Assert.Equal(new[] { "hamlet_grown_3", "hamlet_grid_3" }, Keys("hamlet", now));

        string Entry(KitEntry e) => $"{e.Module}|{e.Min}|{e.Max}|{e.Required}|{e.Weight}";
        foreach (var (before, after, modules) in new[]
        {
            ("city_grown_7", "city_grown_8", new[] { "city_school_1", "city_fire_station_1", "city_scrapyard_1", "city_scrapyard_2" }),
            ("city_grid_7", "city_grid_8", new[] { "city_school_1", "city_fire_station_1", "city_scrapyard_1", "city_scrapyard_2" }),
            ("town_grown_3", "town_grown_4", new[] { "town_school_1" }),
            ("town_grid_3", "town_grid_4", new[] { "town_school_1" }),
        })
        {
            var old = Content.KitByKey(before)!;
            var kit = Content.KitByKey(after)!;
            Assert.Equal((now, 0, now - 1), (kit.MinTerrainGeneration, kit.MaxTerrainGeneration, old.MaxTerrainGeneration));
            Assert.Equal((old.Extent, old.ModulesMin, old.ModulesMax, old.Layout, old.Weight), (kit.Extent, kit.ModulesMin, kit.ModulesMax, kit.Layout, kit.Weight));
            Assert.Equal(old.Entries.Select(Entry), kit.Entries.Take(old.Entries.Count).Select(Entry));
            var added = kit.Entries.Skip(old.Entries.Count).ToList();
            Assert.Equal(modules.SelectMany(m => new[] { m, m + "_alien" }), added.Select(e => e.Module));
            Assert.All(added, e => Assert.True(e.Min == 0 && e.Max == 1 && !e.Required && e.Weight is >= 1 and <= 100, $"{e.Module}: a chance in per cent"));
        }

        foreach (var kit in Content.StructureKits.Where(k => k.Kind == StructureKit.KindSettlement && k.MinTerrainGeneration < now))
        {
            Assert.DoesNotContain(kit.Entries, e => StructureRoles.IsTownLifeBuilding(SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole));
        }
    }

    /// <summary>The share of the cities each building stands in, over 200 seeds per kit: the new three where the kit wants them,
    /// never two of one function, and every older building within three points of the kit before (the supermarket and the
    /// spaceport, which every city should have, too).</summary>
    [Theory]
    [InlineData("city_grown_7", "city_grown_8")]
    [InlineData("city_grid_7", "city_grid_8")]
    public void ACity_GetsTheTownLifeOnTop_AndNoOlderBuildingBecomesRarer(string before, string after)
    {
        var older = StructureRoles.CityBuildings.Where(f => !StructureRoles.IsTownLifeBuilding(f)).Concat(StructureRoles.CityServices).ToList();
        var was = Shares(before, "city", out double lotsBefore);
        var now = Shares(after, "city", out double lotsNow);
        _out.WriteLine($"lots: {before} {lotsBefore:F1}, {after} {lotsNow:F1}");
        foreach (string f in older.Concat(StructureRoles.TownLifeBuildings))
        {
            _out.WriteLine($"{after} {f}: {now.GetValueOrDefault(f):P1} (before {was.GetValueOrDefault(f):P1})");
        }

        _out.WriteLine($"{after} scrapyard with the house: {now.GetValueOrDefault("house+yard"):P1}, the yard alone: {now.GetValueOrDefault("yard"):P1}");
        Assert.All(older, f => Assert.True(now.GetValueOrDefault(f) >= was.GetValueOrDefault(f) - 0.03, $"{f}: {was.GetValueOrDefault(f):P1} -> {now.GetValueOrDefault(f):P1}"));
        Assert.InRange(now[StructureRoles.School], 0.52, 0.68);
        Assert.InRange(now[StructureRoles.FireStation], 0.42, 0.58);
        Assert.InRange(now[StructureRoles.Scrapyard], 0.42, 0.58);
        Assert.True(now["house+yard"] > now["yard"] && now["yard"] > 0.05, "the yard with the house is the usual one");
    }

    [Theory]
    [InlineData("town_grown_3", "town_grown_4")]
    [InlineData("town_grid_3", "town_grid_4")]
    public void ATown_HasASchoolInAboutTwoOfFive_AndNeitherAScrapyardNorAFireStation(string before, string after)
    {
        var was = Shares(before, "town", out double lotsBefore);
        var now = Shares(after, "town", out double lotsNow);
        _out.WriteLine($"{after}: school {now[StructureRoles.School]:P1}; lots {lotsBefore:F1} -> {lotsNow:F1}");
        Assert.InRange(now[StructureRoles.School], 0.35, 0.45);
        Assert.DoesNotContain(StructureRoles.Scrapyard, now.Keys);
        Assert.DoesNotContain(StructureRoles.FireStation, now.Keys);
        foreach (string f in new[] { StructureRoles.Market, StructureRoles.Board, StructureRoles.Tavern, StructureRoles.Clinic, StructureRoles.Library, StructureRoles.Pen, StructureRoles.Field })
        {
            _out.WriteLine($"{after} {f}: {now.GetValueOrDefault(f):P1} (before {was.GetValueOrDefault(f):P1})");
            Assert.True(now.GetValueOrDefault(f) >= was.GetValueOrDefault(f) - 0.03, f);
        }
    }

    private static Dictionary<string, double> Shares(string kit, string tier, out double lots)
    {
        var hits = new Dictionary<string, double>(StringComparer.Ordinal);
        lots = 0;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            var plan = Plan(kit, tier, seed);
            lots += plan.Lots.Count(l => l.Module.Length > 0) / (double)Seeds;
            foreach (var g in plan.Lots.GroupBy(l => l.Function))
            {
                Assert.True(!StructureRoles.IsCityBuilding(g.Key) || g.Count() == 1, $"{kit} seed {seed}: {g.Count()} x {g.Key}");
                hits[g.Key] = hits.GetValueOrDefault(g.Key) + (1.0 / Seeds);
            }

            if (plan.Lots.FirstOrDefault(l => l.Function == StructureRoles.Scrapyard) is { } yard)
            {
                string kind = yard.Module.StartsWith("city_scrapyard_1", StringComparison.Ordinal) ? "house+yard" : "yard";
                hits[kind] = hits.GetValueOrDefault(kind) + (1.0 / Seeds);
            }
        }

        return hits;
    }

    /// <summary>No settlement with houses is without a child: every plan of every regular kit of generation 63 has the beds
    /// <see cref="FamilyHouses.Wanted"/> asks for — six where a school stands — and swapping the houses changes nothing else.</summary>
    [Theory]
    [InlineData("hamlet_grown_3", "hamlet", 1)]
    [InlineData("hamlet_grid_3", "hamlet", 1)]
    [InlineData("village_grown_3", "village", 2)]
    [InlineData("village_grid_3", "village", 2)]
    [InlineData("town_grown_4", "town", 3)]
    [InlineData("town_grid_4", "town", 3)]
    [InlineData("city_grown_8", "city", 3)]
    [InlineData("city_grid_8", "city", 3)]
    [InlineData("town_grown_1", "town", 3)] // a kit from before, drawn now and then
    [InlineData("village_grid_2", "village", 2)]
    public void EverySettlementWithHouses_HasChildrensBeds(string kit, string tier, int atLeast)
    {
        int houseless = 0, schools = 0, min = int.MaxValue, minSchool = int.MaxValue;
        double sum = 0;
        for (long seed = 1; seed <= 120; seed++)
        {
            var plan = Plan(kit, tier, seed);
            var plain = Plan(kit, tier, seed, families: false);
            Assert.Equal(plain.Lots.Select(l => (l.Function, l.X, l.Y, l.Z, l.W, l.L, l.Turns, l.Mirrored)),
                plan.Lots.Select(l => (l.Function, l.X, l.Y, l.Z, l.W, l.L, l.Turns, l.Mirrored)));
            int houses = plan.Lots.Count(l => l.Function == StructureRoles.House);
            if (houses == 0)
            {
                houseless++;
                continue;
            }

            int beds = ChildBeds(plan);
            int families = plan.Lots.Count(l => l.Module.Length > 0 && FamilyHouses.ChildBeds(SettlementPlanner.ModuleByKey(Pool, l.Module)) > 0);
            bool school = plan.Lots.Any(l => l.Function == StructureRoles.School);
            schools += school ? 1 : 0;
            sum += beds;
            min = Math.Min(min, beds);
            minSchool = school ? Math.Min(minSchool, beds) : minSchool;
            Assert.True(beds >= Math.Min(school ? 6 : atLeast, houses), $"{kit} seed {seed}: {beds} children's beds in {families} of {houses} houses");
            Assert.True(tier != "city" || families >= 2, $"{kit} seed {seed}: {families} families");
            Assert.Equal(plan.Serialize(), Plan(kit, tier, seed).Serialize());
        }

        _out.WriteLine($"{kit}: at least {min} children's beds, {sum / (120 - houseless):F1} on average; {schools} of 120 with a school, there at least "
            + $"{(schools > 0 ? minSchool : 0)}; {houseless} without a house");
        // A few hamlets are a market and workshops only; so are some places of the older kits, which name fewer houses.
        Assert.InRange(houseless, 0, kit switch { "village_grid_2" => 60, "town_grown_1" => 20, _ => tier == "hamlet" ? 12 : 0 });
    }

    private static SettlementStructure Bake(SettlementPlan plan, string tier, long seed)
        => SettlementPlanBaker.Bake(plan, tier, ruined: false, seed, "grass", Content, Pool);

    /// <summary>The families live by the school (#4682): in every settlement with one at least four children's beds — nearly
    /// everywhere all six; all there are in a town with very few houses — lie within the way a child walks in the morning (<see cref="SchoolDaySystem.SchoolReach"/>), here
    /// as the server measures it, from the first pupil's place.</summary>
    [Theory]
    [InlineData("city_grown_8", "city")]
    [InlineData("city_grid_8", "city")]
    [InlineData("town_grown_4", "town")]
    [InlineData("town_grid_4", "town")]
    public void WhereASchoolStands_TheChildrenLiveNearIt(string kit, string tier)
    {
        var schools = new int[SchoolDaySystem.SchoolChildCap + 1];
        int all = SchoolDaySystem.SchoolChildCap;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            var plan = Plan(kit, tier, seed);
            if (plan.Lots.All(l => l.Function != StructureRoles.School))
            {
                continue;
            }

            var markers = Bake(plan, tier, seed).Markers;
            var school = markers.First(m => m.Type == SettlementPlanBaker.PupilMarker).LocalPos;
            int near = markers.Count(m => m.Type == SettlementPlanBaker.ChildMarker
                && Math.Sqrt(Math.Pow(m.LocalPos.X - school.X, 2) + Math.Pow(m.LocalPos.Y - school.Y, 2) + Math.Pow(m.LocalPos.Z - school.Z, 2)) <= SchoolDaySystem.SchoolReach);
            schools[Math.Min(near, all)]++;
            Assert.True(near >= Math.Min(4, ChildBeds(plan)), $"{kit} seed {seed}: {near} of {ChildBeds(plan)} children's beds in reach"); // a town of three houses has three
        }

        _out.WriteLine($"{kit}: schools by the number of children's beds in reach, 0 to 6: {string.Join(", ", schools)}");
        Assert.True(schools[all] >= schools.Sum() * 0.8, "six children in most schools");
    }

    /// <summary>An entry marked as required (or with a minimum) in somebody's own kit stands in every settlement, whatever its
    /// weight; the chance in per cent is for the others.</summary>
    [Fact]
    public void ARequiredSchool_IsNoRoll()
    {
        var kit = System.Text.Json.JsonSerializer.Deserialize<StructureKit>(System.Text.Json.JsonSerializer.Serialize(Content.KitByKey("town_grown_4")!))!;
        foreach (var e in kit.Entries.Where(e => e.Module.StartsWith("town_school_1", StringComparison.Ordinal)))
        {
            (e.Required, e.Weight) = (true, 1);
        }

        for (long seed = 1; seed <= Seeds; seed++)
        {
            var request = new SettlementPlanRequest { Tier = "town", Seed = seed, Kit = kit, Pool = Pool, Ground = SettlementPlannerTests.Hills };
            Assert.Equal(StructureRoles.School, Assert.Single(SettlementPlanner.PickExtras(request, SettlementPlanner.IsAlien(seed))).FunctionOrRole);
            if (seed <= 40)
            {
                Assert.Single(SettlementPlanner.Plan(request).Lots, l => l.Function == StructureRoles.School);
            }
        }
    }

    /// <summary>Every keeper sleeps in its own building, never in a neighbour's bed and never in a child's (#4682): over many
    /// plans, with the server's own rule. A world from before generation 63 keeps the rule it has.</summary>
    [Fact]
    public void EveryKeeper_SleepsOnItsOwnLot_AndNoChildLosesItsBed()
    {
        using var now = new NpcLifeWorld(Content, "beds63", configure: c => c.World.TerrainGeneration = WorldDescription.TownLifeGeneration);
        using var before = new NpcLifeWorld(Content, "beds62", configure: c => c.World.TerrainGeneration = WorldDescription.TownLifeGeneration - 1);
        int keepers = 0, strayedBefore = 0;
        foreach (var (kit, tier) in new[] { ("town_grown_4", "town"), ("town_grid_4", "town"), ("city_grown_8", "city"), ("city_grid_8", "city") })
        {
            for (long seed = 1; seed <= 60; seed++)
            {
                var layout = Bake(Plan(kit, tier, seed), tier, seed);
                var (posts, childBeds) = now.Server.CityPostBedsForTest(layout);
                Assert.All(posts, p => Assert.True(p.Bed != null && p.OwnLot, $"{kit} seed {seed}: the {p.Post} sleeps at {p.Bed}"));
                Assert.Equal(layout.Markers.Count(m => m.Type == SettlementPlanBaker.ChildMarker), childBeds);
                keepers += posts.Count;
                strayedBefore += before.Server.CityPostBedsForTest(layout).Posts.Count(p => !p.OwnLot);
            }
        }

        _out.WriteLine($"{keepers} keepers, all at home; by the rule of the older worlds {strayedBefore} sleep next door");
        Assert.True(strayedBefore > 0, "the older rule has no stray keeper any more — this test proves nothing");
    }

    /// <summary>A plot-grid settlement of an outgrown kit in a new world houses families too, one in an older world does not.</summary>
    [Theory]
    [InlineData("hamlet_modular_1", "hamlet")]
    [InlineData("village_modular_2", "village")]
    [InlineData("town_modular_1", "town")]
    [InlineData("city_modular_2", "city")]
    public void APlotGridSettlement_HousesFamilies_FromGeneration63(string kitKey, string tier)
    {
        var kit = Content.KitByKey(kitKey)!;
        int houses = 0;
        int Count(int generation, long seed)
        {
            var composition = new List<string>();
            SettlementGenerator.Generate(tier, ruined: false, seed, "grass", Content, Array.Empty<StructureTemplate>(), 0.0, composition,
                layout: SettlementLayoutSpec.FromKit(kit, tier, new Random((int)seed)), kit: kit, kitModules: Pool, terrainGeneration: generation);
            Assert.Contains(composition, k => k.Length > 0);
            houses = composition.Count(k => SettlementPlanner.ModuleByKey(Pool, k) is { FunctionOrRole: StructureRoles.House });
            return composition.Where(k => k.Length > 0).Sum(k => FamilyHouses.ChildBeds(SettlementPlanner.ModuleByKey(Pool, k)));
        }

        int withHouses = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            Assert.Equal(0, Count(WorldDescription.TownLifeGeneration - 1, seed));
            Assert.True(Count(WorldDescription.TownLifeGeneration, seed) > 0 || houses == 0, $"{kitKey} seed {seed}: no child");
            withHouses += houses > 0 ? 1 : 0;
        }

        Assert.True(withHouses >= 8, $"{withHouses} of 20 with houses");
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The city buildings (terrain generation 52, #4223 — tools/gen_city_buildings_modules.py), the plan side: the fourth city
/// kits, the shares of the four buildings, at most one of each, never a garage without a spaceport — and the proof that a
/// world of generation 51 plans every settlement exactly as before. #4480: the fifth city kits (generation 57) are the fourth
/// ones plus the police station (PoliceStationTests), #4592: the sixth ones (generation 60) the fifth plus the restaurant
/// (RestaurantTests); the share and bake rules here run over all of them.
/// </summary>
public sealed class CityBuildingsPlanTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private readonly ITestOutputHelper _out;

    public CityBuildingsPlanTests(ITestOutputHelper output) => _out = output;

    /// <summary>An integer-only hill (no trigonometry: a pinned hash must not hang on a platform's last float bit).</summary>
    private static int Steps(int x, int z) => 64 + (((x * 7) + (z * 3)) / 11 % 5) - (((x + (2 * z)) / 17) % 3);

    private static SettlementPlan PlanFor(string kit, string tier, long seed, int generation)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = Content.KitByKey(kit)!,
            Pool = Pool,
            Ground = Steps,
            WaterSide = (int)(seed % 5) - 1, // every side of the box, and no water at all
            Revision = SettlementPlan.RevisionFor(generation),
        });

    /// <summary>FNV-1a over the pinned plan text: every lot (module, place, turns, mirror, height), every column's kind and
    /// height, the colour and the form.</summary>
    private static ulong Fingerprint(SettlementPlan plan)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in plan.Serialize())
        {
            h = unchecked((h ^ c) * 1099511628211UL);
        }

        return h;
    }

    private static ulong FingerprintOf(string kit, string tier)
    {
        ulong h = 0;
        for (long seed = 1; seed <= 6; seed++)
        {
            h = unchecked((h * 31) + Fingerprint(PlanFor(kit, tier, seed * 7919, WorldDescription.CityServicesGeneration)));
        }

        return h;
    }

    private static SettlementPlan CityPlan(string kit, long seed, int extent = 0)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = "city",
            Seed = seed,
            Kit = Content.KitByKey(kit)!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            WaterSide = (int)(seed % 5) - 1,
            Extent = extent,
        });

    public static IEnumerable<object[]> FourthKits()
    {
        yield return new object[] { "city_grown_4" };
        yield return new object[] { "city_grid_4" };
    }

    /// <summary>The fourth to the eighth city kits (#4480: the fifth ones add the police station, #4592: the sixth ones the
    /// restaurant, #4619: the seventh ones the implant shop, #4682-#4684: the eighth ones the school, the scrapyard and the fire
    /// station).</summary>
    public static IEnumerable<object[]> CityBuildingKits()
    {
        yield return new object[] { "city_grown_4" };
        yield return new object[] { "city_grid_4" };
        yield return new object[] { "city_grown_5" };
        yield return new object[] { "city_grid_5" };
        yield return new object[] { "city_grown_6" };
        yield return new object[] { "city_grid_6" };
        yield return new object[] { "city_grown_7" };
        yield return new object[] { "city_grid_7" };
        yield return new object[] { "city_grown_8" };
        yield return new object[] { "city_grid_8" };
    }

    /// <summary>The city buildings of the seventh kits: all but those of the town life (generation 63, the eighth kits).</summary>
    private static readonly string[] SeventhKitBuildings = StructureRoles.CityBuildings.Where(f => !StructureRoles.IsTownLifeBuilding(f)).ToArray();

    /// <summary>The city buildings of the sixth kits: also without the implant shop (generation 61, the seventh kits).</summary>
    private static readonly string[] SixthKitBuildings = SeventhKitBuildings.Where(f => f != StructureRoles.ImplantShop).ToArray();

    /// <summary>The city buildings of the fifth kits: also without the restaurant (generation 60, the sixth kits).</summary>
    private static readonly string[] FifthKitBuildings = SixthKitBuildings.Where(f => f != StructureRoles.Restaurant).ToArray();

    /// <summary>The city buildings of the fourth kits: also without the police station (generation 57, the fifth kits).</summary>
    private static readonly string[] FourthKitBuildings = FifthKitBuildings.Where(f => f != StructureRoles.Police).ToArray();

    /// <summary>The city buildings a kit may draw.</summary>
    private static string[] BuildingsOf(string kit) => kit[^1] switch
    {
        '4' => FourthKitBuildings,
        '5' => FifthKitBuildings,
        '6' => SixthKitBuildings,
        '7' => SeventhKitBuildings,
        _ => StructureRoles.CityBuildings,
    };

    [Fact]
    public void TheFourthCityKits_AreDrawnFromGeneration52_AndOnlyACityGetsThem()
    {
        int now = WorldDescription.CityBuildingsGeneration;
        Assert.Equal(new[] { "city_grown_4", "city_grid_4" },
            Content.KitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now).Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal));
        Assert.Equal(new[] { "city_grown_3", "city_grid_3" },
            Content.KitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now - 1).Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal));

        // The third city kits are now kits a new world has outgrown: the rare draw from before still reaches them.
        var before = Content.OutgrownKitsFor(StructureKit.KindSettlement, "city", null, "meadowlands", now).Select(k => k.Key).ToList();
        Assert.Contains("city_grown_3", before);
        Assert.Contains("city_grid_3", before);
        Assert.DoesNotContain("city_grown_4", before);

        foreach (string tier in new[] { "hamlet", "village", "town" })
        {
            var kits = Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", now);
            Assert.Equal(new[] { $"{tier}_grown_3", $"{tier}_grid_3" }, kits.Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal));
            Assert.All(kits, k => Assert.DoesNotContain(k.Entries, e => SettlementPlanner.ModuleByKey(Pool, e.Module) is { } m && StructureRoles.IsCityBuilding(m.FunctionOrRole)));
        }

        Assert.Contains(Content.KitByKey("town_grown_3")!.Entries, e => e.Module == "lively_town_landmark_clock"); // a town keeps its old clock
        foreach (var (key, data) in FourthKits().Select(o => (string)o[0]).Select(k => (k, Content.KitByKey(k)!)))
        {
            var third = Content.KitByKey(key.Replace("_4", "_3", StringComparison.Ordinal))!;
            Assert.Equal(now, data.MinTerrainGeneration);
            Assert.Equal(WorldDescription.PoliceStationGeneration - 1, data.MaxTerrainGeneration); // #4480: the fifth kits follow
            Assert.Equal(now - 1, third.MaxTerrainGeneration);
            Assert.DoesNotContain(data.Entries, e => e.Module == "lively_town_landmark_clock"); // the new tower replaces it
            Assert.Equal(third.Entries.Count - 1 + 8, data.Entries.Count);
            Assert.DoesNotContain(data.Entries, e => SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole == StructureRoles.Police);
            foreach (string function in FourthKitBuildings)
            {
                var named = data.Entries.Where(e => SettlementPlanner.ModuleByKey(Pool, e.Module)?.FunctionOrRole == function).ToList();
                Assert.Equal(2, named.Count); // human and alien
                Assert.All(named, e => Assert.True(e.Min == 0 && e.Max == 1 && !e.Required, $"{key}: {e.Module} is no free draw"));
            }
        }
    }

    /// <summary>
    /// The share of the cities a building stands in, over 160 seeds per kit: each of the four in roughly half to two
    /// thirds of them (the garage counting only the cities whose spaceport was seated) — measured at 300 seeds per kit
    /// when the weights were chosen (docs: artifacts/docs/city.md). Never two of one function, never a garage without a
    /// spaceport.
    /// </summary>
    [Theory]
    [MemberData(nameof(CityBuildingKits))]
    public void EachBuilding_StandsInAboutHalfToTwoThirdsOfTheCities_AtMostOnce(string kit)
    {
        const int Seeds = 160;
        var buildings = BuildingsOf(kit);
        var stands = buildings.ToDictionary(f => f, _ => 0, StringComparer.Ordinal);
        int ported = 0;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            var plan = CityPlan(kit, seed);
            bool port = plan.Lots.Any(l => l.Function == StructureRoles.Spaceport);
            ported += port ? 1 : 0;
            foreach (string function in buildings)
            {
                int n = plan.Lots.Count(l => l.Function == function);
                Assert.True(n <= 1, $"{kit} seed {seed}: {n} × {function}");
                stands[function] += n;
            }

            Assert.True(port || !plan.Lots.Any(l => l.Function == StructureRoles.Garage), $"{kit} seed {seed}: a garage without a spaceport");
        }

        var shares = buildings.ToDictionary(f => f, f => stands[f] / (double)(f == StructureRoles.Garage ? ported : Seeds), StringComparer.Ordinal);
        foreach (var (function, share) in shares)
        {
            _out.WriteLine($"{kit} {function}: {share:P1} ({ported} of {Seeds} cities with a spaceport)");
        }

        // The police station, the restaurant and the implant shop are drawn for "about every second city" (their own tests: 0.38 to 0.62) …
        Assert.All(shares.Where(s => s.Key is StructureRoles.Police or StructureRoles.Restaurant or StructureRoles.ImplantShop), s => Assert.InRange(s.Value, 0.38, 0.62));
        // … the first four for half to two thirds; the town life's three have shares of their own (TownLifePlanTests).
        Assert.All(shares.Where(s => s.Key is not (StructureRoles.Police or StructureRoles.Restaurant or StructureRoles.ImplantShop)
            && !StructureRoles.IsTownLifeBuilding(s.Key)), s => Assert.InRange(s.Value, 0.45, 0.75));
    }

    [Fact]
    public void AGarage_IsDropped_WhenTheCityHasNoSpaceport()
    {
        var kit = Content.KitByKey("city_grown_4")!;
        int dropped = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            // A box of 56 cannot take the apron of 59 × 40: the spaceport is picked but never seated.
            var request = new SettlementPlanRequest { Tier = "city", Seed = seed, Kit = kit, Pool = Pool, Extent = 56 };
            var picked = SettlementPlanner.PickModules(request, SettlementPlanner.IsAlien(seed),
                new Random(StableHashing.Seed32("settlement:plan", seed)));
            var plan = SettlementPlanner.Plan(request);
            Assert.DoesNotContain(plan.Lots, l => l.Function is StructureRoles.Spaceport or StructureRoles.Garage);
            dropped += picked.Any(m => m.FunctionOrRole == StructureRoles.Garage) ? 1 : 0;
        }

        Assert.True(dropped > 0, "no seed of forty picked a garage — the rule was never tried");
    }

    [Theory]
    [MemberData(nameof(CityBuildingKits))]
    public void ABakedCity_SignsItsBuildings_SeatsTheirKeepers_AndKeepsEveryDialFree(string kit)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (long seed = 1; seed <= 10; seed++)
        {
            var plan = CityPlan(kit, seed);
            var s = SettlementPlanBaker.Bake(plan, "city", ruined: false, seed, "grass", Content, Pool);
            foreach (var lot in plan.Lots.Where(l => StructureRoles.IsCityBuilding(l.Function)))
            {
                seen.Add(lot.Function);
                bool Inside(SettlementMarker m) => lot.Covers(m.LocalPos.X, m.LocalPos.Z);
                var signs = s.Markers.Where(m => m.Type == SettlementPlanBaker.SignMarker && Inside(m)).ToList();
                if (lot.Function == StructureRoles.ClockTower)
                {
                    Assert.Empty(signs); // the dials are its sign
                    var clock = Assert.Single(s.Markers, m => m.Type == "clock" && Inside(m)).LocalPos;
                    foreach (var (ox, oz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        Assert.NotEqual(0, s.Get(clock.X + (2 * ox), clock.Y, clock.Z + (2 * oz))); // the dial plate
                        Assert.Equal(0, s.Get(clock.X + (3 * ox), clock.Y, clock.Z + (3 * oz))); // nothing in front of it
                    }
                }
                else if (lot.Module.StartsWith("city_scrapyard_2", StringComparison.Ordinal))
                {
                    Assert.Empty(signs); // the yard alone: no door, nobody's home
                    Assert.DoesNotContain(s.Markers, m => m.Type == CityPosts.ScrapDealer && Inside(m));
                }
                else
                {
                    var sign = Assert.Single(signs);
                    Assert.Equal(lot.Function, MarkerSettings.Parse(sign.Data).Get("fn"));
                    string keeper = lot.Function switch
                    {
                        StructureRoles.TownHall => "mayor",
                        StructureRoles.Pharmacy => "pharmacist",
                        StructureRoles.Police => CityPosts.PoliceOfficer,
                        StructureRoles.Restaurant => CityPosts.Waiter,
                        StructureRoles.ImplantShop => CityPosts.CyborgTrader,
                        StructureRoles.School => CityPosts.Teacher,
                        StructureRoles.Scrapyard => CityPosts.ScrapDealer,
                        StructureRoles.FireStation => CityPosts.Firefighter,
                        _ => "mechanic",
                    };
                    Assert.Single(s.Markers, m => m.Type == keeper && Inside(m));
                }

                Assert.DoesNotContain(s.Markers, m => m.Type == "npc" && Inside(m)); // the keeper is the one resident
            }

            var doors = s.Markers.Where(m => RoomFurnisher.IsDoorMarker(m.Type)).Select(m => m.LocalPos).ToList();
            var blocked = RoomFurnisher.BlockedDoorLanes(s.Get, s.GetShape, s.Width, s.Height, s.Length, doors);
            Assert.True(blocked.Count == 0, $"{kit} seed {seed}: door lanes blocked at {string.Join(" ", blocked.Take(4))}");
        }

        Assert.Equal(BuildingsOf(kit).OrderBy(f => f, StringComparer.Ordinal), seen.OrderBy(f => f, StringComparer.Ordinal));
    }

    [Fact]
    public void ACityPlanOfGeneration52_IsDeterministic_AndPinsLosslessly()
    {
        foreach (string kit in new[] { "city_grown_4", "city_grid_4", "city_grown_5", "city_grid_5", "city_grown_6", "city_grid_6", "city_grown_7", "city_grid_7", "city_grown_8", "city_grid_8" })
        {
            for (long seed = 1; seed <= 3; seed++)
            {
                var a = CityPlan(kit, seed);
                Assert.Equal(a.Serialize(), CityPlan(kit, seed).Serialize());
                Assert.True(SettlementPlan.TryParse(a.Serialize(), out var back));
                Assert.Equal(a.Serialize(), back.Serialize());
            }
        }
    }

    /// <summary>Generation 51 is untouched: the plans of the third kits of a city and a town — computed from the planner as it
    /// was before the city buildings — come out bit for bit the same.</summary>
    [Theory]
    [InlineData("city_grown_3", "city", 10724765317207509161UL)]
    [InlineData("city_grid_3", "city", 14349517332983654441UL)]
    [InlineData("town_grown_3", "town", 8295753877808189499UL)]
    [InlineData("town_grid_3", "town", 10801864500850444987UL)]
    public void APlanOfGeneration51_IsWhatItWasBeforeTheCityBuildings(string kit, string tier, ulong expected)
    {
        ulong now = FingerprintOf(kit, tier);
        _out.WriteLine($"{kit}: {now}UL");
        Assert.Equal(expected, now);
    }
}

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
/// The city services (terrain generation 51, #4201 — tools/gen_city_services_modules.py): the kits of generation 51 lay out
/// bigger settlements, every city planned from them holds exactly one spaceport (an apron of 59 × 40 in a corner of its
/// box, six landing fields, joined to the road net by its gate lane) and exactly one supermarket (a hall with a grocer's
/// till and three to five machines), no smaller settlement has either, and a world from before generation 51 still draws
/// the kits it was made with.
/// </summary>
public sealed class CityServicesPlanTests
{
    private const string Family = "settlement_city_services";

    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly List<StructureTemplate> Services = Pool.Where(t => t.Kit == Family).ToList();
    private static readonly string[] Tiers = { "hamlet", "village", "town", "city" };
    private static readonly string[] Machines = { "vending_machine", "return_machine", "poster_machine", "arcade_machine", "parcel_station" };
    private readonly ITestOutputHelper _out;

    public CityServicesPlanTests(ITestOutputHelper output) => _out = output;

    public static IEnumerable<object[]> CityKits()
    {
        yield return new object[] { "city_grown_3" };
        yield return new object[] { "city_grid_3" };
    }

    private static SettlementPlan PlanFor(string kit, string tier, long seed)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = Content.KitByKey(kit)!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            WaterSide = (int)(seed % 5) - 1, // every side of the box, and no water at all
        });

    private static int Buildings(SettlementPlan plan)
        => plan.Lots.Count(l => l.Module.Length > 0 && !StructureRoles.IsLandmark(l.Function)
            && l.Function is not (StructureRoles.Field or StructureRoles.Garden or StructureRoles.Pen or StructureRoles.Spaceport));

    [Fact]
    public void TheKitsOfGeneration51_ReplaceTheLivelyOnes_AndOnlyACityNamesTheServices()
    {
        Assert.True(WorldDescription.CurrentTerrainGeneration >= WorldDescription.CityServicesGeneration);
        foreach (string tier in Tiers)
        {
            var now = Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", WorldDescription.CityServicesGeneration);
            Assert.Equal(new[] { $"{tier}_grown_3", $"{tier}_grid_3" }, now.Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal));
            Assert.All(now, k => Assert.True(k.IsPlanned));

            var before = Content.KitsFor(StructureKit.KindSettlement, tier, null, "meadowlands", WorldDescription.CityServicesGeneration - 1);
            Assert.Equal(new[] { $"{tier}_grown_2", $"{tier}_grid_2" }, before.Select(k => k.Key).OrderByDescending(k => k, StringComparer.Ordinal));

            foreach (var kit in now)
            {
                var named = kit.Entries.Select(e => SettlementPlanner.ModuleByKey(Pool, e.Module)).Where(m => m is not null)
                    .Select(m => m!.FunctionOrRole).Where(StructureRoles.IsCityService).Distinct().OrderBy(f => f, StringComparer.Ordinal).ToList();
                Assert.Equal(tier == "city" ? new[] { StructureRoles.Spaceport, StructureRoles.Supermarket } : Array.Empty<string>(), named);
            }
        }
    }

    [Fact]
    public void TheServiceModules_AreWhole()
    {
        Assert.Equal(8, Services.Count); // a spaceport and three supermarkets, human and alien
        foreach (var t in Services)
        {
            Assert.Empty(t.Rows); // expanded at load
            Assert.Equal("city", t.Tier);
            Assert.Equal(WorldDescription.CityServicesGeneration, t.MinTerrainGeneration);
            Assert.True(StructureRoles.IsCityService(t.Function), $"{t.Key}: function '{t.Function}'");
            var markers = t.Cells.Where(c => c.Kind == "marker").ToList();
            Assert.Contains(markers, m => m.Id == "entrance" && m.Z == 0); // the road side
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.True(c.X >= 0 && c.Y >= 0 && c.Z >= 0 && c.X < t.Width && c.Y < t.Height && c.Z < t.Length, $"{t.Key}: a cell leaves the box");
            }
        }

        foreach (bool alien in new[] { false, true })
        {
            Assert.Single(Services, t => t.Function == StructureRoles.Spaceport && t.IsAlienStyle == alien);
            Assert.Equal(3, Services.Count(t => t.Function == StructureRoles.Supermarket && t.IsAlienStyle == alien));
        }
    }

    [Fact]
    public void ASpaceport_HasSixLandingFields_EachASquareOfABasePad_UnderOpenSky()
    {
        foreach (var port in Services.Where(t => t.Function == StructureRoles.Spaceport))
        {
            Assert.Equal((59, 40), (port.Width, port.Length));
            var fields = port.Cells.Where(c => c.Kind == "marker" && c.Id == CityLandingFields.Marker).ToList();
            Assert.Equal(CityLandingFields.PerSpaceport, fields.Count);
            var blocks = port.Cells.Where(c => c.Kind == "block").ToDictionary(c => (c.X, c.Y, c.Z), c => c.Id);
            int half = BasePadRules.HalfSize;
            foreach (var f in fields)
            {
                Assert.Equal(1, f.Y); // one block above the field's floor
                for (int x = f.X - half; x <= f.X + half; x++)
                {
                    for (int z = f.Z - half; z <= f.Z + half; z++)
                    {
                        Assert.True(blocks.ContainsKey((x, 0, z)), $"{port.Key}: the field at ({f.X},{f.Z}) has no floor at ({x},{z})");
                        for (int y = 1; y < port.Height; y++)
                        {
                            Assert.False(blocks.ContainsKey((x, y, z)), $"{port.Key}: something stands on the field at ({x},{y},{z})");
                        }
                    }
                }
            }

            // No two fields share a column: six ships stand side by side.
            foreach (var a in fields)
            {
                foreach (var b in fields.Where(b => !ReferenceEquals(a, b)))
                {
                    Assert.True(Math.Abs(a.X - b.X) > 2 * half || Math.Abs(a.Z - b.Z) > 2 * half, $"{port.Key}: two fields overlap");
                }
            }
        }
    }

    [Fact]
    public void ASupermarket_HasItsTill_ItsGrocer_ItsDoor_AndThreeToFiveMachines()
    {
        var counts = new List<int>();
        foreach (var market in Services.Where(t => t.Function == StructureRoles.Supermarket))
        {
            var blocks = market.Cells.Where(c => c.Kind == "block").ToList();
            var markers = market.Cells.Where(c => c.Kind == "marker").ToList();
            var machines = blocks.Where(c => Machines.Contains(c.Id)).Select(c => c.Id).ToList();
            Assert.InRange(machines.Count, 3, 5);
            Assert.Equal(machines.Count, machines.Distinct().Count()); // never two of a kind
            Assert.Contains("vending_machine", machines); // every supermarket sells food at night …
            Assert.Contains("parcel_station", machines); // … and has the parcel station
            Assert.Contains(blocks, c => c.Id == "shop_counter");
            Assert.Single(markers, m => m.Id == NpcProfessions.ByFunction("shop")!.Marker); // the grocer at the till
            Assert.Contains(markers, m => RoomFurnisher.IsDoorMarker(m.Id));
            Assert.DoesNotContain(markers, m => m.Id is "room" or "npc"); // a hall, nobody's home: no bed, no furnishing pass
            Assert.DoesNotContain(blocks, c => c.Id == FurnitureShapes.BedKey);
            var blocked = RoomFurnisher.BlockedDoorLanes(market);
            Assert.True(blocked.Count == 0, $"{market.Key}: its door lane is blocked at {string.Join(" ", blocked.Take(3))}");
            if (!market.IsAlienStyle)
            {
                counts.Add(machines.Count);
            }
        }

        Assert.Equal(new[] { 3, 4, 5 }, counts.OrderBy(c => c));
    }

    [Theory]
    [MemberData(nameof(CityKits))]
    public void EveryCity_HasExactlyOneSpaceportAndOneSupermarket_JoinedToTheRoadNet(string kit)
    {
        for (long seed = 1; seed <= 24; seed++)
        {
            var plan = PlanFor(kit, "city", seed);
            var port = Assert.Single(plan.Lots, l => l.Function == StructureRoles.Spaceport);
            Assert.Single(plan.Lots, l => l.Function == StructureRoles.Supermarket);
            Assert.True((port.W, port.L) is (59, 40) or (40, 59), $"{kit} seed {seed}: an apron of {port.W} × {port.L}");
            Assert.True(port.X >= 2 && port.Z >= 2 && port.X + port.W <= plan.Width - 2 && port.Z + port.L <= plan.Length - 2,
                $"{kit} seed {seed}: the apron leaves the box");
            bool atEdgeX = port.X == 2 || port.X + port.W == plan.Width - 2, atEdgeZ = port.Z == 2 || port.Z + port.L == plan.Length - 2;
            Assert.True(atEdgeX && atEdgeZ, $"{kit} seed {seed}: the apron is not in a corner");

            var seen = new HashSet<(int, int)>();
            foreach (var lot in plan.Lots)
            {
                for (int x = lot.X; x < lot.X + lot.W; x++)
                {
                    for (int z = lot.Z; z < lot.Z + lot.L; z++)
                    {
                        Assert.True(seen.Add((x, z)), $"{kit} seed {seed}: two lots share ({x},{z})");
                    }
                }
            }

            var walk = SettlementPlannerTests.Reachable(plan);
            foreach (var lot in plan.Lots)
            {
                Assert.True(SettlementPlannerTests.Frontage(plan, lot).Any(walk.Contains),
                    $"{kit} seed {seed}: lot {lot.Module} at ({lot.X},{lot.Z}) has no way to the plaza");
            }

            // The apron is one level: every column of it carries the lot's height.
            for (int x = port.X; x < port.X + port.W; x++)
            {
                for (int z = port.Z; z < port.Z + port.L; z++)
                {
                    Assert.Equal(port.Y, plan.HeightAt(x, z));
                }
            }
        }
    }

    [Fact]
    public void NoSmallerSettlement_HasACityService()
    {
        foreach (string tier in Tiers.Where(t => t != "city"))
        {
            foreach (string layout in new[] { "grown_3", "grid_3" })
            {
                for (long seed = 1; seed <= 12; seed++)
                {
                    var plan = PlanFor($"{tier}_{layout}", tier, seed);
                    Assert.DoesNotContain(plan.Lots, l => StructureRoles.IsCityService(l.Function));
                }
            }
        }
    }

    [Fact]
    public void ACityFromBeforeGeneration51_HasNeither()
    {
        for (long seed = 1; seed <= 12; seed++)
        {
            Assert.DoesNotContain(PlanFor("city_grown_2", "city", seed).Lots, l => StructureRoles.IsCityService(l.Function));
            Assert.DoesNotContain(PlanFor("city_grid_2", "city", seed).Lots, l => StructureRoles.IsCityService(l.Function));
        }
    }

    [Fact]
    public void TheSettlementsOfGeneration51_AreBigger()
    {
        // The middle settlement of 40 seeds, per tier and layout: about 5 / 10 / 18 / 35 buildings (the kits before laid
        // out about 3 / 6 / 9 / 12). The city's count leaves its spaceport out.
        var expected = new Dictionary<string, (int Min, int Max)>
        {
            ["hamlet"] = (4, 6),
            ["village"] = (9, 12),
            ["town"] = (16, 21),
            ["city"] = (32, 40),
        };
        foreach (string tier in Tiers)
        {
            foreach (string layout in new[] { "grown", "grid" })
            {
                int Median(string kit)
                {
                    var counts = Enumerable.Range(1, 40).Select(seed => Buildings(PlanFor(kit, tier, seed))).OrderBy(c => c).ToList();
                    return counts[counts.Count / 2];
                }

                int now = Median($"{tier}_{layout}_3"), before = Median($"{tier}_{layout}_2");
                _out.WriteLine($"{tier} {layout}: {before} → {now} buildings");
                Assert.InRange(now, expected[tier].Min, expected[tier].Max);
                Assert.True(now > before, $"{tier} {layout}: {now} buildings, {before} before");
            }
        }
    }

    [Theory]
    [MemberData(nameof(CityKits))]
    public void ACityPlan_IsDeterministic_AndPinsLosslessly(string kit)
    {
        for (long seed = 1; seed <= 4; seed++)
        {
            var a = PlanFor(kit, "city", seed);
            Assert.Equal(a.Serialize(), PlanFor(kit, "city", seed).Serialize());
            Assert.True(SettlementPlan.TryParse(a.Serialize(), out var back));
            Assert.Equal(a.Serialize(), back.Serialize());
        }
    }

    [Theory]
    [MemberData(nameof(CityKits))]
    public void ABakedCity_CarriesItsSixFields_ItsGrocer_AndItsMachines(string kit)
    {
        for (long seed = 3; seed <= 5; seed++)
        {
            var plan = PlanFor(kit, "city", seed);
            var s = SettlementPlanBaker.Bake(plan, "city", ruined: false, seed, "grass", Content, Pool);
            var fields = s.Markers.Where(m => m.Type == CityLandingFields.Marker).ToList();
            Assert.Equal(CityLandingFields.PerSpaceport, fields.Count);
            Assert.Single(fields.Select(f => f.LocalPos.Y).Distinct()); // one level
            int half = BasePadRules.HalfSize;
            foreach (var f in fields)
            {
                var c = f.LocalPos;
                for (int x = c.X - half; x <= c.X + half; x += half)
                {
                    for (int z = c.Z - half; z <= c.Z + half; z += half)
                    {
                        Assert.NotEqual(0, s.Get(x, c.Y - 1, z)); // the floor
                        for (int y = c.Y; y < s.Height; y++)
                        {
                            Assert.Equal(0, s.Get(x, y, z)); // open sky over it
                        }
                    }
                }
            }

            string KeyAt(int x, int y, int z) => Content.BlockById(new BlocksBeyondTheStars.Shared.Primitives.BlockId(s.Get(x, y, z)))?.Key ?? string.Empty;
            var market = Assert.Single(plan.Lots, l => l.Function == StructureRoles.Supermarket);
            var found = new HashSet<string>();
            for (int x = market.X; x < market.X + market.W; x++)
            {
                for (int z = market.Z; z < market.Z + market.L; z++)
                {
                    for (int y = market.Y; y < Math.Min(s.Height, market.Y + 6); y++)
                    {
                        string key = KeyAt(x, y, z);
                        if (Machines.Contains(key))
                        {
                            found.Add(key);
                        }
                    }
                }
            }

            Assert.InRange(found.Count, 3, 5);
            Assert.Contains(s.Markers, m => m.Type == NpcProfessions.ByFunction("shop")!.Marker
                && m.LocalPos.X >= market.X && m.LocalPos.X < market.X + market.W && m.LocalPos.Z >= market.Z && m.LocalPos.Z < market.Z + market.L);

            var doors = s.Markers.Where(m => RoomFurnisher.IsDoorMarker(m.Type)).Select(m => m.LocalPos).ToList();
            var blocked = RoomFurnisher.BlockedDoorLanes((x, y, z) => s.InBounds(x, y, z) ? s.Get(x, y, z) : (ushort)0,
                (x, y, z) => s.InBounds(x, y, z) ? s.GetShape(x, y, z) : 0, s.Width, s.Height, s.Length, doors);
            Assert.True(blocked.Count == 0, $"{kit} seed {seed}: door lanes blocked at {string.Join(" ", blocked.Take(4))}");
        }
    }

    [Fact]
    public void ARuinedCity_HasNoLandingFields()
    {
        var plan = PlanFor("city_grown_3", "city", 7);
        var s = SettlementPlanBaker.Bake(plan, "city", ruined: true, 7, "grass", Content, Pool);
        Assert.DoesNotContain(s.Markers, m => m.Type == CityLandingFields.Marker);
    }
}

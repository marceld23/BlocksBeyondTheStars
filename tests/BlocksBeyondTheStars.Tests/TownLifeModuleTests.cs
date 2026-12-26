// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The modules of the town life (terrain generation 63, #4681-#4684 — tools/gen_town_life_modules.py) by numbers: the family
/// houses are twins of the ordinary ones with children's beds, the school has a desk and a free place for each of its eight
/// pupils and a yard one can walk into, the scrapyard's dealer stands behind an open counter and the yard holds few blocks
/// worth selling, the fire station houses a red engine. Every keeper has a bed, every spot is reachable on foot from the road
/// and no block does anything. The kits and shares are in <see cref="TownLifePlanTests"/>.
/// </summary>
public sealed class TownLifeModuleTests
{
    private const string Family = "settlement_town_life";
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly List<StructureTemplate> Modules = Pool.Where(t => t.Kit == Family).ToList();

    /// <summary>Every block the new modules may use besides the material tokens: walls, furniture, lamps and scrap — none of them
    /// a station, a machine or a device.</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "aluminium_block", "bed", "blackened_sandstone", "brass_block", "concrete", "crate", "cushion", "dirt", "engine_panel",
        "flora_crystal", "flora_marigold", "floor_lamp", "flower_pot", "glass", "grass", "ladder", "lantern", "light_blue", "light_red",
        "metal_panel", "quartz_block", "rusted_panel", "sand", "scrap_metal", "scrap_pile", "strip_light_cyan", "strip_light_warm", "table_lamp",
        "tree_leaves", "wood_crate", "wood_log", "wood_planks", "wood_planks_light", "stone",
    };

    /// <summary>What a player gets paid for at a scrap dealer's counter.</summary>
    private static readonly HashSet<string> Salvage = new(StringComparer.Ordinal) { "scrap_pile", "scrap_metal", "rusted_panel", "broken_machine" };

    private static StructureTemplate Module(string key) => Assert.Single(Pool, t => t.Key == key);

    private static Dictionary<(int, int, int), TemplateCell> BlocksOf(StructureTemplate t)
        => t.Cells.Where(c => c.Kind == "block").ToDictionary(c => (c.X, c.Y, c.Z));

    private static List<TemplateCell> MarkersOf(StructureTemplate t, string id) => t.Cells.Where(c => c.Kind == "marker" && c.Id == id).ToList();

    /// <summary>Whether an NPC can walk from <paramref name="start"/> to a cell of the module.</summary>
    private static Func<Vector3i, bool> WalkFrom(StructureTemplate t, Vector3i start)
    {
        var blocks = BlocksOf(t);
        bool Solid(Vector3i c) => blocks.ContainsKey((c.X, c.Y, c.Z));
        bool Free(Vector3i c) => !Solid(c);
        bool Standable(Vector3i c) => c.X >= 0 && c.Z >= 0 && c.X < t.Width && c.Z < t.Length && c.Y > 0
            && Solid(new Vector3i(c.X, c.Y - 1, c.Z)) && Free(c) && Free(new Vector3i(c.X, c.Y + 1, c.Z));
        Assert.True(Standable(start), $"{t.Key}: nobody can stand at the entrance");
        return goal => NpcGridPath.Find(start, goal, Standable, Free, null, new NpcGridPath.Limits(40, 24, 20000), out _) != null;
    }

    private static Vector3i Cell(TemplateCell c) => new(c.X, c.Y, c.Z);

    [Fact]
    public void EveryModule_ComesInBothStyles_FromGeneration63_WithPlainBlocksOnly()
    {
        var keys = new[]
        {
            "city_fire_station_1", "city_school_1", "city_scrapyard_1", "city_scrapyard_2", "city_tall_family_house_1", "town_family_house_1",
            "town_family_house_2", "town_school_1", "village_family_house_1", "village_family_house_2", "village_family_house_3",
        };
        Assert.Equal(keys.SelectMany(k => new[] { k, k + "_alien" }).OrderBy(k => k, StringComparer.Ordinal),
            Modules.Select(t => t.Key).OrderBy(k => k, StringComparer.Ordinal));
        foreach (var t in Modules.Concat(Pool.Where(m => m.Key is "earth_notice_house_2" or "earth_inn_2" or "earth_school_1" or "earth_scrapyard_1" or "earth_fire_station_1")))
        {
            Assert.Equal(t.Key.EndsWith("_alien", StringComparison.Ordinal), t.IsAlienStyle);
            Assert.Equal(WorldDescription.TownLifeGeneration, t.MinTerrainGeneration);
            Assert.Empty(t.Rows); // expanded at load
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.Null(TemplateDevices.DataFor(c));
                Assert.True(t.Kit != Family || MaterialTokens.IsToken(c.Id) || Plain.Contains(c.Id), $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z})");
            }

            var blocked = RoomFurnisher.BlockedDoorLanes(t);
            Assert.True(blocked.Count == 0, $"{t.Key}: a door lane is blocked at {string.Join(" ", blocked.Take(3))}");
        }
    }

    [Theory]
    [InlineData("city_school_1", "school", "teacher", 22, 14, 11)]
    [InlineData("town_school_1", "school", "teacher", 19, 14, 11)]
    [InlineData("city_scrapyard_1", "scrapyard", "scrap_dealer", 22, 11, 12)]
    [InlineData("city_fire_station_1", "fire_station", "firefighter", 17, 15, 13)]
    public void ABuildingWithAKeeper_HasOneFrontDoor_ItsPost_AndABed_AllReachableFromTheRoad(string key, string function, string keeper, int w, int h, int l)
    {
        Assert.Equal((StructureRoles.School, StructureRoles.Scrapyard, StructureRoles.FireStation),
            (CityPosts.SchoolFunction, CityPosts.ScrapyardFunction, CityPosts.FireStationFunction));
        foreach (var t in new[] { Module(key), Module(key + "_alien") })
        {
            Assert.Equal((function, w, h, l), (t.Function, t.Width, t.Height, t.Length));
            Assert.True(StructureRoles.IsCityBuilding(t.Function) && StructureRoles.IsTownLifeBuilding(t.Function));
            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            Assert.Equal((1, 0), (entrance.Y, entrance.Z)); // the road side
            var front = Assert.Single(t.Cells, c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            Assert.Equal(entrance.X, front.X);
            Assert.Empty(MarkersOf(t, "room")); // furnished here …
            Assert.Empty(MarkersOf(t, "npc")); // … and the keeper is the one resident
            foreach (string other in new[] { CityPosts.Teacher, CityPosts.ScrapDealer, CityPosts.Firefighter }.Where(m => m != keeper))
            {
                Assert.Empty(MarkersOf(t, other));
            }

            var post = Assert.Single(MarkersOf(t, keeper));
            var bed = Assert.Single(BlocksOf(t).Values, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead);
            double far = Math.Sqrt(Math.Pow(bed.X - post.X, 2) + Math.Pow(bed.Z - post.Z, 2));
            Assert.True(far <= SvGameServer.CityPostBedReach, $"{t.Key}: the bed is {far:F1} blocks from the post");
            var reach = WalkFrom(t, new Vector3i(entrance.X, 1, entrance.Z));
            Assert.True(reach(Cell(post)), $"{t.Key}: nobody gets to the {keeper}'s post");
            Assert.True(reach(Cell(bed)), $"{t.Key}: nobody gets to the bed");
        }
    }

    [Fact]
    public void TheSchool_HasEightDesksFacingTheBoard_AndAYardWithPlacesToPlay()
    {
        foreach (var t in Modules.Where(m => m.Function == StructureRoles.School))
        {
            var blocks = BlocksOf(t);
            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            var reach = WalkFrom(t, new Vector3i(entrance.X, 1, entrance.Z));
            var pupils = MarkersOf(t, SettlementPlanBaker.PupilMarker);
            Assert.Equal(8, pupils.Count);
            var chairs = new HashSet<(int, int, int)>();
            foreach (var p in pupils)
            {
                Assert.True(reach(Cell(p)), $"{t.Key}: a pupil cannot get to its desk at {p.X},{p.Z}");
                var chair = Assert.Single(new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }.Select(d => (p.X + d.Item1, p.Y, p.Z + d.Item2)),
                    c => blocks.TryGetValue(c, out var b) && ShapeCode.ShapeOf(b.Shape) == (int)BlockShape.Chair); // the one next to the marker is its own
                Assert.True(chairs.Add(chair));
                Assert.Equal((1, 0), ShapeCode.YawDirection(ShapeCode.OrientationOf(blocks[chair].Shape))); // the back away from the board in the west
                Assert.Equal((int)BlockShape.Table, ShapeCode.ShapeOf(blocks[(chair.Item1 - 1, 1, chair.Item3)].Shape));
            }

            // The board: a dark panel on the west wall with chalk-white lines on it, the teacher in front of its middle.
            var board = blocks.Values.Where(c => c.X == 1 && c.Z is >= 2 and <= 8 && c.Id == "concrete" && c.Y is 2 or 3).ToList();
            Assert.Equal(14, board.Count);
            Assert.Equal(6, blocks.Values.Count(c => c.X == 2 && c.Id == "quartz_block"));
            var teacher = Assert.Single(MarkersOf(t, CityPosts.Teacher));
            Assert.Equal((2, 5), (teacher.X, teacher.Z));
            Assert.All(pupils, p => Assert.True(p.X > teacher.X));

            var yard = MarkersOf(t, SettlementPlanBaker.SchoolyardMarker);
            Assert.Equal(4, yard.Count);
            Assert.All(yard, y => Assert.True(reach(Cell(y)), $"{t.Key}: nobody gets to {y.X},{y.Z} in the yard"));
            Assert.All(yard, y => Assert.True(y.X >= t.Width - 8, "outside the house"));
            Assert.Contains(blocks.Values, c => c.Id == "sand" && c.Y == 0);
            Assert.Contains(blocks.Values, c => c.Id == "ladder");
            Assert.Contains(blocks.Values, c => c.Id == "tree_leaves");
            Assert.Contains(blocks.Values, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Bench);
            Assert.Single(blocks.Values, c => c.Id == "brass_block" && c.Y == 3 && c.Z == 0); // the bell beside the front door
            Assert.True(TemplateTransform.CanMirror(t));
        }
    }

    [Fact]
    public void TheScrapyard_SellsOverAnOpenCounter_AndHoldsFewBlocksWorthSelling()
    {
        foreach (var t in Modules.Where(m => m.Function == StructureRoles.Scrapyard))
        {
            var blocks = BlocksOf(t);
            int valuable = blocks.Values.Count(c => Salvage.Contains(c.Id));
            Assert.InRange(valuable, 8, 20);
            Assert.Contains(blocks.Values, c => c.Id == "blackened_sandstone" && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Cylinder); // old wheels
            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            if (t.Key.StartsWith("city_scrapyard_2", StringComparison.Ordinal))
            {
                Assert.Equal((14, 9, 12), (t.Width, t.Height, t.Length));
                Assert.Equal(entrance, Assert.Single(t.Cells, c => c.Kind == "marker")); // no keeper, no door
                Assert.DoesNotContain(blocks.Values, c => c.Id == "bed");
                Assert.True(WalkFrom(t, new Vector3i(entrance.X, 1, entrance.Z))(new Vector3i(6, 1, 7)), $"{t.Key}: one cannot walk in");
                continue;
            }

            var dealer = Assert.Single(MarkersOf(t, CityPosts.ScrapDealer));
            var counter = blocks[(dealer.X, 1, dealer.Z - 1)];
            Assert.Equal((int)BlockShape.Counter, ShapeCode.ShapeOf(counter.Shape));
            Assert.All(new[] { 2, 3 }, y => Assert.False(blocks.ContainsKey((dealer.X, y, dealer.Z - 1)), "the front over the counter is open"));
            Assert.Equal(1, counter.Z); // the road is right in front of it
        }
    }

    [Fact]
    public void TheFireStation_HousesARedEngine_ThatFitsThroughItsGate()
    {
        const int Red = 0xD01C1C;
        foreach (var t in Modules.Where(m => m.Function == StructureRoles.FireStation))
        {
            var blocks = BlocksOf(t);
            var blue = blocks.Values.Where(c => c.Id == "light_blue").ToList();
            Assert.Equal(2, blue.Count); // steady lights: the block has a flickering twin, which nothing here uses
            var engine = blocks.Values.Where(c => c.X is >= 3 and <= 5 && c.Z is >= 4 and <= 10 && c.Y is >= 1 and <= 3).ToList();
            Assert.True(engine.Count(c => c.Tint == Red) >= 20, "red");
            AssertHovers(engine);
            Assert.True(engine.Count(c => c.Id == "glass") >= 5, "a cab with windows");
            Assert.Equal(5, engine.Count(c => c.Id == "aluminium_block" && c.Y == 3)); // the ladder on top
            Assert.All(blue, c => Assert.Equal(3, c.Y));

            // The gate: four wide, three high, in line with the engine.
            for (int x = 3; x <= 6; x++)
            {
                Assert.All(new[] { 1, 2, 3 }, y => Assert.False(blocks.ContainsKey((x, y, 1)), $"the gate at ({x},{y})"));
            }

            Assert.True(blocks.Values.Max(c => c.Y) >= 13, "the hose tower");
            Assert.Single(blocks.Values, c => c.Id == "brass_block"); // the bell
        }
    }

    /// <summary>The engine stands in Earth's fire station too, turned the same way.</summary>
    [Fact]
    public void EarthsFireEngine_HoversToo()
        => AssertHovers(BlocksOf(Module("earth_fire_station_1")).Values.Where(c => c.X is >= 10 and <= 12 && c.Z is >= 7 and <= 13 && c.Y is >= 1 and <= 3).ToList());

    /// <summary>Nothing one can ride in the game has wheels: the whole underside hangs half a block over the floor, with a line of
    /// light along both sides. A dark dye keeps that light by the engine; undyed it would colour the whole hall.</summary>
    private static void AssertHovers(List<TemplateCell> engine)
    {
        Assert.DoesNotContain(engine, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Cylinder);
        var underside = engine.Where(c => c.Y == 1).ToList();
        Assert.Equal(21, underside.Count);
        Assert.All(underside, c => Assert.Equal(((int)BlockShape.Slab, 1), (ShapeCode.ShapeOf(c.Shape), ShapeCode.UpFaceOf(c.Shape))));
        var glow = underside.Where(c => c.Id == "strip_light_cyan").ToList();
        Assert.Equal(10, glow.Count);
        Assert.All(glow, c => Assert.Equal(0x1E6E80, c.Tint));
    }

    /// <summary>Every ordinary house a settlement kit names has a family twin: the same footprint, door and mirror image, the
    /// grown-ups' beds it had, and per child marker one bed of its own.</summary>
    [Fact]
    public void EveryOrdinaryHouse_HasAFamilyTwin_InWhichNoGrownUpLosesTheBed()
    {
        var houses = Content.StructureKits.Where(k => k.Kind == StructureKit.KindSettlement && !k.PinOnly).SelectMany(k => k.Entries).Select(e => e.Module).Distinct()
            .Select(k => SettlementPlanner.ModuleByKey(Pool, k)).Where(m => m is { FunctionOrRole: StructureRoles.House } && FamilyHouses.ChildBeds(m) == 0).ToList();
        Assert.True(houses.Count >= 18, $"{houses.Count} houses");
        foreach (var house in houses)
        {
            var twin = FamilyHouses.TwinOf(Pool, house!);
            Assert.True(twin != null, $"{house!.Key} has no family twin");
            Assert.True(Math.Abs(twin!.Height - house.Height) <= 2, $"{house.Key} -> {twin.Key}: another height");
            Assert.Equal(TemplateTransform.CanMirror(house), TemplateTransform.CanMirror(twin));
            int before = Beds(house).Count, now = Beds(twin).Count, children = FamilyHouses.ChildBeds(twin);
            Assert.True(now - children >= before - 1, $"{house.Key}: {before} beds, {twin.Key}: {now} with {children} for children");
            Assert.True(now > children, $"{twin.Key}: the children live alone");
        }
    }

    [Fact]
    public void AChildsBed_IsTheOneNextToItsMarker()
    {
        foreach (var t in Modules.Where(m => m.FunctionOrRole == StructureRoles.House))
        {
            var children = MarkersOf(t, SettlementPlanBaker.ChildMarker);
            Assert.InRange(children.Count, 1, 2);
            Assert.Equal(children.Count, BlocksOf(t).Values.Count(c => c.Id == "bed" && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead));
            var free = Beds(t);
            foreach (var m in children) // the server pairs them in this order (GameServer.TakeChildBeds)
            {
                var bed = free.Where(b => b.Y == m.Y).OrderBy(b => Math.Pow(b.X - m.X, 2) + Math.Pow(b.Z - m.Z, 2)).First();
                Assert.True(Math.Pow(bed.X - m.X, 2) + Math.Pow(bed.Z - m.Z, 2) <= 2, $"{t.Key}: the bed of the child at {m.X},{m.Y},{m.Z} is {bed}");
                Assert.True(BlocksOf(t).ContainsKey((bed.X, bed.Y, bed.Z)), $"{t.Key}: a grown-up's bed stands nearer to the child's marker");
                free.Remove(bed);
            }
        }
    }

    /// <summary>The bed heads of a house as it stands furnished.</summary>
    private static List<Vector3i> Beds(StructureTemplate t)
    {
        var s = SettlementGenerator.FromTemplate(t, Content);
        ushort bed = Content.GetBlock("bed")!.NumericId.Value;
        var beds = new List<Vector3i>();
        for (int x = 0; x < s.Width; x++)
            for (int y = 0; y < s.Height; y++)
                for (int z = 0; z < s.Length; z++)
                {
                    if (s.Get(x, y, z) == bed && ShapeCode.ShapeOf(s.GetShape(x, y, z)) != (int)BlockShape.BedFoot)
                    {
                        beds.Add(new Vector3i(x, y, z));
                    }
                }

        return beds;
    }
}

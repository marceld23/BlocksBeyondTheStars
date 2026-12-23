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

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The city buildings (terrain generation 52, #4223 — tools/gen_city_buildings_modules.py), the modules by numbers: the
/// town hall, the clock tower, the pharmacy and the tuning garage, each human and alien — their sizes, their one door and
/// entrance, their keeper and bed, the clock's 5 × 5 × 5 head, the green cross, the garage's roof lights and console, and
/// no block that works for whoever stands beside it.
/// </summary>
public sealed class CityBuildingsModuleTests
{
    private const string Family = "settlement_city_buildings";
    private const string Console = "tuning_console";
    private const string Dial = "travertine";

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Buildings = Content.SettlementTemplates.Where(t => t.IsModule && t.Kit == Family).ToList();

    /// <summary>The keeper marker of each building ("" = nobody's home).</summary>
    private static readonly Dictionary<string, string> Keepers = new(StringComparer.Ordinal)
    {
        [StructureRoles.TownHall] = "mayor",
        [StructureRoles.ClockTower] = string.Empty,
        [StructureRoles.Pharmacy] = "pharmacist",
        [StructureRoles.Garage] = "mechanic",
    };

    /// <summary>Every block a city building may use besides the material tokens: plain blocks, lamps, beds — nothing that
    /// works for anybody who stands beside it (and the tuning console, only in the garage).</summary>
    private static readonly HashSet<string> Plain = new(StringComparer.Ordinal)
    {
        "glass", "wood_planks", "wood_planks_light", "wood_planks_mahogany", "flower_pot", "crate", "wood_crate", "lantern",
        "strip_light_warm", "light_red", "light_green", "light_blue", "light_white", "bed", "metal_panel", "steel_floor",
        "concrete", Dial, "blackened_sandstone",
    };

    private static StructureTemplate Module(string key) => Assert.Single(Buildings, t => t.Key == key);

    private static Dictionary<(int, int, int), TemplateCell> BlocksOf(StructureTemplate t)
        => t.Cells.Where(c => c.Kind == "block").ToDictionary(c => (c.X, c.Y, c.Z));

    private static List<TemplateCell> MarkersOf(StructureTemplate t, string id) => t.Cells.Where(c => c.Kind == "marker" && c.Id == id).ToList();

    [Fact]
    public void TheEightModules_AreWhole_AndSizedAsBuilt()
    {
        Assert.Equal(8, Buildings.Count); // four buildings, human and alien
        var sizes = new Dictionary<string, (int W, int H, int L)>(StringComparer.Ordinal)
        {
            [StructureRoles.TownHall] = (12, 17, 11),
            [StructureRoles.ClockTower] = (7, 22, 7),
            [StructureRoles.Pharmacy] = (12, 11, 10),
            [StructureRoles.Garage] = (15, 7, 12),
        };
        foreach (string function in StructureRoles.CityBuildings.Where(sizes.ContainsKey)) // the police station: PoliceStationTests, the restaurant: RestaurantTests
        {
            foreach (bool alien in new[] { false, true })
            {
                var t = Assert.Single(Buildings, b => b.Function == function && b.IsAlienStyle == alien);
                Assert.Equal("city", t.Tier);
                Assert.Equal(WorldDescription.CityBuildingsGeneration, t.MinTerrainGeneration);
                Assert.Empty(t.Rows); // expanded at load
                Assert.Equal(sizes[function], (t.Width, t.Height, t.Length));
                foreach (var c in t.Cells)
                {
                    Assert.True(c.X >= 0 && c.Y >= 0 && c.Z >= 0 && c.X < t.Width && c.Y < t.Height && c.Z < t.Length, $"{t.Key}: a cell leaves the box");
                }
            }
        }
    }

    [Fact]
    public void EveryBuilding_HasOneFrontDoor_OneEntrance_ItsKeeper_AndAFreeDoorLane()
    {
        foreach (var t in Buildings)
        {
            var entrance = Assert.Single(MarkersOf(t, SettlementPlanBuilder.EntranceMarker));
            Assert.Equal((1, 0), (entrance.Y, entrance.Z)); // the road side
            var doors = t.Cells.Where(c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id)).ToList();
            var front = Assert.Single(doors, d => d.Y == 1 && d.Z <= 3); // the door the baker hangs the sign at
            Assert.Equal(entrance.X, front.X);

            string keeper = Keepers[t.Function];
            foreach (string post in new[] { "mayor", "pharmacist", "mechanic", "clock" })
            {
                int expected = post == keeper || (post == "clock" && t.Function == StructureRoles.ClockTower) ? 1 : 0;
                Assert.True(expected == MarkersOf(t, post).Count, $"{t.Key}: {MarkersOf(t, post).Count} '{post}' marker(s)");
            }

            // Furnished here: no room marker (the room furnisher keeps out), no extra resident.
            Assert.DoesNotContain(t.Cells, c => c.Kind == "marker" && c.Id is "room" or "npc");
            var blocked = RoomFurnisher.BlockedDoorLanes(t);
            Assert.True(blocked.Count == 0, $"{t.Key}: a door lane is blocked at {string.Join(" ", blocked.Take(3))}");
        }
    }

    [Fact]
    public void EveryKeeper_HasABed_AndTheClockTowerNone()
    {
        foreach (var t in Buildings)
        {
            int beds = t.Cells.Count(c => c.Kind == "block" && c.Id == FurnitureShapes.BedKey && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.BedHead);
            Assert.Equal(t.Function == StructureRoles.ClockTower ? 0 : 1, beds);
        }
    }

    [Fact]
    public void TheKeeperAndTheBed_AreReachableOnFoot_FromTheDoor()
    {
        foreach (var t in Buildings.Where(b => b.Function != StructureRoles.ClockTower))
        {
            var blocks = BlocksOf(t);
            bool Solid(Vector3i c) => blocks.ContainsKey((c.X, c.Y, c.Z));
            bool Free(Vector3i c) => !Solid(c);
            bool Standable(Vector3i c) => c.X >= 0 && c.Z >= 0 && c.X < t.Width && c.Z < t.Length && c.Y > 0
                && Solid(new Vector3i(c.X, c.Y - 1, c.Z)) && Free(c) && Free(new Vector3i(c.X, c.Y + 1, c.Z));

            var door = t.Cells.First(c => c.Kind == "marker" && RoomFurnisher.IsDoorMarker(c.Id) && c.Y == 1 && c.Z <= 3);
            var start = new Vector3i(door.X, 1, door.Z + 1);
            Assert.True(Standable(start), $"{t.Key}: the cell inside the door is blocked");
            var keeper = Assert.Single(MarkersOf(t, Keepers[t.Function]));
            var bed = t.Cells.First(c => c.Kind == "block" && c.Id == FurnitureShapes.BedKey);
            foreach (var goal in new[] { new Vector3i(keeper.X, keeper.Y, keeper.Z), new Vector3i(bed.X, bed.Y, bed.Z) })
            {
                var path = NpcGridPath.Find(start, goal, Standable, Free, null, new NpcGridPath.Limits(24, 24, 8000), out _);
                Assert.True(path != null, $"{t.Key}: ({goal.X},{goal.Y},{goal.Z}) cannot be reached on foot");
            }
        }
    }

    [Fact]
    public void NoBuilding_UsesABlockThatWorks()
    {
        foreach (var t in Buildings)
        {
            foreach (var c in t.Cells.Where(c => c.Kind == "block"))
            {
                bool console = c.Id == Console && t.Function == StructureRoles.Garage;
                Assert.True(MaterialTokens.IsToken(c.Id) || Plain.Contains(c.Id) || console, $"{t.Key}: '{c.Id}' at ({c.X},{c.Y},{c.Z})");
                Assert.True(MaterialTokens.IsToken(c.Id) || Content.GetBlock(c.Id) is not null, $"{t.Key}: unknown block '{c.Id}'");
                Assert.Null(TemplateDevices.DataFor(c));
            }
        }
    }

    [Theory]
    [InlineData("city_clock_tower_1")]
    [InlineData("city_clock_tower_1_alien")]
    public void TheClockTower_HasAClosedHeadOfFiveCubed_WithAFlatDialPlateOnEveryFace(string key)
    {
        var t = Module(key);
        var blocks = BlocksOf(t);
        var clock = Assert.Single(MarkersOf(t, "clock"));
        int cx = clock.X, cy = clock.Y, cz = clock.Z;
        Assert.InRange(t.Height, 20, 24);
        Assert.InRange(cy, 10, t.Height - 4); // up in the tower, the roof above the head

        // The head: every cell of the 5 × 5 × 5 cube's shell is a block, the marker's cell is none.
        Assert.False(blocks.ContainsKey((cx, cy, cz)), "the clock marker's cell is a wall");
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Max(Math.Abs(dy), Math.Abs(dz))) == 2)
                    {
                        Assert.True(blocks.ContainsKey((cx + dx, cy + dy, cz + dz)), $"{key}: the head has a hole at ({cx + dx},{cy + dy},{cz + dz})");
                    }
                }

        // The four side faces: the middle 3 × 3 is the dial plate, nothing stands in front of any of the 5 × 5 — the face
        // is flat, and the dial the client draws 2.5 blocks out from the marker's cell centre lies on its surface.
        foreach (var (ox, oz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            for (int a = -2; a <= 2; a++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    int x = cx + (2 * ox) + (oz != 0 ? a : 0), z = cz + (2 * oz) + (ox != 0 ? a : 0);
                    var cell = blocks[(x, cy + dy, z)];
                    bool middle = Math.Abs(a) <= 1 && Math.Abs(dy) <= 1;
                    Assert.True(!middle || cell.Id == Dial, $"{key}: the dial plate at ({x},{cy + dy},{z}) is '{cell.Id}'");
                    Assert.Equal(0, cell.Shape); // a full cube: flat
                    for (int k = 1; k <= 3; k++)
                    {
                        Assert.False(blocks.ContainsKey((x + (k * ox), cy + dy, z + (k * oz))), $"{key}: something stands in front of a dial at ({x},{cy + dy},{z})");
                    }
                }
        }

        Assert.Equal(9 * 4, blocks.Values.Count(c => c.Id == Dial)); // the dial plates and nothing else of that block
        Assert.DoesNotContain(blocks.Values, c => c.Id.StartsWith("light_", StringComparison.Ordinal) && c.Y >= cy - 2 && c.Y <= cy + 2);
    }

    [Theory]
    [InlineData("city_pharmacy_1")]
    [InlineData("city_pharmacy_1_alien")]
    public void ThePharmacy_ShowsAGreenCross_OnItsFront(string key)
    {
        var t = Module(key);
        var blocks = BlocksOf(t);
        var green = blocks.Values.Where(c => c.Id == "light_green").ToList();
        Assert.True(green.Count >= 5, $"{key}: {green.Count} green lights");
        Assert.Single(green.Select(c => c.Z).Distinct()); // one plane: the front
        bool IsGreen(int x, int y, int z) => blocks.TryGetValue((x, y, z), out var c) && c.Id == "light_green";
        Assert.Contains(green, c => IsGreen(c.X - 1, c.Y, c.Z) && IsGreen(c.X + 1, c.Y, c.Z) && IsGreen(c.X, c.Y - 1, c.Z) && IsGreen(c.X, c.Y + 1, c.Z));
        int x0 = green.Min(c => c.X), x1 = green.Max(c => c.X), y0 = green.Min(c => c.Y), y1 = green.Max(c => c.Y);
        Assert.True(x1 - x0 >= 2 && y1 - y0 >= 2, $"{key}: the cross is {x1 - x0 + 1} × {y1 - y0 + 1}");
        Assert.DoesNotContain(green, c => (c.X == x0 || c.X == x1) && (c.Y == y0 || c.Y == y1)); // a plus, not a square
        var door = Assert.Single(MarkersOf(t, "door_slide"), d => d.Z <= 3);
        Assert.All(green, c => Assert.Equal(door.Z, c.Z)); // on the wall of the front door …
        Assert.All(green, c => Assert.False(blocks.ContainsKey((c.X, c.Y, c.Z - 1)), $"{key}: the cross is hidden at ({c.X},{c.Y})")); // … seen from the street
        Assert.All(green, c => Assert.True(c.Y > 3, "the cross hangs above the door"));
    }

    [Theory]
    [InlineData("city_garage_1")]
    [InlineData("city_garage_1_alien")]
    public void TheGarage_HasItsConsole_ItsMechanic_AndColouredLightsOnItsRoof(string key)
    {
        var t = Module(key);
        var blocks = BlocksOf(t);
        var console = Assert.Single(blocks.Values, c => c.Id == Console);
        Assert.Equal(5, (console.Shape >> 8) & 7); // its front looks out of −Z: into the hall, toward the gate
        Assert.False(blocks.ContainsKey((console.X, console.Y, console.Z - 1)), "the console's front is walled in");
        var mechanic = Assert.Single(MarkersOf(t, "mechanic"));
        Assert.Equal(1, Math.Max(Math.Abs(mechanic.X - console.X), Math.Abs(mechanic.Z - console.Z)));
        Assert.Equal(console.Y, mechanic.Y);

        var roof = blocks.Values.Where(c => c.Id.StartsWith("light_", StringComparison.Ordinal)).ToList();
        Assert.True(roof.Count >= 8, $"{key}: {roof.Count} roof lights");
        Assert.Equal(new[] { "light_blue", "light_green", "light_red", "light_white" }, roof.Select(c => c.Id).Distinct().OrderBy(s => s, StringComparer.Ordinal));
        Assert.All(roof, c => Assert.Equal(t.Height - 1, c.Y)); // on the roof
        Assert.All(roof, c => Assert.True(blocks.ContainsKey((c.X, c.Y - 1, c.Z)), "a roof light stands on the roof"));

        // The gate is wide: the front door's opening is four cells.
        var gate = Assert.Single(MarkersOf(t, "door_slide"), d => d.Z <= 3);
        int width = Enumerable.Range(gate.X, 6).TakeWhile(x => !blocks.ContainsKey((x, 1, gate.Z))).Count();
        Assert.Equal(4, width);
    }

    [Theory]
    [InlineData("city_town_hall_1")]
    [InlineData("city_town_hall_1_alien")]
    public void TheTownHall_HasTwoStoreys_AGableRoof_AndCrossedFlagsOnTheRidge(string key)
    {
        var t = Module(key);
        var blocks = BlocksOf(t);
        var mayor = Assert.Single(MarkersOf(t, "mayor"));
        Assert.Equal(1, mayor.Y); // downstairs, behind the desk
        Assert.Contains(blocks.Values, c => c.Z == mayor.Z - 1 && c.Y == 1 && ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Table); // the desk
        var bed = blocks.Values.First(c => c.Id == FurnitureShapes.BedKey);
        Assert.True(bed.Y >= 5, "the mayor sleeps upstairs");
        Assert.Contains(blocks.Values, c => ShapeCode.ShapeOf(c.Shape) == (int)BlockShape.Stairs);

        // The gable: the roof narrows row by row to a ridge, the flags stand above it as an X seen from the front.
        int ridge = blocks.Values.Where(c => c.Id == MaterialTokens.Roof && c.X == 0).Max(c => c.Y);
        int RowDepth(int y) => blocks.Values.Count(c => c.X == 0 && c.Y == y && c.Id == MaterialTokens.Roof);
        Assert.True(RowDepth(ridge) < RowDepth(ridge - 2), "the roof does not narrow to a ridge");
        var flags = blocks.Values.Where(c => c.Y > ridge).ToList();
        Assert.Single(flags.Select(c => c.Z).Distinct()); // one plane, facing the street
        Assert.All(flags, c => Assert.True(c.Id is MaterialTokens.Accent or MaterialTokens.Roof, "the flags take the city's colour"));
        var poles = flags.Where(c => c.Id == MaterialTokens.Accent).ToList();
        Assert.Contains(poles, p => poles.Any(q => q.X == p.X - 1 && q.Y == p.Y - 1) && poles.Any(q => q.X == p.X + 1 && q.Y == p.Y - 1)
            && poles.Any(q => q.X == p.X - 1 && q.Y == p.Y + 1) && poles.Any(q => q.X == p.X + 1 && q.Y == p.Y + 1)); // the crossing
        Assert.True(flags.Count(c => c.Id == MaterialTokens.Roof) >= 6, "two flag cloths");
    }
}

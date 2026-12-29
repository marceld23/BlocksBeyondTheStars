// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Room = (string Name, System.Collections.Generic.List<(int X, int Z)> Region, System.Collections.Generic.HashSet<(int X, int Z)> Reserved, int Clearance);

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The cosy rooms of terrain generation 54 (#4341): the room furnisher's level 2. A level-2 room keeps every level-1 piece
/// but its floor light (which becomes a lamp), adds a carpet, an armchair, a sofa, stools, a bookcase, a planter or a store
/// room's wall shelves by the room's role — upright, with their backs to a wall, never on a reserved cell (the resident's
/// spot, the door lanes, the ladder corner), never cutting a way through the room (<c>.Ways</c>) — and never adds a light or
/// a crafting station.
/// Level 1 and the generation-53 world are pinned by <see cref="RoomFurnisherGoldenTests"/>.
/// </summary>
public sealed partial class CosyRoomsGenerationTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly long[] Seeds = { 1, 7, 20261211, 42 };

    private const int FloorY = 1;

    /// <summary>The keys a level-2 room may add to what level 1 put there.</summary>
    private static readonly HashSet<string> CosyKeys = new(StringComparer.Ordinal) { "rug", "cushion", "table_lamp", "floor_lamp" };

    /// <summary>The keys that make a block a crafting station (the server's station check).</summary>
    private static readonly string[] StationKeys = { "workbench", "forge", "detoxifier", "matter_forge", "algae_tank", "campfire", "decontaminator" };

    private readonly record struct W(int X, int Y, int Z, ushort B, int Shape, int Tint, int Glow);

    private static IEnumerable<Room> Rooms() => RoomFurnisherGoldenTests.Rooms();

    private static IEnumerable<RoomFurnisher.RoomRole> Roles()
        => Enum.GetValues(typeof(RoomFurnisher.RoomRole)).Cast<RoomFurnisher.RoomRole>();

    private static IEnumerable<(string Name, RoomFurnisher.Style Style, RoomFurnisher.Palette Palette)> CosyPalettes()
    {
        foreach (var style in new[] { RoomFurnisher.Style.Village, RoomFurnisher.Style.Town, RoomFurnisher.Style.Alien, RoomFurnisher.Style.Station })
        {
            yield return (style.ToString(), style, RoomFurnisher.PaletteFor(style, Content, RoomFurnisher.CosyLevel));
        }

        yield return ("VillageBlue", RoomFurnisher.Style.Village, RoomFurnisher.PaletteFor(RoomFurnisher.Style.Village, Content, RoomFurnisher.CosyLevel, 0x2244AA));
        var lit = RoomFurnisher.PaletteFor(RoomFurnisher.Style.Station, Content, RoomFurnisher.CosyLevel);
        lit.CeilingLit = true;
        yield return ("StationCeilingLit", RoomFurnisher.Style.Station, lit);
    }

    /// <summary>The level-1 palette of the same style (and ceiling light) as a level-2 one.</summary>
    private static RoomFurnisher.Palette ClassicOf(RoomFurnisher.Style style, RoomFurnisher.Palette cosy)
    {
        var p = RoomFurnisher.PaletteFor(style, Content, RoomFurnisher.ClassicLevel);
        p.CeilingLit = cosy.CeilingLit;
        return p;
    }

    private static List<W> Furnish(RoomFurnisher.Palette p, RoomFurnisher.RoomRole role, Room room, long seed, Random? rng = null)
    {
        var writes = new List<W>();
        RoomFurnisher.Furnish((x, y, z, b, shape, tint, glow) => writes.Add(new W(x, y, z, b, shape, tint, glow)),
            room.Region, FloorY, room.Clearance, p, role, new HashSet<(int X, int Z)>(room.Reserved), rng ?? new Random(unchecked((int)seed)));
        return writes;
    }

    private static string KeyOf(ushort b) => Content.BlockById(new BlockId(b))?.Key ?? "?" + b;

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static int Form(W w) => ShapeCode.ShapeOf(w.Shape);

    private static (int X, int Z) Back(W w) => ShapeCode.YawDirection(ShapeCode.OrientationOf(w.Shape));

    /// <summary>Every case: palette × role × room × seed, the level-1 and the level-2 writes.</summary>
    private static IEnumerable<(string Name, RoomFurnisher.Palette Cosy, RoomFurnisher.RoomRole Role, Room Room, List<W> One, List<W> Two)> Cases()
    {
        foreach (var (name, style, cosy) in CosyPalettes())
        {
            var classic = ClassicOf(style, cosy);
            foreach (var role in Roles())
            {
                foreach (var room in Rooms())
                {
                    foreach (long seed in Seeds)
                    {
                        yield return ($"{name}/{role}/{room.Name}/{seed}", cosy, role, room,
                            Furnish(classic, role, room, seed), Furnish(cosy, role, room, seed));
                    }
                }
            }
        }
    }

    [Fact]
    public void Generation54_TurnsOnTheCosyRooms_AndEveryLaterOneKeepsThem()
    {
        Assert.Equal(54, WorldDescription.CosyRoomsGeneration);
        Assert.Equal(55, WorldDescription.TrainingRoomGeneration); // #4376: only the pool of station kits grew
        Assert.Equal(56, WorldDescription.WreckSignsGeneration); // #4444–#4446: wreck lamps, slime, the DISTRU plants
        Assert.Equal(57, WorldDescription.PoliceStationGeneration); // #4480: the police station in the cities
        Assert.Equal(58, WorldDescription.GuardianRailGeneration); // #4504/#4505: the Guardian lines and the SPS garages
        Assert.Equal(WorldDescription.GuardianRailGeneration, WorldDescription.SpsGarageGeneration);
        Assert.Equal(59, WorldDescription.LandscapeCharacterGeneration); // #4548: calm, average and exciting landscapes
        Assert.Equal(60, WorldDescription.RestaurantGeneration); // #4592: the restaurant in the cities
        Assert.Equal(61, WorldDescription.ImplantShopGeneration); // #4619: the implant shop in the cities
        Assert.Equal(62, WorldDescription.GrowthFormsGeneration); // the growth forms
        Assert.Equal(63, WorldDescription.TownLifeGeneration); // the town life
        Assert.Equal(64, WorldDescription.RefinedStructuresGeneration); // #4805: the refined structures
        Assert.Equal(WorldDescription.RefinedStructuresGeneration, WorldDescription.CurrentTerrainGeneration);
        Assert.Equal(RoomFurnisher.CosyLevel, RoomFurnisher.LevelFor(WorldDescription.CurrentTerrainGeneration));
        Assert.Equal(RoomFurnisher.ClassicLevel, RoomFurnisher.LevelFor(WorldDescription.HivesAndGemsGeneration));
        Assert.Equal(RoomFurnisher.CosyLevel, RoomFurnisher.LevelFor(WorldDescription.CosyRoomsGeneration));
        Assert.Equal(SettlementPlan.ApiaryRevision, SettlementPlan.RevisionFor(WorldDescription.HivesAndGemsGeneration));
        Assert.Equal(SettlementPlan.CosyRevision, SettlementPlan.RevisionFor(WorldDescription.CosyRoomsGeneration));
        Assert.Equal(SettlementPlan.CosyRevision, SettlementPlan.RevisionFor(WorldDescription.TownLifeGeneration));
        Assert.Equal(SettlementPlan.RefinedRevision, SettlementPlan.CurrentRevision);
    }

    [Fact]
    public void LevelTwo_IsDeterministic_AndDrawsTheCallersRandomExactlyAsLevelOne()
    {
        foreach (var (name, style, cosy) in CosyPalettes())
        {
            var classic = ClassicOf(style, cosy);
            foreach (var role in Roles())
            {
                foreach (var room in Rooms())
                {
                    foreach (long seed in Seeds)
                    {
                        Assert.Equal(Furnish(cosy, role, room, seed), Furnish(cosy, role, room, seed));
                        var one = new Random(unchecked((int)seed));
                        var two = new Random(unchecked((int)seed));
                        Furnish(classic, role, room, seed, one);
                        Furnish(cosy, role, room, seed, two);
                        Assert.True(one.Next() == two.Next(), $"{name}/{role}/{room.Name}/{seed}: the caller's stream moved differently");
                    }
                }
            }
        }
    }

    [Fact]
    public void LevelTwo_KeepsTheReservedCellsFree_AndHasAsManyLightsAsLevelOne()
    {
        foreach (var (name, cosy, _, room, one, two) in Cases())
        {
            Assert.DoesNotContain(two, w => room.Reserved.Contains((w.X, w.Z)));
            Assert.All(two, w => Assert.Contains((w.X, w.Z), room.Region));
            Assert.True(two.Select(w => (w.X, w.Y, w.Z)).Distinct().Count() == two.Count, $"{name}: two writes on one cell");
            int lightsOne = one.Count(w => w.B == cosy.Light);
            int lightsTwo = two.Count(w => w.B == cosy.Light || (w.B != 0 && (w.B == cosy.TableLamp || w.B == cosy.FloorLamp)));
            Assert.True(lightsOne == lightsTwo, $"{name}: {lightsOne} light(s) at level 1, {lightsTwo} at level 2");
        }
    }

    /// <summary>Level 2 keeps every level-1 piece where it stood — but the light it swaps for a lamp; the sick bay and the
    /// workshop keep exactly their level-1 pieces.</summary>
    [Fact]
    public void LevelTwo_KeepsEveryLevelOnePiece_ButTheLight()
    {
        foreach (var (name, cosy, role, _, one, two) in Cases())
        {
            if (role is RoomFurnisher.RoomRole.Medbay or RoomFurnisher.RoomRole.Workshop)
            {
                Assert.Equal(one, two);
                continue;
            }

            var kept = new HashSet<W>(two);
            foreach (var w in one.Where(w => !kept.Contains(w)))
            {
                Assert.True(w.B == cosy.Light && w.Shape == 0, $"{name}: level 1's {KeyOf(w.B)} at ({w.X},{w.Y},{w.Z}) is gone");
            }
        }
    }

    [Fact]
    public void EveryPiece_IsARealBlock_WithAValidUprightForm_AndNoneIsANewCraftingStation()
    {
        foreach (var (name, cosy, _, _, one, two) in Cases())
        {
            var before = new HashSet<string>(one.Select(w => KeyOf(w.B)), StringComparer.Ordinal);
            var joinery = KeyOf(cosy.Joinery);
            foreach (var w in two)
            {
                var def = Content.BlockById(new BlockId(w.B));
                Assert.True(def is not null, $"{name}: block {w.B} is not a block");
                Assert.Equal(0, w.Glow);
                Assert.True(w.Shape == 0 || ShapeCode.IsValidShape(Form(w)), $"{name}: {def!.Key} has form {Form(w)}");
                Assert.True(w.Shape == 0 || ShapeCode.UpFaceOf(w.Shape) == ShapeCode.UpPlusY, $"{name}: {def!.Key} lies on its side");
                if (ShapeCode.IsBitmapForm(Form(w)))
                {
                    Assert.True(def!.Shapeable, $"{name}: {def.Key} cannot take the form {Form(w)}");
                }

                if (!before.Contains(def!.Key))
                {
                    Assert.True(CosyKeys.Contains(def.Key) || def.Key == joinery, $"{name}: level 2 brought {def.Key}");
                    Assert.DoesNotContain(def.Key, StationKeys);
                }
            }
        }
    }

    /// <summary>Every new piece that has a back turns it to a wall (the cell behind it is not the room's) and keeps the cell
    /// in front of it in the room, so it can be reached.</summary>
    [Fact]
    public void TheNewPieces_TurnTheirBacksToAWall_AndFaceTheRoom()
    {
        var walled = new[] { BlockShape.Armchair, BlockShape.SofaLeft, BlockShape.SofaRight, BlockShape.Bookcase, BlockShape.Trough, BlockShape.Shelf };
        int pieces = 0;
        foreach (var (name, cosy, _, room, _, two) in Cases())
        {
            var region = new HashSet<(int X, int Z)>(room.Region);
            foreach (var w in two.Where(w => walled.Contains((BlockShape)Form(w)) || (w.B == cosy.Cushion && Form(w) == (int)BlockShape.Bench)))
            {
                var d = Back(w);
                Assert.True(!region.Contains((w.X + d.X, w.Z + d.Z)), $"{name}: the {(BlockShape)Form(w)} at ({w.X},{w.Z}) has its back to the room");
                Assert.True(region.Contains((w.X - d.X, w.Z - d.Z)), $"{name}: the {(BlockShape)Form(w)} at ({w.X},{w.Z}) faces a wall");
                pieces++;
            }
        }

        Assert.True(pieces > 100, $"only {pieces} pieces against a wall");
    }
}

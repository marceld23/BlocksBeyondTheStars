// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What each role gets at level 2 (#4341).</summary>
public sealed partial class CosyRoomsGenerationTests
{
    private static bool IsTavern(RoomFurnisher.RoomRole role) => role is RoomFurnisher.RoomRole.Tavern or RoomFurnisher.RoomRole.Lounge;

    private static bool IsHome(RoomFurnisher.RoomRole role)
        => role is RoomFurnisher.RoomRole.House or RoomFurnisher.RoomRole.Upper or RoomFurnisher.RoomRole.Cabin or RoomFurnisher.RoomRole.CabinNoBed;

    [Fact]
    public void TheCarpetAndTheCushions_TakeTheSettlementsColour_ElseAWarmTone()
    {
        foreach (var (name, style, p) in CosyPalettes())
        {
            Assert.Equal(name == "VillageBlue" ? 0x2244AA : RoomFurnisher.WarmToneOf(style), p.CosyTint);
            Assert.Equal(Id("rug"), p.Carpet);
            Assert.Equal(Id("cushion"), p.Cushion);
            Assert.Equal(style == RoomFurnisher.Style.Alien ? 0 : Id("table_lamp"), p.TableLamp); // an alien room keeps its crystal glow
        }

        foreach (var (name, cosy, _, _, _, two) in Cases())
        {
            Assert.All(two.Where(w => w.B == cosy.Carpet || w.B == cosy.Cushion), w => Assert.True(w.Tint == cosy.CosyTint, name));
            Assert.All(two.Where(w => w.B != cosy.Carpet && w.B != cosy.Cushion), w => Assert.True(w.Tint == 0, name));
        }
    }

    /// <summary>The sofa: the left end (seen from the front), benches, the right end, in one straight row along a wall.</summary>
    [Fact]
    public void TheSofa_HasItsArmrestsAtTheOuterEnds()
    {
        int sofas = 0;
        foreach (var (name, cosy, role, _, _, two) in Cases().Where(c => IsTavern(c.Role)))
        {
            var cushions = two.Where(w => w.B == cosy.Cushion).ToDictionary(w => (w.X, w.Z));
            foreach (var end in cushions.Values.Where(w => Form(w) == (int)BlockShape.SofaLeft))
            {
                var d = Back(end);
                (int X, int Z) left = (-d.Z, d.X);
                Assert.False(cushions.ContainsKey((end.X + left.X, end.Z + left.Z)), $"{name}: a seat beyond the left armrest");
                int length = 1;
                var c = (X: end.X - left.X, Z: end.Z - left.Z);
                while (cushions.TryGetValue(c, out var w) && Form(w) == (int)BlockShape.Bench && Back(w) == d)
                {
                    length++;
                    c = (c.X - left.X, c.Z - left.Z);
                }

                Assert.True(cushions.TryGetValue(c, out var right) && Form(right) == (int)BlockShape.SofaRight && Back(right) == d,
                    $"{name}: the sofa from ({end.X},{end.Z}) has no right end");
                Assert.InRange(length + 1, 2, 4);
                sofas++;
            }

            Assert.Equal(cushions.Values.Count(w => Form(w) == (int)BlockShape.SofaLeft), cushions.Values.Count(w => Form(w) == (int)BlockShape.SofaRight));
            Assert.True(cushions.Values.Count(w => Form(w) == (int)BlockShape.SofaLeft) <= 1, $"{name}: more than one sofa ({role})");
        }

        Assert.True(sofas > 20, $"only {sofas} sofas");
    }

    [Fact]
    public void TheStools_StandAtTheCounter_FacingIt()
    {
        int stools = 0;
        foreach (var (name, cosy, _, _, _, two) in Cases().Where(c => IsTavern(c.Role)))
        {
            var counter = two.Where(w => w.B == cosy.Counter && Form(w) == (int)BlockShape.Slab).Select(w => (w.X, w.Z)).ToHashSet();
            foreach (var stool in two.Where(w => Form(w) == (int)BlockShape.Stool))
            {
                Assert.Equal(cosy.Joinery, stool.B);
                var d = Back(stool);
                Assert.True(counter.Contains((stool.X - d.X, stool.Z - d.Z)), $"{name}: the stool at ({stool.X},{stool.Z}) does not face the counter");
                stools++;
            }

            Assert.True(two.Count(w => Form(w) == (int)BlockShape.Stool) <= 2, name);
        }

        Assert.True(stools > 10, $"only {stools} stools");
    }

    /// <summary>A home: the light becomes a table lamp on the table (a floor lamp where there is no table), one armchair, a carpet.</summary>
    [Fact]
    public void AHome_GetsATableLampOnItsTable_AnArmchair_AndACarpet()
    {
        int lamps = 0, armchairs = 0, carpets = 0;
        foreach (var (name, cosy, _, _, one, two) in Cases().Where(c => IsHome(c.Role) && c.Cosy.TableLamp != 0))
        {
            var tables = two.Where(w => w.Y == FloorY && w.B == cosy.TableMaterial && Form(w) == (int)BlockShape.Table).Select(w => (w.X, w.Z)).ToHashSet();
            bool lit = one.Any(w => w.B == cosy.Light);
            Assert.DoesNotContain(two, w => w.B == cosy.Light);
            foreach (var lamp in two.Where(w => w.B == cosy.TableLamp))
            {
                Assert.Equal(FloorY + 1, lamp.Y);
                Assert.True(tables.Contains((lamp.X, lamp.Z)), $"{name}: a table lamp beside the table");
                lamps++;
            }

            Assert.True(!lit || two.Count(w => w.B == cosy.TableLamp || w.B == cosy.FloorLamp) == 1, $"{name}: the light was not swapped");
            Assert.True(tables.Count == 0 || !lit || two.Any(w => w.B == cosy.TableLamp), $"{name}: a table but a floor lamp");
            Assert.All(two.Where(w => w.B == cosy.Carpet), w => Assert.Equal(ShapeCode.Pack(BlockShape.Sheet, 0), w.Shape));
            armchairs += two.Count(w => w.B == cosy.Cushion && Form(w) == (int)BlockShape.Armchair);
            carpets += two.Any(w => w.B == cosy.Carpet) ? 1 : 0;
            Assert.True(two.Count(w => Form(w) == (int)BlockShape.Armchair) <= 1, name);
        }

        Assert.True(lamps > 20 && armchairs > 20 && carpets > 20, $"{lamps} table lamps, {armchairs} armchairs, {carpets} carpets");
    }

    [Fact]
    public void AHall_GetsAFloorLamp_ABookcase_AndAPlanter()
    {
        int bookcases = 0, planters = 0;
        foreach (var (name, cosy, role, _, one, two) in Cases().Where(c => c.Role is RoomFurnisher.RoomRole.Hall or RoomFurnisher.RoomRole.Market or RoomFurnisher.RoomRole.Board))
        {
            bool swaps = cosy.FloorLamp != 0 && one.Any(w => w.B == cosy.Light && w.Shape == 0) && cosy.Light != cosy.Terminal;
            Assert.True(!swaps || two.Count(w => w.B == cosy.FloorLamp && w.Y == FloorY) == 1, $"{name}: no floor lamp");
            Assert.True(cosy.TableLamp == 0 || !two.Any(w => w.B == cosy.TableLamp), $"{name}: a table lamp in a {role}");
            Assert.All(two.Where(w => Form(w) is (int)BlockShape.Bookcase or (int)BlockShape.Trough), w => Assert.Equal(cosy.Joinery, w.B));
            bookcases += two.Count(w => Form(w) == (int)BlockShape.Bookcase);
            planters += two.Count(w => Form(w) == (int)BlockShape.Trough);
        }

        Assert.True(bookcases > 20 && planters > 20, $"{bookcases} bookcases, {planters} planters");
    }

    /// <summary>Decoration never changes a world system: every room keeps exactly the crates (and so the loot) level 1 gives
    /// it — the same cells, the same count — and a store room's wall shelves come on top, on free wall cells.</summary>
    [Fact]
    public void EveryRoom_KeepsExactlyItsLevelOneCrates_AndAStoreRoomGetsShelvesOnTop()
    {
        int shelves = 0, crates = 0;
        foreach (var (name, cosy, role, room, one, two) in Cases())
        {
            var cratesOne = one.Where(w => w.B == cosy.Storage).Select(w => (w.X, w.Y, w.Z, w.Shape)).OrderBy(c => c).ToList();
            var cratesTwo = two.Where(w => w.B == cosy.Storage).Select(w => (w.X, w.Y, w.Z, w.Shape)).OrderBy(c => c).ToList();
            Assert.True(cratesOne.SequenceEqual(cratesTwo), $"{name}: {cratesOne.Count} crates at level 1, {cratesTwo.Count} at level 2");
            crates += role == RoomFurnisher.RoomRole.Storage ? cratesOne.Count : 0;

            var placed = two.Where(w => Form(w) == (int)BlockShape.Shelf).ToList();
            Assert.True(role == RoomFurnisher.RoomRole.Storage || placed.Count == 0, $"{name}: a shelf in a {role}");
            Assert.InRange(placed.Count, 0, 2);
            Assert.All(placed, w => Assert.Equal(cosy.Joinery, w.B));
            Assert.DoesNotContain(placed, w => one.Any(o => (o.X, o.Z) == (w.X, w.Z) && o.Y == w.Y) || room.Reserved.Contains((w.X, w.Z)));
            shelves += placed.Count;
        }

        Assert.True(crates > 100 && shelves > 20, $"{crates} store-room crates, {shelves} shelves");
    }

    /// <summary>The new seats are seats to whoever looks for one (the residents' evening seat, the player's E).</summary>
    [Fact]
    public void TheNewSeats_AreSeats()
    {
        foreach (var form in new[] { BlockShape.Armchair, BlockShape.SofaLeft, BlockShape.SofaRight, BlockShape.Stool, BlockShape.Bench })
        {
            Assert.True(FurnitureShapes.IsSeat((int)form), form.ToString());
            Assert.Contains((int)form, FurnitureShapes.SeatForms);
        }
    }

    /// <summary>The extras never fill more than half of a room's floor (the carpet is walked on and does not count).</summary>
    [Fact]
    public void TheExtras_LeaveHalfTheFloorFree()
    {
        foreach (var (name, cosy, _, room, one, two) in Cases())
        {
            int floorOne = one.Where(w => w.Y == FloorY).Select(w => (w.X, w.Z)).Distinct().Count();
            int floorTwo = two.Where(w => w.Y == FloorY && w.B != cosy.Carpet).Select(w => (w.X, w.Z)).Distinct().Count();
            Assert.True(floorTwo <= System.Math.Max(floorOne, room.Region.Count / 2),
                $"{name}: {floorTwo} of {room.Region.Count} floor cells furnished");
        }
    }
}

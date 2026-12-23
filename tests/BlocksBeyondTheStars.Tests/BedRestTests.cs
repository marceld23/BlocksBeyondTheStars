// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A player in a bed is seen lying in it (#4573): the presence shows the body in the middle of the bed with the head at the
/// headboard, only while the player really is beside that bed; one bed takes one sleeper, a settler included.
/// </summary>
public sealed class BedRestTests
{
    private static PlayerPresence Seen(NpcLifeWorld w, BlocksBeyondTheStars.GameServer.PlayerSession who)
        => w.Server.PresenceForTest(who.State.PlayerId);

    private static bool Lies(NpcLifeWorld w, BlocksBeyondTheStars.GameServer.PlayerSession who)
        => GearLook.Has(Seen(w, who).Gear, GearLook.LyingInBed);

    private static void StandBeside(BlocksBeyondTheStars.GameServer.PlayerSession who, Vector3i bed, int feet)
        => who.State.Position = new Vector3f(bed.X + 1.5f, feet, bed.Z + 0.5f);

    [Fact]
    public void APlayerInBed_IsShownInIt_AndStandsBesideItAgainAfterwards()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_seen");
        var bed = w.Bed(NpcLifeWorld.Cx + 3, NpcLifeWorld.Cz + 3); // the foot one block toward +Z
        string id = w.Player.State.PlayerId;
        StandBeside(w.Player, bed, w.Feet);
        w.Player.State.Yaw = 30f;
        w.Player.State.Inventory.SetSlot(0, new ItemStack("iron_plate", 1));
        w.Player.State.SelectedHotbarSlot = 0;
        Assert.False(Lies(w, w.Player));
        Assert.Equal("iron_plate", Seen(w, w.Player).Held);

        // Either half of the bed gives the same place.
        foreach (var half in new[] { bed, new Vector3i(bed.X, bed.Y, bed.Z + 1) })
        {
            w.Server.SetLyingForTest(id, half);
            var seen = Seen(w, w.Player);
            Assert.True(GearLook.Has(seen.Gear, GearLook.LyingInBed));
            Assert.Equal(bed.X + 0.5f, seen.X, 3);
            Assert.Equal(bed.Y, seen.Y, 3);
            Assert.Equal(bed.Z + 1f, seen.Z, 3);
            Assert.Equal(180f, Math.Abs(seen.Yaw), 3); // from the foot (+Z) to the head (−Z)
            Assert.Equal(string.Empty, seen.Held);
            Assert.False(seen.Seated);
        }

        Assert.Equal(bed.X + 1.5f, w.Player.State.Position.X); // the body itself never moved

        w.Server.SetSeatedForTest(id, false); // getting up is the message that also leaves a chair
        var up = Seen(w, w.Player);
        Assert.False(GearLook.Has(up.Gear, GearLook.LyingInBed));
        Assert.Equal(bed.X + 1.5f, up.X);
        Assert.Equal(30f, up.Yaw);
        Assert.Equal("iron_plate", up.Held);
    }

    [Fact]
    public void WhoeverIsTakenAwayFromTheBed_NoLongerLiesInIt()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_away");
        var bed = w.Bed(NpcLifeWorld.Cx + 3, NpcLifeWorld.Cz + 3);
        StandBeside(w.Player, bed, w.Feet);
        w.Server.SetLyingForTest(w.Player.State.PlayerId, bed);
        Assert.True(Lies(w, w.Player));

        w.Player.State.Health = 0f;
        Assert.False(Lies(w, w.Player));
        w.Player.State.Health = 100f;
        w.Player.State.Position = new Vector3f(bed.X - 40f, w.Feet, bed.Z); // a respawn, a teleport
        Assert.False(Lies(w, w.Player));
    }

    [Fact]
    public void OnlyARealBedInReach_IsLainInto()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_checks");
        string id = w.Player.State.PlayerId;
        var bed = w.Bed(NpcLifeWorld.Cx + 3, NpcLifeWorld.Cz + 3);
        var chair = w.Chair(NpcLifeWorld.Cx + 6, NpcLifeWorld.Cz + 3);
        var ruin = new Vector3i(NpcLifeWorld.Cx + 6, w.Feet, NpcLifeWorld.Cz + 6);
        w.Set(ruin.X, ruin.Y, ruin.Z, FurnitureShapes.AbandonedBedKey, ShapeCode.Pack((int)BlockShape.BedHead, 0));
        StandBeside(w.Player, bed, w.Feet);

        foreach (var cell in new[] { chair, ruin, new Vector3i(bed.X + 1, bed.Y, bed.Z) })
        {
            w.Server.SetLyingForTest(id, cell);
            Assert.False(Lies(w, w.Player), $"lies at {cell}");
        }

        w.Player.State.Position = new Vector3f(bed.X + 14f, w.Feet, bed.Z);
        w.Server.SetLyingForTest(id, bed);
        Assert.Null(w.Player.State.RestPlace);

        // Lying down leaves a chair, and an unknown flag never seats anybody (an older server reads "stands up").
        StandBeside(w.Player, bed, w.Feet);
        w.Server.SetSeatedForTest(id, true, chair);
        Assert.True(w.Player.State.Seated);
        w.Server.SetLyingForTest(id, bed);
        Assert.False(w.Player.State.Seated);
        Assert.True(Lies(w, w.Player));
        w.Server.SetSeatedForTest(id, true, chair);
        Assert.False(Lies(w, w.Player));
    }

    [Fact]
    public void OneBed_OneSleeper()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_two");
        var bed = w.Bed(NpcLifeWorld.Cx + 3, NpcLifeWorld.Cz + 3);
        var guest = w.Server.AddLocalPlayer("Guest");
        guest.State.AboardShip = false;
        StandBeside(w.Player, bed, w.Feet);
        StandBeside(guest, bed, w.Feet);

        w.Server.SetLyingForTest(w.Player.State.PlayerId, bed);
        w.Server.SetLyingForTest(guest.State.PlayerId, new Vector3i(bed.X, bed.Y, bed.Z + 1)); // the foot half of the same bed
        Assert.True(Lies(w, w.Player));
        Assert.False(Lies(w, guest));

        w.Server.SetLyingForTest(w.Player.State.PlayerId, bed); // no conflict with oneself
        Assert.True(Lies(w, w.Player));
        w.Server.SetLyingForTest(w.Player.State.PlayerId, null);
        w.Server.SetLyingForTest(guest.State.PlayerId, bed);
        Assert.True(Lies(w, guest));
    }

    [Fact]
    public void ASettler_RestsBesideItsBed_WhileAPlayerLiesInIt_AndNobodyLiesDownOnASettler()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_settler");
        int baseId = w.FoundBase();
        var bed = w.Bed(NpcLifeWorld.Cx - 1, NpcLifeWorld.Cz + 5);
        w.Server.ScanBaseLifeForTest();
        var settler = w.Server.BaseResidentsForTest(baseId).Single(r => r.Slot == 0);
        StandBeside(w.Player, bed, w.Feet);
        string id = w.Player.State.PlayerId;
        w.Server.SetLyingForTest(id, bed);
        Assert.True(Lies(w, w.Player));

        bool everLay = false, walked = false;
        w.TickAt(0.9, 60,
            until: () => walked && !w.Server.NpcHasGoalForTest(settler.NpcId),
            every: () =>
            {
                everLay |= w.Server.NpcRoutineForTest(settler.NpcId).Pose == 2;
                walked |= w.Server.NpcHasGoalForTest(settler.NpcId);
            });
        w.TickAt(0.9, 6, every: () => everLay |= w.Server.NpcRoutineForTest(settler.NpcId).Pose == 2);
        Assert.True(walked, "the settler never set off for its bed");
        Assert.False(everLay, "the settler lay down into the player");
        Assert.True(Lies(w, w.Player));

        w.Server.SetLyingForTest(id, null);
        w.TickAt(0.9, 10, until: () => w.Server.NpcRoutineForTest(settler.NpcId).Pose == 2);
        var sleeping = w.Server.NpcRoutineForTest(settler.NpcId);
        Assert.Equal(2, sleeping.Pose);
        Assert.Equal(bed.X + 0.5f, sleeping.Pos.X, 3);
        Assert.Equal(bed.Z + 1f, sleeping.Pos.Z, 3);

        w.Server.SetLyingForTest(id, bed);
        Assert.False(Lies(w, w.Player));
    }

    /// <summary>A bed across the world's seam: its halves lie at the two ends of the numbering and are still one bed.</summary>
    [Fact]
    public void ABedAcrossTheSeam_IsOneBed()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "rest_seam");
        int last = w.Server.World.Circumference - 1, y = w.Feet + 40; // high above the ground: nothing else stands there
        int head = ShapeCode.Pack((int)BlockShape.BedHead, 1);
        Assert.True(FurnitureShapes.TryBedPartnerOffset(head, out int dx, out int dz));
        Assert.Equal(0, dz);
        int headX = dx > 0 ? last : 0, footX = dx > 0 ? 0 : last;
        w.Set(headX, y, 40, "bed", head);
        w.Set(footX, y, 40, "bed", FurnitureShapes.BedPartnerDescriptor(head));

        var guest = w.Server.AddLocalPlayer("Guest");
        foreach (var who in new[] { w.Player, guest })
        {
            who.State.AboardShip = false;
            who.State.Position = new Vector3f(headX + 0.5f, y, 41.5f);
        }

        w.Server.SetLyingForTest(w.Player.State.PlayerId, new Vector3i(headX, y, 40));
        Assert.True(Lies(w, w.Player));
        w.Server.SetLyingForTest(guest.State.PlayerId, new Vector3i(footX, y, 40));
        Assert.False(Lies(w, guest));
        w.Server.SetLyingForTest(w.Player.State.PlayerId, null);
        w.Server.SetLyingForTest(guest.State.PlayerId, new Vector3i(footX, y, 40));
        Assert.True(Lies(w, guest));
    }

    /// <summary>The place in a bed: four directions, both halves, and a short bed that keeps the head inside its cell.</summary>
    [Fact]
    public void ABedPlace_KnowsItsEnds()
    {
        var cell = new Vector3i(10, 5, 20);
        for (int yaw = 0; yaw < 4; yaw++)
        {
            int head = ShapeCode.Pack((int)BlockShape.BedHead, yaw);
            var fromHead = BedPlace.At(cell, head);
            var fromFoot = BedPlace.At(fromHead.Partner, FurnitureShapes.BedPartnerDescriptor(head));
            Assert.Equal(fromHead.Middle, fromFoot.Middle);
            Assert.Equal(fromHead.HeadYaw, fromFoot.HeadYaw, 4);
            Assert.Equal(fromHead.Cell, fromFoot.Partner);
            Assert.Equal(fromHead.Partner, fromFoot.Cell);

            // Half a block from the middle toward the head lies the head cell's centre.
            Assert.Equal(cell.X + 0.5f, fromHead.Middle.X + (Math.Sin(fromHead.HeadYaw) * 0.5), 3);
            Assert.Equal(cell.Z + 0.5f, fromHead.Middle.Z + (Math.Cos(fromHead.HeadYaw) * 0.5), 3);
        }

        var bunk = BedPlace.At(cell, 0, lookYawDegrees: 80f); // looked almost along +X
        Assert.Equal(90f, bunk.HeadYawDegrees, 3);
        Assert.Equal(cell.X + 0.5f - BedPlace.ShortBedShift, bunk.Middle.X, 3);
        Assert.Equal(cell.Z + 0.5f, bunk.Middle.Z, 3);
        Assert.Equal(cell.Y + BedPlace.FullCellLift, bunk.Middle.Y);
        Assert.Equal(bunk.Cell, bunk.Partner);
    }

    /// <summary>The bit is a state of the server's presence, never a piece of gear, and it is readable as the sign bit.</summary>
    [Fact]
    public void TheLyingBit_IsNoGear()
    {
        Assert.Equal(0, GearLook.Mask(_ => true) & GearLook.LyingInBed);
        int mask = GearLook.LyingInBed | GearLook.SpringBoots | GearLook.Style(GearLook.BootsStyleShift, GearLook.StyleRessaw);
        Assert.True(mask < 0);
        Assert.True(GearLook.Has(mask, GearLook.LyingInBed));
        Assert.True(GearLook.Has(mask, GearLook.SpringBoots));
        Assert.Equal(GearLook.StyleRessaw, GearLook.BootsStyle(mask));
    }
}

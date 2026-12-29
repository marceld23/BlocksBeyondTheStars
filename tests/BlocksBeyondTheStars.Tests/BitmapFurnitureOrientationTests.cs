// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4336: the Auto orientation of the built-in bitmap furniture never tips a form onto a wall. Against the side of a block
/// it stands upright with its back to that block; on a floor it follows the player's heading like the chair; a turn or an
/// up-face chosen on the rotate key wins; the chair and every other form keep today's rule. The pure rule
/// (<see cref="BuiltInBitmapForms.TryAutoOrientation"/>) is what the client's ghost and intent use; the server's Auto path
/// (an intent without an up-face) is checked through real placements.
/// </summary>
public sealed class BitmapFurnitureOrientationTests
{
    private static readonly int[] SideFaces = { 2, 3, 4, 5 };

    /// <summary>The furniture among the bitmap forms; the ship parts (#4765) stand by rules of their own, below.</summary>
    private static readonly BuiltInBitmapForms.Form[] Furniture =
        BuiltInBitmapForms.All.Where(f => f.Stand == BuiltInBitmapForms.AutoStand.BackToWall).ToArray();

    private readonly GameContent _content = TestContent.Shared;

    public static TheoryData<int> FormIndices()
    {
        var data = new TheoryData<int>();
        foreach (var f in Furniture)
        {
            data.Add(f.Index);
        }

        return data;
    }

    /// <summary>The horizontal step from a cell to the block whose <paramref name="clickedFace"/> was clicked.</summary>
    private static (int X, int Z) TowardTheWall(int clickedFace)
    {
        var (dx, _, dz) = ShapeCode.FaceDirection(clickedFace);
        return (-dx, -dz);
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void TheRule_AgainstASideFace_StandsUpright_WithItsBackToTheWall(int form)
    {
        foreach (int face in SideFaces)
        {
            for (int heading = 0; heading < 4; heading++)
            {
                Assert.True(BuiltInBitmapForms.TryAutoOrientation(form, face, heading, out int yaw, out int up));
                Assert.Equal(ShapeCode.UpPlusY, up);
                Assert.Equal(TowardTheWall(face), ShapeCode.YawDirection(yaw)); // local +Z, the back, toward the wall
            }
        }
    }

    [Theory]
    [MemberData(nameof(FormIndices))]
    public void TheRule_OnAFloorOrCeiling_OrWithoutAFace_FollowsTheHeading(int form)
    {
        foreach (int face in new[] { 0, 1, -1 })
        {
            for (int heading = 0; heading < 4; heading++)
            {
                Assert.True(BuiltInBitmapForms.TryAutoOrientation(form, face, heading, out int yaw, out int up));
                Assert.Equal((heading, ShapeCode.UpPlusY), (yaw, up));
            }
        }
    }

    /// <summary>#4765: a gun put on the side of a hull points away from it; on a floor its mouth points where the player looks.</summary>
    [Theory]
    [InlineData(BlockShape.GunBarrel)]
    [InlineData(BlockShape.GunMuzzle)]
    public void AGun_StandsUpright_WithItsMouthAwayFromTheHull_OrWhereThePlayerLooks(BlockShape gun)
    {
        foreach (int face in SideFaces)
        {
            Assert.True(BuiltInBitmapForms.TryAutoOrientation((int)gun, face, 1, out int yaw, out int up));
            var (wx, wz) = TowardTheWall(face);
            Assert.Equal((-wx, -wz), ShapeCode.YawDirection(yaw));
            Assert.Equal(ShapeCode.UpPlusY, up);
        }

        var looks = new[] { (0, 1), (1, 0), (0, -1), (-1, 0) }; // heading 0..3: +Z, +X, −Z, −X
        for (int heading = 0; heading < 4; heading++)
        {
            Assert.True(BuiltInBitmapForms.TryAutoOrientation((int)gun, 0, heading, out int yaw, out int up));
            Assert.Equal(looks[heading], ShapeCode.YawDirection(yaw));
            Assert.Equal(ShapeCode.UpPlusY, up);
        }
    }

    [Theory]
    [InlineData((int)BlockShape.HullVent)] // #4765: they lie on the clicked face, like a plate
    [InlineData((int)BlockShape.Antenna)]
    [InlineData((int)BlockShape.PipeRun)]
    [InlineData((int)BlockShape.RunningLight)]
    [InlineData((int)BlockShape.CornerRamp)]
    [InlineData((int)BlockShape.InnerCornerRamp)]
    [InlineData((int)BlockShape.Chair)]
    [InlineData((int)BlockShape.Bench)]
    [InlineData((int)BlockShape.Table)]
    [InlineData((int)BlockShape.Ramp)]
    [InlineData(ShapeCode.FirstCustom)]
    [InlineData(ShapeCode.FirstReservedBuiltIn)]
    public void TheRule_LeavesEveryOtherFormToTheGeneralAutoRule(int form)
    {
        Assert.False(BuiltInBitmapForms.TryAutoOrientation(form, 2, 1, out _, out _));
    }

    /// <summary>A world with a stone wall block floating beside one empty spot per side face — no floor under the spot, so
    /// the server's Auto finds that wall — and the player standing below with many of every form.</summary>
    private static (NpcLifeWorld World, Vector3i[] Spots) WallSpots(GameContent content, string name)
    {
        var w = new NpcLifeWorld(content, name);
        var spots = new Vector3i[SideFaces.Length];
        for (int i = 0; i < SideFaces.Length; i++)
        {
            var spot = new Vector3i(NpcLifeWorld.Cx - 9 + (6 * i), w.Feet + 2, NpcLifeWorld.Cz + 6);
            var (wx, wz) = TowardTheWall(SideFaces[i]);
            w.Set(spot.X + wx, spot.Y, spot.Z + wz, "stone");
            spots[i] = spot;
        }

        foreach (var f in Furniture)
        {
            w.Player.State.Inventory.Add(ItemKey.Compose("mud", 0, 0, f.Index), 20, 999);
        }

        w.Player.State.Inventory.Add(ItemKey.Compose("mud", 0, 0, (int)BlockShape.Chair), 20, 999);
        return (w, spots);
    }

    /// <summary>Places one form at <paramref name="spot"/> from beside it, reads the stored descriptor and mines it again.</summary>
    private static int PlaceAndRead(NpcLifeWorld w, Vector3i spot, int form, float playerYaw, int upFace = -1, int yaw = -1)
    {
        string id = w.Player.State.PlayerId;
        w.Player.State.Position = new Vector3f(spot.X + 0.5f, w.Feet, spot.Z - 1.5f);
        w.Player.State.Yaw = playerYaw;
        w.Server.PlaceBlock(id, spot.X, spot.Y, spot.Z, ItemKey.Compose("mud", 0, 0, form), upFace: upFace, yaw: yaw);
        int descriptor = w.Server.World.GetShape(spot);
        Assert.False(w.Server.World.GetBlock(spot).IsAir, $"form {form} was not placed at {spot}");
        w.Server.MineBlock(id, spot.X, spot.Y, spot.Z);
        Assert.True(w.Server.World.GetBlock(spot).IsAir);
        return descriptor;
    }

    [Fact]
    public void OnTheServer_EveryFormPlacedAgainstAWall_StandsUpright_WithItsBackToIt()
    {
        var (w, spots) = WallSpots(_content, "bitmap_auto_walls");
        using (w)
        {
            foreach (var f in Furniture)
            {
                for (int i = 0; i < SideFaces.Length; i++)
                {
                    int d = PlaceAndRead(w, spots[i], f.Index, playerYaw: 90f);
                    Assert.Equal(f.Index, ShapeCode.ShapeOf(d));
                    Assert.Equal(ShapeCode.UpPlusY, ShapeCode.UpFaceOf(d));
                    Assert.Equal(TowardTheWall(SideFaces[i]), ShapeCode.YawDirection(ShapeCode.OrientationOf(d)));
                }
            }
        }
    }

    [Fact]
    public void OnTheServer_AChairAgainstAWall_StillTipsOntoIt_AsBefore()
    {
        // Pinned before #4336's rule: with no up-face chosen the chair's base rests on the wall (up-face = the face
        // pointing away from it) and its yaw is the player's heading.
        var (w, spots) = WallSpots(_content, "bitmap_auto_chair");
        using (w)
        {
            for (int i = 0; i < SideFaces.Length; i++)
            {
                int d = PlaceAndRead(w, spots[i], (int)BlockShape.Chair, playerYaw: 90f);
                Assert.Equal(ShapeCode.Pack(BlockShape.Chair, 1, SideFaces[i]), d);
            }
        }
    }

    [Fact]
    public void OnTheServer_AFormOnTheFloor_FollowsTheHeading_EvenBesideAWall()
    {
        using var w = new NpcLifeWorld(_content, "bitmap_auto_floor");
        var spot = new Vector3i(NpcLifeWorld.Cx + 4, w.Feet, NpcLifeWorld.Cz + 4);
        w.Set(spot.X - 1, spot.Y, spot.Z, "stone"); // a wall beside it: the floor still wins, as for every form
        foreach (var f in Furniture)
        {
            w.Player.State.Inventory.Add(ItemKey.Compose("mud", 0, 0, f.Index), 4, 999);
            for (int heading = 0; heading < 4; heading++)
            {
                int d = PlaceAndRead(w, spot, f.Index, playerYaw: heading * 90f);
                Assert.Equal(ShapeCode.Pack(f.Index, heading, ShapeCode.UpPlusY), d);
            }
        }
    }

    [Fact]
    public void OnTheServer_AChosenOrientation_Wins()
    {
        var (w, spots) = WallSpots(_content, "bitmap_auto_manual");
        using (w)
        {
            foreach (var f in Furniture)
            {
                // The rotate key may still tip a form onto any face…
                Assert.Equal(ShapeCode.Pack(f.Index, 1, 2), PlaceAndRead(w, spots[0], f.Index, 0f, upFace: 2, yaw: 1));
                // …and a chosen turn without an up-face is kept, upright.
                Assert.Equal(ShapeCode.Pack(f.Index, 3, ShapeCode.UpPlusY), PlaceAndRead(w, spots[1], f.Index, 0f, yaw: 3));
            }
        }
    }
}

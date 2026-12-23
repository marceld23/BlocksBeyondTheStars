// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4260: the vehicle workshop. The arena is the stone pad of <see cref="NpcLifeWorld"/>: a workshop block at
/// (<see cref="Wx"/>, feet, <see cref="Wz"/>) with its front toward −Z, so its build box lies toward +Z, the player in
/// front of it. Everything runs through the server's own handler: the box read, every refusal (world and inventory
/// untouched), the blocks used up, the previous design's blocks handed back, the design on the deployed vehicle and in
/// the save.
/// </summary>
public sealed class VehicleWorkshopTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly Localizer En = Content.CreateLocalizer(GameLocale.English);

    private const int Wx = NpcLifeWorld.Cx + 6, Wz = NpcLifeWorld.Cz;
    private const int FrontNegZ = 5;

    private static NpcLifeWorld Arena(string name)
    {
        var w = new NpcLifeWorld(Content, name);
        w.Set(Wx, w.Feet, Wz, SvGameServer.VehicleWorkshopBlock, CubeFacing.Pack(FrontNegZ));
        w.Player.State.Position = new Vector3f(Wx + 0.5f, w.Feet, Wz - 1.5f);
        return w;
    }

    private static Vector3i Cell(NpcLifeWorld w, int x, int y, int z)
    {
        var (cx, cy, cz) = VehicleDesign.BoxCell(Wx, w.Feet, Wz, FrontNegZ, x, y, z);
        return new Vector3i(cx, cy, cz);
    }

    private static void Put(NpcLifeWorld w, int x, int y, int z, string key, int shape = 0)
    {
        var c = Cell(w, x, y, z);
        w.Set(c.X, c.Y, c.Z, key, shape);
    }

    /// <summary>A plain sled: the whole 3×5 floor of <paramref name="key"/> — fifteen blocks.</summary>
    private static void Floor(NpcLifeWorld w, string key = "iron_wall")
    {
        for (int x = 0; x < VehicleDesign.Width; x++)
        {
            for (int z = 0; z < VehicleDesign.Length; z++)
            {
                Put(w, x, 0, z, key);
            }
        }
    }

    private static string? Build(NpcLifeWorld w, PlayerSession who, string kind = VehicleDesign.SpeederKind, bool reset = false)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextVehicleWorkshopAt = 0; // the pace is a guard against double clicks, not what these tests are about
        w.Server.BuildVehicleDesignForTest(who, new BuildVehicleDesignIntent { X = Wx, Y = w.Feet, Z = Wz, Kind = kind, Reset = reset });
        return w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    private static string Design(NpcLifeWorld w, string kind = VehicleDesign.SpeederKind) => w.Server.VehicleDesignForTest(NpcLifeWorld.Owner, kind);

    private static bool IsAir(NpcLifeWorld w, int x, int y, int z) => w.Server.World.GetBlock(Cell(w, x, y, z)).IsAir;

    private static int BoxBlocks(NpcLifeWorld w)
    {
        int n = 0;
        for (int x = 0; x < VehicleDesign.Width; x++)
        {
            for (int y = 0; y < VehicleDesign.Height; y++)
            {
                for (int z = 0; z < VehicleDesign.Length; z++)
                {
                    n += IsAir(w, x, y, z) ? 0 : 1;
                }
            }
        }

        return n;
    }

    private static string Named(string key, string blockKey)
        => En.Get(key).Replace("{block}", En.Get(Content.GetBlock(blockKey)!.NameKey));

    // ---------------------------------------------------------------- building

    [Fact]
    public void ABuild_UsesTheBlocksUp_AndTheyBecomeThePlayersDesign()
    {
        using var w = Arena("vw_build");
        Floor(w);
        Put(w, 1, 1, 4, "glass");

        Assert.Null(Build(w, w.Player));

        Assert.Equal(0, BoxBlocks(w)); // the blocks left the world …
        Assert.True(VehicleDesign.TryDecode(Design(w), out var cells)); // … and are the design
        Assert.Equal(16, VehicleDesign.BlockCount(cells));
        Assert.Equal("iron_wall", cells[VehicleDesign.Index(0, 0, 0)].Key);
        Assert.Equal("glass", cells[VehicleDesign.Index(1, 1, 4)].Key);
        Assert.Equal(0, w.Player.State.Inventory.CountOf("iron_wall")); // a first build hands nothing back
        var list = w.Transport.Sent.Select(s => s.Msg).OfType<VehicleDesignList>().Last();
        Assert.Equal(new[] { VehicleDesign.SpeederKind }, list.Kinds);
        Assert.Equal(Design(w), list.Codes.Single());
    }

    [Fact]
    public void ADeployedVehicle_TakesTheDesignAtOnce_AndANewOneIsBornWithIt()
    {
        using var w = Arena("vw_deployed");
        w.Player.State.Inventory.Add("speeder", 2, 1);
        string first = w.Server.DeploySpeederForTest(NpcLifeWorld.Owner);
        Assert.NotEqual(string.Empty, first);
        Floor(w);

        Assert.Null(Build(w, w.Player));

        string code = Design(w);
        var sent = w.Transport.Sent.Select(s => s.Msg).OfType<SpeederList>().Last();
        Assert.Equal(code, sent.Speeders.Single(s => s.Id == first).Design);

        string second = w.Server.DeploySpeederForTest(NpcLifeWorld.Owner);
        Assert.NotEqual(string.Empty, second);
        Assert.All(w.Player.State.DeployedSpeeders, rec => Assert.Equal(code, rec.Design));
    }

    [Fact]
    public void ARebuild_HandsThePreviousDesignsBlocksBack()
    {
        using var w = Arena("vw_rebuild");
        Floor(w, "iron_wall");
        Assert.Null(Build(w, w.Player));

        Floor(w, "wood_planks");
        Assert.Null(Build(w, w.Player));

        Assert.Equal(15, w.Player.State.Inventory.CountOf("iron_wall"));
        Assert.True(VehicleDesign.TryDecode(Design(w), out var cells));
        Assert.All(cells.Where(c => !c.IsEmpty), c => Assert.Equal("wood_planks", c.Key));
    }

    [Fact]
    public void AReset_HandsTheBlocksBack_AndASecondResetHasNothingToDo()
    {
        using var w = Arena("vw_reset");
        Floor(w);
        Assert.Null(Build(w, w.Player));

        Assert.Null(Build(w, w.Player, reset: true));

        Assert.Equal(string.Empty, Design(w));
        Assert.Equal(15, w.Player.State.Inventory.CountOf("iron_wall"));
        Assert.Equal("@srv.vehicle_workshop.standard_speeder", Build(w, w.Player, reset: true));
        Assert.Equal(15, w.Player.State.Inventory.CountOf("iron_wall")); // nothing is handed out twice
    }

    [Fact]
    public void TheBoatsDesign_IsItsOwn()
    {
        using var w = Arena("vw_boat");
        Floor(w, "wood_planks");
        Assert.Null(Build(w, w.Player, VehicleDesign.BoatKind));

        Assert.NotEqual(string.Empty, Design(w, VehicleDesign.BoatKind));
        Assert.Equal(string.Empty, Design(w)); // the speeder keeps its standard design
        Assert.Equal("@srv.vehicle_workshop.standard_speeder", Build(w, w.Player, reset: true));
    }

    [Fact]
    public void ADyedBlock_KeepsItsDye_AndComesBackDyed()
    {
        using var w = Arena("vw_dye");
        Floor(w);
        var c = Cell(w, 0, 0, 0);
        const int Red = 0xCC2222;
        w.Server.World.SetBlock(c, w.Block("iron_wall"), Red, 0, 0, NpcLifeWorld.Owner);

        Assert.Null(Build(w, w.Player));
        Assert.True(VehicleDesign.TryDecode(Design(w), out var cells));
        Assert.Equal(Red, cells[VehicleDesign.Index(0, 0, 0)].Tint);

        Assert.Null(Build(w, w.Player, reset: true));
        Assert.Equal(1, w.Player.State.Inventory.CountOf(ItemKey.Compose("iron_wall", Red, 0)));
        Assert.Equal(14, w.Player.State.Inventory.CountOf("iron_wall"));
    }

    [Fact]
    public void TheDesign_SurvivesARestart()
    {
        using var w = Arena("vw_restart");
        Floor(w);
        Assert.Null(Build(w, w.Player));
        string code = Design(w);

        w.Restart();

        Assert.Equal(code, Design(w));
        Assert.Equal(0, BoxBlocks(w)); // the used-up blocks stay gone
    }

    [Fact]
    public void PlacedByHand_TheBoxLiesBehindTheBlock_AwayFromThePlayer()
    {
        using var w = new NpcLifeWorld(Content, "vw_placed");
        w.Player.State.Position = new Vector3f(Wx + 0.5f, w.Feet, Wz - 1.5f);
        w.Player.State.Yaw = 0f; // looking +Z: the front turns back to the player (−Z), the box lies ahead (+Z)
        w.Player.State.Inventory.Add(SvGameServer.VehicleWorkshopBlock, 1, 16);
        w.Server.PlaceBlock(NpcLifeWorld.Owner, Wx, w.Feet, Wz, SvGameServer.VehicleWorkshopBlock);
        Assert.Equal(FrontNegZ, CubeFacing.FrontOf(w.Server.World.GetShape(new Vector3i(Wx, w.Feet, Wz))));

        Floor(w); // Cell() assumes exactly this front
        Assert.Null(Build(w, w.Player));
        Assert.Equal(0, BoxBlocks(w));
    }

    // ---------------------------------------------------------------- refusals: world and inventory untouched

    [Fact]
    public void ABlockOnTheSeat_StopsTheBuild()
    {
        using var w = Arena("vw_seat");
        Floor(w);
        Put(w, 1, 1, 2, "iron_wall");

        Assert.Equal("@srv.vehicle_workshop.seat", Build(w, w.Player));
        Assert.Equal(16, BoxBlocks(w));
        Assert.Equal(string.Empty, Design(w));
    }

    [Fact]
    public void NoFloorUnderTheSeat_StopsTheBuild()
    {
        using var w = Arena("vw_floor");
        Floor(w);
        var seatFloor = Cell(w, 1, 0, 2);
        w.Server.World.SetBlock(seatFloor, BlocksBeyondTheStars.Shared.Primitives.BlockId.Air, 0, 0, 0, NpcLifeWorld.Owner);

        Assert.Equal("@srv.vehicle_workshop.floor", Build(w, w.Player));
        Assert.Equal(14, BoxBlocks(w));
    }

    [Fact]
    public void TooFewBlocks_StopTheBuild()
    {
        using var w = Arena("vw_few");
        Put(w, 1, 0, 2, "iron_wall");
        Put(w, 1, 0, 1, "iron_wall");

        Assert.Equal(En.Get("srv.vehicle_workshop.too_few").Replace("{count}", "6"), Build(w, w.Player));
        Assert.Equal(2, BoxBlocks(w));
    }

    [Fact]
    public void NaturalGround_IsNeverUsedUp()
    {
        using var w = Arena("vw_natural");
        Floor(w);
        var c = Cell(w, 0, 1, 0);
        w.Server.World.SetBlock(c, w.Block("stone")); // no owner: the world's own block

        Assert.Equal(Named("srv.vehicle_workshop.natural", "stone"), Build(w, w.Player));
        Assert.Equal(16, BoxBlocks(w));
        Assert.Equal(string.Empty, Design(w));
    }

    [Theory]
    [InlineData("workbench")]
    [InlineData("lantern")]
    [InlineData("floor_lamp")] // #4339
    [InlineData("stove")]      // #4340: furniture with a front
    [InlineData("holo_computer_lava")] // #4583
    [InlineData("light_switch")]       // #4587
    [InlineData("ring_lamp")]          // #4586
    [InlineData("wood_crate")]
    [InlineData("crystal_conduit")]
    public void AMachineALampOrACrate_IsNoVehicleMaterial(string key)
    {
        using var w = Arena("vw_not_" + key);
        Floor(w);
        Put(w, 0, 1, 0, key);

        Assert.Equal(Named("srv.vehicle_workshop.not_allowed", key), Build(w, w.Player));
        Assert.Equal(16, BoxBlocks(w));
    }

    [Fact]
    public void AShapedBlock_IsRefused()
    {
        using var w = Arena("vw_shaped");
        Floor(w);
        Put(w, 0, 1, 0, "stone", ShapeCode.Pack((int)BlockShape.Slab, 0, 0));

        Assert.Equal(Named("srv.vehicle_workshop.shaped", "stone"), Build(w, w.Player));
        Assert.Equal(16, BoxBlocks(w));
    }

    [Fact]
    public void AnotherPlayersBase_IsProtected()
    {
        using var w = Arena("vw_protected");
        w.FoundBase();
        Floor(w);
        var guest = w.Server.AddLocalPlayer("Guest");
        guest.State.AboardShip = false;
        guest.State.Position = w.Player.State.Position;

        Assert.Equal("@srv.vehicle_workshop.protected", Build(w, guest));
        Assert.Equal(15, BoxBlocks(w));
        Assert.Equal(string.Empty, w.Server.VehicleDesignForTest("Guest", VehicleDesign.SpeederKind));
    }

    [Fact]
    public void FarFromTheWorkshop_OrAtAnotherBlock_NothingHappens()
    {
        using var w = Arena("vw_away");
        Floor(w);
        w.Player.State.Position = new Vector3f(Wx + 30.5f, w.Feet, Wz);
        Assert.Equal("@srv.vehicle_workshop.away", Build(w, w.Player));

        w.Player.State.Position = new Vector3f(Wx + 0.5f, w.Feet, Wz - 1.5f);
        int before = w.Transport.Sent.Count;
        w.Player.Throttles.NextVehicleWorkshopAt = 0;
        w.Server.BuildVehicleDesignForTest(w.Player, new BuildVehicleDesignIntent { X = Wx + 1, Y = w.Feet - 1, Z = Wz, Kind = VehicleDesign.SpeederKind });
        Assert.Equal("@srv.vehicle_workshop.away", w.Transport.Sent.Skip(before).Select(s => s.Msg).OfType<ActionRejected>().Last().Reason);
        Assert.Equal(15, BoxBlocks(w));
    }

    [Fact]
    public void AFullBackpack_SpillsTheReturnedBlocksOntoTheGround()
    {
        using var w = Arena("vw_full");
        Floor(w);
        Assert.Null(Build(w, w.Player));
        var inv = w.Player.State.Inventory;
        for (int i = 0; i < inv.SlotCount; i++)
        {
            inv.SetSlot(i, inv.Slots[i] ?? new ItemStack("stone", 1024));
        }

        int drops = w.Server.DropPackets.Count;
        Assert.Null(Build(w, w.Player, reset: true));

        Assert.Equal(string.Empty, Design(w));
        Assert.Equal(0, inv.CountOf("iron_wall"));
        Assert.True(w.Server.DropPackets.Count > drops); // what did not fit lies at the workshop
        Assert.Equal(15, w.Server.DropPackets.SelectMany(d => d.Items).Where(s => !s.IsEmpty && s.Item == "iron_wall").Sum(s => s.Count));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4340 + #4343: the kitchen, the bath and the wardrobe. Six furniture blocks — stove, fridge, wardrobe, toilet, sink and
/// bathtub — built at the workshop; the stove is a cooking place (the campfire station without the fire), the others are
/// furniture. Aboard the own ship a stove anywhere in the hull the player stands in cooks — the own ship parked or in
/// space, and a friend's ship the player visits — read from the hull's cells, so taking the stove out takes the station.
/// </summary>
public sealed class KitchenBathTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_kitchenbath_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    private SvGameServer NewServer(string name, RecordingTransport transport, out SqliteWorldRepository repo, bool starterShip, bool visits = false)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = visits ? 9 : 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = starterShip,
            PlaceSettlements = false,
        };
        if (visits)
        {
            // The docking-visit setup of ShipVisitTests: no wrecks, a small view, no creatures.
            config.PlaceWrecks = false;
            config.ViewDistanceChunks = 1;
            config.Rules.CreatureAbundance = AlienActivity.Off;
            config.Rules.ShipDocking = DockingMode.Free;
        }

        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    private BlockId Block(string key) => _content.GetBlock(key)!.NumericId;

    private static void EmptyPack(PlayerSession p)
    {
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }
    }

    private static void Give(PlayerSession p, string item, int count = 1)
        => Assert.Equal(0, p.State.Inventory.Add(item, count, 1024));

    /// <summary>One craft order, and the refusal that came back — null when it was crafted.</summary>
    private static string? Craft(SvGameServer server, RecordingTransport t, PlayerSession who, string recipe)
    {
        int before = t.Sent.Count;
        server.Craft(who.State.PlayerId, recipe);
        var result = t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<CraftResult>().Last();
        return result.Success ? null : result.Reason;
    }

    /// <summary>One edit of a ship's structure (build, or mine with <paramref name="mine"/>); the refusal, or null.</summary>
    private static string? Edit(SvGameServer server, RecordingTransport t, PlayerSession who, string owner, Vector3i cell, string? item, bool mine = false)
    {
        int before = t.Sent.Count;
        server.HandleStructureEditForTest(who.State.PlayerId,
            new StructureEditIntent { StructureId = "ship:" + owner, X = cell.X, Y = cell.Y, Z = cell.Z, ItemKey = item ?? string.Empty, Mine = mine });
        return t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    /// <summary>A starter ship's pilot just inside the rear hatch — parked on the planet, or in the walkable interior out in
    /// space — and a free cabin cell beside them.</summary>
    private static (PlayerSession Pilot, Vector3i Cell) InTheCabin(SvGameServer server, bool inSpace, string name = "Pilot")
    {
        var pilot = server.AddLocalPlayer(name);
        EmptyPack(pilot);
        if (inSpace)
        {
            server.EnterSpace(name);
            server.EnterShipInterior(name);
            Assert.True(server.InShipInterior(name));
        }

        var hatch = server.BuildShipStructureForTest(name).DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest(name);
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 1.5f);
        Assert.True(pilot.State.AboardShip);
        pilot.State.InstantBuild = true;
        return (pilot, new Vector3i(hatch.X, hatch.Y, hatch.Z + 2));
    }

    // ---------------- The six blocks ----------------

    /// <summary>Each block is a workshop-made, hand-mined, solid furniture block that drops itself, has a front, is
    /// decoration in the build menu, and no NPC takes it for a floor.</summary>
    [Theory]
    [InlineData("stove")]
    [InlineData("fridge")]
    [InlineData("wardrobe")]
    [InlineData("toilet")]
    [InlineData("sink")]
    [InlineData("bathtub")]
    public void EveryKitchenAndBathBlock_IsWorkshopFurniture_ThatDropsItself(string key)
    {
        var block = _content.GetBlock(key);
        Assert.NotNull(block);
        Assert.True(block!.Solid);
        Assert.Equal("toward", block.Facing);
        Assert.Equal(key, Assert.Single(block.Drops).Item);
        Assert.Equal(key, _content.GetItem(key)!.PlacesBlock);
        Assert.True(KitchenBath.IsKey(key));

        var recipe = Assert.Single(_content.Recipes.Values, r => r.Outputs.Any(o => o.Item == key));
        Assert.Equal(CraftingStation.Workshop, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));

        Assert.Equal(NpcFooting.NoFloor, NpcFootings.Of(key, 0));
        Assert.Equal(CrystalDeviceKind.None, CrystalNetRules.KindOf(block));
    }

    /// <summary>The stove cooks without being a fire: no glow, no light, nothing that catches fire.</summary>
    [Fact]
    public void TheStove_HasNoFireRole()
    {
        var stove = _content.GetBlock(KitchenBath.Stove)!;
        Assert.True((stove.Emission ?? 0f) == 0f);
        Assert.True((stove.LightRadius ?? 0) == 0);
        Assert.False(stove.Flammable);
        Assert.Equal(KitchenBath.Stove, KitchenBath.SecondStationBlock(CraftingStation.Campfire));
        Assert.Null(KitchenBath.SecondStationBlock(CraftingStation.Workshop));
    }

    // ---------------- The stove on the ground ----------------

    /// <summary>On a world a stove in reach is the cooking place: the meat is cooked, the station list a client gets names
    /// the campfire station, and "find station" points at the stove.</summary>
    [Fact]
    public void OnTheGround_AStoveInReach_Cooks()
    {
        var t = new RecordingTransport();
        var server = NewServer("kitchen_ground", t, out var repo, starterShip: false);
        using (repo)
        {
            var p = server.AddLocalPlayer("Cook");
            EmptyPack(p);
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(0, 120, 0);
            Give(p, "creature_meat");
            Assert.Equal("@need_station:campfire", Craft(server, t, p, "cooked_meat"));
            Assert.DoesNotContain("campfire", server.StationsInReachForTest("Cook").Available);

            server.World.SetBlock(new Vector3i(1, 120, 0), Block(KitchenBath.Stove));

            Assert.Contains("campfire", server.StationsInReachForTest("Cook").Available);
            Assert.Null(Craft(server, t, p, "cooked_meat"));
            Assert.Equal(1, p.State.Inventory.CountOf("cooked_meat"));
            var found = server.LocateStationForTest("Cook", "campfire");
            Assert.True(found.Found);
            Assert.Equal(KitchenBath.Stove, found.BlockKey);
            Assert.Equal((1, 120, 0), (found.X, found.Y, found.Z));
        }
    }

    // ---------------- The stove aboard ----------------

    /// <summary>Aboard the own ship — parked, or in the walkable interior out in space — the meat is refused with the line
    /// that names the stove until a stove is built into the hull; then it cooks, and the station list aboard names the
    /// campfire station. Taking the stove out again takes the station with it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Aboard_AStoveInTheHull_Cooks_AndTakingItOutTakesTheStation(bool inSpace)
    {
        var t = new RecordingTransport();
        var server = NewServer("kitchen_aboard_" + inSpace, t, out var repo, starterShip: true);
        using (repo)
        {
            var (pilot, cell) = InTheCabin(server, inSpace);
            Give(pilot, "creature_meat", 2);

            Assert.Equal("@srv.craft.need_block_aboard:Stove", Craft(server, t, pilot, "cooked_meat"));
            Assert.DoesNotContain("campfire", server.StationsInReachForTest("Pilot").Available);

            Assert.Null(Edit(server, t, pilot, "Pilot", cell, KitchenBath.Stove));
            Assert.Equal(Block(KitchenBath.Stove), server.BuildShipStructureForTest("Pilot").Get(cell));

            Assert.Contains("campfire", server.StationsInReachForTest("Pilot").Available);
            Assert.Null(Craft(server, t, pilot, "cooked_meat"));
            Assert.Equal(1, pilot.State.Inventory.CountOf("cooked_meat"));

            Assert.Null(Edit(server, t, pilot, "Pilot", cell, null, mine: true));
            Assert.True(server.BuildShipStructureForTest("Pilot").Get(cell).IsAir);
            Assert.Equal(1, pilot.State.Inventory.CountOf(KitchenBath.Stove)); // it comes back to the hands

            Assert.DoesNotContain("campfire", server.StationsInReachForTest("Pilot").Available);
            Assert.Equal("@srv.craft.need_block_aboard:Stove", Craft(server, t, pilot, "cooked_meat"));
            Assert.Equal(1, pilot.State.Inventory.CountOf("creature_meat"));
        }
    }

    /// <summary>A campfire built into the cabin is no cooking place aboard (it is a world-only fire, #2219) — only the stove
    /// is; the refusal keeps naming the stove.</summary>
    [Fact]
    public void Aboard_ACampfireInTheHull_DoesNotCook()
    {
        var t = new RecordingTransport();
        var server = NewServer("kitchen_aboard_campfire", t, out var repo, starterShip: true);
        using (repo)
        {
            var (pilot, cell) = InTheCabin(server, inSpace: false);
            Give(pilot, "creature_meat");
            Assert.Null(Edit(server, t, pilot, "Pilot", cell, "campfire"));

            Assert.Equal("@srv.craft.need_block_aboard:Stove", Craft(server, t, pilot, "cooked_meat"));
        }
    }

    /// <summary>A docked guest walks over into the host's ship: refused there while the host's hull has no stove, and
    /// cooks once the host has built one — the hull the guest stands in is the host's.</summary>
    [Fact]
    public void AVisitor_CooksAtTheStoveInTheHostsShip()
    {
        var t = new RecordingTransport();
        var server = NewServer("kitchen_visit", t, out var repo, starterShip: false, visits: true);
        using (repo)
        {
            var host = server.AddLocalPlayer("Host");
            var guest = server.AddLocalPlayer("Guest");
            foreach (var s in server.Sessions.Values)
            {
                s.Ships[s.ActiveShipId].Modules.Add("docking_module");
            }

            server.EnterSpace("Host");
            server.EnterSpace("Guest");
            server.ShipMove("Host", 0f, 0f, 0f, 0f);
            server.ShipMove("Guest", 12f, 0f, 0f, 45f);
            server.RequestDock("Guest", "Host");
            Assert.True(server.AreDocked("Guest", "Host"));
            server.EnterShipInterior("Host");
            Assert.True(server.InShipInterior("Host"));

            server.VisitShip("Guest", "Host");
            Assert.Equal("Host", server.VisitedHostOf("Guest"));
            server.Tick(0.2);
            Assert.True(guest.State.AboardShip);
            EmptyPack(guest);
            Give(guest, "creature_meat");
            Assert.Equal("@srv.craft.need_block_aboard:Stove", Craft(server, t, guest, "cooked_meat"));

            // The host builds a stove into the own hull, standing just inside the hatch.
            var hatch = server.BuildShipStructureForTest("Host").DoorCells.Single(c => c.Z == 0);
            var (origin, _) = server.LandedShipBoundsForTest("Host");
            host.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 1.5f);
            host.State.InstantBuild = true;
            var cell = new Vector3i(hatch.X, hatch.Y, hatch.Z + 2);
            Assert.Null(Edit(server, t, host, "Host", cell, KitchenBath.Stove));

            Assert.Contains("campfire", server.StationsInReachForTest("Guest").Available);
            Assert.Null(Craft(server, t, guest, "cooked_meat"));
            Assert.Equal(1, guest.State.Inventory.CountOf("cooked_meat"));
        }
    }

    /// <summary>The structure's "holds a block" answer follows every cell write (it is cached on the revision).</summary>
    [Fact]
    public void TheHullsHoldsAnswer_FollowsEveryCellWrite()
    {
        var s = new SpaceStructure();
        var stove = Block(KitchenBath.Stove);
        Assert.False(s.Holds(stove));

        s.Set(new Vector3i(1, 1, 1), stove);
        Assert.True(s.Holds(stove));
        Assert.False(s.Holds(Block("fridge")));
        Assert.True(s.Holds(stove)); // asking for another block in between does not lose the first answer

        s.Set(new Vector3i(1, 1, 1), BlockId.Air);
        Assert.False(s.Holds(stove));
    }
}

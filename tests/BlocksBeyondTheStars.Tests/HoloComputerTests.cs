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
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Microsoft.Data.Sqlite;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4583: the holo computer — four displays that follow each other on the use key, seen by everybody, kept by the
/// world and by a ship, and one item for all of them.</summary>
public sealed class HoloComputerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_holo_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose() => DeviceTestWorlds.Delete(_root);

    private SvGameServer NewServer(string world, RecordingTransport t, out SqliteWorldRepository repo, bool starterShip = false)
        => DeviceTestWorlds.Start(_root, world, _content, t, out repo, starterShip);

    private string KeyAt(SvGameServer server, Vector3i at) => _content.BlockById(server.World.GetBlock(at))?.Key ?? "air";

    // ------------------------------------------------------------------------------------------------ the content

    [Fact]
    public void TheDisplays_FollowEachOther_AndComeRound()
    {
        Assert.Equal(new[] { "holo_computer", "holo_computer_lava", "holo_computer_paint", "holo_computer_gpt" }, HoloComputer.Keys);
        string? key = HoloComputer.ItemKey;
        foreach (string next in HoloComputer.Keys.Skip(1).Append(HoloComputer.ItemKey))
        {
            key = HoloComputer.NextKey(key);
            Assert.Equal(next, key);
        }

        Assert.Null(HoloComputer.NextKey("stone"));
        Assert.Null(HoloComputer.NextKey(null));
        Assert.False(HoloComputer.IsKey("gaming_pc"));
    }

    [Fact]
    public void EveryDisplay_IsTheSameBlock_AndGivesTheOneItemBack()
    {
        var first = _content.GetBlock(HoloComputer.ItemKey)!;
        foreach (string key in HoloComputer.Keys)
        {
            var def = _content.GetBlock(key)!;
            Assert.Equal((first.Hardness, first.Solid, first.Facing, first.Emission), (def.Hardness, def.Solid, def.Facing, def.Emission));
            Assert.Equal(CubeFacing.Toward, def.Facing);
            Assert.True(def.Usable, key);
            Assert.True(def.Mineable, key);
            Assert.Equal(new[] { HoloComputer.ItemKey }, def.Drops.Select(d => d.Item).ToArray());
            Assert.Equal(key == HoloComputer.ItemKey, _content.GetItem(key) is not null);
            Assert.Equal(CrystalDeviceKind.None, CrystalNetRules.KindOf(def)); // no Crystal Net device
            Assert.Equal(0, BlockLight.NaturalColorOf(def));                    // its screen shines, it lights no room
        }

        var recipe = _content.Recipes[HoloComputer.ItemKey];
        Assert.Equal(CraftingStation.Workshop, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));
    }

    [Theory]
    [InlineData(GameLocale.English, "The Floor Is Lava")]
    [InlineData(GameLocale.German, "Der Boden ist Lava")]
    public void EveryDisplay_HasAName_ForThePrompt(GameLocale language, string lava)
    {
        var loc = _content.CreateLocalizer(language);
        Assert.Equal(4, HoloComputer.Keys.Select(HoloComputer.DisplayNameKey).Distinct().Count());
        Assert.All(HoloComputer.Keys, k => Assert.True(loc.Has(HoloComputer.DisplayNameKey(k)), k));
        Assert.Equal("Blocks Beyond the Stars", loc.Get(HoloComputer.DisplayNameKey("holo_computer")));
        Assert.Equal(lava, loc.Get(HoloComputer.DisplayNameKey("holo_computer_lava")));
        Assert.Equal("Space GPT", loc.Get(HoloComputer.DisplayNameKey("holo_computer_gpt")));
        Assert.Contains("{0}", loc.Get("ui.holo_computer.next"));
    }

    // ------------------------------------------------------------------------------------------------ in the world

    [Fact]
    public void TheUseKey_ShowsTheNextDisplay_KeepsTheFront_AndSurvivesARestart()
    {
        var at = new Vector3i(2, 200, 0);
        int shape;
        var server = NewServer("holo_world", new RecordingTransport(), out var repo);
        using (repo)
        {
            var p = DeviceTestWorlds.Builder(server, "Builder", HoloComputer.ItemKey);
            p.State.Yaw = 90f;
            server.PlaceBlock("Builder", at.X, at.Y, at.Z, HoloComputer.ItemKey);
            shape = server.World.GetShape(at);
            Assert.Equal(CubeFacing.FrontForPlacement(CubeFacing.Toward, -1, 90f), CubeFacing.FrontOf(shape));

            foreach (string next in HoloComputer.Keys.Skip(1).Append(HoloComputer.ItemKey).Append("holo_computer_lava"))
            {
                server.HandleUseBlock(p, new UseBlockIntent { X = at.X, Y = at.Y, Z = at.Z });
                Assert.Equal(next, KeyAt(server, at));
                Assert.Equal(shape, server.World.GetShape(at));
            }

            DeviceTestWorlds.Stop(server, repo);
        }

        server = NewServer("holo_world", new RecordingTransport(), out repo);
        using (repo)
        {
            var p = DeviceTestWorlds.Builder(server, "Builder");
            Assert.Equal("holo_computer_lava", KeyAt(server, at));
            Assert.Equal(shape, server.World.GetShape(at));

            server.MineBlock("Builder", at.X, at.Y, at.Z);
            Assert.Equal("air", KeyAt(server, at));
            Assert.Equal(1, p.State.Inventory.CountOf(HoloComputer.ItemKey));
        }
    }

    [Fact]
    public void AnybodyInReach_MaySwitchIt_ButNotFromAfar_AndAWatcherNever()
    {
        var at = new Vector3i(2, 200, 0);
        var server = NewServer("holo_reach", new RecordingTransport(), out var repo);
        using (repo)
        {
            var builder = DeviceTestWorlds.Builder(server, "Builder", HoloComputer.ItemKey);
            server.PlaceBlock("Builder", at.X, at.Y, at.Z, HoloComputer.ItemKey);
            server.PlaceBaseForTest(builder, new Vector3i(at.X, at.Y, at.Z + 3));
            var guest = DeviceTestWorlds.Builder(server, "Guest");
            Assert.True(server.BaseProtectedForTest(at, "Guest"));
            var use = new UseBlockIntent { X = at.X, Y = at.Y, Z = at.Z };

            guest.State.Position = new Vector3f(20, 200, 0);
            server.HandleUseBlock(guest, use);
            Assert.Equal("holo_computer", KeyAt(server, at));

            guest.State.Position = new Vector3f(0, 200, 0);
            guest.Spectating = true;
            server.HandleUseBlock(guest, use);
            Assert.Equal("holo_computer", KeyAt(server, at));

            guest.Spectating = false;
            server.HandleUseBlock(guest, use); // like a door: a guest may press it in somebody's base …
            Assert.Equal("holo_computer_lava", KeyAt(server, at));
            server.MineBlock("Guest", at.X, at.Y, at.Z); // … and not take it away
            Assert.Equal("holo_computer_lava", KeyAt(server, at));
        }
    }

    // ------------------------------------------------------------------------------------------------ aboard

    [Fact]
    public void AboardTheOwnShip_ItSwitches_ForEverybody_AndSurvivesARestart()
    {
        Vector3i cell;
        HullCellLook look;
        var t = new RecordingTransport();
        var server = NewServer("holo_ship", t, out var repo, starterShip: true);
        using (repo)
        {
            (var pilot, cell) = DeviceTestWorlds.InTheCabin(server);
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, cell, HoloComputer.ItemKey));
            look = HullCellLook.Of(server.BuildShipStructureForTest("Pilot"), cell);

            var use = new UseBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z, Frame = "ship:Pilot" };
            server.HandleUseBlock(pilot, use);
            server.HandleUseBlock(pilot, use);
            Assert.Equal("holo_computer_paint", server.ParkedShipBlockKeyForTest("Pilot", cell));
            Assert.Equal(look, HullCellLook.Of(server.PlacedHullForTest("Pilot", construction: false)!, cell));
            var seen = t.Sent.Select(s => s.Msg).OfType<StructureBlockChanged>().Last(m => m.StructureId == "ship:Pilot" && m.X == cell.X && m.Y == cell.Y && m.Z == cell.Z);
            Assert.Equal(_content.GetBlock("holo_computer_paint")!.NumericId.Value, seen.Block);

            server.HandleUseBlock(pilot, new UseBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z, Frame = "ship:Nobody" });
            Assert.Equal("holo_computer_paint", server.ParkedShipBlockKeyForTest("Pilot", cell));
            DeviceTestWorlds.Stop(server, repo);
        }

        t = new RecordingTransport();
        server = NewServer("holo_ship", t, out repo, starterShip: true);
        using (repo)
        {
            var (pilot, _) = DeviceTestWorlds.InTheCabin(server);
            Assert.Equal("holo_computer_paint", server.ParkedShipBlockKeyForTest("Pilot", cell));
            Assert.Equal(look, HullCellLook.Of(server.PlacedHullForTest("Pilot", construction: false)!, cell));
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, cell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(HoloComputer.ItemKey));
        }
    }
}

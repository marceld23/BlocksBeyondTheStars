// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4587: the light switch in the own ship — an authored hull and a self-built one, through a restart — and who may
/// connect lamps there.</summary>
public sealed class LightSwitchShipTests : IDisposable
{
    private const string Ship = "ship:Pilot";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shipswitch_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose() => DeviceTestWorlds.Delete(_root);

    private static void Send(SvGameServer server, PlayerSession who, Vector3i cell, int action, Vector3i lamp = default)
    {
        server.TickForTest(LightSwitchRules.FlipSeconds + 0.05);
        server.HandleLightSwitch(who, new LightSwitchIntent
        {
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            Action = action,
            LampX = lamp.X,
            LampY = lamp.Y,
            LampZ = lamp.Z,
            Frame = Ship,
        });
    }

    [Fact]
    public void InTheStarterShip_ItSwitchesTheCabinLamp_AndTheLinkSurvivesARestart()
    {
        Vector3i sw, lamp;
        var t = new RecordingTransport();
        var server = DeviceTestWorlds.Start(_root, "ship_authored", _content, t, out var repo, starterShip: true);
        using (repo)
        {
            (var pilot, sw) = DeviceTestWorlds.InTheCabin(server);
            lamp = new Vector3i(sw.X, sw.Y + 1, sw.Z);
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, sw, "light_switch"));
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, lamp, "ring_lamp"));

            Send(server, pilot, sw, LightSwitchIntent.ActionFlip); // no lamps yet: the list, the ship as its frame
            var list = t.To<LightSwitchLamps>(pilot).Last();
            Assert.Equal(Ship, list.Frame);
            Assert.Contains(list.Lamps, l => l.Block == "ring_lamp" && (l.X, l.Y, l.Z) == (lamp.X, lamp.Y, lamp.Z));

            Send(server, pilot, sw, LightSwitchIntent.ActionPick, lamp);
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(sw, "Pilot"));
            Send(server, pilot, sw, LightSwitchIntent.ActionFlip);
            Assert.Equal("ring_lamp_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            DeviceTestWorlds.Stop(server, repo);
        }

        t = new RecordingTransport();
        server = DeviceTestWorlds.Start(_root, "ship_authored", _content, t, out repo, starterShip: true);
        using (repo)
        {
            var (pilot, _) = DeviceTestWorlds.InTheCabin(server);
            Assert.Equal("ring_lamp_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            Send(server, pilot, sw, LightSwitchIntent.ActionFlip);
            Assert.Equal("ring_lamp", server.ParkedShipBlockKeyForTest("Pilot", lamp));

            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, lamp, null, mine: true));
            Assert.Empty(server.LightSwitchLampsForTest(sw, "Pilot"));
        }
    }

    [Fact]
    public void AGuestAboard_MayPress_ButOnlyTheOwnerConnects()
    {
        var t = new RecordingTransport();
        var server = DeviceTestWorlds.Start(_root, "ship_guest", _content, t, out var repo, starterShip: true);
        using (repo)
        {
            var (pilot, sw) = DeviceTestWorlds.InTheCabin(server);
            var lamp = new Vector3i(sw.X, sw.Y + 1, sw.Z);
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, sw, "light_switch"));
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, lamp, "lantern"));
            Send(server, pilot, sw, LightSwitchIntent.ActionPick, lamp);
            var guest = server.AddLocalPlayer("Guest");
            guest.State.Position = pilot.State.Position;

            Send(server, guest, sw, LightSwitchIntent.ActionDrop, lamp);
            Assert.Equal("@srv.light_switch.ship_owner", t.To<ActionRejected>(guest).Last().Reason);
            Send(server, guest, sw, LightSwitchIntent.ActionFlip);
            Assert.Equal("lantern_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(sw, "Pilot"));
        }
    }

    /// <summary>A self-built ship keeps its design in its own cells: a switched lamp is written there, comes back dark after a
    /// restart, and a mined one stays gone.</summary>
    [Fact]
    public void InASelfBuiltShip_TheSwitchedLampIsPartOfTheDesign()
    {
        var sw = new Vector3i(3, 1, 3); // a free corner of the cabin
        var lamp = new Vector3i(3, 2, 3);
        var t = new RecordingTransport();
        var server = DeviceTestWorlds.Start(_root, "ship_selfbuilt", _content, t, out var repo, flatTerrain: true);
        using (repo)
        {
            server.AddLocalPlayer("Host");
            var pilot = server.AddLocalPlayer("Pilot");
            DeviceTestWorlds.EmptyPack(pilot);
            var core = CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);
            pilot.State.InstantBuild = true;
            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f);
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, sw, "light_switch", structure: "shipyard:"));
            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, lamp, "lantern", structure: "shipyard:"));
            server.CommissionShipForTest("Pilot");
            Assert.True(pilot.Ships.Values.Single(s => s.IsCustom).Commissioned);

            Send(server, pilot, sw, LightSwitchIntent.ActionPick, lamp);
            Send(server, pilot, sw, LightSwitchIntent.ActionFlip);
            Assert.Equal("lantern_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            var design = SvGameServer.ParseCustomCells(pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells);
            Assert.Equal(_content.GetBlock("lantern_off")!.NumericId, design[lamp]);
            DeviceTestWorlds.Stop(server, repo);
        }

        t = new RecordingTransport();
        server = DeviceTestWorlds.Start(_root, "ship_selfbuilt", _content, t, out repo, starterShip: true, flatTerrain: true);
        using (repo)
        {
            server.AddLocalPlayer("Host");
            var pilot = server.AddLocalPlayer("Pilot");
            DeviceTestWorlds.EmptyPack(pilot);
            pilot.State.InstantBuild = true;
            var (origin, _) = server.LandedShipBoundsForTest("Pilot");
            pilot.State.Position = new Vector3f(origin.X + 2.5f, origin.Y + 1f, origin.Z + 2.5f);
            Assert.Equal("lantern_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(sw, "Pilot"));
            Send(server, pilot, sw, LightSwitchIntent.ActionFlip);
            Assert.Equal("lantern", server.ParkedShipBlockKeyForTest("Pilot", lamp));

            Assert.Null(DeviceTestWorlds.Edit(server, t, pilot, lamp, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf("lantern"));
            Assert.Empty(server.LightSwitchLampsForTest(sw, "Pilot"));
            Assert.True(server.BuildShipStructureForTest("Pilot").Get(lamp).IsAir); // the hull built again keeps the cell empty
        }
    }
}

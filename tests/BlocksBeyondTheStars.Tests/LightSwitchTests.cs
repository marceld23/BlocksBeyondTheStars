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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4587: the light switch in the world — which lamps it takes, what a press does, who may connect, and that lamps that are
/// gone, far away in an unloaded chunk, on a second switch or on a Crystal Net are handled as the rules say. Aboard a ship:
/// <see cref="LightSwitchShipTests"/>.
/// </summary>
public sealed class LightSwitchTests : IDisposable
{
    private const int Blue = 0x3366CC;
    private static readonly Vector3i Switch = new(2, 200, 0);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_lightswitch_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly RecordingTransport _t = new();

    public void Dispose()
    {
        _t.Dispose();
        DeviceTestWorlds.Delete(_root);
    }

    private SvGameServer NewServer(string world, out SqliteWorldRepository repo)
        => DeviceTestWorlds.Start(_root, world, _content, _t, out repo);

    private string KeyAt(SvGameServer server, Vector3i at) => _content.BlockById(server.World.GetBlock(at))?.Key ?? "air";

    private void Stamp(SvGameServer server, Vector3i at, string key, int tint = 0)
        => server.World.SetBlock(at, _content.GetBlock(key)!.NumericId, tint);

    private static void Send(SvGameServer server, PlayerSession who, int action, Vector3i lamp = default, Vector3i? at = null)
    {
        var cell = at ?? Switch;
        server.HandleLightSwitch(who, new LightSwitchIntent
        {
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            Action = action,
            LampX = lamp.X,
            LampY = lamp.Y,
            LampZ = lamp.Z,
        });
    }

    /// <summary>A press; the switch answers one press per quarter second, so the clock moves on first.</summary>
    private static void Flip(SvGameServer server, PlayerSession who, Vector3i? at = null)
    {
        server.TickForTest(LightSwitchRules.FlipSeconds + 0.05);
        Send(server, who, LightSwitchIntent.ActionFlip, at: at);
    }

    private static void Pick(SvGameServer server, PlayerSession who, Vector3i lamp, Vector3i? at = null)
        => Send(server, who, LightSwitchIntent.ActionPick, lamp, at);

    private static void Drop(SvGameServer server, PlayerSession who, Vector3i lamp) => Send(server, who, LightSwitchIntent.ActionDrop, lamp);

    private string? LastRefusal(PlayerSession who) => _t.To<ActionRejected>(who).LastOrDefault()?.Reason;

    private LightSwitchLamps LastList(PlayerSession who) => _t.To<LightSwitchLamps>(who).Last();

    /// <summary>A builder in the air beside a switch that hangs on a stone.</summary>
    private PlayerSession WithSwitch(SvGameServer server, params string[] items)
    {
        var p = DeviceTestWorlds.Builder(server, "Builder", items.Append("light_switch").ToArray());
        Stamp(server, new Vector3i(Switch.X, Switch.Y, Switch.Z - 1), "stone");
        server.PlaceBlock("Builder", Switch.X, Switch.Y, Switch.Z, "light_switch", upFace: 4);
        Assert.Equal("light_switch", KeyAt(server, Switch));
        return p;
    }

    // ------------------------------------------------------------------------------------------------ the rules

    [Fact]
    public void TheSwitch_HangsOnAWall_IsWalkedThrough_AndNeedsNoBlueprint()
    {
        var def = _content.GetBlock(LightSwitchRules.BlockKey)!;
        Assert.Equal(CubeFacing.Wall, def.Facing);
        Assert.False(def.Solid);
        Assert.True(WalkThroughBlocks.IsProp(def.Key));
        Assert.Equal(CrystalDeviceKind.None, CrystalNetRules.KindOf(def));
        Assert.Equal(0, BlockLight.NaturalColorOf(def));
        var recipe = _content.Recipes[LightSwitchRules.BlockKey];
        Assert.Equal(CraftingStation.Workshop, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));
    }

    [Fact]
    public void ItSwitches_EveryLightWithAnUnlitTwin_AndNothingElse()
    {
        foreach (string key in FurnitureLamps.LitKeys.Concat(new[]
                 {
                     "lantern", "torch", "light_white", "light_red", "light_green", "light_blue", "strip_light_cyan", "strip_light_warm",
                 }))
        {
            var lit = _content.GetBlock(key)!;
            var off = _content.GetBlock(key + "_off")!;
            Assert.True(LightSwitchRules.IsSwitchable(_content, lit), key);
            Assert.True(LightSwitchRules.IsSwitchable(_content, off), off.Key);
            Assert.Same(off, LightSwitchRules.TwinOf(_content, lit));
            Assert.Same(lit, LightSwitchRules.TwinOf(_content, off));
            Assert.True(LightSwitchRules.IsLit(lit));
            Assert.False(LightSwitchRules.IsLit(off));
        }

        foreach (string key in new[] { "stone", "beam_block", "forge", "forge_off", "campfire", "crystal_switch", "light_switch", "holo_computer" })
        {
            Assert.False(LightSwitchRules.IsSwitchable(_content, _content.GetBlock(key)), key);
        }

        Assert.False(LightSwitchRules.IsSwitchable(_content, null));
        Assert.True(LightSwitchRules.InRange(16, 0, 0));
        Assert.False(LightSwitchRules.InRange(16, 1, 0));
    }

    // ------------------------------------------------------------------------------------------------ a press

    [Fact]
    public void APress_TurnsThePickedLampsOffAndOn_KeepingDyeAndFront()
    {
        var server = NewServer("switch_press", out var repo);
        using (repo)
        {
            var wall = new Vector3i(2, 201, 0);
            var dyed = new Vector3i(4, 200, 1);
            var other = new Vector3i(4, 200, 3);
            var p = WithSwitch(server, "wall_lamp", ItemKey.Compose("light_panel", Blue, 0), "table_lamp");
            server.PlaceBlock("Builder", wall.X, wall.Y, wall.Z, "wall_lamp", upFace: 4);
            server.PlaceBlock("Builder", dyed.X, dyed.Y, dyed.Z, ItemKey.Compose("light_panel", Blue, 0));
            server.PlaceBlock("Builder", other.X, other.Y, other.Z, "table_lamp");
            int shape = server.World.GetShape(wall);
            Pick(server, p, wall);
            Pick(server, p, dyed);

            Flip(server, p);
            Assert.Equal(("wall_lamp_off", "light_panel_off", "table_lamp"), (KeyAt(server, wall), KeyAt(server, dyed), KeyAt(server, other)));
            Assert.Equal(shape, server.World.GetShape(wall));
            Assert.Equal(Blue, server.World.GetModifier(dyed).Tint);
            Assert.Contains(_t.Messages().OfType<SoundFx>(), s => s.SoundId == "crystal_switch");

            Send(server, p, LightSwitchIntent.ActionFlip); // right away again: one press per quarter second
            Assert.Equal("wall_lamp_off", KeyAt(server, wall));

            Flip(server, p);
            Assert.Equal(("wall_lamp", "light_panel"), (KeyAt(server, wall), KeyAt(server, dyed)));
            Assert.Equal(Blue, server.World.GetModifier(dyed).Tint);

            // Mined while it is dark, the lamp gives back the lit, dyed item.
            Flip(server, p);
            server.MineBlock("Builder", dyed.X, dyed.Y, dyed.Z);
            Assert.Equal(64, p.State.Inventory.CountOf(ItemKey.Compose("light_panel", Blue, 0)));
        }
    }

    [Fact]
    public void ALampOnTwoSwitches_NeverGetsOutOfStep()
    {
        var server = NewServer("switch_two", out var repo);
        using (repo)
        {
            var second = new Vector3i(2, 200, 2);
            var shared = new Vector3i(4, 200, 1);
            var own = new Vector3i(4, 201, 1);
            var p = WithSwitch(server);
            Stamp(server, second, "light_switch");
            Stamp(server, shared, "lantern");
            Stamp(server, own, "lantern");
            Pick(server, p, shared);
            Pick(server, p, own);
            Pick(server, p, shared, second);

            Flip(server, p, second); // the shared lamp goes dark, the first switch's own one stays lit
            Assert.Equal(("lantern_off", "lantern"), (KeyAt(server, shared), KeyAt(server, own)));
            Flip(server, p); // one of the first switch's lamps is lit: all off
            Assert.Equal(("lantern_off", "lantern_off"), (KeyAt(server, shared), KeyAt(server, own)));
            Flip(server, p); // none is: all on
            Assert.Equal(("lantern", "lantern"), (KeyAt(server, shared), KeyAt(server, own)));
        }
    }

    [Fact]
    public void ALampOnACrystalNet_KeepsFollowingItsNet()
    {
        var server = NewServer("switch_net", out var repo);
        using (repo)
        {
            var net = new Vector3i(4, 200, 3);
            var free = new Vector3i(4, 201, 0);
            var p = WithSwitch(server, "crystal_switch", "crystal_conduit", "lantern");
            server.PlaceBlock("Builder", 2, 200, 3, "crystal_switch");
            server.PlaceBlock("Builder", 3, 200, 3, "crystal_conduit");
            server.PlaceBlock("Builder", net.X, net.Y, net.Z, "lantern");
            Stamp(server, free, "lantern");
            server.SetCrystalDeviceForTest(p, new Vector3i(2, 200, 3), action: 0); // lever ON
            server.TickForTest(0.7);
            Assert.Equal("lantern", KeyAt(server, net));

            Pick(server, p, net);
            Assert.True(Assert.Single(LastList(p).Lamps, l => l.Z == net.Z && l.X == net.X).Networked);
            Flip(server, p);
            Assert.Equal("@srv.light_switch.all_networked", LastRefusal(p));
            Assert.Equal("lantern", KeyAt(server, net));

            Pick(server, p, free);
            Flip(server, p);
            Assert.Equal(("lantern", "lantern_off"), (KeyAt(server, net), KeyAt(server, free)));
            Flip(server, p); // the net's lit lamp does not count: the free one comes back on
            Assert.Equal(("lantern", "lantern"), (KeyAt(server, net), KeyAt(server, free)));
        }
    }

    [Fact]
    public void ALampInAnUnloadedChunk_KeepsItsLinkAndItsLight()
    {
        var server = NewServer("switch_unloaded", out var repo);
        using (repo)
        {
            var near = new Vector3i(4, 200, 1);
            var far = new Vector3i(2, 200, 15);
            var p = WithSwitch(server);
            Stamp(server, near, "lantern");
            Stamp(server, far, "lantern");
            while (WorldConstants.WorldToChunk(far) == WorldConstants.WorldToChunk(Switch))
            {
                far = new Vector3i(far.X, far.Y, far.Z + 1);
                Stamp(server, far, "lantern");
            }

            Pick(server, p, near);
            Pick(server, p, far);
            Assert.Equal(2, server.LightSwitchLampsForTest(Switch).Count);

            server.World.UnloadFarChunks(new[] { WorldConstants.WorldToChunk(Switch) }, 0);
            Assert.False(server.World.IsChunkLoaded(WorldConstants.WorldToChunk(far)));
            server.HandleLightSwitch(p, new LightSwitchIntent { X = Switch.X, Y = Switch.Y, Z = Switch.Z });
            Assert.Equal("lantern_off", KeyAt(server, near));
            Assert.Equal(2, server.LightSwitchLampsForTest(Switch).Count);
            Assert.False(server.World.IsChunkLoaded(WorldConstants.WorldToChunk(far))); // a press loads nothing

            Assert.Equal("lantern", KeyAt(server, far)); // reading it loads the chunk again
            Flip(server, p); // now it counts: one lamp is lit, so both go dark
            Assert.Equal(("lantern_off", "lantern_off"), (KeyAt(server, near), KeyAt(server, far)));
        }
    }

    // ------------------------------------------------------------------------------------------------ the list

    [Fact]
    public void AnEmptySwitch_OpensItsList_ThePickedLampsLead_AndTheLimitsHold()
    {
        var server = NewServer("switch_list", out var repo);
        using (repo)
        {
            var p = WithSwitch(server);
            var lamps = Enumerable.Range(0, LightSwitchRules.MaxLamps + 1).Select(i => new Vector3i(4 + (i % 4), 200 + (i / 4), 2)).ToArray();
            foreach (var at in lamps)
            {
                Stamp(server, at, "table_lamp_off", Blue);
            }

            Stamp(server, new Vector3i(Switch.X, 200, 17), "lantern"); // 17 blocks away: out of the switch's reach
            Send(server, p, LightSwitchIntent.ActionFlip);
            var list = LastList(p);
            Assert.Equal((Switch.X, Switch.Y, Switch.Z, 0), (list.X, list.Y, list.Z, list.Picked));
            Assert.Equal(lamps.Length, list.Lamps.Length);
            Assert.All(list.Lamps, l => Assert.Equal(("table_lamp", Blue, false, false, false), (l.Block, l.Tint, l.On, l.Picked, l.Networked)));

            Pick(server, p, lamps[^1]);
            list = LastList(p);
            Assert.Equal(1, list.Picked);
            Assert.True(list.Lamps[0].Picked);
            Assert.Equal(lamps[^1], new Vector3i(list.Lamps[0].X, list.Lamps[0].Y, list.Lamps[0].Z));

            Pick(server, p, new Vector3i(Switch.X, 200, 17));
            Assert.Equal("@srv.light_switch.too_far", LastRefusal(p));
            Pick(server, p, new Vector3i(3, 203, 3)); // air
            Assert.Equal("@srv.light_switch.lamp_gone", LastRefusal(p));

            foreach (var at in lamps)
            {
                Pick(server, p, at);
            }

            Assert.Equal("@srv.light_switch.full", LastRefusal(p));
            Assert.Equal(LightSwitchRules.MaxLamps, server.LightSwitchLampsForTest(Switch).Count);
            Drop(server, p, lamps[^1]);
            Assert.Equal(LightSwitchRules.MaxLamps - 1, LastList(p).Picked);
        }
    }

    [Fact]
    public void AMinedLampDropsOut_AMinedSwitchForgets_AndTheRestSurvivesARestart()
    {
        var server = NewServer("switch_save", out var repo);
        var first = new Vector3i(4, 200, 1);
        var second = new Vector3i(5, 200, 1); // beside, not on top: a lamp falls with the one it stands on
        var gone = new Vector3i(4, 200, 2);
        using (repo)
        {
            var p = WithSwitch(server);
            foreach (var at in new[] { first, second, gone })
            {
                Stamp(server, at, "lantern");
                Pick(server, p, at);
            }

            server.MineBlock("Builder", first.X, first.Y, first.Z);
            Assert.Equal(new[] { second, gone }, server.LightSwitchLampsForTest(Switch));
            Stamp(server, gone, "stone"); // gone some other way: noticed at the next press
            Flip(server, p);
            Assert.Equal(new[] { second }, server.LightSwitchLampsForTest(Switch));
            Assert.Equal("lantern_off", KeyAt(server, second));
            DeviceTestWorlds.Stop(server, repo);
        }

        server = NewServer("switch_save", out repo);
        using (repo)
        {
            var p = DeviceTestWorlds.Builder(server, "Builder", "light_switch");
            Assert.Equal(new[] { second }, server.LightSwitchLampsForTest(Switch));
            Assert.Equal("lantern_off", KeyAt(server, second));
            Flip(server, p);
            Assert.Equal("lantern", KeyAt(server, second));

            server.MineBlock("Builder", Switch.X, Switch.Y, Switch.Z);
            Assert.Empty(server.LightSwitchLampsForTest(Switch));
            Assert.Equal(65, p.State.Inventory.CountOf("light_switch"));
            server.PlaceBlock("Builder", Switch.X, Switch.Y, Switch.Z, "light_switch", upFace: 4);
            Assert.Empty(server.LightSwitchLampsForTest(Switch)); // a new switch starts without lamps
            Assert.Empty(repo.ListLightSwitches(server.World.LocationId));
        }
    }

    // ------------------------------------------------------------------------------------------------ who may what

    [Fact]
    public void AGuest_MayPress_ButOnlyWhoMayBuildThere_Connects()
    {
        var server = NewServer("switch_guest", out var repo);
        using (repo)
        {
            var lamp = new Vector3i(4, 200, 1);
            var spare = new Vector3i(4, 201, 1);
            var p = WithSwitch(server);
            Stamp(server, lamp, "lantern");
            Stamp(server, spare, "lantern");
            server.PlaceBaseForTest(p, new Vector3i(Switch.X, Switch.Y, Switch.Z + 4));
            var guest = DeviceTestWorlds.Builder(server, "Guest");
            Assert.True(server.BaseProtectedForTest(Switch, "Guest"));

            Send(server, guest, LightSwitchIntent.ActionFlip); // no lamps yet, and the guest may not connect any
            Assert.Equal("@srv.light_switch.no_lamps", LastRefusal(guest));
            Pick(server, p, lamp);
            Flip(server, guest);
            Assert.Equal("lantern_off", KeyAt(server, lamp));

            foreach (int action in new[] { LightSwitchIntent.ActionList, LightSwitchIntent.ActionPick, LightSwitchIntent.ActionDrop })
            {
                int before = _t.To<ActionRejected>(guest).Count;
                Send(server, guest, action, action == LightSwitchIntent.ActionPick ? spare : lamp);
                Assert.Equal("@srv.protect.base", LastRefusal(guest));
                Assert.Equal(before + 1, _t.To<ActionRejected>(guest).Count);
            }

            Assert.Empty(_t.To<LightSwitchLamps>(guest));
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(Switch));
        }
    }

    [Fact]
    public void ALampInSomebodysBase_CannotBeConnectedFromOutside()
    {
        var server = NewServer("switch_foreign", out var repo);
        using (repo)
        {
            // The neighbour's zone begins a few blocks beside the switch: the lamp hangs inside it, the switch outside.
            // The neighbour joins first: the first player of a world is its admin, who may build anywhere.
            var lamp = new Vector3i(Switch.X + 6, 200, 0);
            var neighbour = DeviceTestWorlds.Builder(server, "Neighbour");
            var p = WithSwitch(server);
            Stamp(server, lamp, "lantern");
            server.PlaceBaseForTest(neighbour, new Vector3i(Switch.X + 3 + WorldConstants.BaseZoneRadius, 200, 0));
            Assert.True(server.BaseProtectedForTest(lamp, "Builder"));
            Assert.False(server.BaseProtectedForTest(Switch, "Builder"));

            Pick(server, p, lamp);
            Assert.Equal("@srv.protect.base", LastRefusal(p));
            Assert.Empty(server.LightSwitchLampsForTest(Switch));
        }
    }

    /// <summary>#4745: a lamp in the next room is connected from beside the lamp, away from the switch.</summary>
    [Fact]
    public void BesideTheLamp_ItConnectsAndDisconnects_ButOnlyWithinTheRangeOfTheSwitch()
    {
        var server = NewServer("switch_beside_lamp", out var repo);
        using (repo)
        {
            var lamp = new Vector3i(Switch.X + 14, 200, 1);
            var far = new Vector3i(Switch.X + LightSwitchRules.Range + 2, 200, 1);
            var p = WithSwitch(server);
            Stamp(server, lamp, "lantern");
            Stamp(server, far, "lantern");
            Pick(server, p, lamp); // from beside the switch, as before
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(Switch));
            Drop(server, p, lamp);

            p.State.Position = new Vector3f(lamp.X, 200, 2);
            Pick(server, p, lamp);
            Assert.Null(LastRefusal(p));
            Assert.Equal(new[] { lamp }, server.LightSwitchLampsForTest(Switch));
            Assert.Equal(1, LastList(p).Picked); // the answer the frames are drawn from
            Pick(server, p, far);
            Assert.Equal("@srv.light_switch.too_far", LastRefusal(p));

            Flip(server, p); // the switch itself still wants a hand on it
            Assert.Equal(("@out_of_reach", "lantern"), (LastRefusal(p), KeyAt(server, lamp)));

            Drop(server, p, lamp);
            Assert.Empty(server.LightSwitchLampsForTest(Switch));

            p.State.Position = new Vector3f(Switch.X + 7, 200, 60); // near neither
            int refusals = _t.To<ActionRejected>(p).Count;
            Pick(server, p, lamp);
            Assert.Equal(("@out_of_reach", refusals + 1), (LastRefusal(p), _t.To<ActionRejected>(p).Count));
            Assert.Empty(server.LightSwitchLampsForTest(Switch));
        }
    }

    [Fact]
    public void ReachIsChecked_AndAWatcherDoesNothing()
    {
        var server = NewServer("switch_reach", out var repo);
        using (repo)
        {
            var lamp = new Vector3i(4, 200, 1);
            var p = WithSwitch(server);
            Stamp(server, lamp, "lantern");
            Pick(server, p, lamp);

            p.State.Position = new Vector3f(30, 200, 0);
            Flip(server, p);
            Assert.Equal("@out_of_reach", LastRefusal(p));
            p.State.Position = new Vector3f(0, 200, 0);
            p.Spectating = true;
            Flip(server, p);
            Assert.Equal("lantern", KeyAt(server, lamp));
            p.Spectating = false;
            Flip(server, p, new Vector3i(3, 200, 0)); // no switch there
            Assert.Equal("@srv.light_switch.gone", LastRefusal(p));
        }
    }
}

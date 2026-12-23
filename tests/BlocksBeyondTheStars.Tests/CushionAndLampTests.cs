// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The furnishings of #4335 and #4339: the cushion — a dyeable building material whose bench is a seat by its form —
/// and the furniture lamps (four, and the three modern ones of #4586) the Crystal Net switches to their unlit twins and back, walked through like the lantern.
/// </summary>
public sealed class CushionAndLampTests : IDisposable
{
    private const int Blue = 0x3366CC;
    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_furnish_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best effort
        }
    }

    private SvGameServer NewServer(out SqliteWorldRepository repo, string world)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig { WorldName = world, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static BlocksBeyondTheStars.GameServer.PlayerSession Builder(SvGameServer server, params string[] items)
    {
        var p = server.AddLocalPlayer("Builder");
        p.State.Position = new Vector3f(0, 200, 0); // up in the air: the cells around are empty and within reach
        foreach (var key in items)
        {
            Assert.Equal(0, p.State.Inventory.Add(key, 64, 1024));
        }

        p.State.SuitEnergy = 100f;
        return p;
    }

    private static void Ticks(SvGameServer server, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.1)
        {
            server.TickForTest(0.1);
        }
    }

    private string KeyAt(SvGameServer server, Vector3i at) => _content.BlockById(server.World.GetBlock(at))?.Key ?? "air";

    // ------------------------------------------------------------------------------------------------ the cushion

    [Fact]
    public void TheCushion_IsADyeableShapeableBuildingMaterial_MadeByHand()
    {
        var cushion = _content.GetBlock("cushion")!;
        Assert.Equal("building", cushion.Category);
        Assert.True(cushion.Tintable);
        Assert.True(cushion.Shapeable);
        Assert.True(cushion.Flammable);
        Assert.True(cushion.Mineable);
        Assert.Equal(ToolKind.None, cushion.RequiredTool);
        Assert.Contains(cushion.Drops, d => d.Item == "cushion");
        Assert.Equal("cushion", _content.GetItem("cushion")!.PlacesBlock);

        var byWool = _content.Recipes["cushion"];
        var byFibre = _content.Recipes["cushion_fiber"];
        foreach (var (recipe, input, count) in new[] { (byWool, "wool", 2), (byFibre, "plant_fiber", 6) })
        {
            Assert.Equal(CraftingStation.Hand, recipe.Station);
            Assert.Null(recipe.RequiredBlueprint);
            Assert.Equal((input, count), (recipe.Inputs.Single().Item, recipe.Inputs.Single().Count));
            Assert.Equal(("cushion", 2), (recipe.Outputs.Single().Item, recipe.Outputs.Single().Count));
        }
    }

    [Fact]
    public void ACushionBench_IsASeat_TheBaseCountsAndASettlerTakes()
    {
        using var w = new NpcLifeWorld(_content, "cushion_bench");
        int baseId = w.FoundBase();
        w.Bed(NpcLifeWorld.Cx - 4, NpcLifeWorld.Cz + 2);
        var bench = new Vector3i(NpcLifeWorld.Cx - 1, w.Feet, NpcLifeWorld.Cz + 5);
        w.Set(bench.X, bench.Y, bench.Z, "cushion", ShapeCode.Pack((int)BlockShape.Bench, 0));
        w.Server.ScanBaseLifeForTest();

        Assert.Equal(1, w.Server.BaseFurnitureForTest(baseId).Seats);
        var settler = w.Server.BaseResidentsForTest(baseId).Single(r => r.Slot == 0);
        Assert.Equal(bench, settler.Seat);
    }

    // ------------------------------------------------------------------------------------------------ the lamps

    [Fact]
    public void TheLamps_AreDyeableLights_WithUnlitTwinsThatDropTheLitItem()
    {
        var radius = new[] { ("table_lamp", 4), ("floor_lamp", 6), ("ceiling_lamp", 7), ("wall_lamp", 4),
            ("neon_tube", 5), ("light_panel", 7), ("ring_lamp", 7) }; // #4586: the modern three
        Assert.Equal(FurnitureLamps.LitKeys, radius.Select(r => r.Item1).ToArray());
        foreach (var (key, r) in radius)
        {
            var lit = _content.GetBlock(key)!;
            Assert.Equal("light", lit.Category);
            Assert.True(lit.Tintable, key);
            Assert.False(lit.Shapeable, key + " is a device form, never a player's shape");
            Assert.NotEqual(0, BlockLight.NaturalColorOf(lit));
            Assert.Equal(r, BlockLight.RadiusOf(lit));
            Assert.Equal(CrystalDeviceKind.Light, CrystalNetRules.KindOf(lit));
            Assert.Equal(key, _content.GetItem(key)!.PlacesBlock);

            var off = _content.GetBlock(CrystalNetRules.LightOffKey(key))!;
            Assert.Equal("building", off.Category);
            Assert.True(off.Tintable, off.Key);
            Assert.Equal(0, BlockLight.NaturalColorOf(off));
            Assert.Equal(CrystalDeviceKind.Light, CrystalNetRules.KindOf(off));
            Assert.Null(_content.GetItem(off.Key));
            Assert.Equal(new[] { key }, off.Drops.Select(d => d.Item).ToArray());
            Assert.Equal(lit.Facing, off.Facing);
        }

        Assert.Equal(CubeFacing.Wall, _content.GetBlock("wall_lamp")!.Facing);
        Assert.Equal(CubeFacing.Wall, _content.GetBlock("neon_tube")!.Facing);
    }

    /// <summary>Collision, water and air as for the lantern: no collider, walked and shot through by players and NPCs
    /// (<see cref="WalkThroughBlocks.IsProp"/> is the NPC movement's walk-through test), flooded like a slim prop, and
    /// never a wall of a sealed room. Any non-air block is aimed at, and every lamp is mined by hand.</summary>
    [Fact]
    public void TheLamps_AreWalkedThrough_FloodAndLeakLikeTheLantern()
    {
        var lantern = _content.GetBlock("lantern")!;
        Assert.True(WalkThroughBlocks.IsProp(lantern.Key)); // the lantern draws its own collider-less geometry
        foreach (var def in _content.Blocks.Values.Where(b => FurnitureLamps.IsKey(b.Key)))
        {
            Assert.Equal(lantern.Solid, def.Solid);
            Assert.True(WalkThroughBlocks.IsProp(def.Key), def.Key);
            Assert.True(WalkThroughBlocks.IsWalkThrough(def.Key), def.Key);
            Assert.False(WalkThroughBlocks.CubeHasCollider(def.Key, def.Liquid), def.Key);
            Assert.Equal(WetCell.IsNonFullKey(lantern.Key), WetCell.IsNonFullKey(def.Key));
            Assert.Equal(lantern.Airtight, def.Airtight);
            Assert.True(def.Mineable, def.Key);
            Assert.Equal(lantern.RequiredTool, def.RequiredTool);
        }

        Assert.Equal(14, _content.Blocks.Values.Count(b => FurnitureLamps.IsKey(b.Key)));
    }

    [Fact]
    public void ACrystalSwitch_TurnsEveryLampOffAndOn_KeepingItsDye_AndTheTwinDropsTheDyedLamp()
    {
        var server = NewServer(out var repo, "lamps_switch");
        using (repo)
        {
            string[] dyed = FurnitureLamps.LitKeys.Select(k => ItemKey.Compose(k, Blue, 0)).ToArray();
            var p = Builder(server, new[] { "crystal_switch", "crystal_conduit" }.Concat(dyed).ToArray());
            server.PlaceBlock("Builder", 1, 200, 0, "crystal_switch");
            server.PlaceBlock("Builder", 2, 200, 0, "crystal_conduit");
            server.PlaceBlock("Builder", 2, 200, -1, "crystal_conduit");
            var cells = new[]
            {
                new Vector3i(3, 200, 0), new Vector3i(2, 199, 0), new Vector3i(2, 201, 0), new Vector3i(2, 200, 1),
                new Vector3i(2, 200, -2), new Vector3i(2, 201, -1), new Vector3i(3, 200, -1),
            };
            for (int i = 0; i < cells.Length; i++)
            {
                // Each beside a conduit, so it joins the net; the wall lamp hangs on the conduit's +Z face, the neon tube on
                // the other end's −Z face.
                server.PlaceBlock("Builder", cells[i].X, cells[i].Y, cells[i].Z, dyed[i], upFace: i == 3 ? 4 : i == 4 ? 5 : -1);
            }

            int wallShape = server.World.GetShape(cells[3]);
            Assert.Equal(4, CubeFacing.FrontOf(wallShape));
            Assert.Equal(5, CubeFacing.FrontOf(server.World.GetShape(cells[4])));
            Assert.Equal(10, server.CrystalCellCount);

            Ticks(server, 0.7); // the switch is off: every lamp goes dark
            AssertLamps(server, cells, lit: false);
            Assert.Equal(wallShape, server.World.GetShape(cells[3])); // the switched lamp keeps hanging on its wall

            server.SetCrystalDeviceForTest(p, new Vector3i(1, 200, 0), action: 0); // lever ON
            Ticks(server, 0.7);
            AssertLamps(server, cells, lit: true);

            server.SetCrystalDeviceForTest(p, new Vector3i(1, 200, 0), action: 0); // lever OFF again
            Ticks(server, 0.7);
            AssertLamps(server, cells, lit: false);

            for (int i = 0; i < cells.Length; i++)
            {
                server.MineBlock("Builder", cells[i].X, cells[i].Y, cells[i].Z);
                Assert.Equal("air", KeyAt(server, cells[i]));
                Assert.Equal(64, p.State.Inventory.CountOf(dyed[i])); // the unlit twin gave back the dyed lit lamp
            }
        }
    }

    private void AssertLamps(SvGameServer server, Vector3i[] cells, bool lit)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            string key = FurnitureLamps.LitKeys[i];
            Assert.Equal(lit ? key : CrystalNetRules.LightOffKey(key), KeyAt(server, cells[i]));
            Assert.Equal(Blue, server.World.GetModifier(cells[i]).Tint);
        }
    }

    [Fact]
    public void LampsStampedIntoARoom_LeaveTheCrystalNetEmpty()
    {
        var server = NewServer(out var repo, "lamps_stamped");
        using (repo)
        {
            int i = 0;
            foreach (var def in _content.Blocks.Values.Where(b => FurnitureLamps.IsKey(b.Key)).OrderBy(b => b.Key, StringComparer.Ordinal))
            {
                server.World.SetBlock(new Vector3i(i++, 200, 5), def.NumericId);
            }

            Ticks(server, 1.0);
            Assert.Equal(0, server.CrystalCellCount);
            Assert.Empty(server.CrystalNetSnapshots);
            Assert.Equal("ceiling_lamp", KeyAt(server, new Vector3i(0, 200, 5))); // a stamped lamp keeps its state
            Assert.Equal("ceiling_lamp_off", KeyAt(server, new Vector3i(1, 200, 5)));
        }
    }

    [Fact]
    public void TheWallLamp_LooksOutOfTheClickedWall_AndOnAFloorTurnsToThePlayer()
    {
        var server = NewServer(out var repo, "lamps_wall");
        using (repo)
        {
            var p = Builder(server, "wall_lamp");
            p.State.Yaw = 90f;
            foreach (int face in new[] { 2, 3, 4, 5 })
            {
                var at = new Vector3i(face - 2, 200, 2);
                server.PlaceBlock("Builder", at.X, at.Y, at.Z, "wall_lamp", upFace: face);
                Assert.Equal("wall_lamp", KeyAt(server, at));
                Assert.Equal(face, CubeFacing.FrontOf(server.World.GetShape(at)));
            }

            // Clicked on a floor (+Y) or a ceiling (−Y): no wall to hang on, so it turns to the player like a "toward" block.
            foreach (int face in new[] { 0, 1 })
            {
                var at = new Vector3i(face, 200, -2);
                server.PlaceBlock("Builder", at.X, at.Y, at.Z, "wall_lamp", upFace: face);
                Assert.Equal("wall_lamp", KeyAt(server, at));
                Assert.Equal(CubeFacing.FrontForPlacement(CubeFacing.Toward, -1, 90f), CubeFacing.FrontOf(server.World.GetShape(at)));
            }
        }
    }

    [Fact]
    public void ALamp_IsNeverRefused_NorDropped_ForWantOfItsMount()
    {
        var server = NewServer(out var repo, "lamps_mount");
        using (repo)
        {
            Builder(server, "cushion", "wall_lamp", "ceiling_lamp", "table_lamp");

            // In the open, with nothing around: placed all the same.
            server.PlaceBlock("Builder", 3, 202, 3, "ceiling_lamp");
            server.PlaceBlock("Builder", 3, 198, 3, "table_lamp");
            Assert.Equal("ceiling_lamp", KeyAt(server, new Vector3i(3, 202, 3)));
            Assert.Equal("table_lamp", KeyAt(server, new Vector3i(3, 198, 3)));

            // On a cushion wall and under a cushion ceiling — and still there when the cushion is mined away.
            server.PlaceBlock("Builder", 1, 200, -3, "cushion");
            server.PlaceBlock("Builder", 1, 200, -2, "wall_lamp", upFace: 4);
            server.PlaceBlock("Builder", 3, 201, -3, "cushion");
            server.PlaceBlock("Builder", 3, 200, -3, "ceiling_lamp", upFace: 1);
            server.MineBlock("Builder", 1, 200, -3);
            server.MineBlock("Builder", 3, 201, -3);
            Assert.Equal("air", KeyAt(server, new Vector3i(1, 200, -3)));
            Assert.Equal("air", KeyAt(server, new Vector3i(3, 201, -3)));
            Assert.Equal("wall_lamp", KeyAt(server, new Vector3i(1, 200, -2)));
            Assert.Equal("ceiling_lamp", KeyAt(server, new Vector3i(3, 200, -3)));
        }
    }
}

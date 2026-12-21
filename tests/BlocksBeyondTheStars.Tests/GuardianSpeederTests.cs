// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian speeder (#4504): a vehicle kind of its own whose kind is its item key — its data (hull 180, speeds 15/23,
/// hovers over water, a blue laser), the workshop recipe behind a hidden blueprint, the deploy that takes the item's hull and
/// never a workshop design, packing it up that gives the Guardian speeder back, and the content checks that keep a new kind
/// honest.
/// </summary>
public sealed class GuardianSpeederTests : IDisposable
{
    private const string Item = "guardian_speeder";

    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_guardian_speeder_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch (System.IO.IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    internal static SvGameServer NewServer(string root, List<SqliteWorldRepository> repos, GameContent content, string name, IServerTransport? transport = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(root, name));
        repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, content, transport ?? new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>A player on a dry stone stage (a speeder only unfolds on dry ground) holding one <paramref name="item"/>.</summary>
    internal static BlocksBeyondTheStars.GameServer.PlayerSession Pilot(SvGameServer server, GameContent content, string name, Vector3f at, string item)
    {
        var p = server.AddLocalPlayer(name);
        p.State.Position = at;
        p.State.Yaw = 0f; // facing +Z
        p.State.Inventory.Add(item, 1, 1);
        int cx = (int)Math.Floor(at.X), cy = (int)Math.Floor(at.Y), cz = (int)Math.Floor(at.Z);
        var stone = content.GetBlock("stone")!.NumericId;
        for (int x = cx - 12; x <= cx + 12; x++)
        {
            for (int z = cz - 12; z <= cz + 40; z++)
            {
                for (int y = cy - 3; y <= cy - 1; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), stone);
                }

                for (int y = cy; y <= cy + 5; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), BlockId.Air);
                }
            }
        }

        return p;
    }

    [Fact]
    public void TheItem_IsAFasterTougherArmedSpeeder_WhoseKindIsItsKey()
    {
        var item = _content.GetItem(Item)!;
        var v = item.Vehicle!;
        Assert.Equal(Item, v.Kind);
        Assert.Equal("ground", v.Medium);
        Assert.True(v.Fuel);
        Assert.True(v.HoverOverWater);
        Assert.Equal(180f, v.Hull);
        Assert.Equal(15f, v.MaxSpeed);
        Assert.Equal(23f, v.BoostSpeed);
        Assert.Equal(ToolKind.Gadget, item.Tool!.Kind);

        var w = v.Weapon!;
        Assert.Equal(30f, w.Damage);
        Assert.Equal(28f, w.Range);
        Assert.Equal(0.5f, w.CooldownSeconds);
        Assert.Equal(1.5f, w.EnergyPerUse);
        Assert.Equal(0x3D8CFF, VehicleWeaponRules.TracerRgb(w)); // the escort wing's blue

        // The plain speeder and the boat keep the old hull and carry no gun.
        Assert.Equal(VehicleProperties.DefaultHull, _content.GetItem("speeder")!.Vehicle!.Hull);
        Assert.Null(_content.GetItem("speeder")!.Vehicle!.Weapon);
        Assert.Null(_content.GetItem("boat")!.Vehicle!.Weapon);
    }

    [Fact]
    public void TheRecipe_TurnsASpeederIntoAGuardianSpeeder_BehindAHiddenBlueprint()
    {
        var recipe = _content.Recipes.Values.Single(r => r.Outputs.Any(o => o.Item == Item));
        Assert.Equal(CraftingStation.Workshop, recipe.Station);
        Assert.Equal(Item, recipe.RequiredBlueprint);
        var inputs = recipe.Inputs.ToDictionary(i => i.Item, i => i.Count);
        Assert.Equal(new Dictionary<string, int>
        {
            ["speeder"] = 1,
            ["guardian_plate"] = 8,
            ["circuit_board"] = 2,
            ["energy_cell_1"] = 2,
            ["light_blue"] = 2,
        }, inputs);

        var bp = _content.GetBlueprint(Item)!;
        Assert.Equal("blueprint:" + Item, bp.HiddenUntil); // hidden until known: never offered for research
    }

    [Fact]
    public void WorkshopDesigns_ApplyOnlyToTheSpeederAndTheBoat()
    {
        Assert.True(VehicleDesign.Designable("speeder"));
        Assert.True(VehicleDesign.Designable("boat"));
        Assert.True(VehicleDesign.Designable(string.Empty)); // an old record without a kind is a speeder
        Assert.False(VehicleDesign.Designable(Item));
    }

    [Fact]
    public void Deploy_TakesTheItemsHull_AndNoDesign_AndPackingItUpGivesTheGuardianSpeederBack()
    {
        var server = NewServer(_root, _repos, _content, "deploy");
        var p = Pilot(server, _content, "Pilot", new Vector3f(10, 64, 10), Item);
        p.State.VehicleDesigns["speeder"] = "1;stone;" + new string('a', VehicleDesign.CellCount); // the player built a speeder design

        string id = server.DeployVehicleForTest("Pilot", Item);

        Assert.NotEqual(string.Empty, id);
        var snap = server.SpeederSnapshots.Single();
        Assert.Equal(Item, snap.Kind);
        Assert.Equal(180f, snap.Hull);
        var rec = p.State.DeployedSpeeders.Single();
        Assert.Equal(180f, rec.HullMax);
        Assert.Equal(string.Empty, rec.Design); // its own look: the speeder design does not reach it
        Assert.Equal(0, p.State.Inventory.CountOf(Item));

        p.State.Position = snap.Pos;
        server.StowSpeederForTest("Pilot", id);

        Assert.Equal(0, server.SpeederCount);
        Assert.Equal(1, p.State.Inventory.CountOf(Item)); // not a plain speeder
        Assert.Equal(0, p.State.Inventory.CountOf("speeder"));
        server.Stop();
    }

    [Fact]
    public void ThePlainSpeeder_StillTakesTheDesign_AndKeepsItsHull()
    {
        var server = NewServer(_root, _repos, _content, "plain");
        var p = Pilot(server, _content, "Pilot", new Vector3f(10, 64, 10), "speeder");
        string code = "1;stone;" + new string('a', VehicleDesign.CellCount);
        p.State.VehicleDesigns["speeder"] = code;

        server.DeployVehicleForTest("Pilot", "speeder");

        var rec = p.State.DeployedSpeeders.Single();
        Assert.Equal(code, rec.Design);
        Assert.Equal(120f, rec.HullMax);
        server.Stop();
    }

    [Fact]
    public void ContentChecks_RefuseABrokenVehicleOrPlan()
    {
        var content = TestContent.Fresh();
        var item = content.GetItem(Item)!;
        item.Vehicle!.Kind = "hover_bike";       // a kind of its own that is not its key
        item.Vehicle.Hull = 0f;
        item.Vehicle.Weapon!.CooldownSeconds = 0f;
        content.GetItem("guardian_speeder_plan")!.TeachesBlueprint = "no_such_blueprint";

        var ex = Assert.Throws<ContentValidationException>(content.Validate);
        string all = string.Join("\n", ex.Problems);
        Assert.Contains("vehicle kind 'hover_bike'", all);
        Assert.Contains("vehicle hull of 0", all);
        Assert.Contains("vehicle weapon without positive damage", all);
        Assert.Contains("teaches unknown blueprint 'no_such_blueprint'", all);
    }
}

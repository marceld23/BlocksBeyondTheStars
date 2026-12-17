// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4433 / #4434: the Guardian drone and the Guardian UFO as ships. They exist as wrecks only (no raider, no trader, no
/// creative grant, no box wreck of an old world), their wreck is drawn only while the world's matching space enemy is
/// switched on, it is never an alien hull of crystal, a hull this small is still a ship after the decay, and claiming the
/// repaired wreck costs titanium ore and Guardian plates on top of the blocks.
/// </summary>
public sealed class GuardianShipWreckTests : IDisposable
{
    private const string Drone = "guardian_drone", Ufo = "guardian_ufo";

    private static readonly GameContent Content = TestContent.Fresh();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardianwreck_" + Guid.NewGuid().ToString("N"));

    public static IEnumerable<object[]> GuardianShips() => new[] { new object[] { Drone }, new object[] { Ufo } };

    private static string KeyOf(ushort id) => Content.BlockById(new BlockId(id))?.Key ?? "?";

    /// <summary>A content in which <paramref name="only"/> is the one shipped ship with a hull layout — so a layout wreck,
    /// when one is drawn at all, is that ship.</summary>
    private static GameContent ContentWithOnlyLayoutOf(string only)
    {
        var content = TestContent.Fresh();
        foreach (var ship in content.Ships.Values.Where(s => s.Key != only))
        {
            ship.Layout = null;
        }

        return content;
    }

    private SvGameServer Boot(string name, long seed, GameContent content, Action<GameRules> rules, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceRuins = false,
            PlaceRailRuins = false,
            PlaceChests = false,
            PlaceVaults = false,
            PlaceDataCubes = false,
            PlaceMonuments = false,
            PlaceFactories = false,
            PlaceBanditCamps = false,
            PlaceLodges = false,
            PlacePioneers = false,
            PlaceLandmarks = false,
            PlaceWrecks = true,
        };
        rules(config.Rules);
        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>The first seed whose start body has a wreck, booted (the caller stops it and disposes the repository).</summary>
    private (SvGameServer Server, SqliteWorldRepository Repo) WithWreck(string tag, GameContent content, Action<GameRules> rules)
    {
        for (long seed = 1; seed <= 60; seed++)
        {
            var server = Boot($"{tag}_{seed}", seed, content, rules, out var repo);
            if (server.HasWreck)
            {
                return (server, repo);
            }

            server.Stop();
            repo.Dispose();
        }

        throw new Xunit.Sdk.XunitException("No wreck on 'rocky' across 60 seeds.");
    }

    [Fact]
    public void TheGuardianShips_AreWreckOnly_WithTheirValuesTheirRuleAndTheirPrice()
    {
        var drone = Content.GetShip(Drone)!;
        var ufo = Content.GetShip(Ufo)!;
        foreach (var ship in new[] { drone, ufo })
        {
            Assert.True(ship.WreckOnly);
            Assert.Equal(ShipDefinition.FactionGuardian, ship.Faction);
            Assert.Equal(ShipWreckRules.OriginGuardian, ship.Wreck!.Origin);
            Assert.Empty(ship.CraftCost); // never built at a shipyard
            Assert.Contains("guardian_scanner", ship.StartModules);
            Assert.NotNull(Content.GetShipLayout(ship.Layout));
        }

        Assert.Equal(ShipWreckRules.RuleSpaceEnemies, drone.Wreck!.Rule);
        Assert.Equal(ShipWreckRules.RuleUfos, ufo.Wreck!.Rule);
        Assert.Equal(new[] { ("titanium_ore", 12), ("guardian_plate", 6) }, drone.Wreck.ClaimCost.Select(c => (c.Item, c.Count)));
        Assert.Equal(new[] { ("titanium_ore", 20), ("guardian_plate", 10) }, ufo.Wreck.ClaimCost.Select(c => (c.Item, c.Count)));

        // The drone: tiny hold, fast, with a boost. The UFO: a big hold, slow, and no boost at all.
        Assert.Equal(12, Content.StartCargoSlots(drone));
        Assert.Equal(72, Content.StartCargoSlots(ufo));
        Assert.False(drone.NoBoost);
        Assert.True(ufo.NoBoost);
        Assert.True(drone.FlightSpeed > ufo.FlightSpeed * 2);
        Assert.True(ufo.BaseHull > drone.BaseHull * 3);

        // What a Guardian ship carries from the start is neither built at a workshop nor taken out.
        foreach (string key in new[] { "guardian_scanner", "cargo_hold_small" })
        {
            var module = Content.GetShipModule(key)!;
            Assert.True(module.BuiltIn);
            Assert.False(module.Removable);
        }

        Assert.DoesNotContain(Content.ShipModules.Values, m => m.BuiltIn && m.Key is not ("guardian_scanner" or "cargo_hold_small"));
    }

    [Fact]
    public void AGuardianWreck_JoinsThePool_OnlyWhileItsWorldRuleIsOn()
    {
        List<string> Pool(Func<string, bool>? ruleOn)
            => WreckGenerator.LayoutDesigns(Content, claimable: true, null, ruleOn).ConvertAll(d => d.Design.Key);

        var plain = Pool(null);
        Assert.DoesNotContain(Drone, plain);
        Assert.DoesNotContain(Ufo, plain);
        Assert.Equal(plain, Pool(_ => false));

        var drones = Pool(rule => rule == ShipWreckRules.RuleSpaceEnemies);
        Assert.Contains(Drone, drones);
        Assert.DoesNotContain(Ufo, drones);
        Assert.Equal(plain, drones.Where(k => k != Drone)); // the others keep their order

        var ufos = Pool(rule => rule == ShipWreckRules.RuleUfos);
        Assert.Contains(Ufo, ufos);
        Assert.DoesNotContain(Drone, ufos);

        // Both hulls fit a crash site and a place among the wrecks in space.
        var space = WreckGenerator.LayoutDesigns(Content, claimable: false, null, _ => true).ConvertAll(d => d.Design.Key);
        Assert.Contains(Drone, space);
        Assert.Contains(Ufo, space);
    }

    [Theory]
    [MemberData(nameof(GuardianShips))]
    public void AGuardianWreck_IsNeverCrystal_AndIsStillAShipAfterTheDecay(string key)
    {
        var design = Content.GetShip(key)!;
        var layout = Content.GetShipLayout(design.Layout)!;
        ushort crystal = Content.GetBlock("crystal")!.NumericId.Value;
        for (long seed = 1; seed <= 40; seed++)
        {
            var w = WreckGenerator.GenerateFromLayout(design, layout, seed, Content);
            Assert.Equal(ShipWreckRules.OriginGuardian, w.Origin);
            Assert.Equal(ShipWreckRules.OriginGuardian, WreckGenerator.OriginOf(design, seed));
            int cables = 0;
            for (int x = 0; x < w.Width; x++)
                for (int y = 0; y < w.Height; y++)
                    for (int z = 0; z < w.Length; z++)
                    {
                        Assert.NotEqual(crystal, w.IntactAt(x, y, z));
                        cables += KeyOf(w.IntactAt(x, y, z)) == "cable_tray" ? 1 : 0;
                    }

            Assert.True(cables >= 3, $"{key}/{seed}: the hull is full of cable trays ({cables})");
            Assert.True(w.BreachCount() > 0, $"{key}/{seed}: a wreck has breaches");
            Assert.True(w.BreachCount() < w.IntactHullCount() / 2,
                $"{key}/{seed}: a wreck is still a ship ({w.BreachCount()} of {w.IntactHullCount()} gone)");
        }
    }

    [Fact]
    public void TheDroneWreck_HoldsOneCache_TheUfoWreck_TheUsualOnes()
    {
        for (long seed = 1; seed <= 12; seed++)
        {
            var drone = Content.GetShip(Drone)!;
            var d = WreckGenerator.GenerateFromLayout(drone, Content.GetShipLayout(drone.Layout)!, seed, Content);
            Assert.Equal(new[] { "loot" }, d.Markers.Select(m => m.Type)); // one free floor cell: one cache, nothing else

            var ufo = Content.GetShip(Ufo)!;
            var u = WreckGenerator.GenerateFromLayout(ufo, Content.GetShipLayout(ufo.Layout)!, seed, Content);
            Assert.True(u.Markers.Count(m => m.Type == "loot") >= 2);
            Assert.True(u.Markers.Count(m => m.Type == "module") >= 1);
            Assert.Contains(u.Markers, m => m.Type == "data_terminal");
        }
    }

    [Fact]
    public void TheWorldRules_DecideWhichGuardianWrecksAWorldDraws()
    {
        foreach (var (drones, ufos) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var server = Boot($"rules_{drones}_{ufos}", 1, Content, r =>
            {
                r.SpaceNpcEnemies = drones ? AlienActivity.Rare : AlienActivity.Off;
                r.AlienUfos = ufos ? AlienActivity.Frequent : AlienActivity.Off;
            }, out var repo);
            using (repo)
            {
                var pool = server.WreckDesignPoolForTest();
                Assert.Equal(drones, pool.Contains(Drone));
                Assert.Equal(ufos, pool.Contains(Ufo));

                // Nobody but a wreck flies a Guardian ship.
                Assert.DoesNotContain(server.RaiderDesignPoolForTest(), k => k is Drone or Ufo);
                Assert.DoesNotContain(server.TraderShipPoolForTest(landing: false), k => k is Drone or Ufo);
                Assert.DoesNotContain(server.TraderShipPoolForTest(landing: true), k => k is Drone or Ufo);
                server.Stop();
            }
        }
    }

    [Fact]
    public void WithTheSpaceEnemiesOff_TheWreckIsNeverAGuardianDrone_EvenIfItIsTheOnlyLayout()
    {
        var (server, repo) = WithWreck("off", ContentWithOnlyLayoutOf(Drone), r => r.SpaceNpcEnemies = AlienActivity.Off);
        using (repo)
        {
            var w = server.WreckForTest!;
            Assert.False(w.FromLayout); // the pool is empty: the classic box, drawn without the wreck-only ships
            Assert.NotEqual(Drone, w.ShipType);
            Assert.NotEqual(Ufo, w.ShipType);
            Assert.NotEqual(ShipWreckRules.OriginGuardian, w.Origin);
            server.Stop();
        }
    }

    [Theory]
    [InlineData(Drone, 12, 6)]
    [InlineData(Ufo, 20, 10)]
    public void AGuardianWreck_IsRepairedWithItsBlocks_AndClaimedForItsPrice(string key, int ore, int plates)
    {
        var (server, repo) = WithWreck("claim_" + key, ContentWithOnlyLayoutOf(key), r =>
        {
            r.SpaceNpcEnemies = AlienActivity.Normal;
            r.AlienUfos = AlienActivity.Normal;
        });
        using (repo)
        {
            var w = server.WreckForTest!;
            Assert.True(w.FromLayout);
            Assert.Equal(key, w.ShipType);
            Assert.Equal(ShipWreckRules.OriginGuardian, w.Origin);
            Assert.StartsWith("Guardian ", server.WreckName, StringComparison.Ordinal);

            var player = server.AddLocalPlayer("Mechanic");
            foreach (var cell in server.WreckRepairCells().ToList())
            {
                string item = Content.Items.Values.First(i => i.PlacesBlock == cell.BlockKey).Key;
                player.State.Position = new Vector3f(cell.Pos.X + 0.5f, cell.Pos.Y + 0.5f, cell.Pos.Z + 0.5f);
                player.State.Inventory.Add(item, 1, 99);
                Assert.True(server.RepairWreck("Mechanic", cell.Pos.X, cell.Pos.Y, cell.Pos.Z, item), $"repairing {cell.BlockKey} at {cell.Pos}");
            }

            Assert.Equal(0, server.WreckRepairRemaining);
            int before = server.OwnedShips.Count;

            // Repaired, but the price is not there: no ship, and nothing is taken.
            Assert.False(server.ClaimWreck("Mechanic").Ok);
            player.State.Inventory.Add("titanium_ore", ore, 1024);
            player.State.Inventory.Add("guardian_plate", plates - 1, 1024);
            Assert.False(server.ClaimWreck("Mechanic").Ok);
            Assert.Equal(before, server.OwnedShips.Count);
            Assert.Equal(ore, player.State.Inventory.CountOf("titanium_ore"));
            Assert.Equal(plates - 1, player.State.Inventory.CountOf("guardian_plate"));

            player.State.Inventory.Add("guardian_plate", 1, 1024);
            var claim = server.ClaimWreck("Mechanic");
            Assert.True(claim.Ok);
            Assert.Equal(0, player.State.Inventory.CountOf("titanium_ore"));
            Assert.Equal(0, player.State.Inventory.CountOf("guardian_plate"));
            var ship = server.OwnedShips[claim.ShipId];
            Assert.Equal(key, ship.ShipType);
            Assert.Contains("guardian_scanner", ship.Modules);
            Assert.Equal(Content.StartCargoSlots(Content.GetShip(key)!), ship.Cargo.SlotCount);

            Assert.False(server.ClaimWreck("Mechanic").Ok); // once
            server.Stop();
        }
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort: a temp folder
        }
    }
}

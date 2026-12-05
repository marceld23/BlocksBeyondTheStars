// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The beehive indoors and at a base (#4270, #4273): in a sealed base room — a greenhouse — a hive near flowers fills at
/// any hour and in any weather; the base gardener harvests the owner's full hives into a base crate (the empty hive stays)
/// and leaves a stranger's hive and a wild one alone.
/// </summary>
public sealed class HiveGreenhouseAndGardenerTests : IDisposable
{
    private const string Stranger = "Neighbour";

    // The greenhouse of BaseSealedRoomTests: mid-air on rocky, the core at (1, 120, 0), a stone shell x[5..15] y[119..123]
    // z[-3..3] with an energy door in the doorway at x 5, z 0 facing the core. Cells at x 10..14 lie beyond the core's
    // radius-8 cube and breathe only through the sealed-room fill.
    private const int CoreX = 1, CoreY = 120, CoreZ = 0;
    private const int ShellMinX = 5, ShellMaxX = 15, ShellMinY = 119, ShellMaxY = 123, ShellMinZ = -3, ShellMaxZ = 3;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hivegreenhouse_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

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
        catch (IOException)
        {
            // best-effort temp cleanup
        }
        catch (UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    private BlockId Block(string key) => _content.GetBlock(key)!.NumericId;

    [Fact]
    public void InASealedBaseRoom_AHiveNearFlowers_FillsAtNightInAStormAndInFrost()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hive_greenhouse"));
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = "hive_greenhouse",
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
        }, _content, new RecordingTransport(), repo);
        server.Start();
        int baseId = BuildGreenhouse(server);

        var hive = new Vector3i(13, CoreY, 1);
        server.World.SetBlock(hive, Block(HiveRules.EmptyKey), 0, 0, 0, "Builder");
        server.World.SetBlock(new Vector3i(11, CoreY, -1), Block("flora_flower"), 0, 0, 0, "Builder");
        Assert.True(server.BaseAirForTest(baseId).Rooms >= 1, "the greenhouse is not a sealed room");

        server.SetLocalDayFractionForTest(0.95, hive.X); // night
        server.SetWeatherForTest("storm");
        server.SetHiveTemperatureForTest(-10f);
        Assert.True(server.HiveCanGatherForTest(hive), "a hive in the greenhouse does not gather");

        server.StepHivesForTest(SvGameServer.HiveFillSeconds);
        Assert.Equal(Block(HiveRules.FullKey), server.World.GetBlock(hive));
        server.Stop();
    }

    /// <summary>Founds the base and builds the greenhouse with its energy door (see the class constants).</summary>
    private int BuildGreenhouse(SvGameServer server)
    {
        var p = server.AddLocalPlayer("Builder");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(CoreX - 1, CoreY, CoreZ);
        p.State.Inventory.Add("base_core", 2, 16);
        server.PlaceBlock("Builder", CoreX, CoreY, CoreZ, "base_core");
        int baseId = server.BaseSnapshots.Single().Id;

        var stone = Block("stone");
        for (int x = ShellMinX; x <= ShellMaxX; x++)
            for (int y = ShellMinY; y <= ShellMaxY; y++)
                for (int z = ShellMinZ; z <= ShellMaxZ; z++)
                {
                    bool interior = x > ShellMinX && x < ShellMaxX && y > ShellMinY && y < ShellMaxY && z > ShellMinZ && z < ShellMaxZ;
                    bool doorway = x == ShellMinX && z == 0 && y >= CoreY && y <= CoreY + 2;
                    if (!interior && !doorway)
                    {
                        server.World.SetBlock(new Vector3i(x, y, z), stone);
                    }
                }

        p.State.Inventory.Add("door_energy", 2, 16);
        p.State.Position = new Vector3f(ShellMinX - 1, CoreY, 0.5f);
        server.PlaceBlock("Builder", ShellMinX, CoreY, 0, "door_energy");
        Assert.Contains(server.DoorSnapshots, d => d.Kind == "energy");
        return baseId;
    }

    [Fact]
    public void TheBaseGardener_HarvestsTheOwnersFullHive_IntoTheCrate_AndLeavesOtherHivesAlone()
    {
        using var w = new NpcLifeWorld(_content, "hive_gardener");
        int baseId = w.FoundBase();
        var crate = Crate(w);
        int cx = NpcLifeWorld.Cx, cz = NpcLifeWorld.Cz;
        var mine = HiveTests.Hive(w, cx + 4, cz + 3, HiveRules.FullKey);
        var theirs = HiveTests.Hive(w, cx - 6, cz + 6, HiveRules.FullKey, owner: Stranger);
        var wild = HiveTests.Hive(w, cx + 8, cz - 8, HiveRules.FullKey, owner: "");
        w.Server.ScanBaseLifeForTest();
        Assert.Contains(w.Server.BaseResidentsForTest(baseId), r => r.Job == "gardener");
        Assert.Equal(new[] { mine }, w.Server.OwnerGardenForTest(baseId));

        var empty = w.Block(HiveRules.EmptyKey);
        w.TickAt(0.45, 120, until: () => w.Server.World.GetBlock(mine) == empty);

        Assert.Equal(empty, w.Server.World.GetBlock(mine)); // harvested — and the empty hive stays standing
        Assert.Equal(2, CountIn(w, crate, "honey", "toxic_honey"));
        Assert.Equal(-1.0, w.Server.FloraRegrowTimerForTest(mine.X, mine.Y, mine.Z)); // a hive never regrows like a plant
        Assert.Equal(NpcLifeWorld.Owner, w.Server.CellEditorForTest(mine));
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(theirs));
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(wild));
    }

    private static StoredContainer Crate(NpcLifeWorld w)
    {
        int x = NpcLifeWorld.Cx - 4, z = NpcLifeWorld.Cz - 3;
        w.Set(x, w.Feet, z, "crate");
        var crate = new StoredContainer
        {
            Id = "hive_crate",
            Planet = w.Server.ActiveLocationId,
            Kind = "crate",
            Position = new Vector3i(x, w.Feet, z),
        };
        w.Server.AddContainerForTest(crate);
        return crate;
    }

    private static int CountIn(NpcLifeWorld w, StoredContainer crate, params string[] items)
        => w.Server.Containers.Single(c => c.Id == crate.Id).Items.Where(s => items.Contains(s.Item)).Sum(s => s.Count);
}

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
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Beehives on a real save (#4270, #4272): a hive that joins the gathering list is on disk by the next tick (its block edit
/// already is), and a wild hive that world generation 53 set on a lush world harvests and fills again like a built one.
/// </summary>
public sealed class HiveWorldTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hiveworld_" + Guid.NewGuid().ToString("N"));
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

    private SvGameServer Start(SqliteWorldRepository repo, string name, string planet, long seed)
    {
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
        }, _content, new RecordingTransport(), repo);
        server.Start();
        return server;
    }

    private static bool Saved(SqliteWorldRepository repo, string world, Vector3i cell)
        => repo.LoadMetadata()?.Hives.TryGetValue(world, out var list) == true
           && list.Any(h => h.X == cell.X && h.Y == cell.Y && h.Z == cell.Z);

    [Fact]
    public void AHiveThatJoinsTheList_IsWrittenOnTheNextTick_NotAfterTheCoalescingMinute()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hive_flush"));
        var server = Start(repo, "hive_flush", "rocky", 4242);
        var p = server.AddLocalPlayer("Keeper");
        p.State.AboardShip = false;
        var empty = _content.GetBlock(HiveRules.EmptyKey)!.NumericId;
        var a = new Vector3i(0, 150, 0);
        var b = new Vector3i(2, 150, 0);
        p.State.Position = new Vector3f(1, 150, 2);

        server.World.SetBlock(a, empty, 0, 0, 0, "Keeper");
        server.TickForTest(0.05);
        Assert.True(Saved(repo, server.ActiveLocationId, a), "the first hive was not written on the next tick");

        server.World.SetBlock(b, empty, 0, 0, 0, "Keeper"); // within the minute the coalesced write waits
        server.TickForTest(0.05);
        Assert.True(Saved(repo, server.ActiveLocationId, b), "a hive that joined within the coalescing minute waited for it");
        server.Stop();
    }

    [Fact]
    public void AWildHiveOfGeneration53_HarvestsAndFillsAgain_LikeABuiltOne()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hive_wildgen"));
        var server = Start(repo, "hive_wildgen", "meadowlands", 11);
        Assert.Equal(WorldDescription.HivesAndGemsGeneration, WorldDescription.CurrentTerrainGeneration);
        var full = _content.GetBlock(HiveRules.FullKey)!.NumericId;

        var hive = FindWildHive(server, full.Value);
        Assert.True(hive.HasValue, "no wild hive in the scanned 8×8 chunk columns of meadowlands (seed 11) — the density moved; widen the scan");
        var cell = hive!.Value;
        Assert.Null(server.CellEditorForTest(cell)); // as world generation made it: not in the block-edit store

        var p = server.AddLocalPlayer("Finder");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(cell.X + 0.5f, cell.Y + 1, cell.Z + 2.5f);
        var before = server.World.GetBlock(cell);
        for (int i = 0; i < 32 && server.World.GetBlock(cell) == before; i++)
        {
            server.MineBlockOnce("Finder", cell.X, cell.Y, cell.Z);
        }

        Assert.Equal(_content.GetBlock(HiveRules.EmptyKey)!.NumericId, server.World.GetBlock(cell));
        Assert.Equal(2, p.State.Inventory.CountOf("honey") + p.State.Inventory.CountOf("toxic_honey"));
        Assert.Equal(SvGameServer.HiveFillSeconds, server.HiveRemainingForTest(cell));

        server.World.SetBlock(new Vector3i(cell.X, cell.Y + 2, cell.Z), _content.GetBlock("flora_flower")!.NumericId);
        HiveTests.FairDay(server, cell);
        server.StepHivesForTest(SvGameServer.HiveFillSeconds);
        Assert.Equal(full, server.World.GetBlock(cell));
        server.Stop();
    }

    /// <summary>The first full hive standing on the surface (or one cell above it) in an 8×8 grid of chunk columns spread
    /// over the world — the same spread the generator's own hive survey uses. Null when there is none.</summary>
    private static Vector3i? FindWildHive(SvGameServer server, ushort full)
    {
        int cs = WorldConstants.ChunkSize;
        for (int i = 0; i < 8; i++)
            for (int j = 0; j < 8; j++)
            {
                int ccx = 3 + (i * 23), ccz = -16 + (j * 4);
                for (int x = 0; x < cs; x++)
                    for (int z = 0; z < cs; z++)
                    {
                        int wx = (ccx * cs) + x, wz = (ccz * cs) + z;
                        int sy = server.SurfaceHeightForTest(wx, wz);
                        for (int dy = 1; dy <= 2; dy++)
                        {
                            var c = new Vector3i(wx, sy + dy, wz);
                            if (server.World.GetBlock(c).Value == full)
                            {
                                return c;
                            }
                        }
                    }
            }

        return null;
    }
}

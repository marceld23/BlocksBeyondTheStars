// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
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
/// The snow blocks a snowfall leaves behind (Lyxette, 2026-12-11: "the snow never thaws, and while I build a roof I shovel more
/// than I build"). #4351: the thaw table lost drifts in unloaded chunks, kept shovelled ones and stopped the snow for good once
/// it was full. #4352: no drift on what a player built, none right beside a player. Everything stands high in the empty air.
/// </summary>
public sealed class WeatherSnowDriftTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_drifts_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best effort
        }
    }

    private SvGameServer Started(out SqliteWorldRepository repo, string world)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig { WorldName = world, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private BlockId Id(string key) => _content.GetBlock(key)!.NumericId;

    private bool IsSnow(SvGameServer server, Vector3i cell) => server.World.GetBlock(cell).Value == Id("snow").Value;

    private static Vector3i Canonical(SvGameServer server, Vector3i cell) => WorldConstants.CanonicalBlock(cell, server.World.Circumference);

    /// <summary>A drift at (x, 121, 0) on one block of stone.</summary>
    private Vector3i Drift(SvGameServer server, int x)
    {
        server.World.SetBlock(new Vector3i(x, 120, 0), Id("stone"));
        server.DepositWeatherSnowForTest(x, 121, 0);
        return new Vector3i(x, 121, 0);
    }

    private static BlocksBeyondTheStars.GameServer.PlayerSession Player(SvGameServer server, float x, float y, float z)
    {
        var p = server.AddLocalPlayer("Builder");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(x, y, z);
        return p;
    }

    // ---------------- #4351: the thaw table ----------------

    [Fact]
    public void ADriftInAnUnloadedChunk_KeepsItsEntry_AndThawsOnceItIsLoadedAgain()
    {
        var server = Started(out var repo, "unloaded");
        using (repo)
        {
            var drift = Drift(server, 5);
            server.World.ForgetChunksIn(drift, drift);

            server.MeltWeatherSnowForTest(); // the entry used to go here while the block stayed for good
            Assert.Contains(drift, server.WeatherDepositCellsForTest);
            Assert.False(server.World.IsChunkLoaded(WorldConstants.WorldToChunk(drift)), "the thaw loads nothing");

            Assert.True(IsSnow(server, drift)); // somebody comes back
            server.MeltWeatherSnowForTest();
            Assert.True(server.World.GetBlock(drift).IsAir, "the drift thaws");
            Assert.Empty(server.WeatherDepositCellsForTest);
        }
    }

    [Fact]
    public void AShovelledDrift_LeavesTheTable_AndAPlayersOwnSnowInThatCellStays()
    {
        var server = Started(out var repo, "shovelled");
        using (repo)
        {
            var drift = Drift(server, 5);
            server.World.SetBlock(drift, BlockId.Air, owner: "Builder");
            Assert.Empty(server.WeatherDepositCellsForTest);
            Assert.Empty(repo.ListWeatherDeposits(server.World.LocationId));

            server.World.SetBlock(drift, Id("snow"), owner: "Builder");
            server.MeltWeatherSnowForTest();
            Assert.True(IsSnow(server, drift), "the thaw never takes a player's snow");
        }
    }

    [Fact]
    public void ADriftDyedByAPlayer_IsStillADrift()
    {
        var server = Started(out var repo, "dyed");
        using (repo)
        {
            var drift = Drift(server, 5);
            server.World.SetBlock(drift, Id("snow"), tint: 0x336699, owner: "Builder");
            Assert.Contains(drift, server.WeatherDepositCellsForTest);
        }
    }

    [Fact]
    public void AtTheLimit_TheDriftsFarthestFromEveryPlayer_MakeRoom_LoadedOrNot()
    {
        var server = Started(out var repo, "full");
        using (repo)
        {
            Player(server, 0.5f, 130f, 0.5f);
            var near = Drift(server, 10);
            var middle = Drift(server, 40);
            var far = Drift(server, 70);
            var away = Drift(server, 200);
            server.World.ForgetChunksIn(away, away);

            server.MakeRoomForSnowForTest(keep: 3);
            Assert.Equal(new[] { near, middle, far }, server.WeatherDepositCellsForTest.OrderBy(c => c.X));
            Assert.False(server.World.IsChunkLoaded(WorldConstants.WorldToChunk(away)), "nothing is loaded for it");
            Assert.True(server.World.GetBlock(away).IsAir, "the drift is gone when the place is loaded again");

            server.MakeRoomForSnowForTest(keep: 0); // the settling area around the player is never touched
            Assert.Equal(new[] { near }, server.WeatherDepositCellsForTest);
            Assert.True(server.World.GetBlock(far).IsAir);
            Assert.True(IsSnow(server, near));
        }
    }

    [Fact]
    public void AStoredBlock_IsClearedWithoutLoading_OnlyWhileItIsStillThatBlock()
    {
        var server = Started(out var repo, "store");
        using (repo)
        {
            var cell = Drift(server, 200);
            server.World.ForgetChunksIn(cell, cell);
            Assert.False(server.World.ClearStoredBlock(cell, Id("stone")), "the store still holds snow");
            Assert.True(server.World.ClearStoredBlock(cell, Id("snow")));
            Assert.False(server.World.ClearStoredBlock(cell, Id("snow")));
            Assert.True(server.World.GetBlock(cell).IsAir);
            server.World.SetBlock(cell, Id("snow"));
            Assert.False(server.World.ClearStoredBlock(cell, Id("snow")), "a resident chunk goes through SetBlock");
        }
    }

    [Fact]
    public void ADriftAcrossTheSeam_IsTrackedUnderItsCanonicalCell_AndOldRowsAreReadThatWay()
    {
        Vector3i raw = new(-3, 121, 0), canonical;
        using (var repo = Open("seam", out var server))
        {
            canonical = Canonical(server, raw);
            Assert.NotEqual(raw, canonical);
            Drift(server, raw.X);
            Assert.Equal(new[] { canonical }, server.WeatherDepositCellsForTest);

            // A row from before the fix, stored under the raw cell.
            repo.DeleteWeatherDeposit(server.World.LocationId, canonical);
            repo.SaveWeatherDeposit(server.World.LocationId, raw, Id("snow").Value, 12.0);
            server.SaveNow();
            server.Stop();
        }

        using (var repo = Open("seam", out var server))
        {
            Assert.Equal(new[] { canonical }, server.WeatherDepositCellsForTest);
            var row = Assert.Single(repo.ListWeatherDeposits(server.World.LocationId));
            Assert.Equal(canonical, row.WorldPosition);
            Assert.True(IsSnow(server, canonical));
            server.MeltWeatherSnowForTest();
            Assert.True(server.World.GetBlock(raw).IsAir);
            Assert.Empty(repo.ListWeatherDeposits(server.World.LocationId));
        }
    }

    private SqliteWorldRepository Open(string world, out SvGameServer server)
    {
        server = Started(out var repo, world);
        return repo;
    }

    // ---------------- #4352: where no drift settles ----------------

    [Fact]
    public void NoDrift_SettlesOnWhatAPlayerBuilt_ButOnTheGroundBesideIt()
    {
        var server = Started(out var repo, "roof");
        using (repo)
        {
            var stone = Id("stone");
            server.World.SetBlock(new Vector3i(0, 120, 0), stone, owner: "Builder");                 // a roof tile
            server.World.SetBlock(new Vector3i(1, 120, 0), stone);                                    // natural ground or a village
            server.World.SetBlock(new Vector3i(2, 120, 0), stone);
            server.World.SetBlock(new Vector3i(2, 120, 0), stone, tint: 0x884422, owner: "Builder"); // ground somebody dyed
            server.World.SetBlock(new Vector3i(3, 120, 0), stone);
            server.World.SetBlock(new Vector3i(3, 121, 0), stone, owner: "Builder");
            server.World.SetBlock(new Vector3i(3, 121, 0), BlockId.Air, owner: "Builder");           // dug down to the ground

            Assert.False(server.SnowSurfaceForTest(0, 122, 0, out _), "a player's roof stays free");
            Assert.True(server.SnowSurfaceForTest(1, 122, 0, out var ground), "the ground beside it does not");
            Assert.Equal(new Vector3i(1, 121, 0), ground);
            Assert.False(server.SnowSurfaceForTest(2, 122, 0, out _), "a dyed block is a player's too");
            Assert.True(server.SnowSurfaceForTest(3, 122, 0, out _), "where a player dug, snow lies again");
        }
    }

    [Theory]
    [InlineData(0, 0, 0, false)]
    [InlineData(2, 0, 0, false)]
    [InlineData(2, 0, -2, false)]
    [InlineData(0, 2, 0, false)]
    [InlineData(0, -2, 1, false)]
    [InlineData(3, 0, 0, true)]
    [InlineData(0, 0, 3, true)]
    [InlineData(1, 3, 0, true)]
    public void NoDrift_SettlesWithinTwoBlocksOfAPlayer(int dx, int dy, int dz, bool settles)
    {
        var server = Started(out var repo, "clear");
        using (repo)
        {
            Player(server, 0.5f, 121f, 0.5f); // on the longitude seam: the zone must wrap
            var cell = new Vector3i(dx, 121 + dy, dz);
            server.World.SetBlock(new Vector3i(cell.X, cell.Y - 1, cell.Z), Id("stone"));
            Assert.Equal(settles, server.SnowSurfaceForTest(cell.X, cell.Y + 1, cell.Z, out _));
            if (dx > 0)
            {
                var mirrored = new Vector3i(-dx, cell.Y, cell.Z);
                server.World.SetBlock(new Vector3i(mirrored.X, mirrored.Y - 1, mirrored.Z), Id("stone"));
                Assert.Equal(settles, server.SnowSurfaceForTest(mirrored.X, mirrored.Y + 1, mirrored.Z, out _));
            }
        }
    }

    /// <summary>The real pass in a blizzard: drifts fall on the ground around the player, none on their build and none in the
    /// clear zone.</summary>
    [Fact]
    public void ABlizzard_LeavesTheRoofAndThePlayerAlone()
    {
        var server = Started(out var repo, "blizzard");
        using (repo)
        {
            const int y = 160;
            var stone = Id("stone");
            repo.RunInTransaction(() =>
            {
                for (int x = -12; x <= 12; x++)
                    for (int z = -12; z <= 12; z++)
                    {
                        server.World.SetBlock(new Vector3i(x, y, z), stone, owner: x > 0 ? "Builder" : string.Empty);
                    }
            });
            Player(server, -5.5f, y + 1, 0.5f);

            for (int pass = 0; pass < 60; pass++)
            {
                server.AccumulateSnowForTest();
            }

            var drifts = server.WeatherDepositCellsForTest.Where(c => c.Y == y + 1).ToList();
            Assert.NotEmpty(drifts);
            foreach (var cell in drifts)
            {
                int dx = WorldConstants.WrapDeltaX(cell.X, server.World.Circumference);
                int dz = WorldConstants.WrapDeltaZ(cell.Z, server.World.Circumference);
                Assert.True(dx <= 0, $"a drift on the player's build at {cell}");
                Assert.False(Math.Abs(dx + 6) <= 2 && Math.Abs(dz) <= 2, $"a drift right beside the player at {cell}");
            }
        }
    }
}

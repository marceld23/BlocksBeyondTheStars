// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4835: machines come back faster in Hard Survival (10–20 s and a pause of 5 s after a kill instead of 20–45 s and 10 s),
/// only in a world created with the new pace, and never more of them at once.
/// </summary>
public sealed class HardSurvivalPaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hardpace_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private static SvGameServer Boot(SqliteWorldRepository repo)
    {
        var config = new ServerConfig { WorldName = "pace", Seed = 9, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static void AssertPace(SvGameServer server, double min, double max, double pause)
    {
        var rolls = Enumerable.Range(0, 40).Select(_ => server.RollEnemyRefillIntervalForTest()).ToArray();
        Assert.All(rolls, t => Assert.InRange(t, min, max));
        Assert.True(rolls.Max() - rolls.Min() > (max - min) / 2, $"the refills should vary across {min}–{max} s, got {string.Join(", ", rolls)}");
        Assert.Equal(pause, server.EnemyKillPauseForTest(), 3);
    }

    [Fact]
    public void ANewWorld_HasTheFastPaceInHardSurvivalOnly()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "pace"));
        var server = Boot(repo);

        AssertPace(server, 20, 45, 10);
        server.ApplyWorldModeForTest(WorldModes.Hard);
        AssertPace(server, 10, 20, 5);
        server.ApplyWorldModeForTest(WorldModes.Adventure);
        AssertPace(server, 20, 45, 10);
    }

    [Fact]
    public void AnOlderWorldSetToHard_KeepsItsPace_AndBothHaveTheSameNumberOfMachines()
    {
        int newCap;
        using (var fresh = new SqliteWorldRepository(new SaveGamePaths(_root, "new")))
        {
            var server = Boot(fresh);
            server.ApplyWorldModeForTest(WorldModes.Hard);
            newCap = server.PlanetEnemyCapForTest(1);
        }

        using (var first = new SqliteWorldRepository(new SaveGamePaths(_root, "old")))
        {
            Boot(first).Stop();
            var meta = first.LoadMetadata()!;
            meta.PacingVersion = 0; // a world from before the new pace
            first.SaveMetadata(meta);
        }

        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "old"));
        var old = Boot(repo);
        old.ApplyWorldModeForTest(WorldModes.Hard);
        Assert.Equal(WorldModes.Hard, old.WorldModeForTest());
        AssertPace(old, 20, 45, 10);
        Assert.Equal(newCap, old.PlanetEnemyCapForTest(1));
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4757: the planets moved farther from their star, and a player's station keeps the spot it was stored at in the flight of its
/// launch body. Where a planet came to stand on such a station, the station is moved out of the planet's keep-out shell on load.
/// </summary>
public sealed class StationShellTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shell_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private SqliteWorldRepository Boot(out SvGameServer server)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "shell"));
        var config = new ServerConfig
        {
            WorldName = "shell",
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceGiantWrecks = false,
            Rules = new GameRules { AdminCheats = true, AllowCheatsInSurvival = true },
        };
        server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), repo);
        server.Start();
        return repo;
    }

    private static Vector3f InSceneOf(CelestialBody home, CelestialBody planet, float nearer = 0f)
    {
        (float X, float Z) Spot(CelestialBody b)
        {
            float r = MathF.Sqrt((b.SystemX * b.SystemX) + (b.SystemZ * b.SystemZ));
            return (b.SystemX * (r - nearer) / r, b.SystemZ * (r - nearer) / r);
        }

        var (hx, hz) = Spot(home);
        var (px, pz) = Spot(planet);
        return new Vector3f((px - hx) * SystemBodyLayout.FlightViewScale, 0f, (pz - hz) * SystemBodyLayout.FlightViewScale);
    }

    [Fact]
    public void AStationThatJupiterCameToStandOn_IsMovedOutOnce_AndTheOthersStayWhereTheyAre()
    {
        const float Shell = 121f + SystemBodyLayout.KeepOutMargin; // Jupiter is drawn 242 across
        var half = new Vector3f(6f, 0.5f, 0.5f);
        var stored = new Dictionary<string, Vector3f>();
        Vector3f jupiter;
        using (var repo = Boot(out var server))
        {
            var admin = server.AddLocalPlayer("Ada");
            admin.State.Role = PlayerRole.WorldAdmin;
            server.HandleForTest(admin, new AdminCommandIntent { Command = "reveal_system", StringArg = "sol" });
            var saturn = server.Galaxy.FindBody("sol-saturn")!;
            jupiter = InSceneOf(saturn, server.Galaxy.FindBody("sol-jupiter")!);
            var before = InSceneOf(saturn, server.Galaxy.FindBody("sol-jupiter")!, nearer: 250f);

            // Built 20 units outside Jupiter's old shell, on the side Jupiter moved to.
            float dx = jupiter.X - before.X, dz = jupiter.Z - before.Z, moved = MathF.Sqrt((dx * dx) + (dz * dz));
            Assert.True(moved > 20f, $"Jupiter moved only {moved} units in Saturn's flight");
            stored["pstation:Ada:0"] = new Vector3f(before.X + (dx / moved * (Shell + 20f)), 4f, before.Z + (dz / moved * (Shell + 20f)));
            Assert.True(StationShell.Distance(stored["pstation:Ada:0"], half, jupiter) < 121f, "the case needs a station inside the globe");

            stored["pstation:Ada:1"] = new Vector3f(jupiter.X, 0f, jupiter.Z + Shell + 3f);    // beside Jupiter
            stored["pstation:Ada:2"] = new Vector3f(jupiter.X, 0f, jupiter.Z - Shell + 5f);    // built from outside, a little in the shell
            stored["pstation:Ada:3"] = new Vector3f(12f, 3f, 40f);                             // beside Saturn, the launch planet

            ushort wall = TestContent.Shared.GetBlock("iron_wall")!.NumericId.Value;
            string cells = string.Join(";", Enumerable.Range(0, 12).Select(x => $"{x}:0:0:{wall}"));
            foreach (var (id, at) in stored)
            {
                repo.SaveSpaceStructure(new StoredSpaceStructure
                {
                    Id = id,
                    OwnerId = "Ada",
                    Name = id,
                    Location = "sol-saturn",
                    PosX = at.X,
                    PosY = at.Y,
                    PosZ = at.Z,
                    Boardable = true,
                    Blocks = cells,
                });
            }

            repo.Flush();
        }

        var loaded = Reload();
        var spot = loaded["pstation:Ada:0"];
        Assert.InRange(StationShell.Distance(spot, half, jupiter), Shell + StationShell.Room - 0.1f, Shell + StationShell.Room + 0.1f);
        Assert.Equal(4f, spot.Y);
        foreach (string id in stored.Keys.Where(k => k != "pstation:Ada:0"))
        {
            Assert.Equal(stored[id], loaded[id]);
        }

        Assert.Equal(loaded, Reload()); // the next start moves nothing
    }

    private Dictionary<string, Vector3f> Reload()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        using var repo = Boot(out var server);
        Assert.NotNull(server.Galaxy.FindBody("sol-saturn"));
        var rows = repo.ListSpaceStructures().Where(r => r.Id.StartsWith("pstation:", StringComparison.Ordinal)).ToList();
        Assert.All(rows, r => Assert.Equal("sol-saturn", server.StationHostBodyForTest(r.Id)));
        repo.Flush();
        return rows.ToDictionary(r => r.Id, r => new Vector3f(r.PosX, r.PosY, r.PosZ));
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]        // in the very middle: pushed towards the launch body
    [InlineData(0f, 25f, 0f)]       // above the middle
    [InlineData(-12f, -6f, 20f)]
    [InlineData(33f, 0f, 1f)]
    public void AHullInAShell_ComesOutSideways_AndIsThenClear(float x, float y, float z)
    {
        var planet = new Vector3f(300f, 0f, -120f);
        var half = new Vector3f(15f, 4f, 7f);
        var at = new Vector3f(planet.X + x, y, planet.Z + z);
        var to = StationShell.Clear(at, half, planet, 31f);

        Assert.Equal(y, to.Y);
        Assert.InRange(StationShell.Distance(to, half, planet), 31f + 10f + StationShell.Room - 0.05f, 31f + 10f + StationShell.Room + 0.05f);
        Assert.Equal(to, StationShell.Clear(to, half, planet, 31f));
        if (x == 0f && z == 0f)
        {
            Assert.True((to.X * to.X) + (to.Z * to.Z) < (planet.X * planet.X) + (planet.Z * planet.Z));
        }
    }
}

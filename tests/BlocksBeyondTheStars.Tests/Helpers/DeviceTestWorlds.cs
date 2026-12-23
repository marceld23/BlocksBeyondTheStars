// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using Microsoft.Data.Sqlite;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The worlds the holo computer's and the light switch's tests (#4583, #4587) stand in: a small server on a SQLite
/// save, a builder up in the empty air, and the pilot in the cabin of the parked starter ship.</summary>
internal static class DeviceTestWorlds
{
    internal static SvGameServer Start(string root, string world, GameContent content, RecordingTransport t, out SqliteWorldRepository repo,
        bool starterShip = false, bool flatTerrain = false)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(root, world));
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = starterShip,
            PlaceSettlements = false,
        }.Lean();
        if (flatTerrain)
        {
            config.World.TerrainGeneration = 0; // the classic terrain the keel tests use
        }

        var server = new SvGameServer(config, content, t, repo);
        server.Start();
        return server;
    }

    internal static void Stop(SvGameServer server, SqliteWorldRepository repo)
    {
        server.Stop();
        repo.Dispose();
        SqliteConnection.ClearAllPools();
    }

    internal static void Delete(string root)
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort
        }
    }

    /// <summary>A player up in the air — the cells around are empty and within reach — with 64 of each item.</summary>
    internal static PlayerSession Builder(SvGameServer server, string name, params string[] items)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0, 200, 0);
        EmptyPack(p);
        foreach (string key in items)
        {
            Assert.Equal(0, p.State.Inventory.Add(key, 64, 1024));
        }

        p.State.SuitEnergy = 100f;
        return p;
    }

    internal static void EmptyPack(PlayerSession p)
    {
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }
    }

    /// <summary>The pilot just inside the parked starter ship's rear hatch, and the free cabin cell in front of them.</summary>
    internal static (PlayerSession Pilot, Vector3i Cell) InTheCabin(SvGameServer server)
    {
        var pilot = server.AddLocalPlayer("Pilot");
        EmptyPack(pilot);
        pilot.State.InstantBuild = true;
        var hatch = server.BuildShipStructureForTest("Pilot").DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 1.5f);
        return (pilot, new Vector3i(hatch.X, hatch.Y, hatch.Z + 2));
    }

    /// <summary>One edit of the player's own ship (build, or mine with <paramref name="mine"/>); the refusal, or null.</summary>
    internal static string? Edit(SvGameServer server, RecordingTransport t, PlayerSession who, Vector3i cell, string? item, bool mine = false,
        string structure = "ship:")
    {
        int before = t.Sent.Count;
        server.HandleStructureEditForTest(who.State.PlayerId, new StructureEditIntent
        {
            StructureId = structure + who.State.PlayerId,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            ItemKey = item ?? string.Empty,
            Mine = mine,
        });
        return t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }
}

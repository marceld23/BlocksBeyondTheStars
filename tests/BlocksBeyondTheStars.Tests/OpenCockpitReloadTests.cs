// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4782, #4784: who quits in the open cockpit finds the ship and a safe place in it when the save is opened again.</summary>
public sealed class OpenCockpitReloadTests : IDisposable
{
    private const string Pilot = "Ada";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_dartreload_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    /// <summary>Runs one session on the same save: open, play, quit.</summary>
    private void Session(Action<SvGameServer, PlayerSession> play, bool leaveFirst = false)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "dart"));
        var config = new ServerConfig
        {
            WorldName = "dart",
            Seed = 4152,
            StartPlanet = "crystal", // no air: only the ship keeps the suit full
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            PlaceStarterShip = true,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
        };
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.FreeSpaceFlight = true;
        var server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), repo);
        server.Start();
        try
        {
            play(server, server.AddLocalPlayer(Pilot));
            if (leaveFirst)
            {
                server.DisconnectLocalPlayerForTest(Pilot);
            }
        }
        finally
        {
            server.Stop();
        }
    }

    [Theory]
    [InlineData(false, false)] // on the pad, the world closed
    [InlineData(false, true)]  // on the pad, the player left first
    [InlineData(true, false)]  // standing up in space, the world closed
    [InlineData(true, true)]
    public void AfterQuitting_TheSaveOpensInTheSameShip_WithTheSameSafePlace(bool inSpace, bool leaveFirst)
    {
        string dart = string.Empty;
        Session((server, s) =>
        {
            s.State.AboardShip = true;
            StarDart.Fly(server, s);
            dart = s.ActiveShipId;
            Assert.Equal(StarDart.PlaceIn(server, Pilot), s.State.Position);
            if (inSpace)
            {
                server.EnterSpace(Pilot);
                server.EnterShipInterior(Pilot);
                Assert.StartsWith("shipint:", s.CurrentLocationId);
                Assert.Equal(StarDart.PlaceIn(server, Pilot), s.State.Position);
            }
        }, leaveFirst);

        Session((server, s) =>
        {
            Assert.Equal(dart, s.ActiveShipId);
            Assert.Equal(StarDart.Key, StarDart.ShipOf(s).ShipType);
            Assert.False(server.InSpace(Pilot));
            Assert.False(server.InShipInterior(Pilot));

            var place = StarDart.PlaceIn(server, Pilot);
            Assert.Equal(place, server.HealTank);
            Assert.Equal(place, s.State.Position);
            Assert.False(server.SealedInHullForTest(place));
            s.State.Oxygen = 60f;
            server.RunVoidRescueForTest();
            for (int i = 0; i < 40; i++)
            {
                server.Tick(0.1);
            }

            Assert.Equal(place, s.State.Position);
            Assert.True(s.State.AboardShip);
            Assert.Equal(100f, s.State.Health);
            Assert.True(s.State.Oxygen > 60f, $"the ship fills the tank, oxygen {s.State.Oxygen}");
        });
    }
}

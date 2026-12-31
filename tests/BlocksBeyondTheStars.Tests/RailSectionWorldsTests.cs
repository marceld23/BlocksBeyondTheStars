// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A listed rail line's sections (#3985) with players on two worlds that both have rails. The worlds shared one clock for "look
/// for a section near a player": a world whose line stood already took the look, and the track of the other never came.
/// </summary>
public sealed class RailSectionWorldsTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EveryWorldWithRails_GetsTheTrackNearItsPlayers(bool firstWaits, bool secondWaits)
    {
        string root = Path.Combine(Path.GetTempPath(), "bbts_rail_two_" + Guid.NewGuid().ToString("N"));
        var config = new ServerConfig { WorldName = "rails", Seed = 77, StartPlanet = "jungle", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        using var repo = new SqliteWorldRepository(new SaveGamePaths(root, "rails"));
        var server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), repo);
        server.Start();
        try
        {
            var (here, first) = BesideALine(server, "Here", null, standing: !firstWaits);
            string home = here.CurrentLocationId;
            string system = server.Galaxy.FindBody(home)!.SystemId;
            string other = server.Galaxy.AllBodies().First(b => b.Id != home && b.SystemId == system
                && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType)).Id;
            var (_, second) = BesideALine(server, "There", other, standing: !secondWaits);
            Assert.True(server.ResidentWorldCount >= 2);

            for (int i = 0; i < 1500 && !(Built(first) && Built(second)); i++)
            {
                server.TickForTest(1.0 / 15);
                Thread.Sleep(1); // the chunks come from the background pool
            }

            Assert.True(Built(first), "the first world's track");
            Assert.True(Built(second), "the second world's track");
        }
        finally
        {
            server.Stop();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, recursive: true); } catch { /* best effort */ }
        }
    }

    private static bool Built(SvGameServer.IntercityLineState line) => line.Sections.All(s => s.Built);

    /// <summary>A player high over two pylons of a listed line.</summary>
    private static (PlayerSession Player, SvGameServer.IntercityLineState Line) BesideALine(SvGameServer server, string name, string? travelTo, bool standing)
    {
        var p = server.AddLocalPlayer(name);
        if (travelTo is not null)
        {
            server.Travel(name, travelTo);
            Assert.Equal(travelTo, p.CurrentLocationId);
        }

        p.State.AboardShip = false;
        p.State.GodMode = true;
        p.State.Position = new Vector3f(0.5f, 200f, 0.5f);
        var line = server.AddListedLineForTest(90, new[] { new Vector3i(8, 120, 8), new Vector3i(8, 120, 26) }, standing);
        Assert.Single(line.Sections);
        Assert.Equal(standing, line.Sections[0].Built);
        return (p, line);
    }
}

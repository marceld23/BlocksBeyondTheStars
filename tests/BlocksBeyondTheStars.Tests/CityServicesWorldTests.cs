// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The city services on a real world (#4190, #4191): a fresh world of generation 51 rolls a city whose spaceport the server
/// reads into six landing fields — on one level, three by two, under open sky, closed to building — and both the fields and
/// a visitor's knowledge of the spaceport are there again after a restart. A world of generation 50 has none.
/// </summary>
public sealed class CityServicesWorldTests : IDisposable
{
    /// <summary>A world with one city (found by a seed search over the generated worlds; a kit change may ask for another).</summary>
    private const string Planet = "meadowlands";
    private const long Seed = 12;

    /// <summary>The middles of two neighbouring fields: a square of 17 and a lane of 2.</summary>
    private const int FieldPitch = CityLandingFields.Size + 2;

    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cityworld_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
        catch (UnauthorizedAccessException)
        {
            // best effort
        }
    }

    private SvGameServer Start(string name, int generation, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = Seed,
            StartPlanet = Planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 0.0,
        };
        config.World.TerrainGeneration = generation;
        config.World.Settlements = Frequency.Frequent;
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    [Fact]
    public void AGeneratedCity_HasSixLandingFields_OnOneLevel_UnderOpenSky()
    {
        var server = Start("fields", WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            var fields = server.CityPadSnapshots;
            Assert.Equal(CityLandingFields.PerSpaceport, fields.Count);
            Assert.Single(fields.Select(f => f.Port).Distinct());
            Assert.Single(fields.Select(f => f.City).Distinct());
            Assert.StartsWith(CityLandingFields.KeyPrefix, fields[0].Port, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(fields[0].City));

            // One level apron, three by two, the fields a square and a lane apart.
            Assert.Single(fields.Select(f => f.Cell.Y).Distinct());
            var xs = fields.Select(f => f.Cell.X).Distinct().OrderBy(v => v).ToList();
            var zs = fields.Select(f => f.Cell.Z).Distinct().OrderBy(v => v).ToList();
            Assert.Equal(new[] { 2, 3 }, new[] { xs.Count, zs.Count }.OrderBy(v => v));
            Assert.All(xs.Zip(xs.Skip(1), (a, b) => b - a), d => Assert.Equal(FieldPitch, d));
            Assert.All(zs.Zip(zs.Skip(1), (a, b) => b - a), d => Assert.Equal(FieldPitch, d));

            // Inside the city's box.
            var box = server.SettlementsForTest.Single(s =>
                fields.All(f => f.Cell.X >= s.MinX && f.Cell.X <= s.MaxX && f.Cell.Z >= s.MinZ && f.Cell.Z <= s.MaxZ));
            Assert.False(box.Ruined);

            foreach (var field in fields)
            {
                var c = field.Cell;
                int blocked = 0, floorless = 0;
                for (int dx = -BasePadRules.HalfSize; dx <= BasePadRules.HalfSize; dx++)
                {
                    for (int dz = -BasePadRules.HalfSize; dz <= BasePadRules.HalfSize; dz++)
                    {
                        floorless += server.World.GetBlock(new Vector3i(c.X + dx, c.Y, c.Z + dz)).IsAir ? 1 : 0;
                        for (int dy = 1; dy <= BasePadRules.Clearance; dy++)
                        {
                            blocked += server.World.GetBlock(new Vector3i(c.X + dx, c.Y + dy, c.Z + dz)).IsAir ? 0 : 1;
                        }
                    }
                }

                Assert.True(floorless == 0, $"field {c}: {floorless} columns without a floor");
                Assert.True(blocked == 0, $"field {c}: {blocked} blocks in the landing volume");
                Assert.True(server.BasePadVolumeForTest(new Vector3i(c.X, c.Y + 1, c.Z))); // nobody builds here
                Assert.True(server.BasePadProtectedForTest(c, "Stranger")); // nobody digs the floor away
            }
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    /// <summary>The city's supermarket stands as planned — one vending machine, one parcel station, three to five machines —
    /// and its hall is one closed room with the grocer's post in it: a grocer sells only inside the shop (the credit
    /// market's <c>@srv.craft.shop_only</c>, <c>GameServer.ResolveMarketPlace</c>), and this hall is far bigger than any shop
    /// before it.</summary>
    [Fact]
    public void TheCitysSupermarket_HasItsMachines_AndItsHallIsOneClosedRoomWithTheGrocer()
    {
        var machineIds = new[] { "vending_machine", "return_machine", "poster_machine", "arcade_machine", "parcel_station" }
            .ToDictionary(k => Content.GetBlock(k)!.NumericId.Value, k => k);
        var server = Start("market", WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            var field = server.CityPadSnapshots[0].Cell;
            var (min, groundY, layout) = server.PlannedSettlementsForTest.Single(p =>
                field.X >= p.Min.X && field.X < p.Min.X + p.Layout.Width && field.Z >= p.Min.Z && field.Z < p.Min.Z + p.Layout.Length);

            var machines = new System.Collections.Generic.List<(string Key, Vector3i Cell)>();
            for (int x = 0; x < layout.Width; x++)
            {
                for (int z = 0; z < layout.Length; z++)
                {
                    for (int y = 0; y < layout.Height; y++)
                    {
                        if (machineIds.TryGetValue(layout.Get(x, y, z), out var key))
                        {
                            var cell = new Vector3i(min.X + x, groundY + y, min.Z + z);
                            Assert.Equal(layout.Get(x, y, z), server.World.GetBlock(cell).Value); // it stands in the world
                            machines.Add((key, cell));
                        }
                    }
                }
            }

            Assert.InRange(machines.Count, 3, 5);
            Assert.Equal(machines.Count, machines.Select(m => m.Key).Distinct().Count());
            var vending = Assert.Single(machines, m => m.Key == "vending_machine").Cell;
            Assert.Single(machines, m => m.Key == "parcel_station");

            // A customer beside the vending machine and the grocer's post share one closed room.
            var beside = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }
                .Select(d => new Vector3i(vending.X + d.Item1, vending.Y, vending.Z + d.Item2))
                .First(c => server.World.GetBlock(c).IsAir);
            var customer = new Vector3f(beside.X + 0.5f, beside.Y, beside.Z + 0.5f);
            var post = server.SettlementMarkers.Where(m => m.Type == "grocer")
                .OrderBy(m => Math.Abs(m.Pos.X - vending.X) + Math.Abs(m.Pos.Z - vending.Z)).First().Pos;
            Assert.InRange(Math.Abs(post.X - vending.X) + Math.Abs(post.Z - vending.Z), 0, 24); // the till of this hall
            Assert.True(server.InSameClosedRoomForTest(customer, post), "the supermarket hall is not one closed room with its grocer");
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    [Fact]
    public void TheFields_AndAVisitorsKnowledge_AreThereAgainAfterARestart()
    {
        var server = Start("restart", WorldDescription.CityServicesGeneration, out var repo);
        (string Body, Vector3i Cell, string Port, string City)[] before;
        Vector3f inTheCity;
        string body;
        try
        {
            before = server.CityPadSnapshots.OrderBy(f => f.Cell.X).ThenBy(f => f.Cell.Z).ToArray();
            Assert.Equal(CityLandingFields.PerSpaceport, before.Length);
            var visitor = server.AddLocalPlayer("Visitor");
            body = visitor.CurrentLocationId;
            Assert.Empty(server.CityPadListForTest(visitor, body)); // not been there yet

            inTheCity = new Vector3f(before[0].Cell.X + 0.5f, before[0].Cell.Y + 1, before[0].Cell.Z + 0.5f);
            visitor.State.Position = inTheCity;
            server.TickCityPortVisitsForTest();
            Assert.Equal(CityLandingFields.PerSpaceport, server.CityPadListForTest(visitor, body).Count);
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }

        var again = Start("restart", WorldDescription.CityServicesGeneration, out var repo2);
        try
        {
            Assert.Equal(before, again.CityPadSnapshots.OrderBy(f => f.Cell.X).ThenBy(f => f.Cell.Z).ToArray());

            var visitor = again.AddLocalPlayer("Visitor");
            visitor.State.Position = new Vector3f(inTheCity.X, inTheCity.Y, inTheCity.Z + 3000); // far from the city: known, not found anew
            var pads = again.CityPadListForTest(visitor, body);
            Assert.Equal(CityLandingFields.PerSpaceport, pads.Count);
            Assert.All(pads, p => Assert.Equal(before[0].City, p.BaseName));

            var stranger = again.AddLocalPlayer("Stranger");
            Assert.Empty(again.CityPadListForTest(stranger, body));
        }
        finally
        {
            again.Stop();
            repo2.Dispose();
        }
    }

    [Fact]
    public void AWorldOfTheGenerationBefore_HasNoSpaceport()
    {
        var server = Start("before", WorldDescription.CityServicesGeneration - 1, out var repo);
        try
        {
            Assert.NotEmpty(server.SettlementsForTest);
            Assert.Empty(server.CityPadSnapshots);
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }
}

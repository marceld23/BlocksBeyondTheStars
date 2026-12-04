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
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The cities' landing fields (#4191, #4192): the six fields of a spaceport are public pads addressed by their cell; a
/// player sees and lands on them only after standing in the city; a landing holds a field like any pad; nobody builds on
/// a field or digs its floor away (an admin may); the planet's trader takes a free field near a player.
/// </summary>
public sealed class CityLandingFieldTests : IDisposable
{
    /// <summary>The city's box corner and side.</summary>
    private static readonly Vector3i Corner = new(60, 200, 60);
    private const int Side = 128;

    /// <summary>The fields' floor cells: two rows of three, 19 apart like the module's (a square of 17 and a lane of 2).</summary>
    private static readonly Vector3i[] Fields =
    {
        new(70, 200, 70), new(89, 200, 70), new(108, 200, 70),
        new(70, 200, 89), new(89, 200, 89), new(108, 200, 89),
    };

    private static readonly Vector3f InTheCity = new(150, 201, 150);
    private static readonly Vector3f FarAway = new(900, 201, 900);

    private readonly string _root;
    private readonly GameContent _content;

    public CityLandingFieldTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_cityfields_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
            // best effort
        }
        catch (UnauthorizedAccessException)
        {
            // best effort
        }
    }

    private SvGameServer Started(out SqliteWorldRepository repo, string tag, bool ship = false)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, tag));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig { WorldName = tag, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = ship };
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        server.RegisterSpaceportForTest("Port Vale", Corner, Side, Fields);
        return server;
    }

    private static PlayerSession Player(SvGameServer server, string name, Vector3f at)
    {
        var p = server.AddLocalPlayer(name);
        p.State.Position = at;
        return p;
    }

    [Fact]
    public void ASpaceport_IsOffered_OnlyOnceThePlayerStoodInTheCity()
    {
        var server = Started(out var repo, "visit");
        using (repo)
        {
            var visitor = Player(server, "Visitor", FarAway);
            var stranger = Player(server, "Stranger", FarAway);
            string body = visitor.CurrentLocationId;
            Assert.Equal(CityLandingFields.PerSpaceport, server.CityPadSnapshots.Count);
            Assert.All(server.CityPadSnapshots, p => Assert.Equal("Port Vale", p.City));

            server.TickCityPortVisitsForTest();
            Assert.Empty(server.CityPadListForTest(visitor, body)); // far away: nothing found

            visitor.State.Position = InTheCity;
            server.TickCityPortVisitsForTest();

            var pads = server.CityPadListForTest(visitor, body);
            Assert.Equal(CityLandingFields.PerSpaceport, pads.Count);
            Assert.All(pads, p =>
            {
                Assert.True(p.City && p.Base && !p.Locked && !p.Occupied && !p.Mine);
                Assert.Equal(-1, p.Index);
                Assert.Equal("Port Vale", p.BaseName);
                Assert.Equal(string.Empty, p.OwnerName);
                Assert.Equal((int)BasePadAccess.Everyone, p.Access);
            });
            Assert.Equal(Fields.OrderBy(f => f.X).ThenBy(f => f.Z), pads.Select(p => new Vector3i(p.CellX, p.CellY, p.CellZ)).OrderBy(f => f.X).ThenBy(f => f.Z));
            Assert.Single(pads.Select(p => (p.BaseX, p.BaseY, p.BaseZ)).Distinct()); // one marker in the land chooser
            Assert.Contains(visitor.State.DiscoveredBases, k => k.StartsWith(CityLandingFields.KeyPrefix, StringComparison.Ordinal));

            Assert.Empty(server.CityPadListForTest(stranger, body)); // the other player was never there
        }
    }

    [Fact]
    public void ALanding_HoldsAField_AndOnlyAVisitorMayLand()
    {
        var server = Started(out var repo, "land", ship: true);
        using (repo)
        {
            var pilot = Player(server, "Pilot", InTheCity);
            var guest = Player(server, "Guest", InTheCity);
            var stranger = Player(server, "Stranger", FarAway);
            string body = pilot.CurrentLocationId;
            server.TickCityPortVisitsForTest();

            server.EnterSpace("Stranger");
            server.LandOnBasePadForTest(stranger, Fields[0]); // never been to the city: stays up there
            Assert.Null(server.HeldBasePadForTest(stranger));

            server.EnterSpace("Pilot");
            server.LandOnBasePadForTest(pilot, Fields[1]);
            Assert.Equal(Fields[1], server.HeldBasePadForTest(pilot));
            Assert.Equal(-1, pilot.AssignedPadIndex);
            Assert.InRange(pilot.State.Position.X, Fields[1].X - BasePadRules.HalfSize, Fields[1].X + BasePadRules.HalfSize + 1);
            Assert.InRange(pilot.State.Position.Z, Fields[1].Z - BasePadRules.HalfSize, Fields[1].Z + BasePadRules.HalfSize + 1);
            Assert.True(pilot.State.Position.Y > Fields[1].Y);
            Assert.True(server.CityPadListForTest(pilot, body).Single(p => p.CellX == Fields[1].X && p.CellZ == Fields[1].Z).Mine);
            var seen = server.CityPadListForTest(guest, body).Single(p => p.CellX == Fields[1].X && p.CellZ == Fields[1].Z);
            Assert.True(seen.Occupied);
            Assert.Equal("Pilot", seen.Occupant);

            server.EnterSpace("Guest");
            server.LandOnBasePadForTest(guest, Fields[1]); // taken
            Assert.Null(server.HeldBasePadForTest(guest));
            server.LandOnBasePadForTest(guest, Fields[2]);
            Assert.Equal(Fields[2], server.HeldBasePadForTest(guest));
        }
    }

    [Fact]
    public void NobodyBuildsOnAField_NorDigsItsFloorAway()
    {
        var server = Started(out var repo, "guard");
        using (repo)
        {
            var f = Fields[0];
            Assert.True(server.BasePadVolumeForTest(new Vector3i(f.X + 8, f.Y + 1, f.Z + 8)));
            Assert.True(server.BasePadVolumeForTest(new Vector3i(f.X, f.Y + BasePadRules.Clearance, f.Z)));
            Assert.False(server.BasePadVolumeForTest(new Vector3i(f.X + 9, f.Y + 1, f.Z))); // the lane between two fields
            Assert.False(server.BasePadVolumeForTest(new Vector3i(f.X, f.Y + BasePadRules.Clearance + 1, f.Z)));

            Assert.True(server.BasePadProtectedForTest(f, "Stranger")); // the floor …
            Assert.True(server.BasePadProtectedForTest(new Vector3i(f.X - 8, f.Y - 2, f.Z + 8), "Stranger")); // … and two under it
            Assert.False(server.BasePadProtectedForTest(new Vector3i(f.X, f.Y - 3, f.Z), "Stranger"));
            Assert.False(server.BasePadProtectedForTest(new Vector3i(f.X, f.Y + 1, f.Z), "Stranger")); // what stands on it may be cleared away
            Assert.False(server.BasePadProtectedForTest(f, "Admin", isAdmin: true));
            Assert.False(server.BasePadProtectedForTest(new Vector3i(f.X + 9, f.Y, f.Z), "Stranger")); // the lane is the settlement's own business
        }
    }

    [Fact]
    public void TheTrader_TakesTheFreeFieldNearestAPlayer_AndNoneFarFromEveryone()
    {
        var server = Started(out var repo, "trader", ship: true);
        using (repo)
        {
            var near = Player(server, "Near", new Vector3f(Fields[4].X + 0.5f, 201, Fields[4].Z + 30.5f));
            var far = Player(server, "Far", FarAway);
            Assert.Equal(Fields[4], server.CityFieldForTraderForTest(near, far));
            Assert.Null(server.CityFieldForTraderForTest(far)); // nobody within reach: the trader takes a communal pad
            Assert.Null(server.CityFieldForTraderForTest());

            // A ship on the nearest field: the trader takes the next one.
            var pilot = Player(server, "Pilot", InTheCity);
            server.TickCityPortVisitsForTest();
            server.EnterSpace("Pilot");
            server.LandOnBasePadForTest(pilot, Fields[4]);
            Assert.Equal(Fields[4], server.HeldBasePadForTest(pilot));
            var next = server.CityFieldForTraderForTest(near);
            Assert.NotNull(next);
            Assert.NotEqual(Fields[4], next!.Value);
            Assert.Contains(next.Value, new[] { Fields[3], Fields[5] }); // a neighbour in the same row
        }
    }

    [Fact]
    public void TheFields_AreStoredInTheSave()
    {
        var server = Started(out var repo, "store");
        using (repo)
        {
            string json = repo.LoadNamedBlob("city_pads") ?? string.Empty;
            Assert.Contains("Port Vale", json, StringComparison.Ordinal);
            Assert.Equal(CityLandingFields.PerSpaceport, json.Split("\"Port\"").Length - 1);

            // A world without the city (the settlements were committed anew and hold none): its fields are gone again.
            server.RegisterSpaceportForTest("Nowhere", Corner, Side);
            Assert.Empty(server.CityPadSnapshots);
            Assert.DoesNotContain("Port Vale", repo.LoadNamedBlob("city_pads") ?? string.Empty, StringComparison.Ordinal);
        }
    }
}

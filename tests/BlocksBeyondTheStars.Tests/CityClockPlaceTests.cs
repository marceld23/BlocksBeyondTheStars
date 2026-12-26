// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The clock tower's point and the pharmacy's trade in the place list (#4211, #4212): a <c>clock</c> marker is a point of
/// kind <see cref="PlacePointKinds.Clock"/> at the marker's cell, first in the place's points so the cap never cuts it; a
/// <c>pharmacist</c> marker names the pharmacy among what the place offers — and a place without these markers sends,
/// byte for byte, the list it sent before.
/// </summary>
public sealed class CityClockPlaceTests : IDisposable
{
    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private const string Village = "Clockham";

    /// <summary>More street lanterns than a place sends points (<c>PlacePointCap</c> 64).</summary>
    private const int ManyLamps = 70;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cityclock_" + Guid.NewGuid().ToString("N"));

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

    private static NpcLifeWorld World(string name, Action<ServerConfig>? configure = null)
    {
        var w = new NpcLifeWorld(Content.Value, name, configure: configure);
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 30, NpcLifeWorld.Cz + 20));
        return w;
    }

    private static Vector3f Marker(NpcLifeWorld w, int dx, int dz, int dy = 0)
        => new(NpcLifeWorld.Cx + dx + 0.5f, w.Feet + dy + 0.5f, NpcLifeWorld.Cz + dz + 0.5f);

    /// <summary>A busy place: a market, a tavern, a clinic, a fire, a chimney, two fields, a sign and more lanterns than
    /// the cap — every kind of point there was before the clock, in a fixed order.</summary>
    private static void Dress(NpcLifeWorld w)
    {
        w.Server.AddSettlementMarkerForTest(Village, "vendor", Marker(w, 12, 0));
        w.Server.AddSettlementMarkerForTest(Village, "tavern", Marker(w, -8, 3));
        w.Server.AddSettlementMarkerForTest(Village, "doctor", Marker(w, 3, -9));
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.FireMarker, Marker(w, 2, 2));
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.ChimneyMarker, Marker(w, -8, 5, 6));
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.SignMarker, Marker(w, 12, -2), "fn=market;side=0");
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.FieldMarker, Marker(w, -15, -15), "w=5;l=3");
        for (int i = 0; i < ManyLamps; i++)
        {
            w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.LampMarker, Marker(w, (i % 35) - 17, i < 35 ? 17 : -17));
        }

        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.FieldMarker, Marker(w, 10, 10), "w=4;l=4");
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).Substring(0, 24);

    private static byte[] PlaceBytes(PlaceList list) => NetCodec.Encode(list);

    // ---- nothing moves without a clock ------------------------------------------------------------------------------

    /// <summary>The busy place without a clock, encoded as the client receives it, pinned from the code before the clock
    /// existed — the order and the cut of its points included. The world keeps the generation it was pinned under: the pad stands above
    /// the highest plant around, so a later generation with other plants moves every height in the list.</summary>
    [Fact]
    public void APlaceWithoutAClock_SendsByteForByteTheListOfBefore()
    {
        using var w = World("noclock", c => c.World.TerrainGeneration = WorldDescription.ImplantShopGeneration);
        Dress(w);
        var list = w.Server.PlaceListForTest();
        var place = Assert.Single(list.Places);
        Assert.Equal(64, place.Points.Length); // the cap cut the last lanterns and the second field
        Assert.DoesNotContain(place.Points, p => p.Kind == PlacePointKinds.Clock);
        string hash = Hash(PlaceBytes(list));
        Assert.True(hash == "E00863EEF26F5042DF7FA439", $"place list hash {hash} — re-pin only for a change that is MEANT to move every place list (a new NetPlace field, say)");
    }

    // ---- the clock --------------------------------------------------------------------------------------------------

    [Fact]
    public void AClockPoint_IsFirst_OfKindClock_AtTheMarkersCell_AndTheCapNeverCutsIt()
    {
        using var w = World("clock");
        Dress(w);
        var without = Assert.Single(w.Server.PlaceListForTest().Places).Points;

        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Clock, Marker(w, 1, -1, 22)); // the middle of the tower's head
        var place = Assert.Single(w.Server.PlaceListForTest().Places);

        Assert.Equal(64, place.Points.Length); // the cap holds …
        var clock = place.Points[0]; // … and the clock is in front, though its marker came last
        Assert.Equal(PlacePointKinds.Clock, clock.Kind);
        Assert.Equal((NpcLifeWorld.Cx + 1, w.Feet + 22, NpcLifeWorld.Cz - 1), (clock.X, clock.Y, clock.Z));
        Assert.Single(place.Points, p => p.Kind == PlacePointKinds.Clock);

        // The other points keep their order; the cap took the last of them instead.
        Assert.Equal(without.Take(63).Select(p => (p.X, p.Y, p.Z, p.Kind)), place.Points.Skip(1).Select(p => (p.X, p.Y, p.Z, p.Kind)));
    }

    [Fact]
    public void AQuietPlace_WithAClock_SendsItAmongItsFewPoints()
    {
        using var w = World("quietclock");
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.LampMarker, Marker(w, 3, 3));
        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Clock, Marker(w, -2, 4, 18));
        var place = Assert.Single(w.Server.PlaceListForTest().Places);
        Assert.Equal(new[] { PlacePointKinds.Clock, PlacePointKinds.Lamp }, place.Points.Select(p => p.Kind));
        Assert.Equal((byte)10, PlacePointKinds.Clock); // pinned: the client and older saves of the list agree on it
    }

    [Fact]
    public void TheCityPosts_NameTheirBuildings_AmongWhatThePlaceOffers()
    {
        using var w = World("posttrades");
        w.Server.AddSettlementMarkerForTest(Village, "vendor", Marker(w, 12, 0));
        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Mayor, Marker(w, -5, 5));
        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Pharmacist, Marker(w, 5, -5));
        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Mechanic, Marker(w, -10, -10));
        w.Server.AddSettlementMarkerForTest(Village, CityPosts.Pharmacist, Marker(w, 6, -5)); // a second counter: one entry

        var place = Assert.Single(w.Server.PlaceListForTest().Places);
        Assert.Equal(new[] { "market", CityPosts.TownHallFunction, CityPosts.PharmacyFunction, CityPosts.GarageFunction }, place.Trades);
        Assert.Empty(place.Points); // a post is no effect point
    }

    /// <summary>The places of a real world of generation 51 (no city building can stand there), encoded, pinned from the
    /// code before the clock existed.</summary>
    [Fact]
    public void TheRealPlacesOfAnOlderWorld_AreByteForByteThoseOfBefore()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "places51"));
        var config = new ServerConfig
        {
            WorldName = "places51",
            Seed = 12,
            StartPlanet = "meadowlands",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 0.0,
        };
        config.World.TerrainGeneration = WorldDescription.CityServicesGeneration;
        config.World.Settlements = Frequency.Frequent;
        var server = new SvGameServer(config, Content.Value, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        try
        {
            var list = server.PlaceListForTest();
            Assert.NotEmpty(list.Places);
            string hash = Hash(PlaceBytes(list));
            Assert.True(hash == "D39C51A8F377FC9900A73B82", $"{list.Places.Length} places, {list.Places.Sum(p => p.Points.Length)} points, hash {hash} — re-pin only for a change that is MEANT to move every place list (a new NetPlace field, say)");
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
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
/// The people of the city buildings (#4208, #4211, #4212, #4213): a <c>mayor</c>, <c>pharmacist</c> or <c>mechanic</c>
/// marker of an intact settlement is one resident more — and a settlement without these markers spawns exactly the people
/// it always did.
/// </summary>
public sealed class CityPostsTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cityposts_" + Guid.NewGuid().ToString("N"));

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

    private SvGameServer Start(string name, string planet, long seed, int generation, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = planet,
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

    private static string Hash(System.Collections.Generic.IEnumerable<string> lines)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
        return Convert.ToHexString(bytes).Substring(0, 24);
    }

    // ---- the core requirement: nothing moves where the markers are not ----------------------------------------------

    /// <summary>The whole cast of three real worlds of fixed seeds — every NPC's id, place, role, job, theme, nameplate,
    /// name, prop, look, spots, bed, seat and keys, in spawn order — pinned from the code before the city posts existed.
    /// None of these settlements holds a city post marker, so not one line may move.</summary>
    [Theory]
    [InlineData("meadowlands", 12L, WorldDescription.CityServicesGeneration, 128, "927A9EE9EBD931ED55652289")]
    [InlineData("jungle", 5L, WorldDescription.CityServicesGeneration, 112, "89C9314A570E3E11A0F56A34")]
    [InlineData("meadowlands", 3L, 45, 64, "C9D93C36F07BD661656BE418")]
    public void ASettlementWithoutTheMarkers_SpawnsExactlyThePeopleOfBefore(string planet, long seed, int generation, int count, string pinned)
    {
        var server = Start($"pin_{planet}_{seed}_{generation}", planet, seed, generation, out var repo);
        try
        {
            var settlements = server.SettlementInstancesForTest;
            Assert.DoesNotContain(settlements.SelectMany(s => s.Markers), m => m.Type is "mayor" or "pharmacist" or "mechanic" or "clock");
            var lines = server.NpcFingerprintForTest();
            string hash = Hash(lines);
            Assert.True(lines.Count == count && hash == pinned,
                $"cast of {planet}/{seed}/{generation}: {lines.Count} people, hash {hash} (pinned {count}, {pinned})");
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    // ---- the table -----------------------------------------------------------------------------------------------------

    [Fact]
    public void TheTable_NamesNinePosts_WithTheirNameplatesPropsAndTheDoctorsGoods()
    {
        Assert.Equal(new[] { CityPosts.Mayor, CityPosts.Pharmacist, CityPosts.Mechanic, CityPosts.PoliceOfficer, CityPosts.Waiter, CityPosts.CyborgTrader, CityPosts.Teacher, CityPosts.ScrapDealer, CityPosts.Firefighter },
            CityPosts.All.Select(p => p.Marker));
        Assert.Equal(new[] { CityPosts.MayorNameKey, CityPosts.PharmacistNameKey, CityPosts.MechanicNameKey, CityPosts.PoliceOfficerNameKey, CityPosts.WaiterNameKey, CityPosts.CyborgTraderNameKey, CityPosts.TeacherNameKey, CityPosts.ScrapDealerNameKey, CityPosts.FirefighterNameKey },
            CityPosts.All.Select(p => p.NameKey));
        Assert.Equal("npc.role.mayor", CityPosts.MayorNameKey); // the client's contract
        Assert.Equal("clock", CityPosts.Clock);
        Assert.False(CityPosts.IsPost(CityPosts.Clock));
        Assert.False(CityPosts.IsPost("vendor"));
        Assert.False(CityPosts.TryGet(null, out _));

        var doctor = NpcProfessions.ByJob("doctor")!;
        foreach (var post in CityPosts.All)
        {
            Assert.True(CityPosts.TryGet(post.Marker, out var found));
            Assert.Same(post, found);
            Assert.Same(post, CityPosts.ByJob(post.Job));
            Assert.Null(NpcProfessions.ByMarker(post.Marker)); // not a profession: no post block, item or recipe
            Assert.Equal(post.Trades, post.Theme.Length > 0);
            Assert.Contains(post.Role, new[] { "vendor", "settler" });
        }

        var pharmacist = CityPosts.ByMarker(CityPosts.Pharmacist)!;
        Assert.True(pharmacist.Trades);
        Assert.Equal(doctor.Theme, pharmacist.Theme); // the same goods as the doctor
        Assert.Equal("npc_medkit", pharmacist.Held);
        Assert.NotEmpty(MarketCounters.Of(Content.Market, pharmacist.Theme)!.Sells);
        Assert.False(CityPosts.ByMarker(CityPosts.Mayor)!.Trades);
        Assert.Equal("npc_hammer", CityPosts.ByMarker(CityPosts.Mechanic)!.Held);

        foreach (string locale in new[] { "en", "de" })
        {
            var text = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "locales", locale + ".json"))).RootElement;
            foreach (var post in CityPosts.All)
            {
                Assert.True(text.TryGetProperty(post.NameKey, out var name) && name.GetString()!.Length > 0, $"{locale}: {post.NameKey}");
                Assert.True(text.TryGetProperty(post.ActivityKey, out _), $"{locale}: {post.ActivityKey}");
            }
        }
    }

    // ---- a settlement given the markers ------------------------------------------------------------------------------

    /// <summary>The intact settlement of the world with the most beds left over after its people took theirs.</summary>
    private static string RoomySettlement(SvGameServer server)
        => server.SettlementResidentsForTest
            .OrderByDescending(s => s.Beds - s.Residents.Count(r => r.Role != "child" && r.Bed != null))
            .First().Name;

    /// <summary>Three spots inside the settlement to stand the posts on: its settlers' idle spots (else any marker).</summary>
    private static Vector3f[] PostSpots(SvGameServer server, string settlement)
    {
        var markers = server.SettlementInstancesForTest.Single(s => s.Name == settlement).Markers;
        var spots = markers.Where(m => m.Type == "npc").Select(m => m.Pos).Distinct().ToList();
        spots.AddRange(markers.Select(m => m.Pos).Distinct().Where(p => !spots.Contains(p)));
        return spots.Take(3).ToArray();
    }

    private static string WithoutId(string line) => line.Substring(line.IndexOf('|', StringComparison.Ordinal));

    /// <summary>Who a resident is, whatever bed it sleeps in: the fingerprint's fields from the settlement to the size
    /// (role, job, theme, name, prop, looks) — without the id before them and the spots, the bed and the keys after.</summary>
    private static string WhoOf(string line) => string.Join("|", line.Split('|').Skip(1).Take(14));

    private static string SettlementOf(string line) => line.Split('|')[1];

    /// <summary>Whether the vendor <paramref name="vendorId"/> serves the visitor where they stand, with the doctor's goods
    /// (the pharmacy's counter).</summary>
    private static bool MedicsServe(SvGameServer server, int vendorId)
    {
        var place = server.MarketPlaceForTest("Visitor", vendorId);
        return place.Refusal.Length == 0 && place.Theme == CityPosts.PharmacyTheme;
    }

    [Fact]
    public void ASettlementWithTheMarkers_GetsItsMayorPharmacistAndMechanic_AndEverybodyElseStaysWhoTheyWere()
    {
        var server = Start("posts", "meadowlands", 12, WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            string target = RoomySettlement(server);
            var spots = PostSpots(server, target);
            Assert.Equal(3, spots.Length);
            var visitor = server.AddLocalPlayer("Visitor");
            server.SetCreditsForTest("Visitor", 1000);

            server.RespawnSettlementNpcsForTest(7);
            var before = server.NpcFingerprintForTest();
            Assert.Empty(server.CityPostResidentsForTest);
            visitor.State.Position = spots[1];
            Assert.DoesNotContain(server.NpcSnapshots.Where(n => n.Role == "vendor"), n => MedicsServe(server, n.Id)); // nobody sells it here yet

            server.AddSettlementMarkerForTest(target, CityPosts.Mayor, spots[0]);
            server.AddSettlementMarkerForTest(target, CityPosts.Pharmacist, spots[1]);
            server.AddSettlementMarkerForTest(target, CityPosts.Mechanic, spots[2]);
            server.RespawnSettlementNpcsForTest(7);

            var people = server.CityPostResidentsForTest;
            Assert.Equal(new[] { CityPosts.Mayor, CityPosts.Pharmacist, CityPosts.Mechanic }, people.Select(p => p.Job));
            for (int i = 0; i < 3; i++)
            {
                var person = people[i];
                var post = CityPosts.ByJob(person.Job)!;
                Assert.Equal(target, person.Settlement);
                Assert.Equal(post.Role, person.Role);
                Assert.Equal(post.NameKey, person.NameKey);
                Assert.Equal(post.Held, person.Held);
                Assert.False(string.IsNullOrWhiteSpace(person.Name));
                Assert.NotNull(person.Bed); // the settlement has beds left over: each sleeps in one
                Assert.Equal((spots[i].X, spots[i].Z), (person.Work.X, person.Work.Z)); // at the post by day
                Assert.Contains("#" + person.Job + "@", person.PersonKey, StringComparison.Ordinal); // #2598: <job>@<post cell>
            }

            Assert.Equal(CityPosts.PharmacyTheme, people[1].Theme);
            Assert.Equal(3, people.Select(p => p.Bed).Distinct().Count());
            Assert.Equal(3, people.Select(p => p.PersonKey).Distinct().Count());

            // Everybody else. Every other settlement to the letter (names, looks, beds, posts and keys; only the ids after
            // the three moved up). In the settlement itself the same people in the same order — a keeper's bed is set aside
            // before anybody picks one (#4208), so only where the others sleep may have moved.
            var ids = people.Select(p => p.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|").ToHashSet();
            var after = server.NpcFingerprintForTest().Where(l => !ids.Any(id => l.StartsWith(id, StringComparison.Ordinal))).ToList();
            Assert.Equal(before.Where(l => SettlementOf(l) != target).Select(WithoutId), after.Where(l => SettlementOf(l) != target).Select(WithoutId));
            Assert.Equal(before.Where(l => SettlementOf(l) == target).Select(WhoOf), after.Where(l => SettlementOf(l) == target).Select(WhoOf));
            var otherBeds = after.Where(l => SettlementOf(l) == target).Select(l => l.Split('|')[19]).Where(b => b != "-").ToHashSet();
            Assert.DoesNotContain(people, k => k.Bed is { } b && otherBeds.Contains(FormattableString.Invariant($"{b.X},{b.Y},{b.Z}"))); // nobody shares a keeper's bed

            // The pharmacist sells the doctor's goods to a customer beside them.
            visitor.State.Position = new Vector3f(spots[1].X + 1f, spots[1].Y, spots[1].Z);
            Assert.True(MedicsServe(server, people[1].Id));
            var medpack = server.MarketQuoteForTest("Visitor", people[1].Id).Offers.Single(o => o.Item == "medpack");
            var bought = MarketTestWorld.BuyOn(server, "Visitor", people[1].Id, medpack.Item, medpack.Lot);
            Assert.True(bought.Success, bought.Reason);

            // The same three again from another world generator (a restart re-derives them): their own lanes.
            server.RespawnSettlementNpcsForTest(991);
            Assert.Equal(people.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey)), server.CityPostResidentsForTest.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey)));
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    /// <summary>#4480: a <c>police_officer</c> marker is one resident more — a vendor of the police goods in the old SPS
    /// armour (look <c>sps_police</c>, never the sleeper's), with one of the Guardian weapons, a bed set aside — and the same
    /// officer with the same weapon after a restart.</summary>
    [Fact]
    public void ASettlementWithAPoliceMarker_GetsItsOfficer_InTheOldArmour_WithAGuardianWeapon()
    {
        var server = Start("police", "meadowlands", 12, WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            string target = RoomySettlement(server);
            var spot = PostSpots(server, target)[0];
            server.AddSettlementMarkerForTest(target, CityPosts.PoliceOfficer, spot);
            server.RespawnSettlementNpcsForTest(7);

            var officer = Assert.Single(server.CityPostResidentsForTest);
            Assert.Equal((CityPosts.PoliceOfficer, "vendor", CityPosts.PoliceTheme, CityPosts.PoliceOfficerNameKey, target),
                (officer.Job, officer.Role, officer.Theme, officer.NameKey, officer.Settlement));
            Assert.Contains(officer.Held, CityPosts.PoliceWeapons);
            Assert.NotNull(officer.Bed);
            Assert.Equal((spot.X, spot.Z), (officer.Work.X, officer.Work.Z));
            string line = Assert.Single(server.NpcFingerprintForTest(), l => l.StartsWith(officer.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|", StringComparison.Ordinal));
            Assert.Equal(CityPosts.PoliceOfficerLook, line.Split('|')[12]);
            Assert.Empty(server.SleeperNpcIdsForTest()); // nothing that finds the sleeper by his look finds the officer

            server.RespawnSettlementNpcsForTest(991);
            var again = Assert.Single(server.CityPostResidentsForTest);
            Assert.Equal((officer.Name, officer.Held, officer.Bed, officer.PersonKey), (again.Name, again.Held, again.Bed, again.PersonKey));
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    /// <summary>#4593, #4619, #4682-#4684: a <c>waiter</c>, <c>cyborg_trader</c>, <c>teacher</c>, <c>scrap_dealer</c> or
    /// <c>firefighter</c> marker is one resident more — a vendor of the building's goods (the teacher sells nothing) in the
    /// keeper's look, with the post's tool and a bed set aside — the same person after a restart, and nobody else changes.</summary>
    [Theory]
    [InlineData(CityPosts.Waiter, CityPosts.RestaurantTheme, CityPosts.WaiterNameKey, CityPosts.WaiterLook)]
    [InlineData(CityPosts.CyborgTrader, CityPosts.ImplantShopTheme, CityPosts.CyborgTraderNameKey, CityPosts.CyborgLook)]
    [InlineData(CityPosts.Teacher, "", CityPosts.TeacherNameKey, CityPosts.TeacherLook, "npc_book")]
    [InlineData(CityPosts.ScrapDealer, CityPosts.ScrapTheme, CityPosts.ScrapDealerNameKey, CityPosts.ScrapDealerLook, "npc_hammer")]
    [InlineData(CityPosts.Firefighter, CityPosts.FireTheme, CityPosts.FirefighterNameKey, CityPosts.FirefighterLook)]
    public void ASettlementWithAKeepersMarker_GetsItsKeeper_AndEverybodyElseStaysWhoTheyWere(string marker, string theme, string nameKey, string look, string held = "")
    {
        var server = Start(marker, "meadowlands", 12, WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            string target = RoomySettlement(server);
            var spot = PostSpots(server, target)[0];
            server.RespawnSettlementNpcsForTest(7);
            var before = server.NpcFingerprintForTest();
            server.AddSettlementMarkerForTest(target, marker, spot);
            server.RespawnSettlementNpcsForTest(7);

            var keeper = Assert.Single(server.CityPostResidentsForTest);
            bool trades = theme.Length > 0;
            Assert.Equal((marker, trades ? "vendor" : "settler", trades ? theme : keeper.Theme, nameKey, target, held),
                (keeper.Job, keeper.Role, keeper.Theme, keeper.NameKey, keeper.Settlement, keeper.Held));
            Assert.NotNull(keeper.Bed);
            Assert.Equal((spot.X, spot.Z), (keeper.Work.X, keeper.Work.Z));
            string id = keeper.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|";
            var after = server.NpcFingerprintForTest();
            Assert.Equal(look, Assert.Single(after, l => l.StartsWith(id, StringComparison.Ordinal)).Split('|')[12]);
            Assert.Equal(before.Select(WhoOf), after.Where(l => !l.StartsWith(id, StringComparison.Ordinal)).Select(WhoOf));

            server.RespawnSettlementNpcsForTest(991);
            var again = Assert.Single(server.CityPostResidentsForTest);
            Assert.Equal((keeper.Name, keeper.Bed, keeper.PersonKey), (again.Name, again.Bed, again.PersonKey));
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    [Fact]
    public void ARuinedSettlement_GetsNoneOfThem()
    {
        var server = Start("ruin", "meadowlands", 12, WorldDescription.CityServicesGeneration, out var repo);
        try
        {
            string target = RoomySettlement(server);
            var spots = PostSpots(server, target);
            server.AddSettlementMarkerForTest(target, CityPosts.Mayor, spots[0]);
            server.AddSettlementMarkerForTest(target, CityPosts.Pharmacist, spots[1]);
            server.AddSettlementMarkerForTest(target, CityPosts.Mechanic, spots[2]);
            server.SetSettlementRuinedForTest(target, true);
            server.RespawnSettlementNpcsForTest(7);

            Assert.Empty(server.CityPostResidentsForTest);
            Assert.DoesNotContain(server.NpcJobsForTest, n => n.Settlement == target);
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }
    }

    // ---- end to end: a real city of generation 52 ---------------------------------------------------------------------

    /// <summary>A generation-52 world whose city holds city buildings (found by a seed search over the generated worlds; a
    /// change of the city kits may ask for another seed).</summary>
    private const string CityPlanet = "meadowlands";
    private const long CitySeed = 1;

    [Fact]
    public void AGeneration52City_HasThePeopleOfItsBuildings_AndItsClock_AndKeepsThemAfterARestart()
    {
        var server = Start("city52", CityPlanet, CitySeed, WorldDescription.CityBuildingsGeneration, out var repo);
        (string Job, string Name, Vector3i? Bed, string PersonKey, string Settlement)[] before;
        try
        {
            var posts = server.SettlementInstancesForTest.Where(s => !s.Ruined)
                .SelectMany(s => s.Markers.Where(m => CityPosts.IsPost(m.Type)).Select(m => (s.Name, m.Type, m.Pos))).ToList();
            Assert.NotEmpty(posts);

            var people = server.CityPostResidentsForTest;
            Assert.Equal(posts.Select(p => (p.Name, p.Type)).OrderBy(p => p), people.Select(p => (p.Settlement, p.Job)).OrderBy(p => p));
            foreach (var person in people)
            {
                var post = CityPosts.ByJob(person.Job)!;
                Assert.Equal(post.NameKey, person.NameKey);
                Assert.Equal(post.Held, person.Held);
                Assert.Equal(post.Role, person.Role);
                // #4208: the keeper lives in the building — its bed there was set aside before anybody else picked one.
                Assert.NotNull(person.Bed);
                var bed = person.Bed!.Value;
                double dx = bed.X + 0.5 - person.Work.X, dz = bed.Z + 0.5 - person.Work.Z;
                Assert.True(Math.Sqrt(dx * dx + dz * dz) <= SvGameServer.CityPostBedReach + 1, $"{person.Job}: the bed lies {Math.Sqrt(dx * dx + dz * dz):F1} blocks from the post");
                Assert.Contains(posts, p => p.Type == person.Job && p.Pos.X == person.Work.X && p.Pos.Z == person.Work.Z);
                if (post.Trades)
                {
                    Assert.Equal(CityPosts.PharmacyTheme, person.Theme);
                }
            }

            // The clock tower's point leads its city's points, at the marker's cell.
            var clocks = server.SettlementInstancesForTest.Where(s => !s.Ruined)
                .SelectMany(s => s.Markers.Where(m => m.Type == CityPosts.Clock).Select(m => (s.Name, m.Pos))).ToList();
            foreach (var group in clocks.GroupBy(c => c.Name))
            {
                var place = Assert.Single(server.PlaceListForTest().Places, p => p.Name == group.Key);
                var expected = group.Select(c => c.Pos.ToBlock()).Select(c => (c.X, c.Y, c.Z)).ToList();
                Assert.Equal(expected, place.Points.Take(expected.Count).Select(p => (p.X, p.Y, p.Z)));
                Assert.All(place.Points.Take(expected.Count), p => Assert.Equal(PlacePointKinds.Clock, p.Kind));
                Assert.Equal(expected.Count, place.Points.Count(p => p.Kind == PlacePointKinds.Clock));
            }

            before = people.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey, p.Settlement)).ToArray();
        }
        finally
        {
            server.Stop();
            repo.Dispose();
        }

        var again = Start("city52", CityPlanet, CitySeed, WorldDescription.CityBuildingsGeneration, out var repo2);
        try
        {
            Assert.Equal(before, again.CityPostResidentsForTest.Select(p => (p.Job, p.Name, p.Bed, p.PersonKey, p.Settlement)).ToArray());
        }
        finally
        {
            again.Stop();
            repo2.Dispose();
        }
    }
}

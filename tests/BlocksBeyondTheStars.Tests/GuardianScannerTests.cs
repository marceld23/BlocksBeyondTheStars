// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Guardian scanner (ship scanner tier 4, #4437): a planet scan counts the structures that stand in the open on a body
/// somebody has visited — from the pinned placement records, without loading the world — and leaves out what the player is
/// meant to find; a body nobody has been on says so. The landing chooser's pad list carries the body's settlements and
/// cities. Below tier 4 the report and the pad list are what they were.
/// </summary>
public sealed class GuardianScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guardianscan_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    private (SvGameServer Server, RecordingTransport Transport, BlocksBeyondTheStars.GameServer.PlayerSession Pilot) Started(string name, string scanner)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var config = new ServerConfig { WorldName = name, Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        var pilot = server.AddLocalPlayer("Surveyor");
        pilot.State.AboardShip = true;
        Fit(server, scanner);
        return (server, transport, pilot);
    }

    /// <summary>Leaves exactly one scanner module on the ship (none = the cockpit's tier 1).</summary>
    private static void Fit(SvGameServer server, string scanner)
    {
        server.Ship.Modules.RemoveAll(m => m is "planet_scanner" or "quantum_scanner" or "guardian_scanner");
        if (scanner.Length > 0)
        {
            server.Ship.Modules.Add(scanner);
        }
    }

    /// <summary>A surveyable body of the home system other than the home body — nobody has been on it yet.</summary>
    private CelestialBody Neighbour(SvGameServer server)
    {
        string home = server.ActiveLocationId;
        string system = server.Galaxy.FindBody(home)!.SystemId;
        return server.Galaxy.AllBodies().First(b => b.SystemId == system && b.Id != home && !string.IsNullOrEmpty(b.PlanetType)
            && _content.Planets.TryGetValue(b.PlanetType!, out var t) && !t.Void);
    }

    private static StructurePlacementRecord Rec(string body, string kind, int index, bool placed = true, string template = "",
        bool? ruined = null, string name = "", int x = 0, int z = 0)
        => new()
        {
            LocationId = body,
            Kind = kind,
            Index = index,
            Placed = placed,
            Template = template,
            Ruined = ruined,
            Name = name,
            X = x,
            Z = z,
        };

    /// <summary>Pins a body's structures as its first load would: two settlements, a city, a ruined settlement, a skipped
    /// settlement, a factory, a lost civilization's site — and the hidden kinds (a vault, chests, a data cube, the Guardian
    /// core, a buried ruin, a unique site, a Sounder site, a text tablet, a rail line) plus one kind nobody has decided.</summary>
    private static void PinStructures(SvGameServer server, string body)
    {
        var meta = server.Metadata;
        meta.StructureCounts[body + "|settlement"] = 5;
        meta.Placements.AddRange(new[]
        {
            Rec(body, "settlement", 0, name: "Ashford", x: 100, z: 40),
            Rec(body, "settlement", 1, name: "Brookvale", x: -300, z: -20),
            Rec(body, "settlement", 2, template: "city:gds", name: "Harbour City", x: 500, z: 10),
            Rec(body, "settlement", 3, ruined: true, name: "Old Hollow"),
            Rec(body, "settlement", 4, placed: false),
            Rec(body, "factory", 0, name: "factory_0"),
            Rec(body, "civ:labyrinth_builders", 0),
            Rec(body, "vault", 0),
            Rec(body, "chest", 0),
            Rec(body, "chest", 1),
            Rec(body, "datacube", 0),
            Rec(body, "guardian_core", 0),
            Rec(body, "underground", 0),
            Rec(body, "unique:observatory", 0),
            Rec(body, "sounder:mirun", 0),
            Rec(body, "text_tablet", 0),
            Rec(body, "rail_line", 0),
            Rec(body, "something_new", 0),
        });
    }

    private static readonly string[] HiddenKinds =
    {
        "vault", "vault_frontier", "chest", "datacube", "guardian_core", "underground", "unique", "sounder", "text_tablet", "rail_line",
    };

    private static LandingPadList PadList(SvGameServer server, RecordingTransport transport, BlocksBeyondTheStars.GameServer.PlayerSession pilot, string body)
    {
        transport.Sent.Clear();
        server.RequestLandingPadsForTest(pilot, body);
        return transport.Sent.Where(x => x.Conn == pilot.ConnectionId).Select(x => x.Msg).OfType<LandingPadList>().Last(l => l.BodyId == body);
    }

    [Fact]
    public void Strength4_OnAVisitedBody_CountsTheShownKinds_AndNoneOfTheHidden()
    {
        var (server, _, _) = Started("visited", "guardian_scanner");
        var body = Neighbour(server);
        PinStructures(server, body.Id);

        var report = server.PlanetScanForTest("Surveyor", body.Id, out string reason);
        Assert.True(report != null, reason);
        Assert.Equal(4, report!.Tier);
        Assert.True(report.SitesKnown);
        Assert.True(report.SitesVisited);
        // In the order of data/scan_structures.json; the skip record, the hidden kinds and the undecided kind stay out.
        Assert.Equal(new[] { ("city", 1), ("settlement", 2), ("ruin", 1), ("factory", 1), ("civ", 1) },
            report.Sites.Select(s => (s.Kind, s.Count)).ToArray());
    }

    [Fact]
    public void Strength4_OnTheHomeBody_ListsWhatItsFirstLoadStamped_WithoutAHiddenKind()
    {
        var (server, _, _) = Started("home", "guardian_scanner");
        string home = server.ActiveLocationId;

        var report = server.PlanetScanForTest("Surveyor", home, out string reason);
        Assert.True(report != null, reason);
        Assert.True(report!.SitesVisited, "the world the server started on was loaded, so its structures are pinned");
        var expected = _content.StructureScan.Count(server.Metadata.Placements, home);
        Assert.Equal(expected, report.Sites.Select(s => (s.Kind, s.Count)).ToList());
        Assert.All(report.Sites, s => Assert.DoesNotContain(s.Kind, HiddenKinds));
        Assert.All(report.Sites, s => Assert.True(s.Count > 0));
    }

    [Fact]
    public void Strength4_OnABodyNobodyHasVisited_SaysSo()
    {
        var (server, _, _) = Started("unvisited", "guardian_scanner");
        var body = Neighbour(server);
        Assert.False(StructureScanRules.Visited(server.Metadata, body.Id));

        var report = server.PlanetScanForTest("Surveyor", body.Id, out string reason);
        Assert.True(report != null, reason);
        Assert.True(report!.SitesKnown);
        Assert.False(report.SitesVisited);
        Assert.Empty(report.Sites);
        Assert.False(StructureScanRules.Visited(server.Metadata, body.Id), "the scan never loads the world");
    }

    [Theory]
    [InlineData("")]
    [InlineData("planet_scanner")]
    [InlineData("quantum_scanner")]
    public void BelowStrength4_TheReportCarriesNoStructureBlock(string scanner)
    {
        var (server, _, _) = Started("below_" + (scanner.Length == 0 ? "cockpit" : scanner), scanner);
        var body = Neighbour(server);
        PinStructures(server, body.Id);

        var report = server.PlanetScanForTest("Surveyor", body.Id, out string reason);
        Assert.True(report != null, reason);
        Assert.True(report!.Tier < 4);
        Assert.False(report.SitesKnown);
        Assert.False(report.SitesVisited);
        Assert.Empty(report.Sites);

        // The rest of the report is the tier-3 one: the Guardian scanner adds the block and nothing else.
        if (scanner == "quantum_scanner")
        {
            Fit(server, "guardian_scanner");
            var guardian = server.PlanetScanForTest("Surveyor", body.Id, out _)!;
            Assert.Equal(report.Rows.Select(r => (r.Topic, r.ValueKey, r.DetailKey, r.Extra, r.Level)),
                guardian.Rows.Select(r => (r.Topic, r.ValueKey, r.DetailKey, r.Extra, r.Level)));
            Assert.Equal(report.Ores.Select(o => (o.Block, o.Abundance)), guardian.Ores.Select(o => (o.Block, o.Abundance)));
            Assert.Equal(report.DataCaches, guardian.DataCaches);
        }
    }

    [Fact]
    public void TheLandingPadList_CarriesTheSettlementsAndCities_OnlyWithStrength4()
    {
        var (server, transport, pilot) = Started("landing", "guardian_scanner");
        var body = Neighbour(server);
        PinStructures(server, body.Id);

        var list = PadList(server, transport, pilot, body.Id);
        var sites = list.Sites.OrderBy(s => s.Name, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Ashford", "Brookvale", "Harbour City" }, sites.Select(s => s.Name));
        Assert.Equal(new[] { "settlement", "settlement", "city" }, sites.Select(s => s.Kind));
        Assert.Equal((100, 40), (sites[0].X, sites[0].Z)); // a settlement without a recorded footprint: its origin
        int half = CityLayoutSpec.Default.Footprint / 2;
        Assert.Equal((500 + half, 10 + half), (sites[2].X, sites[2].Z)); // a classic city: the middle of its grid

        Fit(server, "quantum_scanner");
        Assert.Empty(PadList(server, transport, pilot, body.Id).Sites);
        Fit(server, string.Empty);
        Assert.Empty(PadList(server, transport, pilot, body.Id).Sites);
    }

    [Fact]
    public void TheLandingPadList_CarriesNoSites_ForAnUnvisitedBody_OrAnotherStarSystem()
    {
        var (server, transport, pilot) = Started("landing_none", "guardian_scanner");
        var body = Neighbour(server);
        Assert.Empty(PadList(server, transport, pilot, body.Id).Sites);

        string system = server.Galaxy.FindBody(server.ActiveLocationId)!.SystemId;
        var far = server.Galaxy.AllBodies().First(b => b.SystemId != system && !string.IsNullOrEmpty(b.PlanetType)
            && _content.Planets.TryGetValue(b.PlanetType!, out var t) && !t.Void);
        PinStructures(server, far.Id);
        Assert.Empty(PadList(server, transport, pilot, far.Id).Sites); // the scan reaches this star system only
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

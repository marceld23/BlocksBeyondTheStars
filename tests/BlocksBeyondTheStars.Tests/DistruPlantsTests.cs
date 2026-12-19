// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4446: the DISTRU-Corporation's two plants on Toxica-Maxima — the reactor plant (hall, cooling towers, chimney, pipe
/// bridge, tanks, the DISTRU counter) and the filter plant (scrubber towers, settling basins, control building). Both are
/// FIXED landmarks of every Toxica-Maxima of terrain generation 56 or later, intact, protected and staffed by crews in the
/// <c>distru_worker</c> look who talk as DISTRU workers; the counter sells the <c>distru</c> assortment and the two DISTRU
/// blueprints in turn. A Toxica-Maxima of generation 55 or older carries exactly the landmark it carried before.
/// </summary>
public sealed class DistruPlantsTests : IDisposable
{
    private const string Reactor = "distru_reactor_plant";
    private const string Filter = "distru_filter_plant";
    private const string Toxica = "toxica_maxima";
    private const string Theme = "distru";
    private const string Look = "distru_worker";

    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Fresh());

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_distru_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _output;

    public DistruPlantsTests(ITestOutputHelper output) => _output = output;

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private static StructureTemplate Template(string key)
        => Shipped.Value.Landmarks.SingleOrDefault(l => l.Key == key) ?? throw new Xunit.Sdk.XunitException($"no landmark {key}");

    private static List<(string Type, Dictionary<string, string> Settings)> Markers(StructureTemplate t)
        => t.Cells.Where(c => c.Kind == "marker").Select(c => (c.Id, Settings(c.Config))).ToList();

    private static Dictionary<string, string> Settings(string? config) => (config ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : string.Empty, StringComparer.Ordinal);

    private static Dictionary<string, string> Locale(string locale)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "locales", locale + ".json")))!;

    // ---------------------------------------------------------------- the content

    /// <summary>Both plants load cleanly, are gated to generation 56, fixed on Toxica-Maxima (reactor first) and named for no
    /// other type, stand intact and protected, are named and described in English and German, keep their cell budgets, have
    /// doors, and carry their crews — five in the reactor plant with the counter's keeper, four in the filter plant.</summary>
    [Fact]
    public void ThePlants_AreGatedTo56_FixedOnToxica_IntactProtectedAndStaffed()
    {
        var content = Shipped.Value;
        Assert.Equal(new[] { (0, Reactor), (1, Filter) }, content.FixedLandmarksFor(content.GetPlanet(Toxica)).Select(f => (f.Index, f.Template.Key)));
        var en = Locale("en");
        var de = Locale("de");
        foreach (var (key, maxCells, crew) in new[] { (Reactor, 120_000, 5), (Filter, 60_000, 4) })
        {
            var t = Template(key);
            Assert.True(t.Landmark);
            Assert.Empty(LandmarkRules.Problems(t));
            Assert.Equal(WorldDescription.WreckSignsGeneration, t.MinTerrainGeneration);
            Assert.Equal(new[] { Toxica }, t.PlanetTypes);
            Assert.False(LandmarkRules.IsRuin(t), key);
            Assert.Equal(LandmarkRules.ProtectionProtected, LandmarkRules.ProtectionOf(t));
            Assert.True(TemplateBody.CellCount(t) <= maxCells, $"{key}: {TemplateBody.CellCount(t)} cells, the budget is {maxCells}");
            foreach (var table in new[] { en, de })
            {
                Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault($"landmark.{key}.name")), key);
                Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault($"landmark.{key}.desc")), key);
            }

            var markers = Markers(t);
            Assert.Contains(markers, m => m.Type.StartsWith("door_", StringComparison.Ordinal));
            var workers = markers.Where(m => m.Type == "npc").ToList();
            Assert.Equal(crew, workers.Count);
            Assert.All(workers, w => Assert.Equal((Look, Look), (w.Settings["look"], w.Settings["job"])));
        }

        var keeper = Assert.Single(Markers(Template(Reactor)), m => m.Type == "vendor");
        Assert.Equal((Theme, Look), (keeper.Settings["theme"], keeper.Settings["look"]));
        Assert.DoesNotContain(Markers(Template(Filter)), m => m.Type == "vendor");
    }

    /// <summary>The DISTRU counter: filters, polymer and the like, every lot its own (the travelling merchant never carries
    /// them), and the two DISTRU blueprints of its own list — valid, priced, not hidden. The crew's talk is matched by their
    /// job, and every line of it reads in English and German.</summary>
    [Fact]
    public void TheCounter_AndTheCrewsTalk_AreData()
    {
        var content = Shipped.Value;
        var counter = MarketCounters.Of(content.Market, Theme);
        Assert.NotNull(counter);
        Assert.NotEmpty(counter!.Sells);
        Assert.All(counter.Sells, o => Assert.True(o.Exclusive, o.Item));
        Assert.Contains(counter.Sells, o => o.Item == "polymer");
        Assert.Equal(new[] { "distru_suit", "atom_blaster" }, counter.BlueprintKeys);
        content.Validate(); // the market check: every blueprint of the list known, priced and not hidden

        var dialog = Assert.Single(content.Dialogs, d => d.Key == Look);
        Assert.Equal(Look, dialog.Job);
        var keys = dialog.Nodes.SelectMany(n => new[] { n.PromptKey }.Concat(n.Choices.SelectMany(c => new[] { c.TextKey, c.ResponseKey })))
            .Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.Ordinal).ToList();
        Assert.True(keys.Count >= 10, "the crew has something to say");
        foreach (var table in new[] { Locale("en"), Locale("de") })
        {
            Assert.All(keys, k => Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault(k)), k));
            Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault("npc.role.distru_worker")));
            Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault("npc.role.distru_vendor")));
        }
    }

    // ---------------------------------------------------------------- on a world

    private SvGameServer Start(GameContent content, string name, long seed, int generation)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = Toxica,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 1.0,
        };
        config.World.TerrainGeneration = generation;
        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private static List<string> Collisions(SvGameServer server)
        => server.FootprintCollisionsForTest().Select(c => $"{c.A.Kind}@{c.A.Cx},{c.A.Cz} × {c.B.Kind}@{c.B.Cx},{c.B.Cz}").ToList();

    /// <summary>
    /// A Toxica-Maxima of generation 55 carries no DISTRU plant, and exactly what it carried before the plants existed: the
    /// same landmark records, the same landmark (key, place, turn) and the same factories as a world booted from content
    /// without the plants (the Toxica list cleared, both templates gone).
    /// </summary>
    [Theory]
    [Trait("Category", "Slow")] // two Toxica boots per seed
    [InlineData(20261218L)]
    [InlineData(7L)]
    public void AToxicaOf55_CarriesNoPlant_AndExactlyWhatItCarriedBefore(long seed)
    {
        const int Generation = WorldDescription.WreckSignsGeneration - 1;
        string s = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var before = TestContent.Fresh();
        before.GetPlanet(Toxica)!.FixedLandmarks.Clear();
        before.SetLandmarks(before.Landmarks.Where(l => l.Key is not (Reactor or Filter)).ToList());

        var old = Start(before, "distru_before_" + s, seed, Generation);
        var then = Snapshot(old);
        old.Stop();

        var now = Start(Shipped.Value, "distru_now_" + s, seed, Generation);
        var nowSnapshot = Snapshot(now);
        Assert.DoesNotContain(now.LandmarksForTest, l => l.Key is Reactor or Filter);
        Assert.DoesNotContain(now.NpcPostsForTest, n => n.Look == Look);
        now.Stop();

        _output.WriteLine($"seed {seed}: {then.Landmarks}; {then.Factories}");
        Assert.Equal(then, nowSnapshot);
    }

    private static (string Records, string Landmarks, string Factories) Snapshot(SvGameServer server)
    {
        string records = string.Join("; ", server.PlacementRecordsForTest.Where(r => r.Kind == LandmarkRules.RecordKind)
            .OrderBy(r => r.Index).Select(r => $"{r.Index}:{r.Template}:{r.Placed}:{r.X},{r.Z}:{r.GroundY}:{r.Seat}"));
        string landmarks = string.Join("; ", server.LandmarksForTest.Select(l => $"{l.Key}@{l.Origin}/{l.Layout.Turns}"));
        string factories = string.Join("; ", server.FootprintsForTest.Where(f => f.Kind == StructureTypeRules.Factory)
            .Select(f => $"{f.Cx},{f.Cz}"));
        return (records, landmarks, factories);
    }

    /// <summary>
    /// A fresh Toxica-Maxima of generation 56 carries both plants under records 0 and 1, on two seats, clear of its factories
    /// and of each other (no two boxes of the footprint registry overlap), intact and protected. The reactor plant's keeper
    /// sells the <c>distru</c> counter; every resident of both wears the closed yellow suit and talks as a DISTRU worker; the
    /// counter has one of its two blueprints on offer every day, in turn.
    /// </summary>
    [Theory]
    [Trait("Category", "Slow")] // a Toxica boot with two big landmarks per seed
    [InlineData(20261218L)]
    [InlineData(7L)]
    [InlineData(4446L)]
    public void EveryToxicaOf56_CarriesBothPlants_ClearOfItsFactories_StaffedByTheCrews(long seed)
    {
        string s = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var server = Start(Shipped.Value, "distru_" + s, seed, WorldDescription.WreckSignsGeneration);
        Assert.Equal(new[] { Reactor, Filter }, server.LandmarksForTest.Select(l => l.Key));
        var records = server.PlacementRecordsForTest.Where(r => r.Kind == LandmarkRules.RecordKind).OrderBy(r => r.Index).ToList();
        Assert.Equal(new[] { (0, Reactor, true), (1, Filter, true) }, records.Select(r => (r.Index, r.Template, r.Placed)));
        Assert.NotEqual(server.LandmarksForTest[0].Origin, server.LandmarksForTest[1].Origin);
        Assert.All(server.LandmarksForTest, l => Assert.False(l.Layout.Ruined, l.Key));
        Assert.All(server.LandmarksForTest, l => Assert.True(l.Protected, l.Key));

        var boxes = server.FootprintsForTest;
        Assert.Equal(2, boxes.Count(f => f.Kind == StructureTypeRules.Landmark));
        Assert.Contains(boxes, f => f.Kind == StructureTypeRules.Factory);
        var collisions = Collisions(server);
        Assert.True(collisions.Count == 0, "footprints overlap: " + string.Join("; ", collisions));

        var keeper = Assert.Single(server.LandmarkResidentsForTest(Reactor), r => r.Role == "vendor");
        Assert.Equal(Theme, keeper.Theme);
        foreach (var (key, crew) in new[] { (Reactor, 5), (Filter, 4) })
        {
            var residents = server.LandmarkResidentLooksForTest(key);
            Assert.All(residents, r => Assert.Equal(Look, r.Look));
            Assert.Equal(crew, residents.Count(r => r.Job == Look && r.NameKey == "npc.role.distru_worker"));
        }

        var offers = Enumerable.Range(0, 4).Select(day => server.OwnBlueprintOnOfferForTest(Theme, "reactor_" + s, day)).ToList();
        Assert.Equal(new[] { "atom_blaster", "distru_suit" }, offers.Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(Enumerable.Range(0, 3), d => Assert.NotEqual(offers[d], offers[d + 1])); // in turn, day by day

        _output.WriteLine($"seed {seed}: " + string.Join(", ", server.LandmarksForTest.Select(l => $"{l.Key}@{l.Origin}/{l.Layout.Turns}")) +
                          $"; {boxes.Count(f => f.Kind == StructureTypeRules.Factory)} factories");
        server.Stop();
    }
}

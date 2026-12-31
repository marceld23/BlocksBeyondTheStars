// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Placement goldens of a current-generation world (#4299). <see cref="StructurePlacementGoldenTests"/> pins terrain
/// generations up to 37; these cases pin generation 53 — the planned settlements (#3584), the site rules of the first ring
/// (#3564) and the wider best-fit rings of the guaranteed search, which the wet start worlds below all reach. A fresh world
/// is booted through the real <see cref="SvGameServer"/>, and what its start body holds afterwards is fingerprinted in five
/// parts, so a failure names what moved:
/// <list type="number">
/// <item><b>records</b> — every placement record of the body, every field the search and the planner decide (the plan
/// without its packed column heights: the deflate stream is not guaranteed byte-identical across runtimes, and the
/// heights reach the save as block edits anyway);</item>
/// <item><b>features</b> — the body's stamped-feature keys;</item>
/// <item><b>loot</b> — the save's generated-loot keys;</item>
/// <item><b>pads</b> — the body's pinned landing pads (every structure search starts from pad 0);</item>
/// <item><b>edits</b> — every block edit the boot wrote on the body, block by key.</item>
/// </list>
/// The same save is booted a second time and must show the same parts. Every hashed value is an integer or a string; the
/// terrain underneath runs through <c>Math.Sin/Cos</c> like every terrain golden, so a Linux-only value would go into
/// <see cref="LinuxPins"/> if CI ever disagreed. A deliberate change of the generation-53 output re-pins from the computed
/// table in the failure message; a speed-up of the placement search must never need that.
/// </summary>
public sealed class CurrentGenerationPlacementGoldenTests : IDisposable
{
    private const int Generation = WorldDescription.HivesAndGemsGeneration; // 53

    private static readonly GameContent Content = TestContent.Shared;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_placegolden53_" + Guid.NewGuid().ToString("N"));

    private readonly ITestOutputHelper _output;

    public CurrentGenerationPlacementGoldenTests(ITestOutputHelper output) => _output = output;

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
    }

    /// <summary>Wet start worlds where the first ring fails for some structures and the wider rings seat them (each has a
    /// stilts seat, which only the wider rings give). A first boot took 10–16 s when these pins were taken (the settlement
    /// search and the landing-pad search), so the cases are Slow: they run on every push to main, and locally with
    /// <c>--filter FullyQualifiedName~CurrentGenerationPlacementGoldenTests</c>.
    /// <para>The frozen ocean (#4307) seats a buried landmark that takes only dry, flat or sloped ground: every candidate of
    /// the rings is a refused style there, so its seat comes from the terminal sweep — the path the style bound prunes.</para></summary>
    [Theory]
    [Trait("Category", "Slow")]
    [InlineData("varied", 4242L)]
    [InlineData("varied", 1L)]
    [InlineData("jungle", 1L)]
    [InlineData("frozen_ocean", 20260903L)]
    public void AFreshWetStartWorld_PlacesThePinnedStructures_AndReplaysThem(string planet, long seed)
    {
        string name = $"{planet}_{seed}";
        var first = BootAndCapture(name, planet, seed);
        var second = BootAndCapture(name, planet, seed);
        Assert.Equal(first.Location, second.Location);

        var moved = first.Parts().Zip(second.Parts()).Where(p => p.First.Hash != p.Second.Hash).Select(p => p.First.Part).ToList();
        _output.WriteLine($"{name}:\n{first.Summary}\n  replay: {(moved.Count == 0 ? "identical" : "differs in " + string.Join(", ", moved))}");
        StructureGoldens.AssertPinned("placement (generation 53) " + name, Pins,
            first.Parts().Select(p => ($"{name}:{p.Part}", p.Hash)).ToList(), LinuxPins, scope: name + ":", note: first.Summary);
        Assert.True(moved.Count == 0, $"{name}: the second boot of the same save changed the {string.Join(", ", moved)}.\n"
            + $"first boot:\n{first.Summary}\nsecond boot:\n{second.Summary}");
    }

    /// <summary>What one boot left on the start body, fingerprinted part by part.</summary>
    private sealed record Snapshot(string Location, ulong Records, ulong Features, ulong Loot, ulong Pads, ulong Edits, string Summary)
    {
        public IEnumerable<(string Part, ulong Hash)> Parts()
        {
            yield return ("records", Records);
            yield return ("features", Features);
            yield return ("loot", Loot);
            yield return ("pads", Pads);
            yield return ("edits", Edits);
        }
    }

    /// <summary>Boots the save (fresh the first time, a reload afterwards), captures the start body's metadata parts, stops
    /// the server and reads the body's block edits back from the save.</summary>
    private Snapshot BootAndCapture(string name, string planet, long seed)
    {
        var paths = new SaveGamePaths(_root, name);
        var clock = Stopwatch.StartNew();
        string location;
        WorldMetadata meta;
        string settlements;
        using (var repo = new SqliteWorldRepository(paths))
        {
            var config = new ServerConfig
            {
                WorldName = name,
                Seed = seed,
                StartPlanet = planet,
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = false,
            };
            config.World.TerrainGeneration = Generation;
            var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
            try
            {
                server.Start();
                meta = server.Metadata;
                location = meta.ActiveLocationId;
                settlements = string.Join(",", server.SettlementTiersForTest);
            }
            finally
            {
                server.Stop();
            }
        }

        var records = meta.Placements.Where(r => r.LocationId == location).ToList();
        string prefix = location + "|";
        var features = meta.StampedFeatures.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        var loot = meta.GeneratedLoot.ToList(); // the save's whole ledger: its keys do not all carry the location
        string pads = meta.BodyLandingPads.TryGetValue(location, out var p) ? p : string.Empty;
        ulong edits = ReadEdits(paths.DatabaseFile, location, out int editCount);
        string summary = $"  location: {location}\n"
                         + "  records: " + string.Join(", ", records.GroupBy(r => r.Kind).OrderBy(g => g.Key, StringComparer.Ordinal)
                             .Select(g => $"{g.Key}×{g.Count()}({g.Count(r => r.Placed)} placed)")) + "\n"
                         + "  seats: " + string.Join(", ", records.Where(r => r.Placed).GroupBy(r => r.Seat).OrderBy(g => g.Key, StringComparer.Ordinal)
                             .Select(g => $"{g.Key}×{g.Count()}")) + "\n"
                         + $"  settlements: {settlements}\n  features: {features.Count}  loot: {loot.Count}  edits: {editCount}\n"
                         + $"  boot: {clock.ElapsedMilliseconds} ms";
        return new Snapshot(location, StructureGoldens.Strings(Content, records.Select(RecordLine)), StructureGoldens.Strings(Content, features),
            StructureGoldens.Strings(Content, loot), StructureGoldens.Strings(Content, new[] { pads }), edits, summary);
    }

    /// <summary>A record as one line: every field the placement search and the planner decide.</summary>
    private static string RecordLine(StructurePlacementRecord r)
        => string.Join("|", r.Kind, I(r.Index), r.Placed ? "1" : "0", I(r.X), I(r.GroundY), I(r.Z), r.OnIsland ? "1" : "0", r.Seat, r.Name,
            r.Template, I(r.Modules), r.Kit, r.KitLayout, r.Composition is null ? "-" : string.Join(",", r.Composition),
            r.Roster is null ? "-" : string.Join(",", r.Roster), I(r.HashRevision), r.Tier ?? "-", r.Ruined is null ? "-" : r.Ruined.Value ? "1" : "0",
            r.Design ?? "-", I(r.Width), I(r.Length), PlanWithoutColumns(r.Plan));

    /// <summary>A plan's text without its packed column heights (the tenth part, a deflate stream in base64).</summary>
    private static string PlanWithoutColumns(string plan)
    {
        var parts = plan.Split('|');
        if (parts.Length > 9)
        {
            parts[9] = "~";
        }

        return string.Join("|", parts);
    }

    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>Every block edit of the body in the save, by cell; the block by key.</summary>
    private static ulong ReadEdits(string databaseFile, string location, out int count)
    {
        var cells = new List<(Vector3i, ushort, int, int, int)>();
        using (var connection = new SqliteConnection($"Data Source={databaseFile};Mode=ReadOnly;Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, tint, glow, shape FROM block_edit WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", location);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                cells.Add((new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)), (ushort)reader.GetInt32(3),
                    reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
            }
        }

        count = cells.Count;
        return StructureGoldens.Cells(Content, cells);
    }

    /// <summary>Taken from main @ 066e85f28 (Windows 11, .NET 10) before the placement search was bounded (#4299); the
    /// frozen-ocean case before the seat-style bound (#4307).</summary>
    private static readonly Dictionary<string, string> Pins = new(StringComparer.Ordinal)
    {
        ["frozen_ocean_20260903:edits"] = "3979bb1e03386bf5",
        ["frozen_ocean_20260903:features"] = "19f629d546e93bd5",
        ["frozen_ocean_20260903:loot"] = "678fb513099f4ce5",
        ["frozen_ocean_20260903:pads"] = "958adbae847c6ee1",
        ["frozen_ocean_20260903:records"] = "7551267adc5a1eff",
        ["jungle_1:edits"] = "252fb557fdc62c11", // re-pinned 2026-12-27: the campfire before a lodge is low (#4721)
        ["jungle_1:features"] = "d500c1d1c66a7ff2",
        ["jungle_1:loot"] = "02c5158f6788947b",
        ["jungle_1:pads"] = "628570d390df8896",
        ["jungle_1:records"] = "16cfa02359f6fc08",
        ["varied_1:edits"] = "b17e3962d68933fa", // re-pinned 2026-12-27: the campfire before a lodge is low (#4721)
        ["varied_1:features"] = "fd6a25f3fc4527c6",
        ["varied_1:loot"] = "586ffe1637e264f6",
        ["varied_1:pads"] = "54e1faff15917818",
        ["varied_1:records"] = "73bef809c1a06002",
        ["varied_4242:edits"] = "eb333682be598dfc", // re-pinned 2026-12-31: a new wreck's engine blocks know their side (#4891); without that the old value comes out
        ["varied_4242:features"] = "be2a6680cf431f74",
        ["varied_4242:loot"] = "4051c7a1e628b365",
        ["varied_4242:pads"] = "fe38a1da7c59c258",
        ["varied_4242:records"] = "cf48d67fed4f0dda", // re-pinned 2026-12-31: a new wreck's engine blocks know their side (#4891); without that the old value comes out
    };

    /// <summary>Linux-only pins, for a case whose terrain differs on that libm (none so far).</summary>
    private static readonly Dictionary<string, string> LinuxPins = new(StringComparer.Ordinal)
    {
    };
}

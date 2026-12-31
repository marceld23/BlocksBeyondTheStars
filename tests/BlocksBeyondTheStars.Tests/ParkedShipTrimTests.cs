// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4890: the small ships parked in the giant carrier wreck look like those that fly: slopes, dyes, small parts and (#4891) engine
/// blocks that say where their exhaust goes. Rooms, doors, chests and sizes stay those of the wreck without it, and a carrier that
/// stands in a world from before keeps its plain ships.
/// </summary>
public sealed class ParkedShipTrimTests : IDisposable
{
    private const string Carrier = "carrier";

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly ushort Nozzle = StandingShipEngines.BlockOf(Content), Wall = Content.GetBlock("iron_wall")!.NumericId.Value;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_parked_trim_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    private static StructureTemplate Ship => Content.GetGiantShip(Carrier)!;

    private static List<ShipLayoutCell> LayoutOf(ParkedShip parked) => Content.GetShipLayout(Content.GetShip(parked.Ship)!.Layout)!.Cells;

    private static Vector3i Place(ParkedShip parked, Vector3i c, int turns)
    {
        var (x, z) = LandmarkGenerator.Turn(parked.X + c.X, parked.Z + c.Z, Ship.Width, Ship.Length, turns);
        return new Vector3i(x, parked.Y + c.Y, z);
    }

    /// <summary>Every ship type as the server flies it today, by key.</summary>
    private Dictionary<string, SpaceStructure> Flying()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "flight"));
        var config = new ServerConfig { WorldName = "flight", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        return Ship.ParkedShips.Select(p => p.Ship).Distinct().ToDictionary(k => k, k => server.BuildNpcShipStructureForTest(k), StringComparer.Ordinal);
    }

    // ---------------------------------------------------------------- the list in the file

    [Fact]
    public void TheList_NamesEveryShipInTheHangars_AndWhereItStands()
    {
        var intact = GiantShipGenerator.BuildIntact(Ship, Content);
        Assert.Equal(16, Ship.ParkedShips.Count);
        foreach (var parked in Ship.ParkedShips)
        {
            Assert.NotNull(Content.GetShipTrim(parked.Ship));
            var cells = LayoutOf(parked).Where(c => c.Kind == "block" && Content.GetBlock(c.Id) is not null).ToList();
            int same = cells.Count(c =>
            {
                var p = Place(parked, new Vector3i(c.X, c.Y, c.Z), 0);
                return intact.Get(p.X, p.Y, p.Z) == Content.GetBlock(c.Id)!.NumericId.Value;
            });

            // Not "all": a layout may change later while the carrier keeps the cells its standing wrecks were built from. Then the trim
            // simply leaves the blocks alone that do not fit.
            Assert.True(same * 10 > cells.Count * 9, $"{parked.Ship} at {parked.X},{parked.Y},{parked.Z}: {same} of {cells.Count} blocks");
        }
    }

    [Fact]
    public void TheList_IsNoPartOfTheFingerprint()
    {
        var content = TestContent.Fresh();
        var ship = content.GetGiantShip(Carrier)!;
        string before = GiantShipGenerator.Fingerprint(ship);
        ship.ParkedShips.Clear();
        Assert.Equal(before, GiantShipGenerator.Fingerprint(ship)); // a standing carrier is still the wreck of this ship
        Assert.Null(GiantShipGenerator.BuildSpace(ship, 7L, content, trim: true, parked: true).Parked);
    }

    // ---------------------------------------------------------------- the look

    /// <summary>One cell of a finished wreck.</summary>
    private readonly record struct Look(ushort Block, int Tint, int Glow, int Shape);

    private static Func<Vector3i, Look> InSpace(bool parked, out GiantDerelictLayout wreck)
    {
        var built = DerelictGenerator.GenerateShip(GiantShipGenerator.BuildSpace(Ship, 7L, Content, trim: true, parked: parked), 7L, Content, false);
        wreck = built;
        return c =>
        {
            var (tint, glow) = built.Layout.GetModifier(c.X, c.Y, c.Z);
            return new Look(built.Layout.Get(c.X, c.Y, c.Z), tint, glow, built.Layout.GetShape(c.X, c.Y, c.Z));
        };
    }

    private static Func<Vector3i, Look> OnPlanet(bool parked, int turns, out LandmarkLayout wreck)
    {
        var built = GiantShipGenerator.BuildPlanet(Ship, 21L, turns, Content, "grass", atmosphere: true, trim: true, parked: parked);
        wreck = built;
        return c =>
        {
            var (tint, glow) = built.Structure.GetModifier(c.X, c.Y, c.Z);
            return new Look(built.Structure.Get(c.X, c.Y, c.Z), tint, glow, built.Structure.GetShape(c.X, c.Y, c.Z));
        };
    }

    /// <summary>Whether a plate beside a small part has this colour on the ship as it was built: soot and the trim's own dyes come later.</summary>
    private static bool IsPaintBeside(GiantSpaceLayout intact, ParkedShip parked, Vector3i part, int tint)
        => ShipExtensionGeometry.AirSteps.Any(d =>
        {
            var p = Place(parked, part + d, 0);
            return intact.Get(p.X, p.Y, p.Z) == Wall
                ? tint == intact.GetModifier(p.X, p.Y, p.Z).Tint
                : tint == 0 && intact.Get(p.X, p.Y, p.Z) != 0;
        });

    /// <summary>The parked ships of a wreck against the same ships in flight: whatever block of them still stands has its form and its
    /// dye, turned with the wreck; whatever else changed is one of their small parts.</summary>
    private void AssertLooksLikeTheFlyingShips(Func<Vector3i, Look> plain, Func<Vector3i, Look> now, IEnumerable<Vector3i> all, int turns)
    {
        var flying = Flying();
        var intact = GiantShipGenerator.BuildIntact(Ship, Content);
        var mine = new HashSet<Vector3i>();
        int formed = 0, dyed = 0, engines = 0, parts = 0;
        foreach (var parked in Ship.ParkedShips)
        {
            foreach (var c in LayoutOf(parked).Select(c => new Vector3i(c.X, c.Y, c.Z)))
            {
                var p = Place(parked, c, turns);
                mine.Add(p);
                var (before, after, flown) = (plain(p), now(p), flying[parked.Ship].LookAt(c));
                Assert.Equal(before.Block, after.Block);
                if (before.Block == 0 || before.Block != flown.Block || before.Shape != 0)
                {
                    Assert.Equal(before.Shape, after.Shape); // gone, burnt to something else, or it has a form of its own
                    continue;
                }

                int form = flown.Shape != 0 ? LandmarkGenerator.TurnShape(flown.Shape, turns) : 0;
                Assert.Equal(before.Block == Nozzle && form == 0 ? StandingShipEngines.MarkFor(turns) : form, after.Shape);
                engines += before.Block == Nozzle && form == 0 ? 1 : 0;
                formed += form != 0 ? 1 : 0;
                if ((before.Tint, before.Glow) != (after.Tint, after.Glow))
                {
                    Assert.Equal((flown.Tint, flown.Glow), (after.Tint, after.Glow));
                    dyed++;
                }
            }

            foreach (var c in Content.GetShipTrim(parked.Ship)!.Cells.Where(c => c.Part))
            {
                var p = Place(parked, new Vector3i(c.X, c.Y, c.Z), turns);
                mine.Add(p);
                if (now(p) != plain(p))
                {
                    Assert.Equal((ushort)0, plain(p).Block);
                    Assert.Equal((Wall, 0), (now(p).Block, now(p).Glow)); // no lamp burns on a wreck
                    Assert.True(c.Tint is > 0 ? now(p).Tint == c.Tint : IsPaintBeside(intact, parked, new Vector3i(c.X, c.Y, c.Z), now(p).Tint),
                        $"the part at {p} has the colour of its plate");
                    parts++;
                }
            }
        }

        Assert.All(all.Where(c => !mine.Contains(c)), c => Assert.Equal(plain(c), now(c)));
        Assert.True(formed > 300 && dyed > 100 && engines > 20 && parts > 50, $"{formed} formed, {dyed} dyed, {engines} engines, {parts} parts");
    }

    [Fact]
    public void ACarrierInSpace_HoldsTheShipsAsTheyFly_AndIsTheSameWreckOtherwise()
    {
        var before = InSpace(parked: false, out var plain);
        var after = InSpace(parked: true, out var wreck);

        // The server pins the hash. It leaves the parked ships out, so a later change to a small ship's trim never keeps a wreck away.
        Assert.Equal(plain.BaseHash, wreck.BaseHash);
        Assert.Equal((plain.Layout.Arrival, plain.Layout.SpawnerSpot, plain.Console), (wreck.Layout.Arrival, wreck.Layout.SpawnerSpot, wreck.Console));
        Assert.Equal(plain.Layout.Doors.Select(d => d.Cell), wreck.Layout.Doors.Select(d => d.Cell));
        Assert.Equal(plain.Chests.Select(m => m.LocalPos), wreck.Chests.Select(m => m.LocalPos));
        Assert.Equal((plain.Layout.RoomCount, plain.Layout.SealedRoomCount), (wreck.Layout.RoomCount, wreck.Layout.SealedRoomCount));
        var kept = wreck.Chests.Select(m => m.LocalPos).Concat(wreck.Layout.Doors.Select(d => d.Cell)).Append(wreck.Layout.Arrival);
        Assert.All(kept, c => Assert.Equal(before(c), after(c)));

        AssertLooksLikeTheFlyingShips(before, after, Box(wreck.Layout.Width, wreck.Layout.Height, wreck.Layout.Length), 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACarrierOnAPlanet_TurnsItsShipsWithIt(int turns)
    {
        var before = OnPlanet(parked: false, turns, out var plain);
        var after = OnPlanet(parked: true, turns, out var wreck);
        var s = wreck.Structure;
        Assert.Equal((plain.Structure.Width, plain.Structure.Height, plain.Structure.Length, plain.GroundRow), (s.Width, s.Height, s.Length, wreck.GroundRow));
        Assert.Equal(plain.Structure.Markers, s.Markers);
        Assert.All(s.Markers, m => Assert.Equal(before(m.LocalPos), after(m.LocalPos)));

        AssertLooksLikeTheFlyingShips(before, after, GiantWreckTestWorlds.AllCells(s), turns);
    }

    private static IEnumerable<Vector3i> Box(int w, int h, int l)
        => from x in Enumerable.Range(0, w) from y in Enumerable.Range(0, h) from z in Enumerable.Range(0, l) select new Vector3i(x, y, z);

    // ---------------------------------------------------------------- wrecks that stand already

    private SvGameServer SpaceServer(out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "space"));
        var config = new ServerConfig { WorldName = "space", Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false, ChunkGenWorkers = 0 };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var server = new SvGameServer(config, Content, new RecordingTransport(), repo) { GiantWreckDesignForTest = Carrier };
        server.Start();
        return server;
    }

    private void Edit(string world, Action<WorldMetadata> edit)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        repo.Initialize();
        var meta = repo.LoadMetadata()!;
        edit(meta);
        repo.SaveMetadata(meta);
    }

    [Fact]
    public void ACarrierInSpaceFromBefore_KeepsItsPlainShips_ANewOneIsPinnedWithThem()
    {
        var engines = new List<int>();
        string id = string.Empty;
        foreach (string mark in new[] { "|t2", "|t2", "|t1", "|t1" }) // new, after a restart, as v2026.12.31 pinned it, after a restart
        {
            if (mark == "|t1")
            {
                Edit("space", meta => meta.GiantWreckDesigns[id] = meta.GiantWreckDesigns[id].Replace("|t2", mark, StringComparison.Ordinal));
            }

            var server = SpaceServer(out var repo);
            using (repo)
            {
                id = GiantWreckPlacer.BodyId(server.Galaxy.FindBody(server.Metadata.ActiveLocationId)!.SystemId, 0);
                Assert.NotNull(server.GiantWreckForTest(id));
                Assert.EndsWith(mark, server.Metadata.GiantWreckDesigns[id], StringComparison.Ordinal);
                engines.Add(server.StationShapesForTest(id).Count(s => CubeFacing.FrontOf(s.Value) == 5));
                server.Stop();
            }
        }

        Assert.True(engines[0] > 20, $"{engines[0]} engine blocks with a side");
        Assert.Equal(new[] { engines[0], engines[0], 0, 0 }, engines);
    }

    [Fact]
    public void ACarrierOnAPlanetFromBefore_IsReadBackWithItsPlainShips()
    {
        var content = TestContent.Fresh();
        var ship = content.GetGiantShip(Carrier)!;
        content.SetGiantShips(new[] { ship });
        var read = new List<(int Pin, int[] Shapes)>();
        for (int start = 0; start < 3; start++) // new, after a restart, as v2026.12.31 recorded it
        {
            if (start == 2)
            {
                Edit("planet", meta =>
                {
                    var rec = meta.Placements.Single(r => r.Kind == GiantShipRules.RecordKind);
                    rec.KitLayout = MarkerSettings.Parse(rec.KitLayout).Set(WreckGenerator.TrimPin, 1).ToString();
                });
            }

            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "planet"));
            var config = GiantWreckTestWorlds.Config("planet", "meadowlands", WorldDescription.CurrentTerrainGeneration, 1.0);
            var server = new SvGameServer(config, content, new RecordingTransport(), repo);
            server.Start();
            var wreck = Assert.Single(server.GiantWrecksForTest);
            if (start < 2)
            {
                GiantWreckTestWorlds.AssertStandsAsBuilt(server, wreck);
            }

            var rec = Assert.Single(server.PlacementRecordsForTest, r => r.Kind == GiantShipRules.RecordKind);
            read.Add((MarkerSettings.Parse(rec.KitLayout).GetInt(WreckGenerator.TrimPin, 0),
                GiantWreckTestWorlds.AllCells(wreck.Structure).Select(c => wreck.Structure.GetShape(c.X, c.Y, c.Z)).ToArray()));
            server.Stop();
        }

        Assert.Equal(new[] { 2, 2, 1 }, read.Select(r => r.Pin));
        Assert.Equal(read[0].Shapes, read[1].Shapes);
        Assert.True(read[0].Shapes.Count(s => CubeFacing.FrontOf(s) >= 0) > 20);
        Assert.DoesNotContain(read[2].Shapes, s => CubeFacing.FrontOf(s) >= 0);
    }
}

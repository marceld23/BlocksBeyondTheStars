// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Blocks Restaurant (#4216, terrain generation 52): a giant bag of fries the school club drew — loaded cleanly and named,
/// narrower at the foot than at the top, fries of different heights standing out of its opening, colours of its own, a closed
/// order room with the fries keeper, three order kiosks and guests, doors, no working block, intact and protected. And the
/// generation gate: a world of generation 51 or older rolls exactly the landmark it rolled before the restaurant existed.
/// </summary>
public sealed class BlocksRestaurantLandmarkTests : IDisposable
{
    private const string Key = "blocks_restaurant";
    private const string BlocksKing = "blocks_king";

    /// <summary>The nine rolled landmarks of every world from generation 39 to 51 (planet-free, air and inhabited).</summary>
    private static readonly string[] RolledBefore =
    {
        "blocks_king", "eifelnyde", "golden_bird_gate", "leaning_tower", "old_mine", "porta_nigra", "portasseum",
        "soundi_statue", "suspension_bridge",
    };

    /// <summary>Blocks that work for anybody beside them — none may stand in the restaurant as decoration (rule 10).</summary>
    private static readonly HashSet<string> WorkingBlocks = new(StringComparer.Ordinal)
    {
        "workbench", "forge", "detoxifier", "matter_forge", "algae_tank", "campfire", "factory_terminal", "decontaminator",
        "bio_lab", "heal_tank", "clone_tank", "vending_machine", "base_core", "station_core", "ship_core", "shop_counter",
        "return_machine", "poster_machine", "arcade_machine", "parcel_station",
    };

    private static readonly Lazy<GameContent> Shipped = new(() => ContentLoader.LoadFromDirectory(TestPaths.DataDir()));

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_blocks_restaurant_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly ITestOutputHelper _output;

    public BlocksRestaurantLandmarkTests(ITestOutputHelper output) => _output = output;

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

    private static Dictionary<string, string> Settings(string data) => data.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : string.Empty, StringComparer.Ordinal);

    private static LandmarkLayout Built() => LandmarkGenerator.Build(Template(Key), 1, 0, Shipped.Value, "grass");

    private static string BlockKey(ushort id) => Shipped.Value.BlockById(new BlockId(id))?.Key ?? string.Empty;

    // ---------------------------------------------------------------- the template

    [Fact]
    public void TheTemplate_LoadsCleanly_IsNamed_RolledFrom52_IntactProtected_AndOnlyOnInhabitedWorldsWithAir()
    {
        var t = Template(Key);
        Assert.True(t.Landmark);
        Assert.Empty(LandmarkRules.Problems(t));
        Assert.Equal($"landmark.{Key}.name", t.NameKey);
        Assert.False(t.PinOnly);
        Assert.Empty(t.PlanetTypes);
        Assert.Equal(WorldDescription.CityBuildingsGeneration, t.MinTerrainGeneration);
        Assert.Equal(Template(BlocksKing).Weight, t.Weight);
        Assert.False(LandmarkRules.IsRuin(t));
        Assert.Equal(LandmarkRules.ProtectionProtected, LandmarkRules.ProtectionOf(t));
        Assert.Equal(new[] { LandmarkRules.RequiresAtmosphere, LandmarkRules.RequiresInhabited }, t.Requires.OrderBy(r => r, StringComparer.Ordinal));
        foreach (string code in new[] { "en", "de" })
        {
            var table = TestLocales.Load(code);
            Assert.Equal("Blocks Restaurant", table[$"landmark.{Key}.name"]); // the brand name in every language
            Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault($"landmark.{Key}.desc")), $"{code}: no Codex text");
        }

        int cells = TemplateBody.CellCount(t);
        _output.WriteLine($"{Key}: {t.Width}×{t.Height}×{t.Length}, {cells} cells");
        Assert.True(cells <= 60_000, $"{cells} cells, the budget is 60 000");
    }

    /// <summary>Giant like Blocks King, and no taller than the tallest rolled landmark.</summary>
    [Fact]
    public void ItIsGiant_WithinTheSizesOfTheOtherLandmarks()
    {
        var t = Template(Key);
        int tallest = RolledBefore.Max(k => Template(k).Height);
        Assert.InRange(t.Width, 60, LandmarkRules.MaxSize);
        Assert.InRange(t.Length, 40, LandmarkRules.MaxSize);
        Assert.InRange(t.Height, Template(BlocksKing).Height, tallest);
    }

    /// <summary>The bag flares out: every few rows it is wider and deeper than below, so the foot is clearly narrower than
    /// the top — and the bag's lip lies above the ground floor.</summary>
    [Fact]
    public void TheBag_IsNarrowerAtTheFoot_ThanAtTheTop()
    {
        var s = Built().Structure;
        int rim = RimRow(s);
        var (footW, footL) = Extent(s, 1);
        var (topW, topL) = Extent(s, rim);
        _output.WriteLine($"foot {footW}×{footL}, top (row {rim}) {topW}×{topL}");
        Assert.True(rim > 30, $"the lip lies on row {rim}");
        Assert.True(topW >= footW + 16, $"the top ({topW}) is not clearly wider than the foot ({footW})");
        Assert.True(topL >= footL + 10, $"the top ({topL}) is not clearly deeper than the foot ({footL})");
        int last = footW;
        for (int y = 1; y <= rim; y++)
        {
            int w = Extent(s, y).W;
            Assert.True(w >= last, $"row {y} is narrower ({w}) than the row below ({last})");
            last = w;
        }
    }

    /// <summary>Fries stand out of the opening: golden columns above the lip, of at least three different heights.</summary>
    [Fact]
    public void GoldenFries_OfDifferentHeights_StandOutOfTheOpening()
    {
        var s = Built().Structure;
        int rim = RimRow(s);
        var tops = new List<int>();
        for (int x = 0; x < s.Width; x++)
        {
            for (int z = 0; z < s.Length; z++)
            {
                int top = -1;
                for (int y = s.Height - 1; y > rim; y--)
                {
                    if (s.Get(x, y, z) != 0)
                    {
                        top = y;
                        break;
                    }
                }

                if (top < 0)
                {
                    continue;
                }

                tops.Add(top);
                for (int y = rim + 1; y <= top; y++)
                {
                    int tint = s.GetModifier(x, y, z).Tint;
                    Assert.True(s.Get(x, y, z) == 0 || IsGolden(tint), $"a cell above the lip at ({x},{y},{z}) is not golden: {tint:X6}");
                }
            }
        }

        var heights = tops.Distinct().OrderBy(h => h).ToList();
        _output.WriteLine($"lip at row {rim}, fries tops {string.Join(", ", heights)} ({tops.Count} columns)");
        Assert.True(heights.Count >= 3, $"only {heights.Count} different fry heights");
        Assert.True(heights[^1] - heights[0] >= 8, "the fries are all about the same height");
        Assert.True(heights[0] > rim + 2, "a fry barely peeks out of the bag");
    }

    /// <summary>Colours of its own: teal, white and navy on the bag, golden fries and letters — no red anywhere.</summary>
    [Fact]
    public void ItsColours_AreItsOwn_NoRedBag()
    {
        var s = Built().Structure;
        var tints = new Dictionary<int, int>();
        for (int x = 0; x < s.Width; x++)
        {
            for (int y = 0; y < s.Height; y++)
            {
                for (int z = 0; z < s.Length; z++)
                {
                    if (s.Get(x, y, z) != 0)
                    {
                        int tint = s.GetModifier(x, y, z).Tint;
                        tints[tint] = tints.GetValueOrDefault(tint) + 1;
                    }
                }
            }
        }

        Assert.DoesNotContain(tints.Keys, t => R(t) > 0xB0 && G(t) < 0x70 && B(t) < 0x70); // no red
        Assert.Contains(tints.Keys, t => G(t) > 0x80 && B(t) > 0x80 && R(t) < 0x40);      // teal
        Assert.Contains(tints.Keys, t => B(t) > 0x40 && R(t) < 0x40 && G(t) < 0x50);      // navy
        var glowing = new List<int>();
        for (int x = 0; x < s.Width; x++)
        {
            for (int y = 0; y < s.Height; y++)
            {
                for (int z = 0; z < s.Length; z++)
                {
                    if (s.Get(x, y, z) != 0 && s.GetModifier(x, y, z).Glow != 0)
                    {
                        glowing.Add(s.GetModifier(x, y, z).Tint);
                    }
                }
            }
        }

        Assert.True(glowing.Count >= 150, $"the sign has only {glowing.Count} glowing cells");
        Assert.All(glowing, t => Assert.True(IsGolden(t) || (R(t) > 0xE0 && G(t) > 0xC0), $"a glowing cell of colour {t:X6}"));
    }

    [Fact]
    public void ItHasTheFriesKeeper_ThreeKiosks_Guests_Doors_AndNoWorkingBlock()
    {
        var t = Template(Key);
        var markers = t.Cells.Where(c => c.Kind == "marker").ToList();
        var keeper = Assert.Single(markers, m => m.Id == "vendor");
        Assert.Equal(("fries", "1"), (Settings(keeper.Config)["theme"], Settings(keeper.Config)["inside"]));
        Assert.InRange(markers.Count(m => m.Id == "npc"), 2, 3);
        Assert.Single(markers, m => m.Id == "door_slide");
        Assert.Contains(markers, m => m.Id == "door_hinge");

        var s = Built().Structure;
        var kiosks = new List<Vector3i>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (int x = 0; x < s.Width; x++)
        {
            for (int y = 0; y < s.Height; y++)
            {
                for (int z = 0; z < s.Length; z++)
                {
                    ushort id = s.Get(x, y, z);
                    if (id == 0)
                    {
                        continue;
                    }

                    string key = BlockKey(id);
                    used.Add(key);
                    if (key == "order_kiosk")
                    {
                        kiosks.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        Assert.Equal(3, kiosks.Count);
        Assert.All(kiosks, k => Assert.Equal(keeper.Y, k.Y));                            // on the order room's floor
        Assert.Single(kiosks.Select(k => k.Z).Distinct());                              // in a row …
        Assert.Equal(2, kiosks.Max(k => k.X) - kiosks.Min(k => k.X));                    // … side by side
        Assert.All(kiosks, k => Assert.Equal(0, s.Get(k.X, k.Y, k.Z + 1)));            // the front looks into the room (+z) …
        Assert.All(kiosks, k => Assert.Equal(4 << 8, s.GetShape(k.X, k.Y, k.Z)));       // … and says so (CubeFacing +Z)
        Assert.Empty(used.Where(WorkingBlocks.Contains));
        Assert.DoesNotContain(used, k => k.Contains("conduit", StringComparison.Ordinal));
    }

    /// <summary>The order room is closed: from the keeper's head the air stays inside walls, floor, ceiling and doors within
    /// the shop rule's reach (24 blocks, 4096 cells) and reaches the counter's customer side and the three kiosks' fronts —
    /// the template's own check (the world check is <see cref="OnAGeneration52World_ItStandsIntact_ItsKeeperSellsInTheClosedOrderRoom_TheKiosksToo"/>).</summary>
    [Fact]
    public void TheOrderRoom_IsClosed_AndSmallEnoughForTheShopRule()
    {
        var t = Template(Key);
        var s = Built().Structure;
        var keeper = t.Cells.Single(c => c.Kind == "marker" && c.Id == "vendor");
        var doors = t.Cells.Where(c => c.Kind == "marker" && c.Id.StartsWith("door_", StringComparison.Ordinal)).ToList();
        bool DoorCell(int x, int y, int z) => doors.Any(d => z == d.Z && x >= d.X && x <= d.X + 2 && y >= d.Y && y <= d.Y + 3);

        var start = new Vector3i(keeper.X, keeper.Y + 1, keeper.Z);
        var seen = new HashSet<Vector3i> { start };
        var frontier = new Queue<Vector3i>(seen);
        while (frontier.Count > 0)
        {
            var c = frontier.Dequeue();
            foreach (var n in new[] { c + new Vector3i(1, 0, 0), c - new Vector3i(1, 0, 0), c + new Vector3i(0, 1, 0), c - new Vector3i(0, 1, 0), c + new Vector3i(0, 0, 1), c - new Vector3i(0, 0, 1) })
            {
                if (seen.Contains(n) || DoorCell(n.X, n.Y, n.Z) || (s.InBounds(n.X, n.Y, n.Z) && s.Get(n.X, n.Y, n.Z) != 0))
                {
                    continue;
                }

                Assert.True(s.InBounds(n.X, n.Y, n.Z), $"the order room is open to the outside at {n}");
                Assert.True(Math.Abs(n.X - start.X) <= 24 && Math.Abs(n.Y - start.Y) <= 24 && Math.Abs(n.Z - start.Z) <= 24, $"the room reaches {n}");
                seen.Add(n);
                frontier.Enqueue(n);
            }
        }

        _output.WriteLine($"the order room: {seen.Count} cells of air");
        Assert.True(seen.Count < 4096, $"{seen.Count} cells — the shop rule gives up at 4096");
        for (int x = 0; x < s.Width; x++)
        {
            for (int z = 0; z < s.Length; z++)
            {
                if (BlockKey(s.Get(x, keeper.Y, z)) == "order_kiosk")
                {
                    Assert.Contains(new Vector3i(x, keeper.Y, z + 1), seen); // a kiosk's customer stands in the room
                }
            }
        }

        Assert.Contains(seen, c => c.Y == keeper.Y && c.Z < keeper.Z - 3); // the customers' side of the counter
    }

    // ---------------------------------------------------------------- the generation gate (rule 9)

    /// <summary>
    /// A world of generation 39 to 51 draws among exactly the nine landmarks it always had and picks, body for body, what it
    /// picked before the restaurant's file existed (the content loaded without it); from generation 52 the restaurant is a
    /// candidate — about one body in ten that rolls a landmark gets it — and the other nine keep their order.
    /// </summary>
    [Theory]
    [InlineData(20261204L)]
    [InlineData(7L)]
    public void AWorldOf51OrOlder_PicksExactlyWhatItPickedBefore_From52TheRestaurantIsRolled(long seed)
    {
        var withIt = Shipped.Value.LandmarksFor(null, "meadowlands", atmosphere: true, inhabited: true);
        var absent = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
        absent.SetLandmarks(absent.Landmarks.Where(l => l.Key != Key).ToList());
        var without = absent.LandmarksFor(null, "meadowlands", atmosphere: true, inhabited: true);
        Assert.Contains(withIt, l => l.Key == Key);
        Assert.DoesNotContain(without, l => l.Key == Key);
        Assert.DoesNotContain(Shipped.Value.LandmarksFor(null, "meadowlands", atmosphere: true, inhabited: false), l => l.Key == Key);

        List<string> Gated(IEnumerable<StructureTemplate> pool, int generation)
        {
            var list = pool.ToList();
            SvGameServer.RemoveYoungerLandmarks(list, generation);
            return list.Select(l => l.Key).ToList();
        }

        Assert.Equal(RolledBefore, Gated(withIt, 51).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(Gated(without, 51), Gated(withIt, 51));
        Assert.Equal(Gated(without, 51), Gated(withIt, 52).Where(k => k != Key)); // the others keep their order
        Assert.Contains(Key, Gated(withIt, 52));

        var server = Start(seed);
        int restaurant = 0;
        const int Bodies = 2000;
        for (int i = 0; i < Bodies; i++)
        {
            string body = "sys" + (i % 37).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":p" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (int generation in new[] { 39, 45, 51 })
            {
                Assert.Equal(server.LandmarkPickForTest(without, generation, body), server.LandmarkPickForTest(withIt, generation, body));
            }

            Assert.NotEqual(Key, server.LandmarkPickForTest(withIt, 51, body));
            string now = server.LandmarkPickForTest(withIt, WorldDescription.CityBuildingsGeneration, body);
            restaurant += now == Key ? 1 : 0;
        }

        _output.WriteLine($"seed {seed}: the restaurant on {restaurant} of {Bodies} bodies at generation 52");
        Assert.InRange(restaurant, Bodies / 20, Bodies / 6); // one of ten candidates of equal weight
        server.Stop();
    }

    // ---------------------------------------------------------------- on a world

    private SvGameServer Start(long seed, GameContent? content = null, string planet = "meadowlands", bool landmarks = false)
    {
        string name = "restaurant_" + seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + (landmarks ? "_lm" : string.Empty);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceLandmarks = landmarks,
            LandmarkChance = 1.0,
        };
        config.World.TerrainGeneration = WorldDescription.CityBuildingsGeneration;
        var server = new SvGameServer(config, content ?? Shipped.Value, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    /// <summary>
    /// The restaurant alone in the pool of a generation-52 world (the inhabited condition lifted for the test world): seated
    /// intact and protected, its keeper sells fries and only inside, three guests, the order room a closed room with the
    /// keeper's post (the street outside is not), and a player in front of a kiosk is served by it.
    /// </summary>
    [Fact]
    [Trait("Category", "Slow")] // a world boot and a stamp
    public void OnAGeneration52World_ItStandsIntact_ItsKeeperSellsInTheClosedOrderRoom_TheKiosksToo()
    {
        var content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
        var t = content.Landmarks.Single(l => l.Key == Key);
        t.Requires = new List<string> { LandmarkRules.RequiresAtmosphere };
        content.SetLandmarks(new[] { t });
        var server = Start(20261204L, content, landmarks: true);
        var lm = Assert.Single(server.LandmarksForTest);
        Assert.Equal(Key, lm.Key);
        Assert.False(lm.Layout.Ruined);

        var keeper = Assert.Single(server.LandmarkResidentsForTest(Key), r => r.Role == "vendor");
        Assert.Equal(("fries", true), (keeper.Theme, keeper.InsideOnly));
        Assert.InRange(server.LandmarkResidentsForTest(Key).Count(r => r.Role != "vendor"), 2, 3);
        var overlay = Assert.Single(_repos[^1].ListStructureOverlays(server.World.LocationId), r => r.Key == "landmark:0");
        _output.WriteLine($"{Key}: an overlay of {overlay.Data.Length} bytes");
        Assert.True(overlay.Data.Length <= 64 * 1024, $"an overlay of {overlay.Data.Length} bytes");

        var post = World(server, lm, lm.Structure.Markers.Single(m => m.Type == "vendor").LocalPos);
        Assert.True(server.IsProtectedStructureCellForTest(World(server, lm, lm.Structure.Markers.Single(m => m.Type == "vendor").LocalPos + new Vector3i(0, -1, 0))));
        for (int x = -28; x <= 28; x += 4)
        {
            for (int z = -28; z <= 28; z += 4)
            {
                for (int y = -8; y <= 28; y += 4)
                {
                    server.World.GetBlock(new Vector3i(post.X + x, post.Y + y, post.Z + z)); // load the chunks round the shop
                }
            }
        }

        var keeperAt = new Vector3f(post.X + 0.5f, post.Y, post.Z + 0.5f);
        var s = lm.Structure;
        var kiosks = new List<Vector3i>();
        for (int x = 0; x < s.Width; x++)
        {
            for (int z = 0; z < s.Length; z++)
            {
                int y = lm.Structure.Markers.Single(m => m.Type == "vendor").LocalPos.Y;
                if (BlockKey(s.Get(x, y, z)) == "order_kiosk")
                {
                    kiosks.Add(new Vector3i(x, y, z));
                }
            }
        }

        Assert.Equal(3, kiosks.Count);
        var shopper = server.AddLocalPlayer("Shopper");
        shopper.State.AboardShip = false;
        foreach (var k in kiosks)
        {
            // The kiosk's customer cell: the free neighbour on the floor (the layout may be turned).
            var front = new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) }
                .Select(d => k + d).First(c => s.InBounds(c.X, c.Y, c.Z) && s.Get(c.X, c.Y, c.Z) == 0 && s.Get(c.X, c.Y + 1, c.Z) == 0);
            var at = World(server, lm, front);
            var stand = new Vector3f(at.X + 0.5f, at.Y, at.Z + 0.5f);
            Assert.True(server.InSameClosedRoomForTest(stand, keeperAt), $"the kiosk at {k} is outside the keeper's room");
            shopper.State.Position = stand;
            var counter = server.MarketPlaceForTest(shopper.State.PlayerId, 0, "fries");
            Assert.True(counter.Refusal.Length == 0, $"the kiosk at {k} does not serve: {counter.Refusal}");
            Assert.Equal("fries", counter.Theme);
        }

        var street = World(server, lm, new Vector3i(1, lm.Layout.GroundRow + 1, 1));
        Assert.False(server.InSameClosedRoomForTest(new Vector3f(street.X + 0.5f, street.Y, street.Z + 0.5f), keeperAt));
        server.Stop();
    }

    private static Vector3i World(SvGameServer server, SvGameServer.LandmarkInstance lm, Vector3i local)
        => WorldConstants.CanonicalBlock(lm.Cell(local), server.World.Circumference);

    // ---------------------------------------------------------------- helpers

    /// <summary>The bag's lip: the highest row with a block on the template's first column (only the bag reaches it).</summary>
    private static int RimRow(SettlementStructure s)
    {
        int rim = 0;
        for (int y = 0; y < s.Height; y++)
        {
            for (int z = 0; z < s.Length; z++)
            {
                if (s.Get(0, y, z) != 0)
                {
                    rim = y;
                }
            }
        }

        return rim;
    }

    /// <summary>The extent (along x, along z) of the blocks of row <paramref name="y"/>.</summary>
    private static (int W, int L) Extent(SettlementStructure s, int y)
    {
        int x0 = int.MaxValue, x1 = -1, z0 = int.MaxValue, z1 = -1;
        for (int x = 0; x < s.Width; x++)
        {
            for (int z = 0; z < s.Length; z++)
            {
                if (s.Get(x, y, z) != 0)
                {
                    x0 = Math.Min(x0, x);
                    x1 = Math.Max(x1, x);
                    z0 = Math.Min(z0, z);
                    z1 = Math.Max(z1, z);
                }
            }
        }

        return x1 < 0 ? (0, 0) : (x1 - x0 + 1, z1 - z0 + 1);
    }

    private static int R(int c) => (c >> 16) & 0xFF;

    private static int G(int c) => (c >> 8) & 0xFF;

    private static int B(int c) => c & 0xFF;

    /// <summary>Golden: a strong red and green, little blue (the fries, their tips, the letters).</summary>
    private static bool IsGolden(int c) => R(c) >= 0xC0 && G(c) >= 0x80 && B(c) <= 0x60;
}

// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4766: the trim of the giant ships. It touches the outer hull only; the rooms, ways, doors, chests and sizes of a wreck are
/// those of the plain one; and a wreck that stands in a world from before keeps its plain hull, in space, on a planet and of
/// the escort cruiser.
/// </summary>
public sealed class GiantShipTrimTests : IDisposable
{
    private const string Pilot = "Pilot";

    private static readonly GameContent Content = TestContent.Shared;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_giant_trim_" + Guid.NewGuid().ToString("N"));
    private readonly ITestOutputHelper _output;

    public GiantShipTrimTests(ITestOutputHelper output) => _output = output;

    public static TheoryData<string> Ships => new() { "ark", "battleship", "carrier", "liner", "squid", "escort_cruiser" };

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

    private static StructureTemplate Ship(string key) => Content.GetGiantShip(key)!;

    // ---------------------------------------------------------------- the rule

    [Theory]
    [MemberData(nameof(Ships))]
    public void TheTrim_TouchesTheOuterHullOnly_AndNoBlockIsLost(string key)
    {
        var plain = GiantShipGenerator.BuildIntact(Ship(key), Content);
        var trimmed = GiantShipGenerator.BuildIntact(Ship(key), Content).WithTrim(lights: true);
        int slopes = 0, parts = 0, lost = 0;
        for (int i = 0; i < plain.Blocks.Length; i++)
        {
            int before = plain.Shapes.TryGetValue(i, out int s) ? s : 0, after = trimmed.Shapes.TryGetValue(i, out int t) ? t : 0;
            var cell = new Vector3i(i / plain.Length / plain.Height, i / plain.Length % plain.Height, i % plain.Length);
            if (plain.Blocks[i] == 0 && trimmed.Blocks[i] != 0)
            {
                parts++;
                Assert.True(LooksOut(plain, cell), $"{key}: the part at {cell} is outside");
                continue;
            }

            lost += plain.Blocks[i] != trimmed.Blocks[i] ? 1 : 0;
            if (before == after)
            {
                continue;
            }

            slopes++;
            Assert.Equal(0, before); // an authored form stays
            foreach (var d in ShipExtensionGeometry.AirSteps)
            {
                // No room, corridor or hangar sees a slope: whatever is free beside one lies outside, and there the slope is not full.
                // Only the cut upright edge of a curve ends flat, at the roof or at the belly.
                var n = cell + d;
                bool free = plain.Get(n.X, n.Y, n.Z) == 0;
                Assert.True(!free || LooksOut(plain, n), $"{key}: {cell} has a room beside it");
                bool cutEnd = d.Y != 0 && ShapeCode.ShapeOf(after) == (int)BlockShape.Ramp && BlockShapeFacts.Turn(after, 1, 0, 0).Y != 0;
                Assert.True(free != Closes(after, d) || (free && cutEnd), $"{key}: form {after} at {cell}, side {d}, free {free}, intact {plain.Blocks[i]}");
            }
        }

        _output.WriteLine($"{key}: {plain.SolidCells} blocks, {slopes} formed, {parts} parts");
        Assert.Equal(0, lost);
        Assert.True(slopes > (key == "escort_cruiser" ? 700 : 3000), $"{key}: {slopes} slopes");
        Assert.InRange(parts, key == "squid" ? 0 : 25, key == "squid" ? 0 : 600);
        Assert.All(plain.Markers, m => Assert.Equal(plain.Get(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z), trimmed.Get(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z)));
    }

    /// <summary>The steps of a tight curve keep a flat top: no roof or belly slope stands alone, and outer corners are rare. Each of
    /// them would be a tooth.</summary>
    [Theory]
    [MemberData(nameof(Ships))]
    public void RoofAndBellyEdges_AreCutOnlyInCalmRuns(string key)
    {
        var plain = GiantShipGenerator.BuildIntact(Ship(key), Content);
        var ship = GiantShipGenerator.BuildIntact(Ship(key), Content).WithTrim(lights: true);
        int slopes = 0, corners = 0;
        bool Formed(Vector3i c) => ShapeCode.ShapeOf(ship.GetShape(c.X, c.Y, c.Z)) is (int)BlockShape.Ramp or (int)BlockShape.CornerRamp or (int)BlockShape.InnerCornerRamp;
        foreach (var (i, shape) in ship.Shapes.Where(s => plain.Blocks[s.Key] != 0 && !plain.Shapes.ContainsKey(s.Key)))
        {
            corners += ShapeCode.ShapeOf(shape) == (int)BlockShape.CornerRamp ? 1 : 0;
            var (x, y, z) = BlockShapeFacts.Turn(shape, 1, 0, 0); // a ramp's edge runs along its own X
            if (ShapeCode.ShapeOf(shape) != (int)BlockShape.Ramp || y != 0)
            {
                continue;
            }

            slopes++;
            var cell = new Vector3i(i / ship.Length / ship.Height, i / ship.Length % ship.Height, i % ship.Length);
            var along = new Vector3i(x, y, z);
            int run = 1;
            for (var c = cell + along; Formed(c); c += along)
            {
                run++;
            }

            for (var c = cell - along; Formed(c); c -= along)
            {
                run++;
            }

            Assert.True(run >= 3, $"{key}: the slope at {cell} stands alone ({run})");
        }

        Assert.True(slopes > 500 && corners * 10 < slopes, $"{key}: {corners} corners on {slopes} slopes");
    }

    /// <summary>The full sides of a slope point at what it leans on. An outer corner keeps only its floor full, an inner one all
    /// but two whole; those two are cut by one corner and still touch full blocks.</summary>
    private static bool Closes(int shape, Vector3i side)
    {
        if (ShapeCode.ShapeOf(shape) == (int)BlockShape.Ramp)
        {
            // Cut ends count as closed: the neighbour there is the next piece of the edge.
            var (hx, hy, hz) = BlockShapeFacts.Turn(shape, 0, 1, 0);
            var (bx, by, bz) = BlockShapeFacts.Turn(shape, 0, 0, -1);
            return (side.X, side.Y, side.Z) != (hx, hy, hz) && (side.X, side.Y, side.Z) != (bx, by, bz);
        }

        var (ux, uy, uz) = BlockShapeFacts.Turn(shape, 0, 1, 0);
        if (ShapeCode.ShapeOf(shape) == (int)BlockShape.InnerCornerRamp)
        {
            return (side.X, side.Y, side.Z) != (ux, uy, uz);
        }

        Assert.Equal((int)BlockShape.CornerRamp, ShapeCode.ShapeOf(shape));
        var (lx, ly, lz) = BlockShapeFacts.Turn(shape, -1, 0, 0);
        var (sx, sy, sz) = BlockShapeFacts.Turn(shape, 0, 0, -1);
        return (side.X, side.Y, side.Z) != (ux, uy, uz) && (side.X, side.Y, side.Z) != (lx, ly, lz) && (side.X, side.Y, side.Z) != (sx, sy, sz);
    }

    private static bool LooksOut(GiantSpaceLayout s, Vector3i c)
    {
        int ways = 0;
        foreach (var d in ShipExtensionGeometry.AirSteps)
        {
            var p = c;
            while (s.InBounds(p.X, p.Y, p.Z) && s.Get(p.X, p.Y, p.Z) == 0)
            {
                p += d;
            }

            ways += s.InBounds(p.X, p.Y, p.Z) ? 0 : 1;
        }

        return ways >= 3;
    }

    [Theory]
    [InlineData("battleship", 11L)]
    [InlineData("squid", 12L)]
    [InlineData("escort_cruiser", 13L)]
    public void AWreckInSpace_IsThePlainWreckWithSlopes(string key, long seed)
    {
        bool fresh = key == "escort_cruiser";
        GiantDerelictLayout Build(bool trim) => DerelictGenerator.GenerateShip(
            GiantShipGenerator.BuildSpace(Ship(key), seed, Content, fresh: fresh, trim: trim), seed, Content, GiantShipGenerator.IsAlien(Ship(key)), fresh);
        var (plain, trimmed) = (Build(false), Build(true));

        Assert.NotEqual(plain.BaseHash, trimmed.BaseHash); // the server can tell them apart
        Assert.Equal(trimmed.BaseHash, Build(true).BaseHash);
        Assert.Equal((plain.Layout.Arrival, plain.Layout.SpawnerSpot, plain.Console), (trimmed.Layout.Arrival, trimmed.Layout.SpawnerSpot, trimmed.Console));
        Assert.Equal(plain.Layout.Doors.Select(d => d.Cell), trimmed.Layout.Doors.Select(d => d.Cell));
        Assert.Equal(plain.Chests.Select(m => m.LocalPos), trimmed.Chests.Select(m => m.LocalPos));
        Assert.Equal((plain.Layout.RoomCount, plain.Layout.SealedRoomCount), (trimmed.Layout.RoomCount, trimmed.Layout.SealedRoomCount));
        int slopes = 0;
        ushort lamp = Content.GetBlock("light_red")!.NumericId.Value;
        for (int x = 0; x < plain.Layout.Width; x++)
            for (int y = 0; y < plain.Layout.Height; y++)
                for (int z = 0; z < plain.Layout.Length; z++)
                {
                    ushort a = plain.Layout.Get(x, y, z), b = trimmed.Layout.Get(x, y, z);
                    Assert.True(a == b || (a == 0 && b != lamp), $"{key} at {x},{y},{z}"); // only parts are new, and no light burns on a wreck
                    slopes += a != 0 && plain.Layout.GetShape(x, y, z) != trimmed.Layout.GetShape(x, y, z) ? 1 : 0;
                }

        Assert.True(slopes > 500, $"{key}: {slopes} slopes");
    }

    [Fact]
    public void AWreckOnAPlanet_IsThePlainWreckWithSlopes_AboveTheGround()
    {
        var t = Ship("carrier");
        LandmarkLayout Build(bool trim) => GiantShipGenerator.BuildPlanet(t, 21L, 1, Content, "grass", atmosphere: true, trim: trim);
        var (plain, trimmed) = (Build(false), Build(true));
        var (a, b) = (plain.Structure, trimmed.Structure);
        Assert.Equal((a.Width, a.Height, a.Length), (b.Width, b.Height, b.Length));
        Assert.Equal(a.Markers, b.Markers);
        Assert.Equal((plain.GroundRow, plain.CavityCount), (trimmed.GroundRow, trimmed.CavityCount));
        int slopes = 0;
        foreach (var c in GiantWreckTestWorlds.AllCells(a))
        {
            Assert.True(a.Get(c.X, c.Y, c.Z) == b.Get(c.X, c.Y, c.Z) || a.Get(c.X, c.Y, c.Z) == 0, $"{c}");
            if (a.GetShape(c.X, c.Y, c.Z) != b.GetShape(c.X, c.Y, c.Z))
            {
                Assert.True(c.Y > plain.GroundRow, $"{c} lies in the ground");
                slopes++;
            }
        }

        Assert.True(slopes > 1500, $"{slopes} slopes");
    }

    [Fact]
    public void AShipWithoutTheMark_StaysPlain_AndTheMarkIsNoPartOfItsFingerprint()
    {
        var hulk = Ship("sample_hulk");
        Assert.False(hulk.HullTrim);
        Assert.Null(GiantShipGenerator.BuildSpace(hulk, 1L, Content, trim: true).Trim);

        var liner = GiantDerelictTestShips.Liner();
        string before = GiantShipGenerator.Fingerprint(liner);
        liner.HullTrim = true;
        Assert.Equal(before, GiantShipGenerator.Fingerprint(liner)); // a standing wreck is still the wreck of this ship
        Assert.All(new[] { "ark", "battleship", "carrier", "liner", "squid", "escort_cruiser" }, k => Assert.True(Ship(k).HullTrim, k));
    }

    // ---------------------------------------------------------------- wrecks that stand already

    private static GameContent WithLiner(bool trim)
    {
        var content = TestContent.Fresh();
        var liner = GiantDerelictTestShips.Liner();
        liner.HullTrim = trim;
        GiantDerelictTestShips.AddTo(content, liner);
        return content;
    }

    private SvGameServer InSpace(string world, GameContent content, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig { WorldName = world, Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false, ChunkGenWorkers = 0 };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var server = new SvGameServer(config, content, new RecordingTransport(), repo) { GiantWreckDesignForTest = GiantDerelictTestShips.Key };
        server.Start();
        return server;
    }

    private static int Slopes(SvGameServer server, string id)
        => server.StationShapesForTest(id).Count(s => ShapeCode.ShapeOf(s.Value) is (int)BlockShape.Ramp or (int)BlockShape.CornerRamp);

    [Fact]
    public void AWreckInSpaceFromBefore_KeepsItsPlainHull_ANewOneHasItsTrim_AndStaysAsBuilt()
    {
        string id, pin;
        var server = InSpace("old", WithLiner(trim: false), out var repo);
        using (repo)
        {
            id = GiantWreckPlacer.BodyId(server.Galaxy.FindBody(server.Metadata.ActiveLocationId)!.SystemId, 0);
            Assert.NotNull(server.GiantWreckForTest(id));
            pin = server.Metadata.GiantWreckDesigns[id];
            Assert.Equal(0, Slopes(server, id));
            server.Stop();
        }

        server = InSpace("old", WithLiner(trim: true), out repo); // the update brought the trim
        using (repo)
        {
            Assert.NotNull(server.GiantWreckForTest(id));
            Assert.Equal(pin, server.Metadata.GiantWreckDesigns[id]);
            Assert.Equal(0, Slopes(server, id));
            server.Stop();
        }

        for (int start = 0; start < 2; start++)
        {
            server = InSpace("new", WithLiner(trim: true), out repo);
            using (repo)
            {
                Assert.NotNull(server.GiantWreckForTest(id));
                string now = server.Metadata.GiantWreckDesigns[id];
                Assert.EndsWith("|t1", now, StringComparison.Ordinal);
                Assert.True(start == 0 || now == pin, "the same wreck after a restart");
                pin = now;
                Assert.True(Slopes(server, id) > 50, $"{Slopes(server, id)} slopes");
                server.Stop();
            }
        }
    }

    [Fact]
    public void AWreckOnAPlanetFromBefore_IsReadBackPlain_ANewOneTrimmed()
    {
        SvGameServer Start(string world, bool trim, out SqliteWorldRepository repo)
        {
            var content = GiantWreckTestWorlds.ContentWithHulk(out var hulk);
            hulk.HullTrim = trim;
            repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
            var config = GiantWreckTestWorlds.Config(world, "meadowlands", WorldDescription.CurrentTerrainGeneration, 1.0);
            var server = new SvGameServer(config, content, new RecordingTransport(), repo);
            server.Start();
            return server;
        }

        static (int[] Shapes, int Pin) Read(SvGameServer server)
        {
            var wreck = Assert.Single(server.GiantWrecksForTest);
            GiantWreckTestWorlds.AssertStandsAsBuilt(server, wreck);
            var rec = Assert.Single(server.PlacementRecordsForTest, r => r.Kind == GiantShipRules.RecordKind);
            return (GiantWreckTestWorlds.AllCells(wreck.Structure).Select(c => wreck.Structure.GetShape(c.X, c.Y, c.Z)).ToArray(),
                MarkerSettings.Parse(rec.KitLayout).GetInt(WreckGenerator.TrimPin, 0));
        }

        var read = new List<(int[] Shapes, int Pin)>();
        foreach (var (world, trim) in new[] { ("before", false), ("before", true), ("after", true), ("after", true) })
        {
            var server = Start(world, trim, out var repo);
            using (repo)
            {
                read.Add(Read(server));
                server.Stop();
            }
        }

        Assert.Equal(new[] { 0, 0, 1, 1 }, read.Select(r => r.Pin));
        Assert.Equal(read[0].Shapes, read[1].Shapes);
        Assert.Equal(read[2].Shapes, read[3].Shapes);
        Assert.True(read[2].Shapes.Count(s => s != 0) > read[0].Shapes.Count(s => s != 0) + 50);
    }

    [Fact]
    public void ACruiserWreckFromBefore_KeepsItsPlainHull()
    {
        var content = TestContent.Fresh();
        content.GetGiantShip(CruiserWreckRules.TemplateKey)!.HullTrim = false;
        string id, hash;
        var server = InSpace("cruiser", content, out var repo);
        using (repo)
        {
            id = Defeat(server);
            hash = server.CruiserWreckRecordForTest(id)!.BaseHash;
            Assert.False(server.CruiserWreckRecordForTest(id)!.Trimmed);
            server.Stop();
        }

        content.GetGiantShip(CruiserWreckRules.TemplateKey)!.HullTrim = true;
        server = InSpace("cruiser", content, out repo);
        using (repo)
        {
            Assert.NotNull(server.CruiserWreckForTest(id));
            Assert.Equal(hash, server.CruiserWreckRecordForTest(id)!.BaseHash);
            int plain = Slopes(server, id);
            string next = Defeat(server); // a cruiser that falls now leaves the ship as it flew
            Assert.True(server.CruiserWreckRecordForTest(next)!.Trimmed);
            Assert.True(Slopes(server, next) > plain + 300, $"{Slopes(server, next)} slopes, {plain} before");
            server.Stop();
        }
    }

    private static string Defeat(SvGameServer server)
    {
        const string Cannon = "ship_cannon_1";
        var before = server.CruiserWreckIdsForTest;
        var s = server.AddLocalPlayer(Pilot);
        s.State.GodMode = true;
        if (!s.Ships[s.ActiveShipId].Modules.Contains(Cannon))
        {
            s.Ships[s.ActiveShipId].Modules.Add(Cannon);
        }

        server.EnterSpace(Pilot);
        server.ShipMove(Pilot, 0f, 0f, 0f);
        var boss = server.SpawnEscortCruiserForTest(Pilot, false, new Vector3f(0f, 0f, 30f))!;
        boss.Boss!.Speed = 0.001f;
        (boss.DamagePerSecond, boss.HeavyDamage, boss.Shield, boss.Hull) = (0f, 0f, 0f, 1f);
        server.FireWeapon(Pilot, Cannon, boss.Id);
        return Assert.Single(server.CruiserWreckIdsForTest, id => !before.Contains(id));
    }
}

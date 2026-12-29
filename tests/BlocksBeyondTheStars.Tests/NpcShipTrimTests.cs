// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4766: the ships nobody flies get the same rework: the Guardians' drone, UFO and commander, the hunters' shuttle, and the
/// raiders and traders, who fly the players' hulls. Hit points, sizes, doors, air and dyes stay.
/// </summary>
public sealed class NpcShipTrimTests : IDisposable
{
    private static readonly GameContent Trimmed = TestContent.Shared;
    private static readonly GameContent Plain = PlainContent();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_npctrim_" + Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _repos = new();
    private readonly List<SvGameServer> _servers = new();
    private readonly Dictionary<string, RecordingTransport> _transports = new();

    public void Dispose()
    {
        _servers.ForEach(s => s.Stop());
        _repos.ForEach(r => r.Dispose());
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

    private static GameContent PlainContent()
    {
        var content = TestContent.Fresh();
        content.SetShipTrims(null);
        return content;
    }

    private SvGameServer Server(GameContent content, string name, bool start = false)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, content, _transports[name] = new RecordingTransport(), repo);
        if (start)
        {
            server.Start();
            _servers.Add(server);
        }

        return server;
    }

    private SpaceStructure Hull(string ship, GameContent content)
    {
        var hull = Server(content, content == Plain ? "plain" : "trimmed").BuildNpcShipStructureForTest(ship);
        ShipExtensionGeometry.EnsureShipAir(hull, content);
        return hull;
    }

    private static (int X, int Y, int Z) Order(Vector3i c) => (c.X, c.Y, c.Z);

    // ---------------------------------------------------------------- the Guardians

    [Theory]
    [InlineData(GuardianShips.Drone, 5)]
    [InlineData(GuardianShips.Ufo, 7)]
    public void AGuardianShip_KeepsItsCabinItsDoorItsDyesAndItsSize(string ship, int parts)
    {
        var plain = Hull(ship, Plain);
        var hull = Hull(ship, Trimmed);
        var trim = Trimmed.GetShipTrim(ship)!;
        var changes = ShipTrims.Resolve(trim, Trimmed, plain.LookAt);
        Assert.Equal(trim.Cells.Count, changes.Count); // every line of the file lies on the hull and changes something
        Assert.Equal(plain.Cells.Count + changes.Count(c => c.Part), hull.Cells.Count);
        Assert.True(changes.Count(c => c.Part) > parts);
        Assert.Equal(plain.Cells.Count, hull.HullCellCount);
        Assert.Equal((plain.ExtentMin, plain.ExtentMax), (hull.ExtentMin, hull.ExtentMax));
        Assert.Equal(plain.SealedAir!.OrderBy(Order), hull.SealedAir!.OrderBy(Order));
        Assert.Equal(plain.DoorCells, hull.DoorCells);
        Assert.Equal(plain.StationCells, hull.StationCells);
        Assert.Equal(ShipExtensionGeometry.DoorOpeningCells(plain).OrderBy(Order), ShipExtensionGeometry.DoorOpeningCells(hull).OrderBy(Order));
        Assert.Equal(ShipExtensionGeometry.ShipHatchCells(plain), ShipExtensionGeometry.ShipHatchCells(hull));
        AssertGuardianLook(plain.Cells.Keys, plain.LookAt, hull.LookAt, changes);

        foreach (var door in ShipExtensionGeometry.DoorOpeningCells(plain).Where(c => c.Z == 0))
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                Assert.True(ShapeCode.IsCube(hull.LookAt(new Vector3i(door.X + dx, 0, 0)).Shape), "the step in is a full block");
                Assert.Equal(plain.Get(new Vector3i(door.X + dx, door.Y, -1)), hull.Get(new Vector3i(door.X + dx, door.Y, -1)));
            }
        }
    }

    [Fact]
    public void TheCommandersClosedHull_GetsThinWingsAndARoundEye_AndKeepsItsDyesAndItsSize()
    {
        var layout = Trimmed.GetShipLayout(GuardianShips.DroneCommanderHull)!;
        var cells = layout.Cells.ToDictionary(c => new Vector3i(c.X, c.Y, c.Z),
            c => new HullLook(Trimmed.GetBlock(c.Id == "engine" ? ShipCellBlocks.EngineNozzleBlock : c.Id)!.NumericId.Value, c.Tint, c.Glow, c.Shape));
        HullLook Before(Vector3i p) => cells.TryGetValue(p, out var look) ? look : default;
        var trim = Trimmed.GetShipTrim(GuardianShips.DroneCommanderHull)!;
        var changes = ShipTrims.Resolve(trim, Trimmed, Before).ToDictionary(c => c.Cell);
        Assert.Equal(trim.Cells.Count, changes.Count);
        AssertGuardianLook(cells.Keys, Before, p => changes.TryGetValue(p, out var c) ? c.Trimmed : Before(p), changes.Values.ToList());

        int Form(int x, int y, int z) => ShapeCode.ShapeOf(changes[new Vector3i(x, y, z)].Trimmed.Shape);
        Assert.Equal((int)BlockShape.Slab, Form(-3, 2, 2));
        Assert.Equal((int)BlockShape.LowRamp, Form(-3, 2, 3)); // the sharp red front edge
        Assert.All(new[] { (0, 1), (1, 0), (4, 1), (3, 0), (0, 3), (1, 4), (4, 3), (3, 4) }, c => Assert.Equal((int)BlockShape.Ramp, Form(c.Item1, c.Item2, 6)));
    }

    /// <summary>The dark hull and the red stay: no dye changes, every new lamp is red, and the left side looks like the right.</summary>
    private static void AssertGuardianLook(IEnumerable<Vector3i> hull, Func<Vector3i, HullLook> before, Func<Vector3i, HullLook> after, IReadOnlyList<ShipTrimChange> changes)
    {
        ushort red = Trimmed.GetBlock("light_red")!.NumericId.Value;
        var cells = hull.ToList();
        int width = cells.Min(c => c.X) + cells.Max(c => c.X);
        foreach (var c in cells)
        {
            var (a, b) = (before(c), after(c));
            Assert.Equal((a.Block, a.Tint, a.Glow), (b.Block, b.Tint, b.Glow));
        }

        foreach (var change in changes)
        {
            var twin = after(new Vector3i(width - change.Cell.X, change.Cell.Y, change.Cell.Z));
            Assert.Equal((change.Trimmed.Block, change.Trimmed.Tint, ShapeCode.ShapeOf(change.Trimmed.Shape)), (twin.Block, twin.Tint, ShapeCode.ShapeOf(twin.Shape)));
            if (change.Part)
            {
                bool lamp = ShapeCode.ShapeOf(change.Trimmed.Shape) == (int)BlockShape.RunningLight;
                Assert.Equal(lamp, change.Trimmed.Block == red);
                Assert.True(lamp || change.Trimmed.Tint is 0x4A4F58 or 0x2A2D33, $"{change.Cell} is painted like the hull");
            }
        }

        Assert.Contains(changes, c => c.Part && c.Trimmed.Block == red);
    }

    [Fact]
    public void TheUfosRim_IsARoundDisc_ItsDiagonalsRunStraight()
    {
        var hull = Hull(GuardianShips.Ufo, Trimmed);
        // Every step of the rim is cut upright, from its rear outer corner to its front inner one; three in a row make one line.
        foreach (var c in new[] { new Vector3i(-1, 2, 5), new Vector3i(0, 2, 6), new Vector3i(1, 2, 7) })
        {
            Assert.Equal(HullEdgeForms.Slope(new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1)), hull.LookAt(c).Shape);
            Assert.Equal(HullEdgeForms.Slope(new Vector3i(1, 0, 0), new Vector3i(0, 0, 1)), hull.LookAt(new Vector3i(6 - c.X, c.Y, c.Z)).Shape);
            Assert.Equal(0xC8322A, hull.LookAt(c).Tint);
        }

        Assert.Equal((int)BlockShape.CornerRamp, ShapeCode.ShapeOf(hull.LookAt(new Vector3i(2, 5, 2)).Shape)); // the dome
    }

    // ---------------------------------------------------------------- the hunters' shuttle

    [Fact]
    public void TheHuntersShuttle_HasSlopesAndSmallParts_InTheSameBox_WithItsHoldFree()
    {
        var cells = HunterShuttleHull.Cells.ToDictionary(c => c.Cell, c => c.Part); // no cell twice
        Assert.All(cells.Keys, c => Assert.True(HunterShuttleHull.InBox(c.X, c.Y, c.Z)));
        Assert.All(HunterShuttleHull.Shapes.Keys, c => Assert.True(cells.ContainsKey(c), $"a form on the empty cell {c}"));
        Assert.All(cells.Where(c => c.Value == HunterShuttleHull.Part.Fitting), c => Assert.NotEqual(0, HunterShuttleHull.ShapeAt(c.Key)));

        // The way in, the hold, the dock, the loot and the step at the hatch.
        for (int x = 2; x <= 4; x++)
            for (int z = 0; z < 8; z++)
            {
                Assert.False(cells.ContainsKey(new Vector3i(x, 1, z)) || cells.ContainsKey(new Vector3i(x, 2, z)), $"the hold at {x},{z}");
                Assert.True(z > 1 || HunterShuttleHull.ShapeAt(new Vector3i(x, 0, z)) == 0);
            }

        foreach (var (c, shape) in HunterShuttleHull.Shapes)
        {
            var mirror = new Vector3i(HunterShuttleHull.Width - 1 - c.X, c.Y, c.Z);
            Assert.Equal(ShapeCode.ShapeOf(shape), ShapeCode.ShapeOf(HunterShuttleHull.ShapeAt(mirror)));
            if (ShapeCode.ShapeOf(shape) is (int)BlockShape.Ramp or (int)BlockShape.CornerRamp or (int)BlockShape.InnerCornerRamp)
            {
                // The high side of a slope never looks out: what is beside it there is hull.
                var (x, y, z) = BlockShapeFacts.Turn(shape, 0, -1, 0);
                Assert.False(cells.ContainsKey(c + new Vector3i(-x, -y, -z)), $"{c} slopes toward the outside");
            }
        }

        Assert.Equal((int)BlockShape.InnerCornerRamp, ShapeCode.ShapeOf(HunterShuttleHull.ShapeAt(new Vector3i(2, 3, 7))));
        Assert.Equal(HullEdgeForms.Slope(new Vector3i(0, 1, 0), new Vector3i(-1, 0, 0)), HunterShuttleHull.ShapeAt(new Vector3i(1, 3, 4)));
    }

    [Fact]
    public void TheShuttleInSpace_AndTheOneOnTheGround_AreTheSameShip()
    {
        var server = Server(Trimmed, "shuttle", start: true);
        server.AddLocalPlayer("Pilot");
        server.EnterSpace("Pilot");
        server.SpawnHunterShuttleForTest("Pilot");
        var flying = server.NpcHullForTest("Pilot", server.HunterShuttleForTest("Pilot")!.Id)!;
        Assert.All(HunterShuttleHull.Cells, c =>
        {
            Assert.Equal(HunterShuttleHull.BlockOf(Trimmed, c.Part)!.NumericId, flying.Get(c.Cell));
            Assert.Equal(HunterShuttleHull.ShapeAt(c.Cell), flying.LookAt(c.Cell).Shape);
        });
        Assert.Equal(HunterShuttleHull.Cells.Count, flying.Cells.Count);
    }

    // ---------------------------------------------------------------- raiders and traders

    [Fact]
    public void ARaider_AndATrader_FlyTheTrimmedHull_AndTheRaiderKeepsItsHitPoints()
    {
        var server = Server(Trimmed, "raid", start: true);
        server.AddLocalPlayer("Pilot");
        server.EnterSpace("Pilot");
        server.SpawnBanditShipForTest("Pilot");
        var raider = server.BanditShipForTest("Pilot")!;
        var hull = server.NpcHullForTest("Pilot", raider.Id)!;
        Assert.True(hull.Shapes.Count > 15, $"{hull.Shapes.Count} forms");

        // Which ship it flies is random: the plain one of the same cells had these hit points before.
        var parts = ShipTrimsOf(hull);
        Assert.InRange(parts.Count, 6, 24);
        var plain = server.RaiderDesignPoolForTest().Select(k => Hull(k, Plain)).First(p => p.Cells.Keys.ToHashSet().SetEquals(hull.Cells.Keys.Except(parts)));
        Assert.Equal(plain.Cells.Count, hull.HullCellCount);
        var tier = Trimmed.Enemy(EnemyCatalog.BanditShip).Tier(EnemyTiers.Normal);
        Assert.Equal(Math.Clamp(40f + (plain.Cells.Count / 6f), tier.Hull, Math.Max(tier.Hull, tier.HullMax)), raider.HullMax);

        Assert.True(server.SpawnTraderForTest("Pilot"));
        string id = server.TradersInSceneForTest("Pilot")[0].Id;
        var sent = _transports["raid"].Sent.Select(m => m.Msg).OfType<SpaceShipDesign>().Last(d => d.Id.Contains(id, StringComparison.Ordinal));
        Assert.True(sent.Shape.Count(f => f != 0) > 15, "the pilots get the forms with the design");
    }

    private static List<Vector3i> ShipTrimsOf(SpaceStructure hull) => hull.Cells.Keys.Where(c => hull.Trim?.IsPart(c) == true).ToList();
}

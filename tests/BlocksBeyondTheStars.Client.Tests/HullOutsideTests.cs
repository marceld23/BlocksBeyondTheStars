// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4763 - #4765: the outside of the ready-made ships as the server builds them, with trims, floors and room colours: the drawn position
/// lights sit on the hull and on their lamps (<see cref="HullLampPlaces"/>), and from below a ship shows hull metal and no
/// room floor (<see cref="HullDetailPlan.WearsHullBelow"/>).
/// </summary>
public sealed class HullOutsideTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] SmallParts = { "HullVent", "Antenna", "PipeRun", "RunningLight" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hulloutside_" + Guid.NewGuid().ToString("N"));
    private SqliteWorldRepository? _repo;

    public static TheoryData<string> Ships => new() { "starter", "scout", "corvette", "courier", "hauler", "thunderbolt", "deathblock", "hammerhead", "star_dart" };

    public void Dispose()
    {
        _repo?.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    private List<HullCell> Ship(string key)
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "w"));
        var config = new ServerConfig { WorldName = "w", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), _repo);
        var build = typeof(SvGameServer).GetMethod("BuildNpcShipStructureForTest", BindingFlags.Instance | BindingFlags.NonPublic)!; // seen by the server suite only
        var hull = (SpaceStructure)build.Invoke(server, new object[] { key })!;
        return hull.Cells.Where(c => !c.Value.IsAir).Select(c =>
        {
            var (tint, glow) = hull.Mods.GetValueOrDefault(c.Key);
            return new HullCell(c.Key.X, c.Key.Y, c.Key.Z, c.Value.Value, hull.Shapes.GetValueOrDefault(c.Key), HullCell.LookOf(tint, glow));
        }).ToList();
    }

    private static string KeyOf(HullCell c) => Content.BlockById(new BlockId(c.Block))!.Key;

    private static Vector3 Middle(List<HullCell> cells) => new Vector3(
        cells.Min(c => c.X) + cells.Max(c => c.X) + 1, cells.Min(c => c.Y) + cells.Max(c => c.Y) + 1, cells.Min(c => c.Z) + cells.Max(c => c.Z) + 1) * 0.5f;

    // ---------------------------------------------------------------- the position lights

    [Theory]
    [MemberData(nameof(Ships))]
    public void EveryPositionLight_SitsOnItsShip(string ship)
    {
        var cells = Ship(ship);
        var at = cells.ToDictionary(c => (c.X, c.Y, c.Z));
        Assert.True(HullLampPlaces.TryFind(cells, Content, Middle(cells), out var port, out var starboard, out var stern));

        // The stern light: on the middle line, in free space, with the surface of a real hull block close below.
        Assert.Equal(Middle(cells).X, stern.X, 3);
        Assert.False(at.TryGetValue(CellOf(stern), out var inside) && ShapeCode.IsCube(inside.Shape), $"{ship}: inside a block");
        int x = (int)MathF.Floor(stern.X - 0.01f);
        var under = at[(x, (int)MathF.Floor(stern.Y - 0.2f), (int)MathF.Floor(stern.Z))];
        float surface = under.Y + (ShapeCode.IsCube(under.Shape) ? 1f : 0.5f); // the middle of a slope is half a block high
        Assert.True((BlockShape)ShapeCode.ShapeOf(under.Shape) is BlockShape.Cube or BlockShape.Ramp, $"{ship}: on a {(BlockShape)ShapeCode.ShapeOf(under.Shape)}");
        Assert.InRange(stern.Y - surface, 0.05f, 0.2f);

        // The side lights: the middle of the lens lies in the lamp, red to port and green to starboard, both on one line.
        foreach (var (place, key) in new[] { (port, "light_red"), (starboard, "light_green") })
        {
            if (!at.TryGetValue(CellOf(place), out var lamp))
            {
                // The Star Dart's wing lamps are whole white blocks: the coloured lens lies on top.
                lamp = at[CellOf(place - Vector3.UnitY)];
                Assert.Equal("star_dart", ship);
                Assert.Equal("light_white", KeyOf(lamp));
                Assert.True(ShapeCode.IsCube(lamp.Shape), $"{ship}: over a lamp that is no whole block");
                Assert.InRange(place.Y - lamp.Y, 1f, 1.1f);
                Assert.InRange(place.X - lamp.X, 0.1f, 0.9f);
                continue;
            }

            Assert.Equal(key, KeyOf(lamp));
            Assert.Equal((int)BlockShape.Slab, ShapeCode.ShapeOf(lamp.Shape)); // half a block high: the old place hung over it
            Assert.InRange(place.Y - lamp.Y, 0.1f, 0.4f);
            Assert.InRange(place.X - lamp.X, 0.1f, 0.9f);
        }

        Assert.Equal((port.Y, port.Z), (starboard.Y, starboard.Z));
    }

    private static (int X, int Y, int Z) CellOf(Vector3 p) => ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));

    [Fact]
    public void ALightNeedsNoLamp_AndNoSmallPartCarriesOne()
    {
        ushort wall = HullDetailPlanTests.Id("iron_wall");
        var cells = new List<HullCell>();
        for (int i = 0; i < 4 * 3 * 5; i++)
        {
            cells.Add(new HullCell(i % 4, (i / 4) % 3, i / 12, wall));
        }

        Assert.True(HullLampPlaces.TryFind(cells, Content, Middle(cells), out var port, out var starboard, out var stern));
        Assert.Equal(new Vector3(2f, 3f + HullLampPlaces.SternLift, 0.5f), stern); // between the two middle blocks of the rear edge
        Assert.Equal(3f, stern.Y - HullLampPlaces.SternLift, 3);
        Assert.Equal(0f, port.X, 0);
        Assert.Equal(4f, starboard.X, 0);

        // A pipe over the rear edge, an antenna on top and a vent on the flank change nothing but the place under the pipe.
        cells.Add(new HullCell(1, 3, 0, wall, ShapeCode.Pack(BlockShape.PipeRun, 0)));
        cells.Add(new HullCell(2, 3, 0, wall, ShapeCode.Pack(BlockShape.PipeRun, 0)));
        cells.Add(new HullCell(0, 3, 1, wall, ShapeCode.Pack(BlockShape.Antenna, 0)));
        cells.Add(new HullCell(-1, 1, 2, wall, ShapeCode.Pack(BlockShape.HullVent, 0, 3)));
        Assert.True(HullLampPlaces.TryFind(cells, Content, new Vector3(2f, 1.5f, 2.5f), out var port2, out _, out var stern2));
        Assert.Equal(port, port2);
        Assert.Equal((3f + HullLampPlaces.SternLift, 0.5f), (stern2.Y, stern2.Z));
        Assert.DoesNotContain((int)stern2.X, new[] { 1, 2 });
        Assert.False(HullLampPlaces.TryFind(new List<HullCell>(), Content, Vector3.Zero, out _, out _, out _));
    }

    /// <summary>The open jet (#4783) is small, but it wears the same finish as every other hull: a bell on each engine and some plates.</summary>
    [Fact]
    public void TheStarDart_HasTwoBells_AndPlates()
    {
        var cells = Ship("star_dart");
        var counts = Enum.GetValues<HullDetailLevel>().Select(level => HullDetailPlan.Build(cells, Content, new HullDetailOptions { Level = level }))
            .Select(plan => (plan.BellCount, plan.PlateCount)).ToList();
        Assert.All(counts, c => Assert.Equal(2, c.BellCount));
        Assert.Equal("0 14 26 26", string.Join(" ", counts.Select(c => c.PlateCount)));
    }

    // ---------------------------------------------------------------- the belly

    [Theory]
    [MemberData(nameof(Ships))]
    public void FromBelow_AShipShowsHull_AndNoFloorOfARoom(string ship)
    {
        var cells = Ship(ship);
        foreach (var level in Enum.GetValues<HullDetailLevel>())
        {
            var plan = HullDetailPlan.Build(cells, Content, new HullDetailOptions { Level = level });
            int floors = 0;
            foreach (var c in cells.Where(c => cells.All(o => o.X != c.X || o.Z != c.Z || o.Y >= c.Y)))
            {
                string key = KeyOf(c);
                bool hull = key is "iron_wall" or "engine_nozzle" || key.StartsWith("light", StringComparison.Ordinal) || key.StartsWith("glass", StringComparison.Ordinal)
                    || SmallParts.Contains(((BlockShape)ShapeCode.ShapeOf(c.Shape)).ToString());
                Assert.True(hull != plan.WearsHullBelow(c.X, c.Y, c.Z), $"{ship} {level}: {key} at {c.X},{c.Y},{c.Z}");
                floors += hull ? 0 : 1;
            }

            Assert.True(floors > 0 || Content.GetShip(ship)!.OpenCockpit, $"{ship}: no room lies on the belly"); // an open ship has no room
        }
    }

    [Fact]
    public void TheEditorABigHullAndAPlayersOwnUnderside_KeepTheirFaces()
    {
        ushort wall = HullDetailPlanTests.Id("iron_wall"), floor = HullDetailPlanTests.Id("medbay_panel");
        var cells = new List<HullCell>();
        for (int i = 0; i < 7 * 5 * 9; i++)
        {
            int x = i % 7, y = (i / 7) % 5, z = i / 35;
            bool shell = x is 0 or 6 || y is 0 or 4 || z is 0 or 8;
            if (shell)
            {
                cells.Add(new HullCell(x, y, z, y == 0 && x is 3 && z is 3 or 4 ? floor : wall, 0, x == 3 && y == 0 && z == 4 ? HullCell.LookOf(0x2244AA, 0) : 0));
            }
        }

        cells.Add(new HullCell(4, -1, 5, floor)); // somebody's own coloured block under the hull
        bool Wears(HullDetailOptions options, int x, int y, int z) => HullDetailPlan.Build(cells, Content, options).WearsHullBelow(x, y, z);

        Assert.True(Wears(new HullDetailOptions(), 3, 0, 3));
        Assert.False(Wears(new HullDetailOptions(), 3, 0, 4)); // dyed by hand: that is what they want to see
        Assert.False(Wears(new HullDetailOptions(), 4, -1, 5));
        Assert.False(Wears(new HullDetailOptions { FaceTaken = (x, _, z, face) => x == 3 && z == 3 && face == 1 }, 3, 0, 3)); // a poster
        Assert.False(Wears(new HullDetailOptions { Belly = false }, 3, 0, 3));
        Assert.False(Wears(new HullDetailOptions { Large = true }, 3, 0, 3));
        Assert.False(Wears(new HullDetailOptions { Plates = false }, 3, 0, 3));

        var plan = HullDetailPlan.Build(cells, Content, new HullDetailOptions());
        var without = HullDetailPlan.Build(cells.Where(c => c.X != 3 || c.Y != 0 || c.Z != 3).ToList(), Content, new HullDetailOptions());
        Assert.Contains(new ChunkCoord(0, 0, 0), plan.ChunksUnlike(without));
        plan.ForgetAround(new Vector3i(3, 0, 3));
        Assert.False(plan.WearsHullBelow(3, 0, 3)); // the block there is another one now
    }

    [Fact]
    public void OnlyPotato_ShowsTheOldFlatPanels_AndNotOnAHullThatNeverHadThem()
    {
        var cells = HullDetailPlanTests.Ship("ship_scout", trimmed: true);
        bool Flat(HullDetailLevel level, bool wanted) => HullDetailPlan.Build(cells, Content, new HullDetailOptions { Level = level, FlatPanels = wanted }).FlatPanels;

        Assert.True(Flat(HullDetailLevel.Potato, true));
        Assert.False(Flat(HullDetailLevel.Potato, false));
        Assert.False(Flat(HullDetailLevel.Low, true));
        Assert.False(Flat(HullDetailLevel.High, true));
    }

    /// <summary>The Unity side, read as text because no pull request check compiles it.</summary>
    [Fact]
    public void TheClient_HandsTheFormsOver_AndDrawsTheBelly()
    {
        string Script(string name) => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

        Assert.Contains("ShipNavLights.Attach(_ship.transform, _shipCells, _shipShapes, _shipCentre, Game?.Content);", Script("SpaceView.ShipFx.cs"));
        Assert.Contains("_shipCells, _shipShapes, _shipCentre, Game?.Content);", Script("SpaceView.Structures.cs"));
        Assert.Contains("ShipMeshBuilder.ShapesOf(rd), pivot, Game.Content);", Script("SpaceView.Entities.cs"));
        Assert.Contains("hull.WearsHullBelow(wx, wy, wz)", Script("ChunkMesher.cs"));
        Assert.Contains("FlatPanels = false", Script("EscortCruiserHullView.cs")); // the cruiser never had the flat panels
    }
}

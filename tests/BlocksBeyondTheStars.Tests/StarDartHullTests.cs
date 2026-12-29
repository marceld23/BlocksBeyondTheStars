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
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4783: the hull of the Star Dart as the server builds it. It is measured in eighths of a cell, because its slopes, steps
/// and half blocks decide whether one can walk in, sit down and look out. The layout is written by tools/ships/star_dart.py.
/// </summary>
public sealed class StarDartHullTests : IDisposable
{
    private const int R = 8;
    private const string Key = "star_dart";

    private static readonly Vector3i Seat = new(1, 2, 8);
    private static readonly Vector3i LegRoom = new(1, 2, 9);
    private static readonly Vector3i Panel = new(1, 2, 10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_stardart_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly SqliteWorldRepository _repo;
    private readonly SpaceStructure _hull;
    private readonly ShipLayout _layout;
    private readonly HashSet<(int X, int Y, int Z)> _solid = new();

    public StarDartHullTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "jet"));
        var config = new ServerConfig { WorldName = "jet", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), _repo);
        _hull = server.BuildNpcShipStructureForTest(Key);
        _layout = _content.GetShipLayout(_content.GetShip(Key)!.Layout)!;
        foreach (var cell in _hull.Cells.Keys)
        {
            _solid.UnionWith(ShipTrimPartsTests.Filled(_hull.LookAt(cell).Shape).Select(v => ((cell.X * R) + v.X, (cell.Y * R) + v.Y, (cell.Z * R) + v.Z)));
        }
    }

    public void Dispose()
    {
        _repo.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    private string BlockAt(Vector3i cell) => _content.BlockById(_hull.Get(cell))!.Key;

    [Fact]
    public void TheHull_IsTheLayout_NoFloorAndNoLampAdded()
    {
        Assert.Equal(183, _layout.Cells.Count);
        Assert.Equal(_layout.Cells.Select(c => (c.X, c.Y, c.Z)).OrderBy(c => c), _hull.Cells.Keys.Select(c => (c.X, c.Y, c.Z)).OrderBy(c => c));
        Assert.Equal(new[] { (-5, 1, 7), (7, 1, 7) }, _hull.Cells.Keys.Where(c => BlockAt(c).StartsWith("light_", StringComparison.Ordinal)).Select(c => (c.X, c.Y, c.Z)).OrderBy(c => c));
        Assert.All(_layout.Cells, c => Assert.Equal((c.Shape, c.Tint), (_hull.LookAt(new Vector3i(c.X, c.Y, c.Z)).Shape, _hull.LookAt(new Vector3i(c.X, c.Y, c.Z)).Tint)));
        Assert.Empty(_hull.DoorCells);
    }

    [Fact]
    public void Size_Is13By5By15_AndFitsALandingSquare()
    {
        Assert.Equal((-5, 7), (_hull.Cells.Keys.Min(c => c.X), _hull.Cells.Keys.Max(c => c.X)));
        Assert.Equal((0, 4), (_hull.Cells.Keys.Min(c => c.Y), _hull.Cells.Keys.Max(c => c.Y)));
        Assert.Equal((0, 14), (_hull.Cells.Keys.Min(c => c.Z), _hull.Cells.Keys.Max(c => c.Z)));
        Assert.Equal((3, 4, 15), (_hull.Width, _hull.Height, _hull.Length));
    }

    [Fact]
    public void LeftAndRight_AreMirrorImages()
    {
        foreach (var cell in _hull.Cells.Keys)
        {
            var (a, b) = (_hull.LookAt(cell), _hull.LookAt(new Vector3i(_hull.Width - 1 - cell.X, cell.Y, cell.Z)));
            Assert.Equal((a.Block, a.Tint, ShapeCode.ShapeOf(a.Shape)), (b.Block, b.Tint, ShapeCode.ShapeOf(b.Shape)));
            Assert.True(ShipTrimPartsTests.Filled(a.Shape).Select(v => (R - 1 - v.X, v.Y, v.Z)).ToHashSet().SetEquals(ShipTrimPartsTests.Filled(b.Shape)), $"the form at {cell} has no mirror image");
        }
    }

    [Fact]
    public void NoPieceHangsFree()
    {
        var left = new HashSet<(int X, int Y, int Z)>(_solid);
        int piece = ShipTrimPartsTests.Piece(left);
        Assert.True(left.Count == 0, $"beside a hull of {piece}: " + string.Join(" ", left.Select(v => (Math.Floor(v.X / (double)R), v.Y / R, v.Z / R)).Distinct().Take(8)));
    }

    [Fact]
    public void TwoEngines_BlowIntoTheOpen()
    {
        var engines = _hull.Cells.Keys.Where(c => BlockAt(c) == ShipCellBlocks.EngineNozzleBlock).OrderBy(c => c.X).ToList();
        Assert.Equal(new[] { new Vector3i(0, 1, 0), new Vector3i(2, 1, 0) }, engines);
        Assert.DoesNotContain(_hull.Cells.Keys, c => c.Z < 0);
        Assert.All(engines, e => Assert.False(_hull.Shapes.ContainsKey(e)));
    }

    [Fact]
    public void TheOwnersColour_IsOnTheFrontHullAndTheFins_AndNowhereElse()
    {
        var own = _hull.Cells.Keys.Where(c => BlockAt(c) == "iron_wall" && _hull.LookAt(c).Tint == 0).ToList();
        Assert.All(own, c => Assert.True(c.Z is >= 8 and <= 11 || (c.Y >= 3 && c.Z is >= 1 and <= 3), $"{c} wears the owner's colour"));
        Assert.Equal(24, own.Count(c => c.Y >= 3)); // both fins as a whole
        Assert.Contains(own, c => c == new Vector3i(1, 2, 11));
        Assert.Contains(_hull.Cells.Keys, c => _hull.LookAt(c).Tint == 0xE0B12E); // the yellow stripe is dyed
    }

    [Fact]
    public void TheSeat_IsUnderTheOpenSky_WithRoomForLegsAndHead()
    {
        Assert.Empty(OpenCockpitRules.Problems(_layout));
        Assert.True(FurnitureShapes.IsSeat(ShapeCode.ShapeOf(_hull.LookAt(Seat).Shape)));
        Assert.True(FurnitureShapes.TrySeatFacingYawDegrees(_hull.LookAt(Seat).Shape, out float yaw));
        Assert.Equal(0f, yaw); // toward the bow
        Assert.Contains(_hull.StationCells, s => s.Type == "cockpit" && s.Cell == Panel);
        Assert.DoesNotContain(_hull.Cells.Keys, c => c.X == Seat.X && c.Z == Seat.Z && c.Y > Seat.Y);
        for (int y = 0; y < 3; y++)
        {
            Assert.True(_hull.Get(new Vector3i(LegRoom.X, LegRoom.Y + y, LegRoom.Z)).IsAir);
        }

        Assert.Equal((int)BlockShape.Cube, ShapeCode.ShapeOf(_hull.LookAt(new Vector3i(LegRoom.X, LegRoom.Y - 1, LegRoom.Z)).Shape));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    public void ThePilot_SeesFreelyAhead(int pitch)
    {
        const float SeatedEye = 1.05f; // PlayerController.Rest.cs
        for (int yaw = -90; yaw <= 90; yaw += 10)
        {
            double p = pitch * Math.PI / 180, a = yaw * Math.PI / 180;
            var (dx, dy, dz) = (Math.Cos(p) * Math.Sin(a), Math.Sin(p), Math.Cos(p) * Math.Cos(a));
            for (double d = 0.3; d < 12; d += 0.06)
            {
                int x = (int)Math.Floor((1.5 + (dx * d)) * R), y = (int)Math.Floor((2 + SeatedEye + (dy * d)) * R), z = (int)Math.Floor((8.5 + (dz * d)) * R);
                var cell = new Vector3i((int)Math.Floor(x / (double)R), y / R, (int)Math.Floor(z / (double)R));
                Assert.True(!_solid.Contains((x, y, z)) || BlockAt(cell) == "glass_clear", $"{cell} stands in the view at {yaw} degrees");
            }
        }
    }

    [Theory]
    [InlineData(-3f)]
    [InlineData(6f)]
    public void OneWalksIn_WithoutAJump(float startX)
    {
        // A body 0.7 wide and 1.8 high that climbs at most 0.6 at once, as on foot in the game (WorldRig).
        var height = new Dictionary<(int X, int Z), double> { [((int)(startX * R), 10 * R)] = 0 };
        var todo = new Queue<(int X, int Z)>(height.Keys);
        while (todo.Count > 0)
        {
            var at = todo.Dequeue();
            foreach (var next in new[] { (at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1) })
            {
                if (next.Item1 is < -64 or > 88 || next.Item2 is < -16 or > 136 || height.ContainsKey(next) || Stand(next, height[at]) is not { } feet)
                {
                    continue;
                }

                height[next] = feet;
                todo.Enqueue(next);
            }
        }

        var inside = height.Where(h => h.Key.X == 12 && h.Key.Z == (9 * R) + 4).ToList();
        Assert.True(inside.Count == 1, "the pilot's place is reached from the ground");
        Assert.Equal(2.0, inside[0].Value, 3);
    }

    /// <summary>The height a body stands at with its middle over a point, coming from <paramref name="feet"/>; null = no way.</summary>
    private double? Stand((int X, int Z) at, double feet)
    {
        const int Radius = 3; // seven eighths of a cell across: a little wider than the body
        var under = new List<(int X, int Z)>();
        for (int x = at.X - Radius; x <= at.X + Radius; x++)
        {
            for (int z = at.Z - Radius; z <= at.Z + Radius; z++)
            {
                under.Add((x, z));
            }
        }

        int reach = (int)Math.Floor((feet + 0.6) * R);
        int floor = 0;
        foreach (var (x, z) in under)
        {
            for (int y = reach - 1; y >= floor; y--)
            {
                if (_solid.Contains((x, y, z)))
                {
                    floor = y + 1;
                    break;
                }
            }
        }

        return under.Any(c => Enumerable.Range(floor, (int)(1.8 * R)).Any(y => _solid.Contains((c.X, y, c.Z)))) ? null : floor / (double)R;
    }
}

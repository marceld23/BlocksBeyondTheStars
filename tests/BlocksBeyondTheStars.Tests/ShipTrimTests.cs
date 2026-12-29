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
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4762, #4764, #4765: the trims of the shipped ships against the plain hull they are laid over. The cabin, its air, its
/// doors and the ship's extent stay; the way in and the plumes stay free; the left side looks like the right one.
/// </summary>
public sealed class ShipTrimTests : IDisposable
{
    private static readonly GameContent Trimmed = TestContent.Shared;
    private static readonly GameContent Plain = PlainContent();
    private static readonly Vector3i[] Sides = { new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1) };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shiptrim_" + Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _repos = new();

    public static TheoryData<string> Ships => new() { "starter", "scout", "corvette", "courier", "hauler", "thunderbolt", "deathblock", "hammerhead" };

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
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

    private SpaceStructure Hull(string ship, GameContent content)
    {
        string name = content == Plain ? "plain" : "trimmed";
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
        var hull = server.BuildNpcShipStructureForTest(ship);
        ShipExtensionGeometry.EnsureShipAir(hull, content);
        return hull;
    }

    private static HullLook Look(SpaceStructure s, Vector3i cell) => s.LookAt(cell);

    [Theory]
    [MemberData(nameof(Ships))]
    public void TheTrim_FitsItsHull_AndLeavesTheCabinTheAirTheDoorsAndTheExtent(string ship)
    {
        var plain = Hull(ship, Plain);
        var hull = Hull(ship, Trimmed);
        var trim = Trimmed.GetShipTrim(ship)!;
        var changes = ShipTrims.Resolve(trim, Trimmed, c => Look(plain, c));

        Assert.Equal(trim.Cells.Count, changes.Count); // every line of the file lies on the hull and changes something
        Assert.All(changes, c => Assert.Equal(c.Trimmed, Look(hull, c.Cell)));
        var changed = changes.Select(c => c.Cell).ToHashSet();
        Assert.All(plain.Cells.Keys.Where(c => !changed.Contains(c)), c => Assert.Equal(Look(plain, c), Look(hull, c)));
        Assert.Equal(plain.Cells.Count + changes.Count(c => c.Part), hull.Cells.Count);

        Assert.Equal(plain.SealedAir!.OrderBy(Order), hull.SealedAir!.OrderBy(Order));
        Assert.Equal((plain.ExtentMin, plain.ExtentMax), (hull.ExtentMin, hull.ExtentMax));
        Assert.Equal((plain.Width, plain.Height, plain.Length), (hull.Width, hull.Height, hull.Length));
        Assert.Equal(plain.DoorCells, hull.DoorCells);
        Assert.Equal(ShipExtensionGeometry.DoorOpeningCells(plain).OrderBy(Order), ShipExtensionGeometry.DoorOpeningCells(hull).OrderBy(Order));
        Assert.Equal(ShipExtensionGeometry.ShipHatchCells(plain), ShipExtensionGeometry.ShipHatchCells(hull));
        Assert.Equal(plain.StationCells, hull.StationCells);
        Assert.Equal(plain.Cells.Count, hull.HullCellCount); // a small part is no hull: raiders keep their hull points
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void TheWayIn_AndThePlumes_StayFree(string ship)
    {
        var plain = Hull(ship, Plain);
        var hull = Hull(ship, Trimmed);
        var openings = ShipExtensionGeometry.DoorOpeningCells(plain);
        foreach (var door in openings.Where(c => c.Z == 0))
        {
            Assert.All(Enumerable.Range(-1, 3), dx =>
            {
                var sill = new Vector3i(door.X + dx, 0, 0);
                Assert.True(ShapeCode.IsCube(hull.LookAt(sill).Shape), $"the step at {sill} is a full block");
                for (int y = 0; y <= plain.Height; y++)
                {
                    var before = new Vector3i(door.X + dx, y, -1);
                    Assert.Equal(plain.Get(before), hull.Get(before)); // nothing new in front of the hatch
                }
            });
        }

        ushort nozzle = Trimmed.GetBlock(ShipCellBlocks.EngineNozzleBlock)!.NumericId.Value;
        var engines = hull.Cells.Keys.Where(c => hull.Get(c).Value == nozzle && !hull.Shapes.ContainsKey(c)).ToList();
        Assert.NotEmpty(engines);
        Assert.All(engines, e =>
        {
            for (int z = e.Z - 1; z >= hull.ExtentMin.Z; z--)
            {
                Assert.True(hull.Get(new Vector3i(e.X, e.Y, z)).IsAir, $"the plume of {e} is free");
            }
        });
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void LeftAndRight_LookAlike_WhereverTheHullIs(string ship)
    {
        var plain = Hull(ship, Plain);
        var hull = Hull(ship, Trimmed);
        foreach (var cell in hull.Cells.Keys)
        {
            var mirror = new Vector3i(plain.Width - 1 - cell.X, cell.Y, cell.Z);
            if (plain.LookAt(cell) != plain.LookAt(mirror) && !IsPad(plain.Get(cell)) && !IsPad(plain.Get(mirror)))
            {
                continue; // the hull itself differs: a room's warm lamp, a nav lamp, the Thunderbolt's one bow gun, the Corvette's hatch
            }

            var (a, b) = (hull.LookAt(cell), hull.LookAt(mirror));
            Assert.True(ShapeCode.ShapeOf(a.Shape) == ShapeCode.ShapeOf(b.Shape) && a.Tint == b.Tint, $"{cell} is {a}, {mirror} is {b}");
        }
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void TheShip_HasADarkBellyLine_OneStripe_AndNoRoomFloorUnderItsWalls(string ship)
    {
        const int Belly = 0x5A646F;
        var hull = Hull(ship, Trimmed);
        bool Outside(Vector3i c) => hull.Get(c).IsAir && !hull.SealedAir!.Contains(c);
        bool InBox(Vector3i c) => c.X >= 0 && c.X < hull.Width && c.Z >= 0 && c.Z < hull.Length;
        var rim = hull.Cells.Keys.Where(c => c.Y == 0 && InBox(c) && Sides.Any(d => Outside(c + d))).ToList();
        Assert.NotEmpty(rim);
        Assert.All(rim, c => Assert.Equal(("iron_wall", Belly), (Trimmed.BlockById(hull.Get(c))!.Key, hull.LookAt(c).Tint)));

        var accents = hull.Mods.Where(m => m.Value.Tint != 0 && m.Value.Tint != Belly && m.Key.Y > 0 && Trimmed.BlockById(hull.Get(m.Key))!.Key == "iron_wall").ToList();
        Assert.Single(accents.Select(m => m.Value.Tint).Distinct());
        Assert.Contains(accents, m => m.Key.X < hull.Width / 2);
        Assert.Contains(accents, m => m.Key.X > hull.Width / 2);
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void SmallParts_AreFew_AndStandOnAHullPlate_AwayFromGlassAndEngines(string ship)
    {
        var plain = Hull(ship, Plain);
        var all = ShipTrims.Resolve(Trimmed.GetShipTrim(ship), Trimmed, c => Look(plain, c)).Where(c => c.Part).ToList();
        var parts = all.Where(c => BuiltInBitmapForms.TryGetVoxels(ShapeCode.ShapeOf(c.Trimmed.Shape), out _)).ToList();
        Assert.InRange(all.Count - parts.Count, 0, 2); // the pieces that join a gun or a lamp to the hull are no fittings
        Assert.All(all, c => Assert.Equal("iron_wall", Trimmed.BlockById(plain.Get(c.Support))?.Key));
        Assert.InRange(parts.Count, 6, plain.Cells.Count < 200 ? 10 : 24);
        var hull = Hull(ship, Trimmed);
        foreach (var part in parts)
        {
            var (dx, dy, dz) = ShapeCode.FaceDirection(ShapeCode.UpFaceOf(part.Trimmed.Shape));
            var under = hull.LookAt(new Vector3i(part.Cell.X - dx, part.Cell.Y - dy, part.Cell.Z - dz));
            Assert.Equal("iron_wall", Trimmed.BlockById(new BlockId(under.Block))?.Key);
            Assert.True(ShapeCode.IsCube(under.Shape), $"{part.Cell} stands on a flat plate");
            Assert.Equal(new Vector3i(part.Cell.X - dx, part.Cell.Y - dy, part.Cell.Z - dz), part.Support);
            Assert.All(ShipExtensionGeometry.AirSteps, d => Assert.DoesNotContain(
                Trimmed.BlockById(plain.Get(part.Cell + d))?.Key, new[] { "glass", "glass_clear", ShipCellBlocks.EngineNozzleBlock }));
        }
    }

    [Fact]
    public void TheDeathblock_KeepsItsSquareRoof_TheOthersHaveSlopes_AndGunsHaveBarrels()
    {
        static int Form(SpaceStructure s, int x, int y, int z) => ShapeCode.ShapeOf(s.LookAt(new Vector3i(x, y, z)).Shape);

        var deathblock = Hull("deathblock", Trimmed);
        Assert.All(deathblock.Cells.Keys.Where(c => c.Y == deathblock.Height && c.Z >= 0), c => Assert.True(ShapeCode.IsCube(deathblock.LookAt(c).Shape)));
        Assert.Equal((int)BlockShape.GunBarrel, Form(deathblock, 0, 2, 4));
        Assert.Equal((int)BlockShape.GunMuzzle, Form(deathblock, 0, 2, 5));

        var scout = Hull("scout", Trimmed);
        Assert.Equal((int)BlockShape.Ramp, Form(scout, 0, 4, 2));
        Assert.Equal((int)BlockShape.CornerRamp, Form(scout, 0, 4, 0));
        Assert.Equal((int)BlockShape.Ramp, Form(scout, 2, 4, 0)); // the edge above the hatch
        Assert.Equal((int)BlockShape.InnerCornerRamp, Form(Hull("thunderbolt", Trimmed), 1, 4, 7));
        Assert.Equal((int)BlockShape.GunMuzzle, Form(Hull("corvette", Trimmed), 0, 2, 7));
    }

    [Fact]
    public void ASlope_LooksOutOfTheHull_AndIsFullTowardTheCabin()
    {
        var hull = Hull("starter", Trimmed);
        // Left roof edge: the high side points to the middle of the ship; right roof edge the other way round.
        Assert.Equal((1, 0), ShapeCode.YawDirection(ShapeCode.OrientationOf(hull.LookAt(new Vector3i(0, 4, 3)).Shape)));
        Assert.Equal((-1, 0), ShapeCode.YawDirection(ShapeCode.OrientationOf(hull.LookAt(new Vector3i(4, 4, 3)).Shape)));
        Assert.Equal((0, 1), ShapeCode.YawDirection(ShapeCode.OrientationOf(hull.LookAt(new Vector3i(2, 4, 0)).Shape)));
        Assert.Equal(1, ShapeCode.UpFaceOf(hull.LookAt(new Vector3i(0, 0, 4)).Shape)); // the belly edge hangs from the floor
    }

    [Fact]
    public void AShapedCell_HoldsTheAir_OnlyWhileItIsTheDesignsOwn()
    {
        var hull = Hull("starter", Trimmed);
        var edge = new Vector3i(1, 4, 6);
        Assert.False(ShapeCode.IsCube(hull.LookAt(edge).Shape));
        int sealedCells = hull.SealedAir!.Count;

        // A slope the owner puts into the roof instead of a plate leaks, as everywhere else.
        var roof = hull.Cells.Keys.First(c => c.Y == 4 && ShapeCode.IsCube(hull.LookAt(c).Shape)
            && hull.SealedAir!.Contains(new Vector3i(c.X, c.Y - 1, c.Z)));
        hull.Set(roof, hull.Get(roof), 0, 0, ShapeCode.Pack(BlockShape.Ramp, 1));
        ShipExtensionGeometry.EnsureShipAir(hull, Trimmed);
        Assert.True(hull.SealedAir!.Count < sealedCells);
    }

    [Fact]
    public void ATrimThatDoesNotFit_IsNamedAtLoad()
    {
        var content = TestContent.Fresh();
        content.SetShipTrims(new[]
        {
            new ShipTrim
            {
                Key = "scout",
                Cells =
                {
                    new ShipTrimCell { X = 40, Y = 0, Z = 0, Form = 5 },
                    new ShipTrimCell { X = 0, Y = 4, Z = 0, Form = 200 },
                    new ShipTrimCell { X = 0, Y = 4, Z = 1, Form = 5, Part = true, Block = "iron_wall" },
                    new ShipTrimCell { X = 0, Y = 4, Z = 2, Block = "no_such_block" },
                    new ShipTrimCell { X = 0, Y = 4, Z = 2 },
                    new ShipTrimCell { X = 0, Y = 9, Z = 2, Form = 5, Part = true, Block = "iron_wall" },
                },
            },
            new ShipTrim { Key = "no_such_ship" },
        });
        var problems = Assert.ThrowsAny<Exception>(content.Validate).Message;
        foreach (string part in new[]
                 {
                     "(40,0,0) is no cell of the hull", "(0,4,0) has an unknown form", "(0,4,1) is a part on a cell the hull already uses",
                     "unknown block 'no_such_block'", "(0,4,2) is listed twice", "(0,4,2) changes nothing", "(0,9,2) is a part outside",
                     "'no_such_ship': no ship type",
                 })
        {
            Assert.Contains(part, problems, StringComparison.Ordinal);
        }
    }

    private static bool IsPad(BlockId block)
        => Plain.BlockById(block)?.Key is "medbay_panel" or "lab_panel" or "cargo_floor" or "engine_panel" or "metal_panel";

    private static (int X, int Y, int Z) Order(Vector3i c) => (c.X, c.Y, c.Z);
}

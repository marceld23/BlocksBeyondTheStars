// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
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
/// #4765: the small parts of a trim are decoration. None hangs in the air once its plate is gone, none stands in a room the
/// owner built onto the hull, and the owner takes them out and builds in their place like in any free cell.
/// </summary>
public sealed class ShipTrimPartsTests : IDisposable
{
    private const string Store = "ship:Pilot";
    private const int R = 8;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shiptrimparts_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<IDisposable> _repos = new();
    private PlayerSession? _pilot;

    public static TheoryData<string> Ships => new()
    {
        "starter", "scout", "corvette", "courier", "hauler", "thunderbolt", "deathblock", "hammerhead", "guardian_drone", "guardian_ufo",
    };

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

    private (SvGameServer Server, SqliteWorldRepository Repo) Started(string ship)
    {
        string name = ship + _repos.Count;
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 7, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = true };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        _pilot = server.AddLocalPlayer("Pilot");
        _pilot.State.InstantBuild = true;
        server.Ship.ShipType = ship;
        return (server, repo);
    }

    private static SpaceStructure Aboard(SvGameServer server)
    {
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        return server.PlacedHullForTest("Pilot", construction: false)!;
    }

    private static SpaceStructure Built(SvGameServer server) => server.BuildShipStructureForTest("Pilot");

    private ushort Id(string block) => _content.GetBlock(block)!.NumericId.Value;

    private List<ShipTrimChange> PartsOf(string ship)
    {
        var plain = TestContent.Fresh();
        plain.SetShipTrims(null);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "plain" + ship));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = "plain" + ship, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var hull = new SvGameServer(config, plain, new LoopbackServerTransport(new LoopbackLink()), repo).BuildNpcShipStructureForTest(ship);
        var parts = ShipTrims.Resolve(_content.GetShipTrim(ship), _content, hull.LookAt).Where(c => c.Part).ToList();
        Assert.NotEmpty(parts);
        Assert.All(parts, c => Assert.False(hull.Get(c.Support).IsAir, $"{c.Cell} is held by a cell of the plain hull"));
        return parts;
    }

    private static void Edit(SvGameServer server, Vector3i cell, string? item)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent
        {
            StructureId = Store,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            ItemKey = item ?? string.Empty,
            Mine = item is null,
        });

    [Theory]
    [MemberData(nameof(Ships))]
    public void WithoutItsPlate_NoPartHangsInTheAir_AndNoneIsHullToRepair(string ship)
    {
        var parts = PartsOf(ship);
        var (server, repo) = Started(ship);
        var whole = Built(server);
        Assert.All(parts, c => Assert.Equal(c.Trimmed, whole.LookAt(c.Cell)));
        Assert.All(parts, c => Assert.DoesNotContain(c.Cell, whole.Baseline));

        foreach (var c in parts)
        {
            repo.SetStructureBlock(Store, c.Support, BlockId.AirValue, ShipExtensionGeometry.OwnerRemovedMark);
        }

        var opened = Built(server);
        Assert.All(parts, c => Assert.True(opened.Get(c.Cell).IsAir, $"the part at {c.Cell} has lost {c.Support}"));
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void ALostShip_HasNoPartOverAHole_AndTheRepairBringsPlateAndPartBack(string ship)
    {
        var parts = PartsOf(ship);
        var (server, _) = Started(ship);
        server.WreckShipHullForTest("Pilot");
        var wreck = Aboard(server);
        var hanging = parts.Where(c => wreck.Get(c.Support).IsAir).ToList();
        Assert.NotEmpty(hanging);
        Assert.All(parts, c => Assert.Equal(wreck.Get(c.Support).IsAir, wreck.Get(c.Cell).IsAir));

        var one = hanging[0];
        Assert.True(server.RepairShipForTest("Pilot", new RepairShipIntent { Mode = "cell", X = one.Support.X, Y = one.Support.Y, Z = one.Support.Z }));
        Assert.Equal(one.Trimmed, wreck.LookAt(one.Cell));
        Assert.True(server.RepairShipForTest("Pilot", new RepairShipIntent { Mode = "all" }));
        Assert.All(parts, c => Assert.Equal(c.Trimmed, wreck.LookAt(c.Cell)));
        Assert.Equal(0, server.ShipRepairMissingCellsForTest("Pilot"));
        var again = Built(server);
        Assert.All(wreck.Cells.Keys, c => Assert.Equal(wreck.LookAt(c), again.LookAt(c)));
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void AnUpperDeckOfTheOwners_HasNoPartOnItsFloor(string ship)
    {
        var parts = PartsOf(ship);
        var (server, repo) = Started(ship);
        var hull = Built(server);
        int top = hull.Height;
        var roof = hull.Cells.Keys.Where(c => c.Y == top && c.X >= 0 && c.X < hull.Width && c.Z >= 0 && c.Z < hull.Length).ToHashSet();
        Assert.NotEmpty(roof);
        foreach (var c in roof)
        {
            bool rim = ShipExtensionGeometry.AirSteps.Any(d => d.Y == 0 && !roof.Contains(c + d));
            for (int y = top + 1; y <= top + 4; y++)
            {
                var cell = new Vector3i(c.X, y, c.Z);
                if ((rim || y == top + 4) && (hull.Get(cell).IsAir || parts.Any(p => p.Cell == cell)))
                {
                    repo.SetStructureBlock(Store, cell, Id("stone"));
                }
            }
        }

        var deck = Built(server);
        ShipExtensionGeometry.EnsureShipAir(deck, _content);
        bool Inside(Vector3i c) => deck.SealedAir!.Contains(c) || (c.Y > top && c.Y < top + 4 && roof.Contains(new Vector3i(c.X, top, c.Z)));
        Assert.All(parts.Where(c => Inside(c.Cell)), c => Assert.True(deck.Get(c.Cell) == BlockId.Air || deck.Get(c.Cell).Value == Id("stone"),
            $"the part at {c.Cell} stands on the floor of the deck"));
        Assert.All(parts.Where(c => !deck.Get(c.Cell).IsAir && deck.LookAt(c.Cell) == c.Trimmed), c =>
            Assert.Contains(ShipExtensionGeometry.AirSteps, d => deck.Get(c.Cell + d).IsAir && !deck.SealedAir!.Contains(c.Cell + d)));
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void AWallOfTheOwners_InFrontOfAPart_LeavesNoPartBehindIt_AlsoTwoCellsAway(string ship)
    {
        var (server, repo) = Started(ship);
        foreach (var part in PartsOf(ship))
        {
            var away = new Vector3i(part.Cell.X - part.Support.X, part.Cell.Y - part.Support.Y, part.Cell.Z - part.Support.Z);
            var wall = new Vector3i(part.Cell.X + (3 * away.X), part.Cell.Y + (3 * away.Y), part.Cell.Z + (3 * away.Z));
            repo.SetStructureBlock(Store, wall, Id("stone"));
            Assert.True(Built(server).Get(part.Cell).IsAir, $"{part.Cell} behind the wall at {wall}");
            repo.SetStructureBlock(Store, wall, BlockId.AirValue);
            Assert.Equal(part.Trimmed, Built(server).LookAt(part.Cell));
        }
    }

    [Fact]
    public void OnFoot_APartComesOut_ABlockTakesItsPlace_AndAWallInFrontSendsItAway()
    {
        var (server, repo) = Started("thunderbolt");
        var live = Aboard(server);
        var vent = new Vector3i(2, 5, 2);
        var pipe = new Vector3i(3, 5, 2);
        var antenna = new Vector3i(4, 5, 6);
        Assert.All(new[] { vent, pipe, antenna }, c => Assert.True(live.Trim!.HoldsPart(live, c), $"a part at {c}"));

        Edit(server, new Vector3i(4, 6, 6), "stone");
        Assert.True(live.Get(new Vector3i(4, 6, 6)).IsAir, "an antenna holds no block");

        Edit(server, vent, null);
        Assert.True(live.Get(vent).IsAir);
        Edit(server, pipe, "stone");
        Assert.Equal(Id("stone"), live.Get(pipe).Value);

        // A room round the antenna, two cells away: its ceiling is straight in front of it.
        foreach (int y in new[] { 5, 6, 7, 8 })
        {
            Edit(server, new Vector3i(2, y, 6), "stone");
        }

        Edit(server, new Vector3i(3, 8, 6), "stone");
        Assert.True(live.Trim!.HoldsPart(live, antenna));
        Edit(server, new Vector3i(4, 8, 6), "stone");
        Assert.True(live.Get(antenna).IsAir, "the ceiling closes over it");

        Assert.Equal(0, server.ShipRepairMissingCellsForTest("Pilot"));
        var again = Built(server);
        Assert.All(new[] { vent, pipe, antenna }, c => Assert.Equal(live.LookAt(c), again.LookAt(c)));

        Edit(server, pipe, null);
        Assert.True(Built(server).Get(pipe).IsAir, "what the owner cleared stays clear");
        Assert.Contains(repo.LoadStructureEdits(Store), r => r.WorldPosition == pipe);
    }

    [Fact]
    public void OnASpacewalk_ThePlateTakesItsPartAlong_AndABlockTakesThePlaceOfAnother()
    {
        var (server, _) = Started("starter");
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        _pilot!.State.Position = new Vector3f(_pilot.State.Position.X, _pilot.State.Position.Y, origin.Z - 1000f);
        server.Tick(0.1);
        Assert.True(_pilot.State.InEva);

        ushort At(int x, int y, int z) => server.StructureBlockForTest("Pilot", x, y, z);
        Assert.NotEqual((ushort)0, At(1, 5, 1));
        Edit(server, new Vector3i(1, 4, 1), null);
        Assert.Equal((0, 0), (At(1, 4, 1), At(1, 5, 1)));
        Edit(server, new Vector3i(3, 5, 2), "stone");
        Assert.Equal(Id("stone"), At(3, 5, 2));
        var again = Built(server);
        Assert.True(again.Get(new Vector3i(1, 5, 1)).IsAir);
        Assert.Equal(Id("stone"), again.Get(new Vector3i(3, 5, 2)).Value);
    }

    [Fact]
    public void BesideAnOwnersDoor_TheLiveShip_LooksLikeTheNextBuild()
    {
        // The corvette's rear corner: the door's upper cell lies in the hull, so the slopes there stand against no opening.
        var (server, _) = Started("corvette");
        var live = Aboard(server);
        var door = new Vector3i(4, -1, 5);
        Edit(server, door, "door_slide");
        Assert.Contains(door, live.PlacedDoorAxes.Keys);
        var again = Built(server);
        Assert.All(live.Cells.Keys.Union(again.Cells.Keys), c => Assert.Equal(live.LookAt(c), again.LookAt(c)));
        Assert.False(ShapeCode.IsCube(again.LookAt(new Vector3i(4, 0, 6)).Shape));
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void EveryPieceOfTheShip_HoldsOnToTheRest(string ship)
    {
        var (server, _) = Started("starter");
        var hull = server.BuildNpcShipStructureForTest(ship);
        var left = new HashSet<(int X, int Y, int Z)>();
        foreach (var cell in hull.Cells.Keys)
        {
            left.UnionWith(Filled(hull.LookAt(cell).Shape).Select(v => ((cell.X * R) + v.X, (cell.Y * R) + v.Y, (cell.Z * R) + v.Z)));
        }

        var piece = Piece(left);
        Assert.True(left.Count == 0, $"hangs free of a hull of {piece}: " + string.Join(" ", left
            .Select(v => (Math.Floor(v.X / (double)R), Math.Floor(v.Y / (double)R), Math.Floor(v.Z / (double)R))).Distinct().Take(8)));
    }

    /// <summary>Takes the biggest connected piece out of the voxels and returns its size; what is left does not touch it.</summary>
    internal static int Piece(HashSet<(int X, int Y, int Z)> left)
    {
        var start = left.First(); // cells come in building order: the first is the floor of the hull
        var todo = new Stack<(int X, int Y, int Z)>();
        todo.Push(start);
        left.Remove(start);
        int count = 0;
        while (todo.Count > 0)
        {
            var (x, y, z) = todo.Pop();
            count++;
            foreach (var d in ShipExtensionGeometry.AirSteps)
            {
                var next = (x + d.X, y + d.Y, z + d.Z);
                if (left.Remove(next))
                {
                    todo.Push(next);
                }
            }
        }

        return count;
    }

    /// <summary>The filled eighths of a cell, for the forms a hull uses. A form not listed counts as a full block.</summary>
    internal static List<(int X, int Y, int Z)> Filled(int shape)
    {
        int form = ShapeCode.ShapeOf(shape);
        bool bitmap = BuiltInBitmapForms.TryGetVoxels(form, out string voxels);
        int grid = bitmap ? CustomShape.GridOf(voxels) : R;
        var filled = new List<(int X, int Y, int Z)>();
        for (int x = 0; x < R; x++)
        {
            for (int y = 0; y < R; y++)
            {
                for (int z = 0; z < R; z++)
                {
                    bool here = (BlockShape)form switch
                    {
                        BlockShape.Slab => y < R / 2,
                        BlockShape.Ramp => y <= z,
                        BlockShape.Stairs => y < R / 2 || z >= R / 2,
                        BlockShape.Chair => x is > 0 and < R - 1 && ((y == 3 && z is > 0 and < R - 1) || (z == 6 && y >= 3) || (y < 3 && x is 1 or R - 2 && z is 1 or R - 2)),
                        BlockShape.LowRamp => 2 * y <= z,
                        BlockShape.CornerRamp => y <= Math.Min(x, z),
                        BlockShape.InnerCornerRamp => y <= Math.Max(x, z),
                        _ => !bitmap || CustomShape.IsFilled(voxels, x * grid / R, y * grid / R, z * grid / R, grid),
                    };
                    if (here)
                    {
                        var t = BlockShapeFacts.Turn(shape, (2 * x) + 1 - R, (2 * y) + 1 - R, (2 * z) + 1 - R);
                        filled.Add(((t.X + R - 1) / 2, (t.Y + R - 1) / 2, (t.Z + R - 1) / 2));
                    }
                }
            }
        }

        return filled;
    }
}

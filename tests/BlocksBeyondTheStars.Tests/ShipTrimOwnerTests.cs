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
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4762: the trim on a ship somebody owns. It is never written into the save, it gives way to what the owner built and
/// hung, and neither damage nor a repair (from before the trims or after) switches it off.
/// </summary>
public sealed class ShipTrimOwnerTests : IDisposable
{
    private const string Store = "ship:Pilot";

    /// <summary>A sloped cell of the starter's left roof edge, its neighbours along the edge, and the cell above it.</summary>
    private static readonly Vector3i Edge = new(0, 4, 3);
    private static readonly Vector3i EdgeBehind = new(0, 4, 2);
    private static readonly Vector3i EdgeAhead = new(0, 4, 4);
    private static readonly Vector3i AboveEdge = new(0, 5, 3);

    /// <summary>A vent on the starter's roof.</summary>
    private static readonly Vector3i Vent = new(1, 5, 1);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shiptrimowner_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<IDisposable> _repos = new();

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

    private (SvGameServer Server, SqliteWorldRepository Repo, PlayerSession Pilot) Started(string name, IServerTransport? transport = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 7, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = true };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, _content, transport ?? new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var pilot = server.AddLocalPlayer("Pilot");
        pilot.State.InstantBuild = true;
        return (server, repo, pilot);
    }

    private ushort Id(string block) => _content.GetBlock(block)!.NumericId.Value;

    private static int Form(HullLook look) => ShapeCode.ShapeOf(look.Shape);

    private static HullLook Rebuilt(SvGameServer server, Vector3i cell) => server.BuildShipStructureForTest("Pilot").LookAt(cell);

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

    [Fact]
    public void AnExistingShip_GetsItsSlopesAtTheNextBuild_AndNothingIsWrittenToTheSave()
    {
        var (server, repo, _) = Started("fresh");
        Assert.Equal((int)BlockShape.Ramp, Form(Rebuilt(server, Edge)));
        Assert.Equal((int)BlockShape.HullVent, Form(Rebuilt(server, Vent)));
        Assert.Empty(repo.LoadStructureEdits(Store));
        Assert.Equal(0, server.ShipRepairMissingCellsForTest("Pilot"));
    }

    [Fact]
    public void ABlockBuiltAgainstASlope_GetsAFullSide_AtOnceAndAfterTheNextBuild_AndTheSlopeComesBack()
    {
        var link = new RecordingTransport();
        var (server, _, pilot) = Started("built", link);
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        var live = server.PlacedHullForTest("Pilot", construction: false)!;
        Assert.Equal((int)BlockShape.Ramp, Form(live.LookAt(Edge)));
        int stripe = live.LookAt(Edge).Tint;
        Assert.NotEqual(0, stripe);

        Edit(server, AboveEdge, "stone");
        Assert.Equal(Id("stone"), live.Get(AboveEdge).Value);
        Assert.Equal(0, live.LookAt(Edge).Shape);
        Assert.Equal(stripe, live.LookAt(Edge).Tint); // only the form gives way
        Assert.Contains(link.To<StructureBlockChanged>(pilot), m => (m.X, m.Y, m.Z) == (Edge.X, Edge.Y, Edge.Z) && m.Shape == 0 && m.Tint == stripe);
        Assert.Equal((int)BlockShape.Ramp, Form(live.LookAt(EdgeBehind))); // a corner is no shared face

        Assert.Equal(0, Rebuilt(server, Edge).Shape);
        Assert.Equal((int)BlockShape.Ramp, Form(Rebuilt(server, EdgeBehind)));

        Edit(server, AboveEdge, null);
        Assert.Equal((int)BlockShape.Ramp, Form(Rebuilt(server, Edge)));
    }

    [Fact]
    public void APartGivesWayToABlockBesideIt_AndIsNoHoleToRepair()
    {
        var (server, _, _) = Started("part");
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        var live = server.PlacedHullForTest("Pilot", construction: false)!;
        Assert.Equal((int)BlockShape.HullVent, Form(live.LookAt(Vent)));

        Edit(server, new Vector3i(Vent.X, Vent.Y, Vent.Z - 1), "stone");
        Assert.True(live.Get(Vent).IsAir);
        Assert.Equal(0, server.ShipRepairMissingCellsForTest("Pilot"));
        Assert.True(Rebuilt(server, Vent).IsAir);
        Assert.Equal((int)BlockShape.HullVent, Form(Rebuilt(server, new Vector3i(3, 5, 1)))); // the one on the other side stays
    }

    [Fact]
    public void AnOldSave_WithARepair_Damage_AndOwnBlocks_KeepsAllThree_AndStillGetsTheTrim()
    {
        var (server, repo, _) = Started("old");
        var trimmed = Rebuilt(server, EdgeAhead);
        repo.SetStructureBlock(Store, Edge, Id("iron_wall"));                      // repaired before the trims: the plain plate
        repo.SetStructureBlock(Store, EdgeAhead, trimmed.Block, trimmed.Shape, trimmed.Tint); // repaired with a trim on
        repo.SetStructureBlock(Store, EdgeBehind, BlockId.AirValue);               // shot out
        repo.SetStructureBlock(Store, Vent, Id("stone"));                          // the owner's own block where a vent would go
        repo.SetStructureBlock(Store, new Vector3i(3, 5, 1), BlockId.AirValue);    // a block of theirs they took away again
        repo.SetStructureBlock(Store, new Vector3i(4, 4, 3), Id("stone"));         // a hull cell they replaced

        var ship = server.BuildShipStructureForTest("Pilot");
        Assert.Equal(((int)BlockShape.Ramp, true), (Form(ship.LookAt(Edge)), ship.LookAt(Edge).Tint != 0));
        Assert.Equal(trimmed, ship.LookAt(EdgeAhead));
        Assert.True(ship.Get(EdgeBehind).IsAir, "damage stays damage");
        Assert.Equal(new HullLook(Id("stone"), 0, 0, 0), ship.LookAt(Vent));
        Assert.DoesNotContain(Vent, ship.Baseline); // theirs: it comes out again on foot
        Assert.True(ship.Get(new Vector3i(3, 5, 1)).IsAir);
        Assert.DoesNotContain(new Vector3i(3, 5, 1), ship.Baseline); // removed on purpose, never "missing"
        Assert.Equal(new HullLook(Id("stone"), 0, 0, 0), ship.LookAt(new Vector3i(4, 4, 3)));
        Assert.Equal(0, ship.LookAt(new Vector3i(4, 4, 4)).Shape); // beside their stone
        Assert.Equal(0, ship.LookAt(new Vector3i(4, 4, 2)).Shape);
    }

    [Fact]
    public void ARepairedEdge_IsSlopedAgain_AndIsStoredAsThePlainHullHasIt()
    {
        var (server, repo, _) = Started("repair");
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        var live = server.PlacedHullForTest("Pilot", construction: false)!;
        var want = live.LookAt(Edge);
        live.Set(Edge, BlockId.Air);
        repo.SetStructureBlock(Store, Edge, BlockId.AirValue);
        Assert.Equal(1, server.ShipRepairMissingCellsForTest("Pilot"));

        Assert.True(server.RepairShipForTest("Pilot", new RepairShipIntent { Mode = "cell", X = Edge.X, Y = Edge.Y, Z = Edge.Z }));
        Assert.Equal(want, live.LookAt(Edge));
        var row = Assert.Single(repo.LoadStructureEdits(Store));
        Assert.Equal((Id("iron_wall"), 0, 0), (row.Block, row.Shape, row.Tint));
        Assert.Equal(want, Rebuilt(server, Edge));
        Assert.Equal(0, server.ShipRepairMissingCellsForTest("Pilot"));
    }

    [Fact]
    public void APosterOnTheRoofEdge_KeepsItsFlatWall()
    {
        var (server, repo, _) = Started("poster");
        repo.SavePoster(new StoredPoster
        {
            Scope = Store,
            Id = 1,
            X = Edge.X,
            Y = Edge.Y,
            Z = Edge.Z,
            Face = ShapeCode.FaceFromDirection(-1, 0, 0),
            W = 1,
            H = 1,
            Palette = PosterFormatTests.Palette(),
            Pixels = PosterFormatTests.Pixels(1, 1),
            OwnerId = "Pilot",
        });

        Assert.Equal(0, Rebuilt(server, Edge).Shape);
        Assert.Equal((int)BlockShape.Ramp, Form(Rebuilt(server, EdgeBehind)));

        // Parked anew, the ship still has its poster: the picture was not pruned for a sloped wall.
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Single(repo.ListPosters(Store));
    }

    [Fact]
    public void ALostShip_IsCarvedLikeAPlainOne_ItsSmallPartsAreNoHull()
    {
        var plain = TestContent.Fresh();
        plain.SetShipTrims(null);
        var carved = new[] { _content, plain }.Select((content, i) =>
        {
            var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "lost" + i));
            _repos.Add(repo);
            var config = new ServerConfig { WorldName = "lost" + i, Seed = 7, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = true };
            var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
            server.Start();
            server.AddLocalPlayer("Pilot");
            server.WreckShipHullForTest("Pilot");
            return repo.LoadStructureEdits(Store).Select(e => (e.WorldPosition.X, e.WorldPosition.Y, e.WorldPosition.Z)).OrderBy(c => c).ToList();
        }).ToList();

        Assert.NotEmpty(carved[0]);
        Assert.Equal(carved[1], carved[0]);
    }
}

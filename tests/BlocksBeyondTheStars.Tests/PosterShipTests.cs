// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4142: posters aboard the player's own ship. They live in ship-local cells under the ship's store id, so they fly with
/// it: still there after a launch and a landing on another world and after a restart. Only the owner hangs and takes
/// them down; a wall cell mined on foot hands its poster back; a ship holds <see cref="SvGameServer.MaxPostersPerShip"/>.
/// </summary>
public sealed class PosterShipTests : IDisposable
{
    private const int North = 4; // the face toward +Z
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shipposter_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private readonly List<IDisposable> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    private SvGameServer NewServer(string name, RecordingTransport transport, Action<ServerConfig>? configure = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            PlaceSettlements = false,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        configure?.Invoke(config);
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>The pilot inside the parked starter ship, two cells in from the rear hatch, and a stone the pilot built
    /// there as a wall (its +Z face looks into the cell the pilot stands in).</summary>
    private static (PlayerSession Pilot, Vector3i Wall) Aboard(SvGameServer server, RecordingTransport t, string name = "Pilot")
    {
        var pilot = server.AddLocalPlayer(name);
        pilot.State.InstantBuild = true;
        var hatch = server.BuildShipStructureForTest(name).DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest(name);
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 3.5f);
        var wall = new Vector3i(hatch.X, hatch.Y, hatch.Z + 2);
        int before = t.Sent.Count;
        server.HandleStructureEditForTest(name, new StructureEditIntent
        {
            StructureId = "ship:" + name,
            X = wall.X,
            Y = wall.Y,
            Z = wall.Z,
            ItemKey = "stone",
        });
        Assert.Null(Refusal(t, pilot, before));
        pilot.State.InstantBuild = false;
        Settle(server);
        return (pilot, wall);
    }

    private static void Settle(SvGameServer server)
    {
        for (int i = 0; i < 4; i++)
        {
            server.Tick(0.05);
        }
    }

    private static string? Refusal(RecordingTransport t, PlayerSession who, int since)
        => t.Sent.Skip(since).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    private static PlacePosterIntent Intent(Vector3i cell, int face, string frame = "ship:Pilot") => new()
    {
        Frame = frame,
        X = cell.X,
        Y = cell.Y,
        Z = cell.Z,
        Face = face,
        W = 1,
        H = 1,
        Palette = PosterFormatTests.Palette(),
        Pixels = PosterFormatTests.Pixels(1, 1),
    };

    private static string? Hang(SvGameServer server, RecordingTransport t, PlayerSession who, PlacePosterIntent intent)
    {
        int before = t.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        server.PlacePosterForTest(who, intent);
        return Refusal(t, who, before);
    }

    [Fact]
    public void APosterAboard_HangsInShipCells_AndComesDownIntoTheHand()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_hang", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add("poster", 1, 16);

        Assert.Null(Hang(server, t, pilot, Intent(wall, North)));
        var poster = Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Equal((wall.X, wall.Y, wall.Z), (poster.X, poster.Y, poster.Z)); // ship-local, not world cells
        Assert.Equal(0, pilot.State.Inventory.CountOf("poster"));
        Assert.Contains(t.To<PosterAdded>(pilot), a => a.Frame == "ship:Pilot" && a.Poster.Id == poster.Id);

        int before = t.Sent.Count;
        server.RemovePosterForTest(pilot, new RemovePosterIntent { Frame = "ship:Pilot", Id = poster.Id });
        Assert.Null(Refusal(t, pilot, before));
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(1, pilot.State.Inventory.CountOf("poster"));
        Assert.Contains(t.To<PosterRemoved>(pilot), r => r.Frame == "ship:Pilot" && r.Id == poster.Id);
        server.Stop();
    }

    [Fact]
    public void MiningTheWallOnFoot_HandsThePosterBack()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_mined", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add("poster", 1, 16);
        Assert.Null(Hang(server, t, pilot, Intent(wall, North)));

        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = "ship:Pilot", X = wall.X, Y = wall.Y, Z = wall.Z, Mine = true });

        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(1, pilot.State.Inventory.CountOf("poster"));
        server.Stop();
    }

    [Fact]
    public void AHoloSignAboard_ComesBackAsAHoloSign_TakenDownOrItsWallMined()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipholo", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.HoloSignItem, 2, 16);
        PlacePosterIntent HoloSign(string text) => new()
        {
            Frame = "ship:Pilot",
            X = wall.X,
            Y = wall.Y,
            Z = wall.Z,
            Face = North,
            W = 1,
            H = 1,
            Kind = BlocksBeyondTheStars.Shared.Posters.PosterKinds.Sign,
            Text = text,
            Style = 2,
        };

        // #4258: taken down by hand, then put up again and its wall mined on foot — a holo sign both times, never a wooden one.
        Assert.Null(Hang(server, t, pilot, HoloSign("Bridge")));
        var sign = Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Equal(2, sign.Style);
        Assert.Equal(1, pilot.State.Inventory.CountOf(SvGameServer.HoloSignItem));
        server.RemovePosterForTest(pilot, new RemovePosterIntent { Frame = "ship:Pilot", Id = sign.Id });
        Assert.Equal(2, pilot.State.Inventory.CountOf(SvGameServer.HoloSignItem));

        Assert.Null(Hang(server, t, pilot, HoloSign("Bridge")));
        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = "ship:Pilot", X = wall.X, Y = wall.Y, Z = wall.Z, Mine = true });
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(2, pilot.State.Inventory.CountOf(SvGameServer.HoloSignItem));
        Assert.Equal(0, pilot.State.Inventory.CountOf(SvGameServer.SignItem));
        server.Stop();
    }

    [Fact]
    public void AStranger_CannotHangOrTakeDownPostersInSomeoneElsesShip()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_stranger", t);
        var (pilot, wall) = Aboard(server, t);
        var stranger = server.AddLocalPlayer("Stranger");
        stranger.State.Position = pilot.State.Position;
        stranger.State.Inventory.Add("poster", 1, 16);

        Assert.Equal("@srv.poster.not_your_ship", Hang(server, t, stranger, Intent(wall, North)));
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(1, stranger.State.Inventory.CountOf("poster"));

        // Over the wire the same: the dispatch table hands it to the handler, which says no.
        int before = t.Sent.Count;
        stranger.Throttles.NextPosterAt = 0;
        server.HandlePayloadForTest(stranger.ConnectionId, NetCodec.Encode(new RemovePosterIntent { Frame = "ship:Pilot", Id = 1 }));
        Assert.Equal("@srv.poster.not_your_ship", Refusal(t, stranger, before));
        server.Stop();
    }

    [Fact]
    public void AVisitingGuest_IsRefusedAtTheGuestGate()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_guest", t, c =>
        {
            c.PlaceStarterShip = false;
            c.ViewDistanceChunks = 1;
            c.Rules.ShipDocking = DockingMode.Free;
            c.Rules.CreatureAbundance = AlienActivity.Off;
        });
        server.AddLocalPlayer("Host");
        var guest = server.AddLocalPlayer("Guest");
        foreach (var s in server.Sessions.Values)
        {
            s.Ships[s.ActiveShipId].Modules.Add("docking_module");
        }

        server.EnterSpace("Host");
        server.EnterSpace("Guest");
        server.ShipMove("Host", 0f, 0f, 0f, 0f);
        server.ShipMove("Guest", 12f, 0f, 0f, 45f);
        server.RequestDock("Guest", "Host");
        server.EnterShipInterior("Host");
        server.VisitShip("Guest", "Host");
        Assert.Equal("Host", server.VisitedHostOf("Guest"));

        int before = t.Sent.Count;
        server.HandlePayloadForTest(guest.ConnectionId, NetCodec.Encode(Intent(new Vector3i(1, 1, 1), North, "ship:Host")));
        server.HandlePayloadForTest(guest.ConnectionId, NetCodec.Encode(new RemovePosterIntent { Frame = "ship:Host", Id = 1 }));
        var refusals = t.Sent.Skip(before).Where(s => s.Conn == guest.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().ToList();
        Assert.Equal(2, refusals.Count(r => r.Action == "poster" && r.Reason == "@srv.visit.look_only"));
        server.Stop();
    }

    [Fact]
    public void AShip_HoldsSixteenPosters()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_cap", t);
        var (pilot, _) = Aboard(server, t);
        pilot.State.InstantBuild = true;
        var spots = server.ShipPosterSpotsForTest("Pilot");
        Assert.True(spots.Count > SvGameServer.MaxPostersPerShip, $"the starter ship offers {spots.Count} wall faces");

        foreach (var (cell, face, front) in spots.Take(SvGameServer.MaxPostersPerShip))
        {
            pilot.State.Position = new Vector3f(front.X + 0.5f, front.Y, front.Z + 0.5f);
            Assert.Null(Hang(server, t, pilot, Intent(cell, face)));
        }

        var (lastCell, lastFace, lastFront) = spots[SvGameServer.MaxPostersPerShip];
        pilot.State.Position = new Vector3f(lastFront.X + 0.5f, lastFront.Y, lastFront.Z + 0.5f);
        Assert.Equal("@srv.poster.cap", Hang(server, t, pilot, Intent(lastCell, lastFace)));
        Assert.Equal(SvGameServer.MaxPostersPerShip, server.ShipPostersForTest("Pilot").Count);
        server.Stop();
    }

    [Fact]
    public void APosterAboard_FliesWithTheShip_ToAnotherWorld_AndThroughARestart()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipposter_travel", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add("poster", 1, 16);
        Assert.Null(Hang(server, t, pilot, Intent(wall, North)));
        int id = server.ShipPostersForTest("Pilot").Single().Id;
        string home = pilot.CurrentLocationId;

        server.EnterSpace("Pilot");
        Assert.True(server.InSpace("Pilot"));
        var system = server.Galaxy.FindBody(home)!.SystemId;
        var dest = server.Galaxy.Systems.First(s => s.Id == system).Bodies
            .First(b => b.Id != home && b.Kind == CelestialKind.Planet && !string.IsNullOrEmpty(b.PlanetType));
        t.Sent.Clear();
        server.LandOnBody("Pilot", dest.Id);
        Assert.Equal(dest.Id, pilot.CurrentLocationId);
        Settle(server);

        Assert.Equal(id, Assert.Single(server.ShipPostersForTest("Pilot")).Id);
        var pages = t.To<PosterList>(pilot).Where(l => l.Frame == "ship:Pilot").ToList();
        Assert.NotEmpty(pages);
        Assert.Contains(pages.SelectMany(l => l.Posters), p => p.Id == id);

        server.Stop();
        _repos[^1].Dispose(); // the restart opens the save afresh
        _repos.RemoveAt(_repos.Count - 1);
        var again = NewServer("shipposter_travel", new RecordingTransport());
        again.AddLocalPlayer("Pilot");
        Assert.Equal(id, Assert.Single(again.ShipPostersForTest("Pilot")).Id);
        again.Stop();
    }
}

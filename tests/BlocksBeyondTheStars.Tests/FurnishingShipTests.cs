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
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4337/#4338: screens and item frames aboard the player's own ship — the ship board of <see cref="PosterShipTests"/>.
/// A wall mined on foot hands a screen back as its own item and an item frame back with the item it showed; the ship's
/// cap for channel screens and frames (<see cref="SvGameServer.MaxFurnishingsPerShip"/>) is kept apart from its picture cap.
/// A frame pruned at parking (its wall went another way) still goes back to its owner, while a pruned photo screen follows
/// the poster rule; the book of returns that wait for an owner's login survives a restart.
/// </summary>
public sealed class FurnishingShipTests : IDisposable
{
    private const int North = 4; // the face toward +Z
    private const string Frame = "ship:Pilot";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_shipfurnish_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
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

    private SvGameServer NewServer(string name, RecordingTransport transport)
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
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>The pilot inside the parked starter ship with a stone wall built two cells in from the rear hatch.</summary>
    private static (PlayerSession Pilot, Vector3i Wall) Aboard(SvGameServer server, RecordingTransport t)
    {
        var pilot = server.AddLocalPlayer("Pilot");
        pilot.State.InstantBuild = true;
        var hatch = server.BuildShipStructureForTest("Pilot").DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 3.5f);
        var wall = new Vector3i(hatch.X, hatch.Y, hatch.Z + 2);
        int before = t.Sent.Count;
        server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Frame, X = wall.X, Y = wall.Y, Z = wall.Z, ItemKey = "stone" });
        Assert.Null(Refusal(t, pilot, before));
        pilot.State.InstantBuild = false;
        for (int i = 0; i < 4; i++)
        {
            server.Tick(0.05);
        }

        return (pilot, wall);
    }

    private static string? Refusal(RecordingTransport t, PlayerSession who, int since)
        => t.Sent.Skip(since).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    private static string? Put(SvGameServer server, RecordingTransport t, PlayerSession who, PlacePosterIntent intent)
    {
        int before = t.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        server.PlacePosterForTest(who, intent);
        return Refusal(t, who, before);
    }

    private static PlacePosterIntent Board(Vector3i cell, int face) => new() { Frame = Frame, X = cell.X, Y = cell.Y, Z = cell.Z, Face = face, W = 1, H = 1 };

    private static PlacePosterIntent Screen(Vector3i cell, int face, string channel)
    {
        var intent = Board(cell, face);
        intent.Kind = PosterKinds.Screen;
        intent.Style = ScreenStyles.Flat;
        intent.Text = channel;
        intent.Palette = channel.Length == 0 ? PosterFormatTests.Palette() : string.Empty;
        intent.Pixels = channel.Length == 0 ? PosterFormatTests.Pixels(1, 1) : string.Empty;
        return intent;
    }

    private static PlacePosterIntent ItemFrame(Vector3i cell, int face, string item)
    {
        var intent = Board(cell, face);
        intent.Kind = PosterKinds.ItemFrame;
        intent.Style = ItemFrameStyles.Wall;
        intent.Text = item;
        return intent;
    }

    private static PlacePosterIntent Photo(Vector3i cell, int face)
    {
        var intent = Board(cell, face);
        intent.Palette = PosterFormatTests.Palette();
        intent.Pixels = PosterFormatTests.Pixels(1, 1);
        return intent;
    }

    private static void Mine(SvGameServer server, Vector3i wall)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Frame, X = wall.X, Y = wall.Y, Z = wall.Z, Mine = true });

    [Fact]
    public void AScreenAboard_HangsInShipCells_AndItsWallMinedHandsItBack()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipscreen", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.FlatScreenItem, 1, 16);

        Assert.Null(Put(server, t, pilot, Screen(wall, North, ScreenChannels.SystemMap)));
        var screen = Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Equal((PosterKinds.Screen, ScreenChannels.SystemMap, wall.X, wall.Y, wall.Z), (screen.Kind, screen.Text, screen.X, screen.Y, screen.Z));
        Assert.Equal(0, pilot.State.Inventory.CountOf(SvGameServer.FlatScreenItem));

        Mine(server, wall);
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(1, pilot.State.Inventory.CountOf(SvGameServer.FlatScreenItem));
        server.Stop();
    }

    [Fact]
    public void AnItemFrameAboard_ComesBackWithItsItem_TakenDownOrItsWallMined()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipframe", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.ItemFrameItem, 1, 16);
        pilot.State.Inventory.Add("iron_ingot", 1, 64);

        Assert.Null(Put(server, t, pilot, ItemFrame(wall, North, "iron_ingot")));
        var frame = Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Equal((0, 0), (pilot.State.Inventory.CountOf(SvGameServer.ItemFrameItem), pilot.State.Inventory.CountOf("iron_ingot")));
        int before = t.Sent.Count;
        server.RemovePosterForTest(pilot, new RemovePosterIntent { Frame = Frame, Id = frame.Id });
        Assert.Null(Refusal(t, pilot, before));
        Assert.Equal((1, 1), (pilot.State.Inventory.CountOf(SvGameServer.ItemFrameItem), pilot.State.Inventory.CountOf("iron_ingot")));

        Assert.Null(Put(server, t, pilot, ItemFrame(wall, North, "iron_ingot")));
        Mine(server, wall);
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal((1, 1), (pilot.State.Inventory.CountOf(SvGameServer.ItemFrameItem), pilot.State.Inventory.CountOf("iron_ingot")));
        server.Stop();
    }

    [Fact]
    public void AWallGoneAnotherWay_PrunesTheFrameAtParking_AndTheOwnerGetsFrameAndItemBack()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipframe_prune", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.ItemFrameItem, 1, 16);
        pilot.State.Inventory.Add("gold_ingot", 1, 64);
        Assert.Null(Put(server, t, pilot, ItemFrame(wall, North, "gold_ingot")));
        Assert.Equal((0, 0), (pilot.State.Inventory.CountOf(SvGameServer.ItemFrameItem), pilot.State.Inventory.CountOf("gold_ingot")));

        // A fight or a redesign took the wall — not the owner's hand on foot: the next parking prunes the frame.
        Assert.True(server.PruneShipBoardForTest(pilot.State.PlayerId, wall));

        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal((1, 1), (pilot.State.Inventory.CountOf(SvGameServer.ItemFrameItem), pilot.State.Inventory.CountOf("gold_ingot")));
        Assert.Equal(0, server.WaitingFurnishingItemsForTest(pilot.State.PlayerId, "gold_ingot"));
        server.Stop();
    }

    [Fact]
    public void APrunedPhotoScreen_FollowsThePosterRule_NothingComesBack()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipscreen_prune", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.FlatScreenItem, 1, 16);
        Assert.Null(Put(server, t, pilot, Screen(wall, North, string.Empty)));

        Assert.True(server.PruneShipBoardForTest(pilot.State.PlayerId, wall));

        // Parity with a poster: a picture whose wall went in a fight or a redesign is dropped without a return.
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal(0, pilot.State.Inventory.CountOf(SvGameServer.FlatScreenItem));
        server.Stop();
    }

    [Fact]
    public void TheWaitingBook_KeepsReturnsThroughARestart_AndHandsThemOutOnce()
    {
        using var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "furnish_book"));
        var book = new FurnishingReturnSystem(repo, new NullGameLogger());
        book.Keep("p1", "gold_ingot", 1);
        book.Keep("p1", "gold_ingot", 2);
        book.Keep("p1", SvGameServer.ItemFrameItem, 1);
        book.Keep("p2", "iron_ingot", 1);
        book.Keep(string.Empty, "iron_ingot", 1); // nobody to keep it for: ignored

        var again = new FurnishingReturnSystem(repo, new NullGameLogger()); // a restart reads the stored document
        Assert.Equal(3, again.CountFor("p1", "gold_ingot"));
        var mine = again.TakeFor("p1");
        Assert.Equal(new[] { ("gold_ingot", 3), (SvGameServer.ItemFrameItem, 1) }, mine.Select(m => (m.Item, m.Count)).ToArray());
        Assert.Empty(again.TakeFor("p1"));
        Assert.Equal(1, new FurnishingReturnSystem(repo, new NullGameLogger()).CountFor("p2", "iron_ingot"));
    }

    /// <summary>#4584/#4585: a photo frame and a pinboard aboard: hung in ship cells, changed there by the owner only, and
    /// handed back as their own items when their wall is mined on foot.</summary>
    [Fact]
    public void APinboardAndAPhotoFrameAboard_ComeBackAsTheirOwnItems_AndOnlyTheOwnerWrites()
    {
        var t = new RecordingTransport();
        var server = NewServer("shippins", t);
        var (pilot, wall) = Aboard(server, t);
        pilot.State.Inventory.Add(SvGameServer.PhotoFrameItem, 1, 16);
        var photo = Photo(wall, North);
        photo.Style = PhotoFrameStyles.Brass;
        Assert.Null(Put(server, t, pilot, photo));
        Assert.Equal(PhotoFrameStyles.Brass, Assert.Single(server.ShipPostersForTest("Pilot")).Style);
        Mine(server, wall);
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        Assert.Equal((1, 0), (pilot.State.Inventory.CountOf(SvGameServer.PhotoFrameItem), pilot.State.Inventory.CountOf("poster")));

        // A pinboard needs a wall of 3 × 2: wherever the starter ship has one.
        pilot.State.Inventory.Add(SvGameServer.PinboardItem, 1, 16);
        foreach (var (cell, face, front) in server.ShipPosterSpotsForTest("Pilot"))
        {
            pilot.State.Position = new Vector3f(front.X + 0.5f, front.Y, front.Z + 0.5f);
            var intent = Board(cell, face);
            (intent.Kind, intent.W, intent.H) = (PosterKinds.Pinboard, PinboardFormat.Width, PinboardFormat.Height);
            if (Put(server, t, pilot, intent) == null)
            {
                break;
            }
        }

        var board = Assert.Single(server.ShipPostersForTest("Pilot"));
        Assert.Equal((PosterKinds.Pinboard, 0), (board.Kind, pilot.State.Inventory.CountOf(SvGameServer.PinboardItem)));
        pilot.Throttles.NextPosterAt = 0;
        var add = new EditPinboardIntent { Frame = Frame, Id = board.Id, Op = PinboardOps.Add, Colour = 2, Text = "Refuel" };
        server.EditPinboardForTest(pilot, add);
        var guest = server.AddLocalPlayer("Guest");
        guest.State.Position = pilot.State.Position;
        int before = t.Sent.Count;
        server.EditPinboardForTest(guest, add);
        Assert.Equal("@srv.furnish.not_your_ship", Refusal(t, guest, before));
        Assert.True(PinboardFormat.TryParse(server.ShipPostersForTest("Pilot").Single().Text, out var notes));
        Assert.Equal(new[] { "Refuel" }, notes.Notes.Select(n => n.Text));

        pilot.State.InstantBuild = false;
        server.RemovePosterForTest(pilot, new RemovePosterIntent { Frame = Frame, Id = board.Id });
        Assert.Equal(1, pilot.State.Inventory.CountOf(SvGameServer.PinboardItem));
        Assert.Empty(server.ShipPostersForTest("Pilot"));
        server.Stop();
    }

    [Fact]
    public void AShip_HoldsSixteenFurnishings_ApartFromItsPictures()
    {
        var t = new RecordingTransport();
        var server = NewServer("shipfurnish_cap", t);
        var (pilot, _) = Aboard(server, t);
        pilot.State.InstantBuild = true;
        var spots = server.ShipPosterSpotsForTest("Pilot");
        int n = SvGameServer.MaxFurnishingsPerShip;
        Assert.True(spots.Count >= n + 3, $"the starter ship offers {spots.Count} wall faces");

        void StandAt(Vector3i front) => pilot.State.Position = new Vector3f(front.X + 0.5f, front.Y, front.Z + 0.5f);
        for (int i = 0; i < n; i++)
        {
            var (cell, face, front) = spots[i];
            StandAt(front);
            Assert.Null(Put(server, t, pilot, i % 2 == 0 ? ItemFrame(cell, face, string.Empty) : Screen(cell, face, ScreenChannels.Clock)));
        }

        var (c1, f1, front1) = spots[n];
        StandAt(front1);
        Assert.Equal("@srv.furnish.cap", Put(server, t, pilot, ItemFrame(c1, f1, string.Empty)));
        Assert.Equal("@srv.furnish.cap", Put(server, t, pilot, Screen(c1, f1, ScreenChannels.Weather)));
        Assert.Null(Put(server, t, pilot, Screen(c1, f1, string.Empty))); // a photo counts with the pictures

        var (c2, f2, front2) = spots[n + 1];
        StandAt(front2);
        Assert.Null(Put(server, t, pilot, Photo(c2, f2))); // and so does a poster
        Assert.Equal(n + 2, server.ShipPostersForTest("Pilot").Count);
        server.Stop();
    }
}

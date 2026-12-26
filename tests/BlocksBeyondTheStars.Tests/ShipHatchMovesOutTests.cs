// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;
using SvSession = BlocksBeyondTheStars.GameServer.PlayerSession;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The second report behind #4669: a player took the rear wall of the Guardian drone away, built the ship further out at
/// the stern and left a framed opening, 3 wide and 3 high, in the new outer wall. The ship's door moves into that opening —
/// by itself when the old rear wall is gone, or where its owner hangs one energy door.
/// </summary>
public sealed partial class ShipHatchMovesOutTests : IDisposable
{
    private const string Ship = "ship:Pilot";
    private const string Drone = "guardian_drone";
    private const int OldNote = 0, NewNote = 1; // the tint of a "taken out" row

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hatchout_" + Guid.NewGuid().ToString("N"));
    private readonly RecordingTransport _t = new();
    private SqliteWorldRepository? _repo;
    private string _home = string.Empty;

    public void Dispose()
    {
        _repo?.Dispose();
        _t.Dispose();
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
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

    // ---------------- Helpers ----------------

    /// <summary>The save, opened (or closed and opened again) with its pilot aboard.</summary>
    private (SvGameServer Server, SvSession Pilot) Started()
    {
        _repo?.Dispose();
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "hatch"));
        var config = new ServerConfig
        {
            WorldName = "hatch",
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, TestContent.Shared, _t, _repo);
        server.Start();
        var pilot = server.AddLocalPlayer("Pilot");
        pilot.State.InstantBuild = true;
        _home = pilot.CurrentLocationId;
        return (server, pilot);
    }

    private (SvGameServer Server, SvSession Pilot) Restarted(SvGameServer server)
    {
        server.SaveAllForTest();
        return Started();
    }

    private (SvGameServer Server, SvSession Pilot) Flying(string ship)
    {
        var (server, pilot) = Started();
        server.FlyShipForTest("Pilot", ship);
        return (server, pilot);
    }

    /// <summary>The ship as a save holds it: <paramref name="edits"/> are written as stored cell edits, then it is loaded.</summary>
    private (SvGameServer Server, SvSession Pilot) Loaded(string ship, Action<Dictionary<Vector3i, string?>> edits, int? taken = null)
    {
        var (server, _) = Flying(ship);
        string store = Ship + "#" + server.ActiveShipId;
        var cells = new Dictionary<Vector3i, string?>();
        edits(cells);
        foreach (var (cell, block) in cells)
        {
            _repo!.SetStructureBlock(store, cell, block is null ? (ushort)0 : TestContent.Shared.GetBlock(block)!.NumericId.Value, block is null ? -1 : 0);
        }

        if (taken is { } tint)
        {
            _repo!.SetStructureBlock(store, new Vector3i(HatchX(server), 1 - 4096, 0), 0, -1, tint);
        }

        return Restarted(server);
    }

    /// <summary>A hall behind the drone (or a wider ship) without its rear wall: inside it is <paramref name="left"/> …
    /// <paramref name="right"/> wide with a roof at <paramref name="roof"/>, and its outer wall — z = -6 … -8, like the
    /// reported ship's — has a framed opening <paramref name="first"/> … <paramref name="last"/>, three high.</summary>
    private static void Hall(Dictionary<Vector3i, string?> cells, int width, int left, int right, int roof, int first, int last)
    {
        for (int x = -1; x <= width; x++)
        {
            for (int y = 1; y < roof; y++) { cells[new Vector3i(x, y, 0)] = null; } // the ship's own rear wall
        }

        for (int x = left - 1; x <= right + 1; x++)
        {
            bool hull = x >= 0 && x < width;
            for (int z = -8; z <= 0; z++)
            {
                bool side = x < left || x > right, open = z <= -6 && x >= first && x <= last;
                if (z < 0 || !hull) { cells[new Vector3i(x, 0, z)] = "iron_wall"; }
                for (int y = 1; y < roof; y++)
                {
                    if (side || (z <= -6 && !(open && y <= 3))) { cells[new Vector3i(x, y, z)] = z <= -7 ? "engine_nozzle" : "iron_wall"; }
                }

                if (z < 0 || roof > 4 || !hull) { cells[new Vector3i(x, roof, z)] = "iron_wall"; }
            }

            for (int y = 1; !hull && y <= roof; y++) { cells[new Vector3i(x, y, 1)] = "iron_wall"; } // beside the cabin
        }
    }

    /// <summary>The reported ship: a hall seven wide with its ceiling at y = 5 and the opening straight behind the hatch.</summary>
    private static void ReportedHull(Dictionary<Vector3i, string?> cells) => Hall(cells, 3, -2, 4, 5, 0, 2);

    /// <summary>An open deck two rows deep outside the opening of <see cref="ReportedHull"/>.</summary>
    private static void Deck(Dictionary<Vector3i, string?> cells)
    {
        for (int x = 0; x <= 2; x++)
        {
            for (int z = -10; z <= -9; z++) { cells[new Vector3i(x, 0, z)] = "iron_wall"; }
        }
    }

    /// <summary>A closed room four rows deep behind a stern that stands, as wide as the ship, with a door of the player's own
    /// in its outer wall at z = -5.</summary>
    private static void RoomWithItsOwnDoor(Dictionary<Vector3i, string?> cells, int width)
    {
        for (int x = -1; x <= width; x++)
        {
            for (int z = -5; z <= 0; z++)
            {
                bool side = x < 0 || x == width;
                if (z == 0 && !side) { continue; }
                cells[new Vector3i(x, 0, z)] = "iron_wall";
                cells[new Vector3i(x, 4, z)] = "iron_wall";
                for (int y = 1; (side || z == -5) && y <= 3; y++) { cells[new Vector3i(x, y, z)] = "iron_wall"; }
            }
        }

        for (int y = 2; y <= 3; y++) { cells[new Vector3i((width - 1) / 2, y, -5)] = null; }
        cells[new Vector3i((width - 1) / 2, 1, -5)] = "door_energy";
    }

    /// <summary>The one door of the design in the stern, in the world and in the save, whatever else hangs in the ship.</summary>
    private static void AssertRearHatch(SvGameServer server, int first, int last, int z)
    {
        Assert.Contains((1, first, last, z, true), Hanging(server));
        Assert.Contains(Saved(server), h => (h.Cell.Z, h.First, h.Last) == (z, first, last));
    }

    private static int HatchX(SvGameServer server) => (server.LandedShipBoundsForTest("Pilot").Size.X - 1) / 2;

    private static Vector3f Centre(Vector3i origin, int x, int y, int z) => new(origin.X + x + 0.5f, origin.Y + y, origin.Z + z + 0.5f);

    private static void Stand(SvGameServer server, SvSession pilot, int x, int z)
        => pilot.State.Position = Centre(server.LandedShipBoundsForTest("Pilot").Origin, x, 1, z);

    private static void Mine(SvGameServer server, int x, int y, int z)
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Ship, X = x, Y = y, Z = z, Mine = true });

    private static void Build(SvGameServer server, int x, int y, int z, string item = "iron_wall")
        => server.HandleStructureEditForTest("Pilot", new StructureEditIntent { StructureId = Ship, X = x, Y = y, Z = z, ItemKey = item });

    private static void Opening(int first, int last, Action<int, int> cell)
    {
        for (int x = first; x <= last; x++)
        {
            for (int y = 3; y >= 1; y--) { cell(x, y); }
        }
    }

    /// <summary>The ship's own doors in the ship as it is saved: rebuilt from the stored edits on every call.</summary>
    private static List<(Vector3i Cell, int First, int Last, bool AxisX)> Saved(SvGameServer server)
    {
        var s = server.BuildShipStructureForTest("Pilot");
        return s.DoorCells.Select(c => s.Hatches?.At(c)).OfType<HullHatch>().Select(h =>
        {
            int along = h.Fit.AxisX ? h.Cell!.Value.X : h.Cell!.Value.Z;
            return (h.Cell.Value, along + h.Fit.Lo, along + h.Fit.Hi, h.Fit.AxisX);
        }).ToList();
    }

    /// <summary>The energy doors of the ship in the world the player stands in: base row, first and last cell, plane.</summary>
    private static List<(int Y, int First, int Last, int Plane, bool AxisX)> Hanging(SvGameServer server)
    {
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        return server.DoorFits.Where(d => d.Kind == "energy" && Math.Abs(d.Pos.X - origin.X) < 24 && Math.Abs(d.Pos.Z - origin.Z) < 24)
            .Select(d =>
            {
                float along = d.AxisX ? d.Pos.X - origin.X : d.Pos.Z - origin.Z, across = d.AxisX ? d.Pos.Z - origin.Z : d.Pos.X - origin.X;
                int first = (int)Math.Round(along - (d.Width / 2f));
                return ((int)Math.Floor(d.Pos.Y) - origin.Y, first, first + (int)Math.Round(d.Width) - 1, (int)Math.Floor(across), d.AxisX);
            }).ToList();
    }

    /// <summary>One door hangs, in the live world and in the save, and it fills these cells of the wall at z.</summary>
    private static void AssertHatch(SvGameServer server, int first, int last, int z)
    {
        Assert.Equal((1, first, last, z, true), Assert.Single(Hanging(server)));
        var saved = Assert.Single(Saved(server));
        Assert.Equal((1, z, first, last, true), (saved.Cell.Y, saved.Cell.Z, saved.First, saved.Last, saved.AxisX));
    }

    private static void AssertNoHatch(SvGameServer server)
    {
        Assert.Empty(Hanging(server));
        Assert.Empty(Saved(server));
    }

    private static void AssertTight(SvGameServer server, bool cabin, bool hall)
    {
        Assert.Equal(cabin, server.ShipCellSealedForTest("Pilot", HatchX(server), 1, 1));
        Assert.Equal(hall, server.ShipCellSealedForTest("Pilot", HatchX(server), 1, -3));
    }

    private List<Vector3i> SentHatchCells()
    {
        var d = _t.Messages().OfType<SpaceShipDesign>().Last(m => m.Id == Ship);
        return d.HatchX.Select((x, i) => new Vector3i(x, d.HatchY[i], d.HatchZ[i])).OrderBy(c => c.X).ThenBy(c => c.Y).ToList();
    }

    private static List<Vector3i> Cells(int first, int last, int z)
        => Enumerable.Range(first, last - first + 1).SelectMany(x => Enumerable.Range(1, 3).Select(y => new Vector3i(x, y, z))).ToList();

    private static void GoInside(SvGameServer server)
    {
        if (!server.InShipInterior("Pilot"))
        {
            if (!server.InSpace("Pilot")) { server.EnterSpace("Pilot"); }
            server.EnterShipInterior("Pilot");
        }

        Assert.True(server.InShipInterior("Pilot"));
    }

    private List<string> Answers(SvSession who, Action act)
    {
        int before = _t.Sent.Count;
        act();
        var mine = _t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).ToList();
        return mine.OfType<ActionRejected>().Select(r => r.Reason).Concat(mine.OfType<ServerMessage>().Select(m => m.Text)).ToList();
    }

    /// <summary>Takes the one hatch of the ship out, standing in front of it.</summary>
    private void TakeOut(SvGameServer server, SvSession pilot)
    {
        server.Tick(0.6);
        server.Tick(0.6);
        var (_, first, last, z, _) = Assert.Single(Hanging(server));
        Stand(server, pilot, (first + last) / 2, z + 1);
        int had = pilot.State.Inventory.CountOf("door_energy");
        var aimed = Centre(server.LandedShipBoundsForTest("Pilot").Origin, last, 2, z).ToBlock();
        Assert.Equal(new[] { "@srv.ship.hatch_taken" }, Answers(pilot, () => server.HandlePayloadForTest(
            pilot.ConnectionId, NetCodec.Encode(new MineBlockIntent { X = aimed.X, Y = aimed.Y, Z = aimed.Z }))));
        Assert.Equal(had + 1, pilot.State.Inventory.CountOf("door_energy"));
        AssertNoHatch(server);
    }

    // ---------------- By itself: the old rear wall is gone ----------------

    [Fact]
    public void OnlyTheRearHatchOfADesign_MayLeaveItsWall()
    {
        var (server, _) = Started();
        foreach (string ship in new[] { "hauler", "scout", "corvette", "courier", "thunderbolt", "deathblock", "hammerhead", Drone, "guardian_ufo" })
        {
            server.FlyShipForTest("Pilot", ship);
            var s = server.BuildShipStructureForTest("Pilot");
            Assert.All(s.DoorCells, c => Assert.Equal(c.Z == 0 ? new Vector3i(0, 0, -1) : null, s.Hatches!.At(c)!.Out));
            Assert.Contains(s.DoorCells, c => c.Z == 0);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldNote)] // taken out of the old stern doorway in v2026.12.27, the reported ship's likely state
    public void TheReportedShip_IsLoaded_AndItsDoorHangsInTheNewOuterOpening(int? note)
    {
        var (server, pilot) = Loaded(Drone, ReportedHull, note);

        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);

        server.EnterSpace("Pilot");
        Assert.Equal(Cells(0, 2, -8), SentHatchCells());
        GoInside(server);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
        server.ExitShipToFlight("Pilot");
        server.LandOnBody("Pilot", _home);
        AssertHatch(server, 0, 2, -8);

        // Taken out now, it stays out: the note is a new one.
        TakeOut(server, pilot);
        AssertTight(server, cabin: false, hall: false);
        (server, _) = Restarted(server);
        AssertNoHatch(server);
    }

    [Fact]
    public void AHatchTakenOutFromNowOn_StaysOut_WhateverTheHullLooksLike()
    {
        var (server, _) = Loaded(Drone, ReportedHull, NewNote);
        AssertNoHatch(server);
        AssertTight(server, cabin: false, hall: false);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(-1, 3)]
    [InlineData(-1, 4)]
    [InlineData(-2, 4)]
    public void TheShipsOwnCeilingHeight_IsNoDoorwayInTheMiddleOfTheHall(int left, int right)
    {
        var (server, _) = Loaded(Drone, c => Hall(c, 3, left, right, 4, 0, 2));
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void AnOuterOpeningAsNarrowAsTheOldOne_GetsTheHatchToo()
    {
        var (server, _) = Loaded(Drone, c => Hall(c, 3, -2, 4, 5, 1, 1));
        AssertHatch(server, 1, 1, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData(5, 0)] // nothing frames a doorway anywhere behind the hatch
    [InlineData(4, -5)] // the low ceiling makes one of the hall's last row
    public void AnOuterOpeningBesideTheHatchsLine_IsNotTaken(int roof, int plane)
    {
        var (server, _) = Loaded(Drone, c => Hall(c, 3, -2, 4, roof, 3, 4));
        Assert.Equal(plane, Assert.Single(Hanging(server)).Plane);
        AssertTight(server, cabin: true, hall: plane < 0);
    }

    [Fact]
    public void ABeamLeftOfTheOldWall_DoesNotHoldTheHatch()
    {
        var (server, _) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            for (int x = -2; x <= 4; x++) { c[new Vector3i(x, 4, 0)] = "iron_wall"; }
        });
        AssertHatch(server, 0, 2, -8);
    }

    [Fact]
    public void AnOldRearWallThatStillStands_KeepsTheHatch_AndTheOldNoteKeepsItOut()
    {
        void Hull(Dictionary<Vector3i, string?> c)
        {
            Hall(c, 3, 0, 2, 4, 0, 2);
            for (int y = 1; y <= 3; y++) { c.Remove(new Vector3i(2, y, 0)); } // one side of the old wall is still there
        }

        var (server, _) = Loaded(Drone, Hull);
        AssertHatch(server, 0, 1, 0);
        AssertTight(server, cabin: true, hall: false);

        (server, _) = Loaded(Drone, Hull, OldNote); // a second drone, its hatch taken out in v2026.12.27
        AssertNoHatch(server);
    }

    [Theory]
    [InlineData("starter")]
    [InlineData(Drone)]
    public void BuiltStepByStep_TheHatchMovesWithTheOutermostOpening(string ship)
    {
        var (server, pilot) = Started();
        if (ship != "starter") { server.FlyShipForTest("Pilot", ship); }
        GoInside(server);
        var (_, size) = server.LandedShipBoundsForTest("Pilot");
        int x = HatchX(server);
        Stand(server, pilot, x, 1);
        ShipExtensionTests.BuildRoomBehindTheHatch(server, size.X, 4, x);
        for (int y = 1; y <= 3; y++) // the corners between the room and the hull, open once the old wall is out
        {
            Build(server, -1, y, 0);
            Build(server, size.X, y, 0);
        }

        var design = Assert.Single(Saved(server));

        // An intact stern with an open room behind it: the hatch stays where it is.
        Opening(x - 1, x + 1, (cx, cy) => Mine(server, cx, cy, -5));
        Assert.Equal(design, Assert.Single(Saved(server)));
        Assert.Equal(0, Assert.Single(Hanging(server)).Plane);

        // The old wall comes out, from outside: with its last block the hatch moves into the outer opening.
        server.StartEvaFromShip("Pilot");
        Opening(0, size.X - 1, (cx, cy) => Mine(server, cx, cy, 0));
        Assert.Equal(Cells(x - 1, x + 1, -5), SentHatchCells());
        GoInside(server);
        AssertHatch(server, x - 1, x + 1, -5);
        AssertTight(server, cabin: true, hall: true);

        // One more frame around the opening, one row further out.
        Stand(server, pilot, x, -4);
        for (int cx = x - 2; cx <= x + 2; cx++) { Build(server, cx, 0, -6); }
        for (int y = 1; y <= 4; y++)
        {
            Build(server, x - 2, y, -6);
            Build(server, x + 2, y, -6);
        }

        for (int cx = x - 1; cx <= x + 1; cx++) { Build(server, cx, 4, -6); }
        AssertHatch(server, x - 1, x + 1, -6);

        // Walled up: no outer opening, so nothing holds the hatch out here.
        Opening(x - 1, x + 1, (cx, cy) => Build(server, cx, cy, -6));
        Assert.DoesNotContain(Saved(server), h => h.Cell.Z < 0);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData("courier", 5, 5)]
    [InlineData("thunderbolt", 9, 7)]
    public void WithTheInnerBulkheadGoneToo_NeverTwoDoorsHangInOneOpening(string ship, int width, int bulkhead)
    {
        var (server, _) = Loaded(ship, c =>
        {
            int middle = (width - 1) / 2;
            Hall(c, width, 0, width - 1, 4, middle - 1, middle + 1);
            Opening(1, width - 2, (x, y) => c[new Vector3i(x, y, bulkhead)] = null);
        });

        var s = server.BuildShipStructureForTest("Pilot");
        Assert.Equal(s.DoorCells.Count, s.DoorCells.Distinct().Count());
        var doors = Saved(server);
        Assert.Single(doors, h => h.Cell.Z == -8);
        var filled = doors.SelectMany(h => Enumerable.Range(h.First, h.Last - h.First + 1)
            .Select(a => h.AxisX ? (a, h.Cell.Z) : (h.Cell.X, a))).ToList();
        Assert.Equal(filled.Count, filled.Distinct().Count());
        Assert.Equal(doors.Count, Hanging(server).Count);
    }

    // ---------------- Things that are no wall ----------------

    [Theory]
    [InlineData("rug", "wood_crate")]
    [InlineData("lantern", "iron_wall")]
    public void FurnitureWhereTheOldWallStood_IsNoWall(string left, string right)
    {
        var (server, pilot) = Loaded(Drone, ReportedHull);
        Stand(server, pilot, 1, -2);
        foreach (var (x, item) in new[] { (0, left), (2, right) })
        {
            Assert.Empty(Answers(pilot, () => Build(server, x, 1, 0, item)));
            AssertHatch(server, 0, 2, -8);
        }

        (server, _) = Restarted(server);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldNote)]
    public void FurnitureAlreadyInTheSave_IsNoWallEither(int? note)
    {
        var (server, _) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            c[new Vector3i(0, 1, 0)] = "flower_pot";
            c[new Vector3i(2, 1, 0)] = "rug";
        }, note);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldNote)]
    public void ThingsOnTheDeckBehindTheDoor_LeaveItWhereItIs(int? note)
    {
        var (server, pilot) = Loaded(Drone, c => { ReportedHull(c); Deck(c); }, note);
        AssertHatch(server, 0, 2, -8);
        Stand(server, pilot, 1, -7);

        void Put(int x, int y, int z, string item)
        {
            Assert.Empty(Answers(pilot, () => Build(server, x, y, z, item)));
            AssertHatch(server, 0, 2, -8);
        }

        Put(1, 1, -9, "rug");
        for (int x = 0; x <= 2; x++) { Put(x, 1, -10, "iron_wall"); } // a railing
        for (int y = 2; y <= 3; y++) { Put(1, y, -10, "iron_wall"); } // a mast in the middle of it
        Mine(server, 0, 1, -10);
        Put(0, 1, -10, "door_slide"); // the player's own door

        (server, _) = Restarted(server);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldNote)]
    public void OwnDoorsAcrossTheWholeWayOut_KeepTheHatch_UnlessItWasTakenOutOnce(int? note)
    {
        var (server, pilot) = Loaded(Drone, c => { ReportedHull(c); Deck(c); }, note);
        Stand(server, pilot, 1, -7);
        Build(server, 0, 1, -10, "door_slide");
        Build(server, 1, 1, -10, "door_slide");
        AssertHatch(server, 0, 2, -8);

        var answers = Answers(pilot, () => Build(server, 2, 1, -10, "door_slide"));
        if (note is null)
        {
            Assert.Empty(answers);
            AssertHatch(server, 0, 2, -8);
        }
        else
        {
            Assert.Equal(new[] { "@srv.ship.hatch_gone" }, answers); // never without a word
            AssertNoHatch(server);
        }
    }

    [Theory]
    [InlineData(null, 1, 0, 2, -7)] // the middle: the next row of the tunnel is still open
    [InlineData(OldNote, 1, 0, 2, -7)]
    [InlineData(OldNote, 0, 1, 2, -8)] // the side: the hatch fills the rest
    public void OneDoorAlreadyHungInTheWideOpening_TheHatchClosesTheRest(int? note, int door, int first, int last, int z)
    {
        var (server, _) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            c[new Vector3i(door, 1, -8)] = "door_energy";
        }, note);
        var hatch = Assert.Single(Saved(server));
        Assert.Equal((first, last, z), (hatch.First, hatch.Last, hatch.Cell.Z));
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void AnOpeningTheOwnerClosedWithDoorsOfTheirOwn_GetsNoHatchThatWasTakenOut()
    {
        var (server, _) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            for (int x = 0; x <= 2; x++) { c[new Vector3i(x, 1, -8)] = "door_energy"; }
        }, OldNote);
        Assert.Empty(Saved(server));
        AssertTight(server, cabin: true, hall: true);
    }

    // ---------------- It moves only where that makes the ship airtight ----------------

    [Theory]
    [InlineData("scout", 5, 1, 3)]
    [InlineData("courier", 5, 1, 3)]
    [InlineData(Drone, 3, 1, 1)]
    public void ASternInOtherBlocks_KeepsTheHatch_WhenTheRoomBehindHasItsOwnDoor(string ship, int width, int first, int last)
    {
        var (server, _) = Loaded(ship, c => RoomWithItsOwnDoor(c, width));
        AssertRearHatch(server, first, last, 0);

        // Swapped from outside, block by block.
        server.EnterSpace("Pilot");
        server.EnterShipInterior("Pilot");
        server.StartEvaFromShip("Pilot");
        foreach (int x in new[] { 0, width - 1 })
        {
            for (int y = 1; y <= 3; y++)
            {
                Mine(server, x, y, 0);
                Build(server, x, y, 0, "steel_floor");
            }
        }

        server.EnterShipInterior("Pilot");
        AssertRearHatch(server, first, last, 0);
        AssertTight(server, cabin: true, hall: true);
        (server, _) = Restarted(server);
        AssertRearHatch(server, first, last, 0);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void ASternInOtherBlocks_KeepsTheHatch_BehindAPorch()
    {
        var (server, _) = Loaded("scout", c =>
        {
            for (int x = 0; x <= 4; x++)
            {
                for (int z = -3; z <= -1; z++)
                {
                    c[new Vector3i(x, 0, z)] = "iron_wall";
                    c[new Vector3i(x, 4, z)] = "iron_wall";
                }

                for (int y = 1; x % 4 == 0 && y <= 3; y++)
                {
                    c[new Vector3i(x, y, 0)] = "steel_floor";
                    c[new Vector3i(x, y, -3)] = "iron_wall"; // the porch's posts
                }
            }
        });
        AssertHatch(server, 1, 3, 0);
        Assert.True(server.ShipCellSealedForTest("Pilot", 2, 1, 1));
    }

    [Theory]
    [InlineData(1)] // a railing
    [InlineData(3)] // posts up to the roof
    public void ARoofOverTheDeck_LeavesTheHatchInTheOuterWall(int height)
    {
        var (server, pilot) = Loaded(Drone, c => { ReportedHull(c); Deck(c); });
        Stand(server, pilot, 1, -7);
        for (int z = -10; z <= -9; z++)
        {
            foreach (int x in new[] { -1, 3 })
            {
                Build(server, x, 0, z);
                for (int y = 1; y <= height && (z == -10 || y == 1); y++) { Build(server, x, y, z); }
            }
        }

        for (int z = -9; z >= -10; z--)
        {
            for (int x = -1; x <= 3; x++) { Build(server, x, 4, z); }
        }

        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
        (server, _) = Restarted(server);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void AnInnerWallWhereTheSternWas_GetsTheHatchOnlyWhileTheHallHasAHole()
    {
        var (server, pilot) = Loaded(Drone, ReportedHull);
        Stand(server, pilot, 1, -2);
        foreach (int x in new[] { -2, -1, 0, 2, 3, 4 })
        {
            for (int y = 1; y <= 4; y++) { Build(server, x, y, 0); }
            AssertHatch(server, 0, 2, -8);
        }

        AssertTight(server, cabin: true, hall: true);

        Mine(server, 1, 5, -3); // high above every doorway
        AssertHatch(server, 1, 1, 0);
        AssertTight(server, cabin: true, hall: false);

        Build(server, 1, 5, -3);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
    }

    [Theory]
    [InlineData(0, 2, 4)] // the ship's own roof height: the side walls frame every row of the hall
    [InlineData(-1, 3, 4)]
    [InlineData(-2, 4, 4)]
    [InlineData(-2, 4, 5)]
    public void AHoleAnywhereInTheHall_LeavesTheHatchInTheOuterWall(int left, int right, int roof)
    {
        var (server, pilot) = Loaded(Drone, c => Hall(c, 3, left, right, roof, 0, 2));
        Stand(server, pilot, 1, -3);
        foreach (var (x, y, z) in new[] { (1, roof, -4), (1, roof, -1), (left - 1, 2, -3), (right + 1, 1, -1) })
        {
            Mine(server, x, y, z);
            AssertHatch(server, 0, 2, -8);
            AssertTight(server, cabin: false, hall: false);
            Build(server, x, y, z, "glass"); // a window in its place
            AssertHatch(server, 0, 2, -8);
            AssertTight(server, cabin: true, hall: true);
        }

        Mine(server, 1, roof, -4);
        (server, _) = Restarted(server);
        AssertHatch(server, 0, 2, -8);
    }

    [Theory]
    [InlineData(0, 2, "rug")]
    [InlineData(1, 1, "wood_crate")]
    public void ThingsRightInsideTheDoor_LeaveItWhereItIs(int first, int last, string item)
    {
        var (server, pilot) = Loaded(Drone, c => Hall(c, 3, -2, 4, 5, first, last));
        Stand(server, pilot, 1, -5);
        for (int x = first; x <= last; x++)
        {
            Assert.Empty(Answers(pilot, () => Build(server, x, 1, -7, item)));
            AssertHatch(server, first, last, -8);
        }

        AssertTight(server, cabin: true, hall: true);
        (server, _) = Restarted(server);
        AssertHatch(server, first, last, -8);
    }

    [Fact]
    public void ACoveredDeckWithPosts_DoesNotGetTheHatch_WhenTheHallHasAHole()
    {
        var (server, pilot) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            for (int x = -1; x <= 3; x++)
            {
                for (int z = -10; z <= -9; z++)
                {
                    c[new Vector3i(x, 0, z)] = "iron_wall";
                    c[new Vector3i(x, 4, z)] = "iron_wall";
                }

                for (int y = 1; x is -1 or 3 && y <= 3; y++) { c[new Vector3i(x, y, -10)] = "iron_wall"; }
            }
        });
        AssertHatch(server, 0, 2, -8);
        Stand(server, pilot, 1, -4);
        Mine(server, -3, 3, -4);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: false, hall: false);
    }

    [Theory]
    [InlineData("scout", 5, 1, 3)]
    [InlineData("courier", 5, 1, 3)]
    [InlineData(Drone, 3, 1, 1)]
    [InlineData("hauler", 7, 2, 4)]
    public void ASternInOtherBlocks_KeepsTheHatch_WhileTheRoomBehindCannotBeClosed(string ship, int width, int first, int last)
    {
        var (server, _) = Flying(ship);
        var design = server.BuildShipStructureForTest("Pilot");
        (server, var pilot) = Loaded(ship, c =>
        {
            RoomWithItsOwnDoor(c, width);
            for (int x = 0; x < width; x++)
            {
                for (int y = 1; y <= 3; y++)
                {
                    c[new Vector3i(x, y, -5)] = null; // open at the back
                    if (!design.Get(new Vector3i(x, y, 0)).IsAir) { c[new Vector3i(x, y, 0)] = "steel_floor"; }
                }
            }

            c[new Vector3i(HatchX(server), 4, -2)] = null;
        });
        AssertRearHatch(server, first, last, 0);
        AssertTight(server, cabin: true, hall: false);

        // With the last block of its roof the room can be closed: the hatch does that, and cabin and room have air.
        Stand(server, pilot, HatchX(server), -2);
        Build(server, HatchX(server), 4, -2);
        AssertRearHatch(server, 0, width - 1, -5);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void TwoDoorsOfTheDesign_NeverShareAnOpening_WhenTheOuterRingComesDown()
    {
        // The rear hatch was taken out in v2026.12.27, the inner door hangs by hand one row inside the outer opening.
        var (server, pilot) = Loaded("courier", c =>
        {
            RoomWithItsOwnDoor(c, 5);
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 1; x <= 3; x++) { c[new Vector3i(x, y, -5)] = null; }
                foreach (int x in new[] { 0, 4 })
                {
                    c[new Vector3i(x, y, 0)] = null;
                    c[new Vector3i(x, y, -4)] = "iron_wall";
                }
            }
        }, OldNote);
        AssertRearHatch(server, 1, 3, -5);
        var inner = Assert.Single(server.BuildShipStructureForTest("Pilot").DoorCells, d => d.Z > 0);
        Stand(server, pilot, inner.X, inner.Z - 1);
        server.Tick(0.6);
        server.Tick(0.6);
        var aimed = Centre(server.LandedShipBoundsForTest("Pilot").Origin, inner.X, 1, inner.Z).ToBlock();
        server.HandlePayloadForTest(pilot.ConnectionId, NetCodec.Encode(new MineBlockIntent { X = aimed.X, Y = aimed.Y, Z = aimed.Z }));
        Stand(server, pilot, 2, -2);
        Assert.Empty(Answers(pilot, () => Build(server, 2, 1, -4, "door_energy")));
        AssertRearHatch(server, 1, 3, -4);

        Assert.Contains("@srv.ship.hatch_gone", Answers(pilot, () =>
        {
            for (int x = 1; x <= 3; x++) { Mine(server, x, 4, -5); }
        }));
        Assert.Equal((1, 1, 3, -4, true), Assert.Single(Hanging(server)));
        (server, _) = Restarted(server);
        Assert.Equal((1, 1, 3, -4, true), Assert.Single(Hanging(server)));
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void OneMoreRoomBehindTheDoor_WithADoorOfThePlayersOwn_LeavesTheHatchBetweenTheRooms()
    {
        var (server, _) = Loaded(Drone, c =>
        {
            ReportedHull(c);
            for (int x = -2; x <= 4; x++)
            {
                for (int z = -12; z <= -9; z++)
                {
                    c[new Vector3i(x, 0, z)] = "iron_wall";
                    c[new Vector3i(x, 4, z)] = "iron_wall";
                    for (int y = 1; y <= 3; y++)
                    {
                        if (x is -2 or 4 || (z == -12 && x != 1)) { c[new Vector3i(x, y, z)] = "iron_wall"; }
                    }
                }
            }

            c[new Vector3i(1, 1, -12)] = "door_energy";
        });
        AssertRearHatch(server, 0, 2, -8);
        AssertTight(server, cabin: true, hall: true);
        Assert.True(server.ShipCellSealedForTest("Pilot", 1, 1, -10));
    }

    [Fact]
    public void AnInnerDoorHungInTheOuterOpening_KeepsIt_WhenTheShipIsBuiltAgainFromItsEdits()
    {
        // The Courier's inner door hangs in the hall's outer opening by its owner's wish; the old stern is gone.
        var (server, _) = Flying("courier");
        var inner = Assert.Single(server.BuildShipStructureForTest("Pilot").DoorCells, d => d.Z != 0);
        var note = new Vector3i(inner.X, inner.Y - 4096, inner.Z);
        (server, _) = Loaded("courier", c => Hall(c, 5, 0, 4, 4, 1, 3));
        string store = Ship + "#" + server.ActiveShipId;
        int packed = ((2 + 512) << 20) | ((1 + 512) << 10) | (-8 + 512);
        _repo!.SetStructureBlock(store, note, 0, 1, packed);
        (server, _) = Restarted(server);

        var s = server.BuildShipStructureForTest("Pilot");
        var outer = Assert.Single(s.DoorCells.Select(c => s.Hatches!.At(c)).OfType<HullHatch>(), h => h.Cell!.Value.Z == -8);
        Assert.Equal((inner, HatchNote.Hung), (outer.Design, outer.Note));
    }

    // ---------------- By hand: one energy door in the opening ----------------

    [Theory]
    [InlineData(0, 2, 0, 1)]
    [InlineData(0, 2, 1, 3)] // the lintel of the middle column
    [InlineData(0, 2, 2, 3)]
    [InlineData(0, 3, 3, 1)]
    [InlineData(-1, 3, -1, 2)]
    [InlineData(-1, 3, 3, 1)]
    [InlineData(-2, 4, -2, 1)]
    [InlineData(-2, 4, 4, 2)]
    public void OneEnergyDoor_AnywhereInTheOpening_FillsItWhole(int first, int last, int x, int y)
    {
        var (server, pilot) = Loaded(Drone, c => Hall(c, 3, -2, 4, 5, first, last), NewNote);
        AssertNoHatch(server);
        Stand(server, pilot, 1, -5);

        Assert.Empty(Answers(pilot, () => Build(server, x, y, -8, "door_energy")));

        AssertHatch(server, first, last, -8);
        AssertTight(server, cabin: true, hall: true);
        (server, pilot) = Restarted(server);
        AssertHatch(server, first, last, -8);
        TakeOut(server, pilot);
    }

    [Fact]
    public void TheOpeningTheOwnerChose_WalledUpAndOpenedAgain_TheSternStaysWithoutADoor()
    {
        var (server, pilot) = Loaded(Drone, ReportedHull, NewNote);
        Stand(server, pilot, 1, -5);
        Build(server, 1, 1, -7, "door_energy"); // not the outermost row: the owner's choice counts
        AssertHatch(server, 0, 2, -7);

        // Narrower it still is the opening he chose.
        Opening(0, 0, (x, y) => Build(server, x, y, -7));
        AssertHatch(server, 1, 2, -7);

        Assert.Equal(new[] { "@srv.ship.hatch_gone" }, Answers(pilot, () => Opening(1, 2, (x, y) => Build(server, x, y, -7))));
        AssertNoHatch(server);
        (server, pilot) = Restarted(server);
        AssertNoHatch(server);

        Stand(server, pilot, 1, -5);
        Opening(0, 2, (x, y) => Mine(server, x, y, -7));
        AssertHatch(server, 0, 2, -7);
    }

    [Fact]
    public void ALostHatch_GoesWhereItsOwnerHangsADoor_InASideWallToo()
    {
        // The old stern walled up: the hatch is gone, not taken out. The hall's side wall has an opening three wide.
        var (server, pilot) = Loaded(Drone, c =>
        {
            Hall(c, 3, 0, 2, 4, 0, 2);
            for (int z = -8; z <= -6; z++) { Opening(0, 2, (x, y) => c[new Vector3i(x, y, z)] = "iron_wall"); }
            Opening(0, 2, (x, y) => c[new Vector3i(x, y, 0)] = "iron_wall");
            Opening(-4, -2, (z, y) => c[new Vector3i(3, y, z)] = null);
        });
        AssertNoHatch(server);
        Stand(server, pilot, 1, -3);

        Assert.Empty(Answers(pilot, () => Build(server, 3, 2, -4, "door_energy")));

        Assert.Equal((1, -4, -2, 3, false), Assert.Single(Hanging(server)));
        Assert.True(server.ShipCellSealedForTest("Pilot", 1, 1, -3));
        (server, _) = Restarted(server);
        Assert.Equal((1, -4, -2, 3, false), Assert.Single(Hanging(server)));
        server.EnterSpace("Pilot");
        Assert.Equal(9, SentHatchCells().Count(c => c.X == 3 && c.Z >= -4 && c.Z <= -2));
    }

    [Fact]
    public void AOneCellOpening_KeepsAnOrdinaryDoor()
    {
        var (server, pilot) = Loaded(Drone, c => Hall(c, 3, -2, 4, 5, 1, 1), NewNote);
        Stand(server, pilot, 1, -5);

        Assert.Empty(Answers(pilot, () => Build(server, 1, 1, -8, "door_energy")));

        Assert.Equal(new Vector3i(1, 1, -8), Assert.Single(server.PlacedShipDoorsForTest("Pilot")).Cell);
        Assert.Empty(Saved(server).Where(h => !server.PlacedShipDoorsForTest("Pilot").Any(p => p.Cell == h.Cell)));
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void ASlideDoorInTheOuterOpening_IsAnOrdinaryDoor()
    {
        var (server, pilot) = Loaded(Drone, ReportedHull, NewNote);
        Stand(server, pilot, 1, -5);
        Build(server, 0, 1, -8, "door_slide");
        Assert.Single(server.PlacedShipDoorsForTest("Pilot"));
        AssertNoHatch(server);
    }
}
